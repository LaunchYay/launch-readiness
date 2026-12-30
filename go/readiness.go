// Package readiness looks at a home page the way a stranger, a chat app and a
// search engine get it, and says what to mend before the link is shared.
//
// It finds a noindex left behind, a robots.txt that keeps search engines out,
// a share picture that doesn't open, a title still from a template, a page that
// is empty without scripts, links that end in an error, and more. It only
// reads: the page, its picture, its robots.txt, its icon and its own links.
//
//	r := new(readiness.Checker).Check(ctx, "http://localhost:3000")
//	if !r.Ready() {
//		fmt.Print(r)
//	}
//
// The command in cmd/launch-readiness does the same from a terminal and ends
// with an error code, so that a build can stop on it. The rules are those of
// check_page.py in the same repository, and the tests hold this package against
// what that script says of some ninety made-up pages.
//
// The same check runs in a browser, without an account, at the [website check]
// of [LaunchYay], a launch platform where founders launch together every Tuesday.
//
// [website check]: https://launchyay.com/check
// [LaunchYay]: https://launchyay.com
package readiness

import (
	"context"
	"errors"
	"fmt"
	"io"
	"net"
	"net/http"
	"net/url"
	"regexp"
	"sort"
	"strings"
	"syscall"
	"time"
	"unicode"
	"unicode/utf8"

	"golang.org/x/net/html/charset"
	"golang.org/x/net/idna"
)

// Version of the rules and of this package.
const Version = "1.1.0"

const (
	agent       = "Mozilla/5.0 (compatible; launch-readiness/1.1; +https://github.com/LaunchYay/launch-readiness)"
	pageMost    = 3_000_000
	pictureMost = 5_000_000
	whatsApp    = 600 // KB: a larger picture may not show there
)

// Level says what a finding asks of you.
type Level string

const (
	Mend   Level = "mend"   // it hurts a launch
	Look   Level = "look"   // it needs your judgment
	OK     Level = "ok"     // it is fine
	Unread Level = "unread" // it couldn't be read from here, which says nothing about the page
)

// Finding is one thing that the check looked at.
type Finding struct {
	Level Level  `json:"level"`
	Check string `json:"check"`
	Found string `json:"found"`
}

// Report is what the check says of one page.
type Report struct {
	URL      string    `json:"url"`
	Findings []Finding `json:"results"`
	// Read is false when the page itself couldn't be read.
	Read bool `json:"-"`
}

// Ready reports whether the page was read and nothing has to be mended.
func (r Report) Ready() bool { return r.Read && !r.has(Mend) }

func (r Report) has(l Level) bool {
	for _, f := range r.Findings {
		if f.Level == l {
			return true
		}
	}
	return false
}

// String gives the findings as text, what has to be mended first.
func (r Report) String() string {
	var b strings.Builder
	for _, g := range []struct {
		level Level
		word  string
	}{{Unread, "COULDN'T READ"}, {Mend, "MEND "}, {Look, "LOOK "}, {OK, "OK   "}} {
		for _, f := range r.Findings {
			if f.Level == g.level {
				fmt.Fprintf(&b, "%s %s: %s\n", g.word, f.Check, f.Found)
			}
		}
	}
	return b.String()
}

// Checker does the check. The zero value is ready to use.
type Checker struct {
	// HTTP does the requests. Nil means a client that waits at most 15 seconds for each.
	HTTP *http.Client
	// Links is how many of the page's own links are opened at most: 0 means 25, less than 0 none.
	Links int

	get func(ctx context.Context, address string, limit int64) answer // for the tests
}

// answer has status 0 when nobody can say, and -1 when there is no such place.
type answer struct {
	status int
	final  string
	header http.Header
	body   []byte
}

