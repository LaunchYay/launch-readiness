// Looks at a home page the way a stranger, a chat app and a search engine get it. It only reads (GET).
// The same rules as check_page.py: test/ holds the two against each other.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace LaunchReadiness
{
    public sealed class Finding { public string Level, Check, Found; }

    public sealed class Answer
    {
        public int Status; // 0: nobody can say, -1: there is no such place
        public string Final, Kind = "", Robots = "", Mitigated = "", Why = "";
        public byte[] Body = new byte[0];
    }

    public static class Checker
    {
        public const string Version = "1.0.1";
        const string Agent = "Mozilla/5.0 (compatible; launch-readiness/1.1; +https://github.com/LaunchYay/launch-readiness)";
        const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex Default = new Regex(@"^(?:vite(?: app| \+ [\w+ ]+)?|create next app|react app|home(?: ?page)?|untitled(?: document)?|document|index)$", I);
        static readonly Regex Vague = new Regex(@"^home(?: ?page)?\s*[•·|:–—-]\s", I);
        static readonly Regex Unfinished = new Regex(@"(?i:lorem ipsum)|\bTODO\b|\bFIXME\b"); // "todo" is Spanish for "all"
        static readonly Regex Example = new Regex(@"your (?:company|product|tagline) here|john doe|jane doe|acme inc", I);
        static readonly Regex Wall = new Regex(@"just a moment|attention required|checking your browser|security check|(are|re) (you )?(a )?human|not a robot|you a robot|robot check|client challenge|access denied|(request|page|you) (was |were |has been |have been )?(rejected|blocked|denied)|captcha|one moment|please wait|bot verification|human verification|ddos", I);
        static readonly Regex WallCode = new Regex(@"_cf_chl_opt|_Incapsula_Resource|captcha-delivery\.com|px-captcha|sgcaptcha|awsWafCookieDomainList");
        static readonly string[] SearchRobots = { "Googlebot", "Bingbot", "OAI-SearchBot" };
        const int PictureMost = 5000000, WhatsApp = 600;

        /// <summary>How a page is fetched. The test puts made-up pages here.</summary>
        public static Func<string, int, Answer> Get = Fetch;

        static Answer Fetch(string url, int limit)
        {
            var a = new Answer { Final = url };
            try
            {
                var ask = (HttpWebRequest)WebRequest.Create(url);
                ask.UserAgent = Agent;
                ask.Accept = "*/*";
                ask.Timeout = ask.ReadWriteTimeout = 15000;
                ask.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                ask.CookieContainer = new CookieContainer(); // some sites send a visitor round until a cookie sticks
                HttpWebResponse r;
                try { r = (HttpWebResponse)ask.GetResponse(); }
                catch (WebException e) when (e.Response is HttpWebResponse) { r = (HttpWebResponse)e.Response; }
                using (r)
                {
                    a.Status = (int)r.StatusCode;
                    a.Final = r.ResponseUri.AbsoluteUri;
                    a.Kind = r.ContentType ?? "";
                    a.Robots = r.Headers["X-Robots-Tag"] ?? "";
                    a.Mitigated = r.Headers["Cf-Mitigated"] ?? "";
                    if (a.Status < 200 || a.Status > 299) return a;
                    using (var from = r.GetResponseStream())
                    using (var to = new MemoryStream())
                    {
                        var part = new byte[16384];
                        int n;
                        while (to.Length < limit && (n = from.Read(part, 0, (int)Math.Min(part.Length, limit - to.Length))) > 0) to.Write(part, 0, n);
                        a.Body = to.ToArray();
                        if (to.Length >= limit) ask.Abort();
                    }
                }
            }
            catch (WebException e)
            {
                a.Status = e.Status == WebExceptionStatus.NameResolutionFailure || e.Status == WebExceptionStatus.ConnectFailure ? -1 : 0;
                a.Why = e.Message;
                a.Body = new byte[0];
            }
            catch (Exception e) { a.Status = 0; a.Why = e.Message; a.Body = new byte[0]; }
            return a;
        }

        /// <summary>Whether an answer says that a page isn't there, or that its server fails. Any other error can be about who asks: a person may get it.</summary>
        static bool Broken(int status) { return status == 404 || status == 410 || status >= 500 && status < 600 && status != 503; }

        /// <summary>Get, and once more when it failed: it may have been a moment.</summary>
        static Answer Sure(string url, int limit)
        {
            var got = Get(url, limit);
            return got.Status < 0 || got.Status >= 500 && Broken(got.Status) ? Get(url, limit) : got;
        }

        /// <summary>Whether a robots.txt lets a robot open a path: its own group, or else the one for all. The longest rule wins, and of two as long the one that allows (RFC 9309).</summary>
        public static bool LetsIn(string robots, string name, string path)
        {
            var mine = new List<string[]>(); var everybody = new List<string[]>(); var here = new List<List<string[]>>();
            bool listing = false, named = false;
            foreach (var line in Regex.Split(robots.TrimStart('\ufeff'), "\r\n|\r|\n"))
            {
                var bare = line.Split('#')[0]; int at = bare.IndexOf(':');
                if (at < 0) continue;
                string key = bare.Substring(0, at).Trim().ToLowerInvariant(), value = bare.Substring(at + 1).Trim();
                if (key == "user-agent")
                {
                    var who = value.Split('/')[0].ToLowerInvariant();
                    if (!listing) here = new List<List<string[]>>();
                    if (who == name.ToLowerInvariant()) { here.Add(mine); named = true; } else if (who == "*") here.Add(everybody);
                    listing = true;
                }
                else if (key == "allow" || key == "disallow" || key == "crawl-delay" || key == "content-signal")
                {
                    listing = false;
                    if (value != "" && key.EndsWith("allow")) foreach (var group in here) group.Add(new[] { key, value });
                }
            }
            int best = -1; bool allowed = true;
            foreach (var rule in named ? mine : everybody)
            {
                var how = "^" + string.Join(".*", rule[1].TrimEnd('$').Split('*').Select(Regex.Escape)) + (rule[1].EndsWith("$") ? "$" : "");
                if (Regex.IsMatch(path, how) && (rule[1].Length > best || rule[1].Length == best && rule[0] == "allow")) { best = rule[1].Length; allowed = rule[0] == "allow"; }
            }
            return allowed;
        }

        sealed class Page
        {
            public Dictionary<string, string> Meta = new Dictionary<string, string>(), Rel = new Dictionary<string, string>();
            public List<string> Links = new List<string>();
            public int H1; public string Lang = "", Title = "", Text = "";
        }

        static string One(string s) { return Regex.Replace(s, @"\s+", " ").Trim(); }

        static Dictionary<string, string> Attributes(string s)
        {
            var a = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(s, @"([^\s=/>""']+)(?:\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+)))?"))
                a[m.Groups[1].Value.ToLowerInvariant()] = WebUtility.HtmlDecode(m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Value);
            return a;
        }

        static string Of(Dictionary<string, string> a, string key) { string v; return a.TryGetValue(key, out v) ? v : ""; }

        static Page Read(string html)
        {
            var p = new Page();
            html = Regex.Replace(html, @"<!--[\s\S]*?-->", " ");
            var t = Regex.Match(Regex.Replace(html, @"<svg\b[\s\S]*?</svg>", " ", I), @"<title\b[^>]*>([\s\S]*?)</title>", I);
            p.Title = t.Success ? One(WebUtility.HtmlDecode(t.Groups[1].Value)) : "";
            var bare = Regex.Replace(html, @"<(script|style|noscript|template|svg)\b[^>]*>[\s\S]*?</\1\s*>", " ", I);
            foreach (Match m in Regex.Matches(bare, @"<(html|meta|link|a|h1)\b((?:""[^""]*""|'[^']*'|[^>""'])*)>", I))
            {
                var a = Attributes(m.Groups[2].Value);
                switch (m.Groups[1].Value.ToLowerInvariant())
                {
                    case "html": p.Lang = Of(a, "lang"); break;
                    case "h1": p.H1++; break;
                    case "a": if (a.ContainsKey("href")) p.Links.Add(a["href"].Trim()); break;
                    case "meta":
                        var n = (Of(a, "property") != "" ? Of(a, "property") : Of(a, "name")).ToLowerInvariant();
                        if (n != "" && !p.Meta.ContainsKey(n)) p.Meta[n] = Of(a, "content").Trim();
                        break;
                    default:
                        foreach (var r in Regex.Split(Of(a, "rel").ToLowerInvariant(), @"\s+")) if (r != "" && !p.Rel.ContainsKey(r)) p.Rel[r] = Of(a, "href");
                        break;
                }
            }
            bare = Regex.Replace(bare, @"<title\b[^>]*>[\s\S]*?</title>", " ", I);
            p.Text = One(WebUtility.HtmlDecode(Regex.Replace(bare, @"<(?:""[^""]*""|'[^']*'|[^>""'])*>", " ")));
            return p;
        }

        /// <summary>The site of an address, to compare it: with www or without it is the same one.</summary>
        static string Site(Uri u) { return Regex.Replace(Host(u), @"^www\.", ""); }
        static string Host(Uri u) { return u.IdnHost.ToLowerInvariant() + (u.IsDefaultPort ? "" : ":" + u.Port); }

        static int Big(byte[] b, int i) { return b[i] << 8 | b[i + 1]; }
        static int Little(byte[] b, int i) { return b[i] | b[i + 1] << 8; }

        /// <summary>Width and height of a PNG, GIF, JPEG or WebP, or null.</summary>
        public static int[] Size(byte[] b)
        {
            Func<int, int, string> text = (i, n) => b.Length < i + n ? "" : Encoding.GetEncoding(28591).GetString(b, i, n);
            try
            {
                if (text(0, 8) == "\x89PNG\r\n\x1a\n") return new[] { Big(b, 16) << 16 | Big(b, 18), Big(b, 20) << 16 | Big(b, 22) };
                if (text(0, 3) == "GIF") return new[] { Little(b, 6), Little(b, 8) };
                if (text(0, 4) == "RIFF" && text(8, 4) == "WEBP")
                {
                    var kind = text(12, 4);
                    if (kind == "VP8X") return new[] { 1 + (Little(b, 24) | b[26] << 16), 1 + (Little(b, 27) | b[29] << 16) };
                    if (kind == "VP8L") { uint n = (uint)Little(b, 21) | (uint)Little(b, 23) << 16; return new[] { (int)(n & 0x3fff) + 1, (int)(n >> 14 & 0x3fff) + 1 }; }
                    if (kind == "VP8 ") return new[] { Little(b, 26) & 0x3fff, Little(b, 28) & 0x3fff };
                }
                if (b.Length > 2 && b[0] == 0xff && b[1] == 0xd8)
                {
                    int i = 2;
                    while (i + 9 < b.Length)
                    {
                        int m = b[i + 1];
                        if (b[i] != 0xff || m == 0xff) i++;
                        else if (m >= 0xc0 && m <= 0xcf && m != 0xc4 && m != 0xc8 && m != 0xcc) return new[] { Big(b, i + 7), Big(b, i + 5) };
                        else if (m >= 0xd0 && m <= 0xd9 || m == 1) i += 2;
                        else i += 2 + Big(b, i + 2);
                    }
                }
            }
            catch (IndexOutOfRangeException) { /* too short */ }
            return null;
        }

        static int Letters(string s) { return s.Length - s.Count(char.IsLowSurrogate); }

        static Uri To(Uri from, string address) { Uri u; return Uri.TryCreate(from, address, out u) ? u : null; }

        /// <summary>All findings for one page. Read is false when the page couldn't be opened, which says nothing about it.</summary>
        public static List<Finding> Look(string address, int most, out bool read, Action<string> tell = null)
        {
            tell = tell ?? (x => { });
            var o = new List<Finding>();
            Action<string, string, string> say = (level, check, found) => o.Add(new Finding { Level = level, Check = check, Found = found });
            address = address.Trim();
            var url = Regex.IsMatch(address, "^https?://", I) ? address : (Regex.IsMatch(address, @"^(localhost|127\.|\[::1\])", I) ? "http://" : "https://") + address;
            read = true;
            Uri asked;
            if (!Uri.TryCreate(url, UriKind.Absolute, out asked)) { read = false; say("unread", "page opens", "that is no web address"); return o; }
            tell("Opening " + url);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var page = Sure(url, 3000000);
            var kind = page.Kind.Split(';')[0].Trim().ToLowerInvariant();
            if (Broken(page.Status)) { say("mend", "page opens", "it gives an error: status " + page.Status); return o; }
            string unread = page.Status >= 400 ? "turned away, status " + page.Status
                : page.Status < 1 ? "no answer: " + page.Why
                : page.Status != 200 ? "status " + page.Status
                : page.Mitigated != "" ? "it wants to see a person first"
                : kind != "" && kind != "text/html" && kind != "application/xhtml+xml" ? "it is " + kind + " and no page"
                : page.Body.All(x => x == 32 || x >= 9 && x <= 13) ? "nothing came" : null;
            if (unread != null) { read = false; say("unread", "page opens", unread); return o; }
            var final = new Uri(page.Final);
            say("ok", "page opens", page.Final + " in " + (clock.ElapsedMilliseconds / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s, " + page.Body.Length / 1024 + " KB of HTML");
            Encoding letters = new UTF8Encoding(false);
            var charset = Regex.Match(page.Kind, @"charset=[""']?([^\s;""']+)", I);
            if (charset.Success) try { letters = Encoding.GetEncoding(charset.Groups[1].Value); } catch (ArgumentException) { }
            var html = letters.GetString(page.Body);
            var p = Read(html);
            if (Letters(p.Text) < 1200 && (Wall.IsMatch(p.Title) || WallCode.IsMatch(html))) { o.Clear(); read = false; say("unread", "page opens", "it wants to see a person first"); return o; }
            var m = p.Meta;
            var host = Host(final);
            bool local = Regex.IsMatch(host, @"^(localhost|127\.|0\.0\.0\.0|\[::1\]|::1)");

            // what a search engine and a chat app show
            int n = Letters(p.Title);
            if (p.Title == "") say("mend", "title", "none");
            else if (Default.IsMatch(p.Title)) say("mend", "title", "still a default: '" + p.Title + "'");
            else if (Vague.IsMatch(p.Title)) say("look", "title", "it begins with a word that says nothing: '" + p.Title + "'");
            else say(n <= 65 ? "ok" : "look", "title", n + " characters: '" + p.Title + "'");
            var d = Of(m, "description");
            n = Letters(d);
            if (d == "") say("mend", "description", "no meta description");
            else say(n >= 50 && n <= 170 ? "ok" : "look", "description", n + " characters: '" + d + "'");
            var pic = new[] { "og:image", "og:image:url", "twitter:image" }.Select(x => Of(m, x)).FirstOrDefault(x => x != "");
            if (pic == null) say("mend", "share picture", "no og:image, so a shared link shows no picture");
            else
            {
                tell("Opening the share picture");
                if (!Regex.IsMatch(pic, "^[a-z][a-z0-9+.-]*:", I)) say("mend", "share picture address", "og:image has to be a whole address, not '" + pic + "'");
                var at = To(final, pic);
                var r = at == null ? new Answer { Status = -1 } : Sure(at.AbsoluteUri, PictureMost + 1);
                var wh = Size(r.Body); int kb = r.Body.Length / 1024;
                double shape = wh == null || wh[1] == 0 ? 0 : (double)wh[0] / wh[1];
                if (r.Status != 200 && r.Status >= 0 && !Broken(r.Status)) say("unread", "share picture", pic + " couldn't be opened from here" + (r.Status > 0 ? ", status " + r.Status : ""));
                else if (r.Status != 200) say("mend", "share picture", pic + " answers " + (r.Status > 0 ? r.Status.ToString() : "nothing"));
                else if (r.Body.Length > PictureMost) say("look", "share picture", "over " + PictureMost / 1000000 + " MB, which some places don't take");
                else if (wh == null || wh[0] == 0 || wh[1] == 0) say("look", "share picture", pic + " opens, but isn't a PNG, JPEG, GIF or WebP that could be measured");
                else if (wh[0] < 600 || shape < 1.7 || shape > 2.1) say("look", "share picture", wh[0] + "x" + wh[1] + "; 1200x630 is shown large and uncut in most places");
                else say("ok", "share picture", wh[0] + "x" + wh[1] + ", " + kb + " KB");
                if (r.Status == 200 && kb >= WhatsApp && r.Body.Length <= PictureMost) say("look", "weight of the share picture", kb + " KB; WhatsApp asks for less than " + WhatsApp + " KB");
                if (Of(m, "twitter:card") != "summary_large_image") say("look", "card on X", "without twitter:card=summary_large_image the picture may be shown small");
            }

            // can it be found
            tell("Reading robots.txt");
            bool hidden = (Of(m, "robots") + " " + page.Robots).ToLowerInvariant().Contains("noindex");
            say(hidden ? "mend" : "ok", "open to search engines", hidden ? "noindex is set" : "no noindex");
            var robots = Get(new Uri(final, "/robots.txt").AbsoluteUri, 512000);
            if (robots.Status == 200 || robots.Status == 404 || robots.Status == 410) // without one every robot may come
            {
                var shut = SearchRobots.Where(x => robots.Status == 200 && !LetsIn(Encoding.UTF8.GetString(robots.Body), x, final.PathAndQuery)).ToArray();
                say(shut.Length > 0 ? "mend" : "ok", "robots.txt", shut.Length > 0 ? "keeps out " + string.Join(", ", shut) : "lets in " + string.Join(", ", SearchRobots));
            }
            var canon = Of(p.Rel, "canonical");
            var elsewhere = canon == "" ? final : To(final, canon) ?? final;
            if (Site(elsewhere) != Site(final) && Regex.IsMatch(Site(elsewhere), @"localhost|127\.0\.0\.1|\.vercel\.app|\.netlify\.app|\.pages\.dev")) say("mend", "canonical", "points to a test address: " + canon);
            else if (Site(elsewhere) != Site(final) && !local) say("mend", "canonical", "points to another host: " + canon);

            // what a visitor meets
            n = p.Text == "" ? 0 : p.Text.Split(' ').Length;
            say(n < 40 ? "mend" : "ok", "text without scripts", n + " word" + (n == 1 ? "" : "s") + " in the HTML that the server sends" + (n < 40 ? ": if a script draws the rest, many readers never see it" : ""));
            say(p.H1 == 1 ? "ok" : "look", "main heading", p.H1 + " h1");
            if (!m.ContainsKey("viewport")) say("mend", "phone", "no viewport, so a phone shows the wide page made small");
            if (p.Lang == "") say("look", "language", "no lang on <html>");
            if (!p.Rel.ContainsKey("icon"))
            {
                int s = Get(new Uri(final, "/favicon.ico").AbsoluteUri, 1).Status;
                if (s == 404 || s == 410) say("look", "icon", "no icon for the browser tab");
                else if (s != 200) say("unread", "icon", "/favicon.ico couldn't be opened from here" + (s > 0 ? ", status " + s : ""));
            }
            foreach (var x in new[] { Tuple.Create("left over from a template", Unfinished), Tuple.Create("words from an example", Example) }) // a page can also write about them
            {
                var left = x.Item2.Matches(p.Text).Cast<Match>().Select(y => y.Value).Distinct().OrderBy(y => y, StringComparer.Ordinal).ToArray();
                if (left.Length > 0) say("look", x.Item1, string.Join(", ", left));
            }
            int empty = p.Links.Count(h => h == "" || h == "#" || h.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase));
            if (empty > 0) say("look", "links to nowhere", empty + " links have no address (fine if a script handles them)");
            foreach (var x in new[] { new[] { "pric", "price" }, new[] { "privacy", "privacy" }, new[] { "terms", "terms" } })
                if (!p.Links.Any(h => h.ToLowerInvariant().Contains(x[0])) && !(x[0] == "pric" && Regex.IsMatch(p.Text, @"\bfree\b|[$€£]\s?\d", I))) say("look", x[1], "no link with '" + x[0] + "' in it");
            if (!p.Links.Any(h => h.StartsWith("mailto:", StringComparison.Ordinal) || Regex.IsMatch(h, "contact|support|help|/cdn-cgi/l/email-protection", I))) say("look", "a way to reach you", "no mail address, contact or support link");

            // own links that lead to an error
            var own = new List<string>();
            foreach (var h in p.Links)
            {
                var u = To(final, h);
                if (u == null || u.Scheme != "http" && u.Scheme != "https" || Host(u) != host) continue;
                var clean = u.GetLeftPart(UriPartial.Query);
                if (!own.Contains(clean) && clean != final.GetLeftPart(UriPartial.Query) && !Regex.IsMatch(clean, @"log-?out|sign-?out|delete|unsubscribe|/cdn-cgi/", I)) own.Add(clean);
            }
            var bad = new List<string>(); int opened = 0, of = Math.Min(most, own.Count);
            for (int i = 0; i < of; i++)
            {
                tell("Opening your own links: " + (i + 1) + " of " + of);
                int s = Sure(own[i], 1).Status;
                if (s != 0) opened++;
                if (s < 0 || Broken(s)) bad.Add(own[i] + " (" + (s > 0 ? s.ToString() : "no answer") + ")");
            }
            say(bad.Count > 0 ? "mend" : "ok", "own links", bad.Count > 0 ? string.Join(", ", bad) : opened + " of " + own.Count + " opened, none broken");
            return o;
        }

        public static readonly string[] Levels = { "mend", "look", "unread", "ok" };
        public static string Word(string level) { return level == "mend" ? "MEND" : level == "look" ? "LOOK" : level == "ok" ? "OK" : "COULDN'T READ"; }

        public static string Report(string url, IEnumerable<Finding> found)
        {
            var all = found.ToList();
            return "Launch Readiness, " + url + "\r\n\r\n" + string.Join("\r\n", Levels.SelectMany(l => all.Where(x => x.Level == l)).Select(x => Word(x.Level) + "  " + x.Check + ": " + x.Found)) + "\r\n";
        }
    }
}
