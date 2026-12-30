// Holds Check.cs against what check_page.py says of each made-up page in ../../test. Nothing goes out to the web.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using System.Text.Json; using System.Text.RegularExpressions; using LaunchReadiness;
static class Same
{
    // Python writes a text with an apostrophe between double quotes; the seconds and an error's own words are other ones here.
    static string Plain(string level, string check, string found) => level + " | " + check + " | " + Regex.Replace(Regex.Replace(found.Replace('"', '\''), @" in \d+\.\d s, .*$", ""), "^no answer: .*", "no answer");
    static int Main(string[] a)
    {
        if (a.Length > 1 && a[0] == "live") { Console.Write(Checker.Report(a[1], Checker.Look(a[1], 25, out _))); return 0; }
        var from = a.Length > 0 ? a[0] : "../../test";
        var cases = JsonDocument.Parse(File.ReadAllText(Path.Combine(from, "cases.json"))).RootElement;
        var said = JsonDocument.Parse(File.ReadAllText(Path.Combine(from, "said.json"))).RootElement;
        int other = 0, all = 0;
        foreach (var c in cases.EnumerateArray())
        {
            all++;
            string name = c.GetProperty("name").GetString(), at = c.GetProperty("at").GetString();
            Checker.Get = (url, limit) =>
            {
                var r = new Answer { Final = url, Status = 404 };
                if (url == at)
                {
                    r.Status = c.TryGetProperty("code", out var code) ? code.GetInt32() : 200;
                    r.Kind = c.TryGetProperty("kind", out var kind) ? kind.GetString() : "text/html; charset=utf-8";
                    r.Robots = c.TryGetProperty("robots", out var robots) ? robots.GetString() : "";
                    r.Body = Encoding.UTF8.GetBytes(string.Join("\n", c.GetProperty("html").EnumerateArray().Select(x => x.GetString())));
                }
                else if (c.TryGetProperty("there", out var there) && there.TryGetProperty(url, out var t))
                {
                    r.Status = t[0].GetInt32(); var b = Convert.FromBase64String(t[1].GetString()); int pad = t.GetArrayLength() > 2 ? t[2].GetInt32() : 0;
                    if (pad > b.Length) Array.Resize(ref b, pad);
                    r.Body = b.Length > limit ? b.Take(limit).ToArray() : b;
                }
                return r;
            };
            var now = Checker.Look(at, 25, out _).Select(x => Plain(x.Level, x.Check, x.Found)).ToList();
            var was = said.GetProperty(name).EnumerateArray().Select(x => Plain(x[0].GetString(), x[1].GetString(), x[2].GetString())).ToList();
            if (now.SequenceEqual(was)) continue;
            other++;
            Console.WriteLine(name + ":\n" + string.Join("\n", now.Except(was).Select(x => "  Check.cs      " + x).Concat(was.Except(now).Select(x => "  check_page.py " + x))));
        }
        Console.WriteLine(all + " pages, " + other + " otherwise than check_page.py");
        return other > 0 ? 1 : 0;
    }
}