func (c *Checker) fetch(ctx context.Context, address string, limit int64) answer {
	if c.get != nil {
		return c.get(ctx, address, limit)
	}
	client := c.HTTP
	if client == nil {
		client = &http.Client{Timeout: 15 * time.Second}
	}
	no := func(err error) answer {
		var dns *net.DNSError
		a := answer{final: address, header: http.Header{}, body: []byte(err.Error())}
		if errors.As(err, &dns) && dns.IsNotFound || errors.Is(err, syscall.ECONNREFUSED) {
			a.status = -1
		}
		return a
	}
	ask, err := http.NewRequestWithContext(ctx, http.MethodGet, address, nil)
	if err != nil {
		return no(err)
	}
	ask.Header.Set("User-Agent", agent)
	ask.Header.Set("Accept", "*/*")
	r, err := client.Do(ask)
	if err != nil {
		return no(err)
	}
	defer r.Body.Close()
	if r.StatusCode >= 400 {
		return answer{r.StatusCode, address, r.Header, nil}
	}
	if how := strings.ToLower(strings.TrimSpace(r.Header.Get("Content-Encoding"))); how != "" && how != "identity" {
		return answer{0, r.Request.URL.String(), r.Header, []byte("it comes packed in a way that this program can't open")}
	}
	body, err := io.ReadAll(io.LimitReader(r.Body, limit))
	if err != nil {
		return no(err)
	}
	return answer{r.StatusCode, r.Request.URL.String(), r.Header, body}
}

// broken says whether an answer means that a page isn't there, or that its
// server fails. Any other error can be about who asks: a person may get it.
func broken(status int) bool {
	return status == 404 || status == 410 || status >= 500 && status < 600 && status != 503
}

// sure asks once more when it failed: it may have been a moment.
func (c *Checker) sure(ctx context.Context, address string, limit int64) answer {
	a := c.fetch(ctx, address, limit)
	if a.status < 0 || a.status >= 500 && broken(a.status) {
		return c.fetch(ctx, address, limit)
	}
	return a
}

var (
	// A title that is nothing else is still a template's. One that only begins with Home names the product too.
	templateTitle = regexp.MustCompile(`(?i)^(?:vite(?: app| \+ [\pL\pN_+ ]+)?|create next app|react app|home(?: ?page)?|untitled(?: document)?|document|index)$`)
	vagueTitle    = regexp.MustCompile(`(?i)^home(?: ?page)?\s*[•·|:–—-]\s`)
	unfinished    = regexp.MustCompile(`(?i:lorem ipsum)|\bTODO\b|\bFIXME\b`) // "todo" is Spanish for "all"
	example       = regexp.MustCompile(`(?i)your (?:company|product|tagline) here|john doe|jane doe|acme inc`)
	wall          = regexp.MustCompile(`(?i)just a moment|attention required|checking your browser|security check|(are|re) (you )?(a )?human|not a robot|you a robot|robot check|client challenge|access denied|(request|page|you) (was |were |has been |have been )?(rejected|blocked|denied)|captcha|one moment|please wait|bot verification|human verification|ddos`)
	wallCode      = regexp.MustCompile(`_cf_chl_opt|_Incapsula_Resource|captcha-delivery\.com|px-captcha|sgcaptcha|awsWafCookieDomainList`)
	localHost     = regexp.MustCompile(`^(localhost|127\.|0\.0\.0\.0|\[::1\])`)
	testHost      = regexp.MustCompile(`localhost|127\.0\.0\.1|\.vercel\.app|\.netlify\.app|\.pages\.dev`)
	priceWords    = regexp.MustCompile(`(?i)\bfree\b|[$€£]\s?\d`)
	reachWords    = regexp.MustCompile(`(?i)contact|support|help|/cdn-cgi/l/email-protection`)
	leaveAlone    = regexp.MustCompile(`(?i)log-?out|sign-?out|delete|unsubscribe|/cdn-cgi/`)
	otherScheme   = regexp.MustCompile(`(?i)^\s*[a-z][a-z0-9+.-]*:`)
	webScheme     = regexp.MustCompile(`(?i)^\s*https?:`)
)

// Those that search for people. GPTBot, ClaudeBot and the like collect for
// training: keeping them out is a choice.
var searchRobots = []string{"Googlebot", "Bingbot", "OAI-SearchBot"}

// site is the site of an address, to compare it: with www or without, and in
// capitals or its own letters, it is the same one.
func site(host string) string {
	if a, err := idna.ToASCII(host); err == nil {
		host = a
	}
	return strings.TrimPrefix(strings.ToLower(host), "www.")
}

func join(base *url.URL, ref string) (*url.URL, bool) {
	u, err := url.Parse(strings.TrimSpace(ref))
	if err != nil {
		return nil, false
	}
	return base.ResolveReference(u), true
}

