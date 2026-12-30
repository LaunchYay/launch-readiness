package readiness

import (
	"encoding/binary"
	"regexp"
	"strings"

	"golang.org/x/net/html"
)

// parsed is what the HTML says as the server sent it, before any script.
type parsed struct {
	meta, rel    map[string]string
	links, words []string
	title, lang  string
	h1           int
}

// Nobody meets what stands in these.
var unseen = map[string]bool{"script": true, "style": true, "noscript": true, "template": true, "svg": true}

func parse(code string) *parsed {
	p := &parsed{meta: map[string]string{}, rel: map[string]string{}}
	z := html.NewTokenizer(strings.NewReader(code))
	skip, titles, inTitle := 0, 0, false
	for {
		kind := z.Next()
		if kind == html.ErrorToken {
			return p
		}
		t := z.Token()
		switch kind {
		case html.TextToken:
			if skip > 0 {
				continue
			}
			if !inTitle {
				p.words = append(p.words, t.Data)
			} else if titles == 1 { // a browser takes the first
				p.title += t.Data
			}
		case html.EndTagToken:
			if unseen[t.Data] && skip > 0 {
				skip--
			} else if t.Data == "title" {
				inTitle = false
			}
		case html.StartTagToken, html.SelfClosingTagToken:
			if unseen[t.Data] {
				if kind == html.StartTagToken {
					skip++
				}
				continue
			}
			if skip > 0 {
				continue
			}
			p.tag(t)
			if t.Data == "title" && kind == html.StartTagToken {
				inTitle = true
				titles++
			}
		}
	}
}

func (p *parsed) tag(t html.Token) {
	a := map[string]string{}
	for _, x := range t.Attr {
		a[x.Key] = x.Val
	}
	switch t.Data {
	case "html":
		p.lang = a["lang"]
	case "h1":
		p.h1++
	case "meta":
		name := a["property"]
		if name == "" {
			name = a["name"]
		}
		if name = strings.ToLower(name); name != "" {
			first(p.meta, name, strings.TrimSpace(a["content"]))
		}
	case "link":
		for _, r := range strings.Fields(strings.ToLower(a["rel"])) {
			first(p.rel, r, a["href"])
		}
	case "a":
		if h, there := a["href"]; there {
			p.links = append(p.links, strings.TrimSpace(h))
		}
	}
}

func first(m map[string]string, k, v string) {
	if _, there := m[k]; !there {
		m[k] = v
	}
}

type rule struct {
	allow bool
	path  string
}

// rules are the lines of a robots.txt for one robot: its own group, or else the one for all (RFC 9309).
func rules(robots, name string) []rule {
	var mine, everybody []rule
	named, listing, forMine, forAll := false, false, false, false
	add := func(to *[]rule, r rule) {
		for _, x := range *to {
			if x == r {
				return
			}
		}
		*to = append(*to, r)
	}
	robots = strings.NewReplacer("\r\n", "\n", "\r", "\n").Replace(strings.TrimLeft(robots, "\uFEFF"))
	for _, line := range strings.Split(robots, "\n") {
		line, _, _ = strings.Cut(line, "#")
		key, value, colon := strings.Cut(line, ":")
		if !colon {
			continue
		}
		key, value = strings.ToLower(strings.TrimSpace(key)), strings.TrimSpace(value)
		switch key {
		case "user-agent": // several in a row are one group
			who, _, _ := strings.Cut(value, "/")
			if !listing {
				forMine, forAll = false, false
			}
			if strings.EqualFold(who, name) {
				named, forMine = true, true
			} else if who == "*" {
				forAll = true
			}
			listing = true
		case "allow", "disallow", "crawl-delay", "content-signal":
			listing = false
			if value == "" || key != "allow" && key != "disallow" {
				continue
			}
			r := rule{key == "allow", value}
			if forMine {
				add(&mine, r)
			}
			if forAll {
				add(&everybody, r)
			}
		}
	}
	if named {
		return mine
	}
	return everybody
}

// letsIn says whether a robots.txt lets a robot open a path. The longest rule wins, and of two as long the one that allows.
func letsIn(robots, name, path string) bool {
	best, allowed := -1, true
	for _, r := range rules(robots, name) {
		parts := strings.Split(strings.TrimRight(r.path, "$"), "*")
		for i := range parts {
			parts[i] = regexp.QuoteMeta(parts[i])
		}
		how := "^" + strings.Join(parts, ".*")
		if strings.HasSuffix(r.path, "$") {
			how += "$"
		}
		if re, err := regexp.Compile(how); err == nil && re.MatchString(path) && (len(r.path) > best || len(r.path) == best && r.allow) {
			best, allowed = len(r.path), r.allow
		}
	}
	return allowed
}

// size gives the width and height of a PNG, GIF, JPEG or WebP.
func size(b []byte) (w, h int, known bool) {
	le, be := binary.LittleEndian, binary.BigEndian
	begins := func(s string) bool { return strings.HasPrefix(string(b[:min(len(b), 16)]), s) }
	u24 := func(i int) int { return int(b[i]) | int(b[i+1])<<8 | int(b[i+2])<<16 }
	switch {
	case begins("\x89PNG\r\n\x1a\n") && len(b) >= 24:
		return int(be.Uint32(b[16:])), int(be.Uint32(b[20:])), true
	case begins("GIF") && len(b) >= 10:
		return int(le.Uint16(b[6:])), int(le.Uint16(b[8:])), true
	case begins("RIFF") && len(b) >= 30 && string(b[8:12]) == "WEBP":
		switch string(b[12:16]) {
		case "VP8X":
			return 1 + u24(24), 1 + u24(27), true
		case "VP8L":
			n := int(le.Uint32(b[21:]))
			return n&0x3FFF + 1, n>>14&0x3FFF + 1, true
		case "VP8 ":
			return int(le.Uint16(b[26:])) & 0x3FFF, int(le.Uint16(b[28:])) & 0x3FFF, true
		}
	case begins("\xff\xd8"):
		for i := 2; i+9 < len(b); {
			m := b[i+1]
			switch {
			case b[i] != 0xFF:
				i++
			case m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC:
				return int(be.Uint16(b[i+7:])), int(be.Uint16(b[i+5:])), true
			case m == 0xFF:
				i++
			case m >= 0xD0 && m <= 0xD9 || m == 1:
				i += 2
			default:
				i += 2 + int(be.Uint16(b[i+2:]))
			}
		}
	}
	return 0, 0, false
}
