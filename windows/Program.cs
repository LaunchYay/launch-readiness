// The window. With an address behind its name it prints the report instead: LaunchReadiness.exe example.com
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LaunchReadiness
{
    static class Program
    {
        [DllImport("kernel32.dll")] static extern bool AttachConsole(int process);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] a)
        {
            ServicePointManager.SecurityProtocol = 0; // what Windows itself finds good
            ServicePointManager.DefaultConnectionLimit = 8;
            if (a.Length > 0 && a[0] != "/show")
            {
                AttachConsole(-1);
                bool read;
                var found = Checker.Look(a[0], 25, out read);
                Console.WriteLine();
                Console.Write(Checker.Report(a[0], found));
                return !read ? 2 : found.Any(x => x.Level == "mend") ? 1 : 0;
            }
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Window(a.Length > 1 ? a[1] : null));
            return 0;
        }
    }

    sealed class Window : Form
    {
        readonly TextBox address = new TextBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 11f), AccessibleName = "Address of your home page" };
        readonly Button go = new Button { Text = "&Check", AutoSize = true, Dock = DockStyle.Right, MinimumSize = new Size(110, 0) };
        readonly ListView list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, ShowGroups = true, BorderStyle = BorderStyle.None, ShowItemToolTips = true, AccessibleName = "What was found" };
        readonly TextBox whole = new TextBox { Dock = DockStyle.Bottom, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Height = 64, BackColor = SystemColors.Window, AccessibleName = "The chosen line in full" };
        readonly Label told = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        readonly Button copy = new Button { Text = "C&opy report", AutoSize = true, Enabled = false }, save = new Button { Text = "&Save report", AutoSize = true, Enabled = false };
        List<Finding> found = new List<Finding>();
        string of = "";

        public Window(string first)
        {
            Text = "Launch Readiness";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(900, 640);
            MinimumSize = new Size(560, 400);
            StartPosition = FormStartPosition.CenterScreen;
            AcceptButton = go;

            var intro = new Label { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 8), Text = "The address of your home page. A local one works too, such as localhost:3000." };
            var row = new Panel { Dock = DockStyle.Top, Height = 34 };
            row.Controls.Add(address); row.Controls.Add(go);
            var top = new Panel { Dock = DockStyle.Top, Height = 80, Padding = new Padding(14, 12, 14, 6) };
            top.Controls.Add(row); top.Controls.Add(intro);

            list.Columns.Add("", 110); list.Columns.Add("What", 200); list.Columns.Add("Found", 540);
            list.Groups.Add("mend", "To mend: this hurts a launch");
            list.Groups.Add("look", "To look at: this needs your judgment");
            list.Groups.Add("unread", "Couldn't be read: this says nothing about the page");
            list.Groups.Add("ok", "Fine");
            list.Resize += (s, e) => Fit();
            list.SelectedIndexChanged += (s, e) => whole.Text = list.SelectedItems.Count == 0 ? "" : list.SelectedItems[0].SubItems[1].Text + ": " + list.SelectedItems[0].SubItems[2].Text;

            var made = new LinkLabel { Text = "Made by LaunchYay", AutoSize = true, Margin = new Padding(12, 9, 0, 0) };
            made.LinkClicked += (s, e) => Open("https://launchyay.com");
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false };
            buttons.Controls.Add(copy); buttons.Controls.Add(save); buttons.Controls.Add(made);
            var foot = new Panel { Dock = DockStyle.Bottom, Height = 48, Padding = new Padding(14, 7, 14, 7) };
            foot.Controls.Add(told); foot.Controls.Add(buttons);

            Controls.Add(list); Controls.Add(whole); Controls.Add(top); Controls.Add(foot);
            told.Text = "It only reads your page, its picture, robots.txt and own links. Nothing is sent anywhere else.";
            go.Click += async (s, e) => await Check();
            copy.Click += (s, e) => { Clipboard.SetText(Checker.Report(of, found)); told.Text = "The report is on your clipboard."; };
            save.Click += (s, e) => Save();
            Shown += async (s, e) => { Fit(); address.Focus(); if (first != null) { address.Text = first; await Check(); } };
        }

        void Fit() { if (list.Columns.Count == 3) list.Columns[2].Width = Math.Max(200, list.ClientSize.Width - list.Columns[0].Width - list.Columns[1].Width - 4); }

        static void Open(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception) { } }

        async Task Check()
        {
            var url = address.Text.Trim();
            if (url == "") { told.Text = "Type the address of your home page first."; address.Focus(); return; }
            go.Enabled = copy.Enabled = save.Enabled = false;
            UseWaitCursor = true;
            list.Items.Clear(); whole.Text = "";
            bool read = false;
            Action<string> tell = x => { if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)(() => told.Text = x)); };
            try { found = await Task.Run(() => Checker.Look(url, 25, out read, tell)); }
            catch (Exception e) { found = new List<Finding> { new Finding { Level = "unread", Check = "page opens", Found = e.Message } }; }
            if (IsDisposed) return;
            of = url;
            list.BeginUpdate();
            foreach (var level in Checker.Levels)
                foreach (var x in found.Where(y => y.Level == level))
                    list.Items.Add(new ListViewItem(new[] { Checker.Word(level), x.Check, x.Found }, list.Groups[level])
                    {
                        UseItemStyleForSubItems = false, ToolTipText = x.Found,
                        ForeColor = SystemInformation.HighContrast ? SystemColors.WindowText : level == "mend" ? Color.Firebrick : level == "look" ? Color.FromArgb(150, 85, 0) : level == "ok" ? Color.FromArgb(20, 110, 50) : Color.DimGray
                    });
            list.EndUpdate();
            int mend = found.Count(x => x.Level == "mend"), look = found.Count(x => x.Level == "look");
            await Task.Delay(50); // after the last word of the check itself
            told.Text = !read ? "The page couldn't be read. That says nothing about the page." : mend == 0 && look == 0 ? "Nothing to mend." : mend + " to mend, " + look + " to look at.";
            UseWaitCursor = false;
            go.Enabled = copy.Enabled = save.Enabled = true;
            address.Focus(); address.SelectAll();
        }

        void Save()
        {
            using (var ask = new SaveFileDialog { Filter = "Text|*.txt", FileName = "launch-readiness.txt" })
                if (ask.ShowDialog(this) == DialogResult.OK)
                    try { File.WriteAllText(ask.FileName, Checker.Report(of, found)); told.Text = "Saved: " + ask.FileName; }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }
}