func cut(b []byte, n int) string {
	r := []rune(strings.ToValidUTF8(string(b), "\uFFFD"))
	return string(r[:min(n, len(r))])
}

func plural(n int) string {
	if n == 1 {
		return ""
	}
	return "s"
}

// Check looks at the page at address. Without http:// or https:// in front it takes https.
func (c *Checker) Check(ctx context.Context, address string) Report {
	if !webScheme.MatchString(address) {
		address = "https://" + address
	}
	rep := Report{URL: address, Read: true}
	say := func(l Level, check, form string, a ...any) {
		rep.Findings = append(rep.Findings, Finding{l, check, fmt.Sprintf(form, a...)})
	}
	most := c.Links
	if most == 0 {
		most = 25
	}

	start := time.Now()
	page := c.sure(ctx, address, pageMost)
	status := page.status
	if broken(status) {
		say(Mend, "page opens", "it gives an error: status %d", status)
		return rep
	}
	kind, _, _ := strings.Cut(page.header.Get("Content-Type"), ";")
	kind = strings.ToLower(strings.TrimSpace(kind))
	unread := ""
	switch {
	case status >= 400:
		unread = fmt.Sprintf("turned away, status %d", status)
	case status < 1:
		unread = "no answer: " + cut(page.body, 120)
	case status != 200:
		unread = fmt.Sprintf("status %d", status)
	case page.header.Get("Cf-Mitigated") != "":
		unread = "it wants to see a person first"
	case kind != "" && kind != "text/html" && kind != "application/xhtml+xml":
		unread = fmt.Sprintf("it is %s and no page", kind)
	case strings.TrimSpace(string(page.body)) == "":
		unread = "nothing came"
	}
	final, err := url.Parse(page.final)
	if err != nil && unread == "" {
		unread = "no answer: " + err.Error()
	}
	if unread != "" {
		say(Unread, "page opens", "%s", unread)
		rep.Read = false
		return rep
	}
	say(OK, "page opens", "%s in %.1f s, %d KB of HTML", page.final, time.Since(start).Seconds(), len(page.body)/1024)
	code := decode(page)
	p := parse(code)
	text := strings.Join(strings.Fields(strings.Join(p.words, " ")), " ")
	if utf8.RuneCountInString(text) < 1200 && (wall.MatchString(p.title) || wallCode.MatchString(code)) {
		rep.Findings, rep.Read = nil, false
		say(Unread, "page opens", "it wants to see a person first")
		return rep
	}
	local := localHost.MatchString(final.Host)

	// what a search engine and a chat app show
	title := strings.Join(strings.Fields(p.title), " ")
	switch n := utf8.RuneCountInString(title); {
	case title == "":
		say(Mend, "title", "none")
	case templateTitle.MatchString(title):
		say(Mend, "title", "still a default: %s", quote(title))
	case vagueTitle.MatchString(title):
		say(Look, "title", "it begins with a word that says nothing: %s", quote(title))
	default:
		say(either(n <= 65, OK, Look), "title", "%d characters: %s", n, quote(title))
	}
	if d := p.meta["description"]; d == "" {
		say(Mend, "description", "no meta description")
	} else {
		n := utf8.RuneCountInString(d)
		say(either(n >= 50 && n <= 170, OK, Look), "description", "%d characters: %s", n, quote(d))
	}
	c.picture(ctx, final, p, say)

	// can it be found
	if strings.Contains(strings.ToLower(p.meta["robots"]+" "+strings.Join(page.header.Values("X-Robots-Tag"), " ")), "noindex") {
		say(Mend, "open to search engines", "noindex is set")
	} else {
		say(OK, "open to search engines", "no noindex")
	}
	robotsAt, _ := join(final, "/robots.txt")
	if r := c.fetch(ctx, robotsAt.String(), 512_000); r.status == 200 || r.status == 404 || r.status == 410 { // without one every robot may come
		path := final.EscapedPath()
		if path == "" {
			path = "/"
		}
		if final.RawQuery != "" {
			path += "?" + final.RawQuery
		}
		robots := ""
		if r.status == 200 {
			robots = strings.ToValidUTF8(string(r.body), "\uFFFD")
		}
		var shut []string
		for _, name := range searchRobots {
			if !letsIn(robots, name, path) {
				shut = append(shut, name)
			}
		}
		if shut != nil {
			say(Mend, "robots.txt", "keeps out %s", strings.Join(shut, ", "))
		} else {
			say(OK, "robots.txt", "lets in %s", strings.Join(searchRobots, ", "))
		}
	}
	if canon := p.rel["canonical"]; canon != "" {
		if u, ok := join(final, canon); ok && site(u.Host) != site(final.Host) {
			if testHost.MatchString(site(u.Host)) {
				say(Mend, "canonical", "points to a test address: %s", canon)
			} else if !local {
				say(Mend, "canonical", "points to another host: %s", canon)
			}
		}
	}

	// what a visitor meets
	n := len(strings.Fields(text))
	if n < 40 {
		say(Mend, "text without scripts", "%d word%s in the HTML that the server sends: if a script draws the rest, many readers never see it", n, plural(n))
	} else {
		say(OK, "text without scripts", "%d words in the HTML that the server sends", n)
	}
	say(either(p.h1 == 1, OK, Look), "main heading", "%d h1", p.h1)
	if _, there := p.meta["viewport"]; !there {
		say(Mend, "phone", "no viewport, so a phone shows the wide page made small")
	}
	if p.lang == "" {
		say(Look, "language", "no lang on <html>")
	}
	if _, there := p.rel["icon"]; !there {
		at, _ := join(final, "/favicon.ico")
		switch s := c.fetch(ctx, at.String(), pageMost).status; {
		case s == 404 || s == 410:
			say(Look, "icon", "no icon for the browser tab")
		case s > 0 && s != 200:
			say(Unread, "icon", "/favicon.ico couldn't be opened from here, status %d", s)
		case s != 200:
			say(Unread, "icon", "/favicon.ico couldn't be opened from here")
		}
	}
	for _, w := range []struct {
		check string
		what  *regexp.Regexp
	}{{"left over from a template", unfinished}, {"words from an example", example}} { // a page can also write about them
		if left := uniq(w.what.FindAllString(text, -1)); left != nil {
			say(Look, w.check, "%s", strings.Join(left, ", "))
		}
	}
	empty := 0
	for _, h := range p.links {
		if h == "" || h == "#" || strings.HasPrefix(strings.ToLower(h), "javascript:") {
			empty++
		}
	}
	if empty > 0 {
		say(Look, "links to nowhere", "%d links have no address (fine if a script handles them)", empty)
	}
	for _, w := range [][2]string{{"pric", "price"}, {"privacy", "privacy"}, {"terms", "terms"}} {
		if !anyLink(p.links, func(h string) bool { return strings.Contains(strings.ToLower(h), w[0]) }) && !(w[0] == "pric" && priceWords.MatchString(text)) {
			say(Look, w[1], "no link with '%s' in it", w[0])
		}
	}
	if !anyLink(p.links, func(h string) bool { return strings.HasPrefix(h, "mailto:") || reachWords.MatchString(h) }) {
		say(Look, "a way to reach you", "no mail address, contact or support link")
	}

	// own links that lead to an error
	own := ownLinks(final, page.final, p.links)
	var bad []string
	opened := 0
	for _, u := range own[:min(max(most, 0), len(own))] {
		s := c.sure(ctx, u, 1).status
		if s != 0 {
			opened++
		}
		if s < 0 {
			bad = append(bad, u+" (no answer)")
		} else if broken(s) {
			bad = append(bad, fmt.Sprintf("%s (%d)", u, s))
		}
	}
	if bad != nil {
		say(Mend, "own links", "%s", strings.Join(bad, ", "))
	} else {
		say(OK, "own links", "%d of %d opened, none broken", opened, len(own))
	}
	return rep
}

func (c *Checker) picture(ctx context.Context, final *url.URL, p *parsed, say func(Level, string, string, ...any)) {
	pic := ""
	for _, name := range []string{"og:image", "og:image:url", "twitter:image"} {
		if pic = p.meta[name]; pic != "" {
			break
		}
	}
	if pic == "" {
		say(Mend, "share picture", "no og:image, so a shared link shows no picture")
		return
	}
	at, ok := join(final, pic)
	if ref, err := url.Parse(pic); err == nil && ref.Scheme == "" {
		say(Mend, "share picture address", "og:image has to be a whole address, not %s", quote(pic))
	}
	a := answer{status: -1}
	if ok {
		a = c.sure(ctx, at.String(), pictureMost+1)
	}
	s, kb := a.status, len(a.body)/1024
	w, h, known := size(a.body)
	switch {
	case s > 0 && s != 200 && !broken(s):
		say(Unread, "share picture", "%s couldn't be opened from here, status %d", pic, s)
	case s == 0:
		say(Unread, "share picture", "%s couldn't be opened from here", pic)
	case s < 0:
		say(Mend, "share picture", "%s answers nothing", pic)
	case s != 200:
		say(Mend, "share picture", "%s answers %d", pic, s)
	case len(a.body) > pictureMost:
		say(Look, "share picture", "over %d MB, which some places don't take", pictureMost/1_000_000)
	case !known || w == 0 || h == 0:
		say(Look, "share picture", "%s opens, but isn't a PNG, JPEG, GIF or WebP that could be measured", pic)
	case w < 600 || float64(w)/float64(h) < 1.7 || float64(w)/float64(h) > 2.1:
		say(Look, "share picture", "%dx%d; 1200x630 is shown large and uncut in most places", w, h)
	default:
		say(OK, "share picture", "%dx%d, %d KB", w, h, kb)
	}
	if s == 200 && kb >= whatsApp && len(a.body) <= pictureMost {
		say(Look, "weight of the share picture", "%d KB; WhatsApp asks for less than %d KB", kb, whatsApp)
	}
	if p.meta["twitter:card"] != "summary_large_image" {
		say(Look, "card on X", "without twitter:card=summary_large_image the picture may be shown small")
	}
}

func ownLinks(final *url.URL, at string, links []string) []string {
	var own []string
	seen := map[string]bool{at: true, at + "/": true}
	for _, h := range links {
		if otherScheme.MatchString(h) && !webScheme.MatchString(h) { // tel:, mailto: and the like
			continue
		}
		u, ok := join(final, h)
		if !ok || u.Host != final.Host || !strings.HasPrefix(u.Scheme, "http") {
			continue
		}
		u.Fragment, u.RawFragment = "", ""
		if u.Path == "" {
			u.Path = "/"
		}
		if s := u.String(); !seen[s] && !leaveAlone.MatchString(s) { // Cloudflare's own, such as a hidden mail address
			seen[s] = true
			own = append(own, s)
		}
	}
	return own
}

func decode(a answer) string {
	if _, set, ok := strings.Cut(strings.ToLower(a.header.Get("Content-Type")), "charset="); ok {
		set, _, _ = strings.Cut(set, ";")
		if e, _ := charset.Lookup(strings.Trim(strings.TrimSpace(set), `"'`)); e != nil {
			if b, err := e.NewDecoder().Bytes(a.body); err == nil {
				return string(b)
			}
		}
	}
	return strings.ToValidUTF8(string(a.body), "\uFFFD")
}

func either(yes bool, a, b Level) Level {
	if yes {
		return a
	}
	return b
}

func anyLink(links []string, is func(string) bool) bool {
	for _, h := range links {
		if is(h) {
			return true
		}
	}
	return false
}

func uniq(a []string) []string {
	var out []string
	seen := map[string]bool{}
	for _, x := range a {
		if !seen[x] {
			seen[x] = true
			out = append(out, x)
		}
	}
	sort.Strings(out)
	return out
}

// quote puts a text between quotes on one line, single ones when it can.
func quote(s string) string {
	q := '\''
	if strings.ContainsRune(s, '\'') && !strings.ContainsRune(s, '"') {
		q = '"'
	}
	var b strings.Builder
	b.WriteRune(q)
	for _, r := range s {
		switch {
		case r == q || r == '\\':
			b.WriteRune('\\')
			b.WriteRune(r)
		case r == '\n':
			b.WriteString(`\n`)
		case r == '\t':
			b.WriteString(`\t`)
		case r == '\r':
			b.WriteString(`\r`)
		case r != ' ' && !unicode.IsPrint(r):
			switch {
			case r < 0x100:
				fmt.Fprintf(&b, `\x%02x`, r)
			case r < 0x10000:
				fmt.Fprintf(&b, `\u%04x`, r)
			default:
				fmt.Fprintf(&b, `\U%08x`, r)
			}
		default:
			b.WriteRune(r)
		}
	}
	b.WriteRune(q)
	return b.String()
}
