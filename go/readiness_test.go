package readiness

import (
	"context"
	"encoding/base64"
	"encoding/json"
	"net/http"
	"net/http/httptest"
	"os"
	"regexp"
	"slices"
	"strings"
	"testing"
)

var (
	seconds  = regexp.MustCompile(` in \d+\.\d s, .*$`)
	noAnswer = regexp.MustCompile(`^no answer: .*`)
)

// The seconds, and the words of an error of the network, differ from run to run.
func plain(level, check, found string) string {
	return level + " | " + check + " | " + noAnswer.ReplaceAllString(seconds.ReplaceAllString(found, ""), "no answer")
}

// What this package says of each made-up page is what check_page.py says of it.
func TestSameAsTheScript(t *testing.T) {
	var cases []struct {
		Name, At, Kind, Robots string
		Code                   *int
		HTML                   []string
		There                  map[string][]any
	}
	said := map[string][][3]string{}
	for file, into := range map[string]any{"../test/cases.json": &cases, "../test/said.json": &said} {
		b, err := os.ReadFile(file)
		if err != nil {
			t.Skip("the made-up pages stand in the repository, not in the module: ", err)
		}
		if err := json.Unmarshal(b, into); err != nil {
			t.Fatal(err)
		}
	}
	for _, c := range cases {
		t.Run(c.Name, func(t *testing.T) {
			checker := Checker{get: func(_ context.Context, address string, limit int64) answer {
				a := answer{404, address, http.Header{}, nil}
				if address == c.At {
					a.status = 200
					if c.Code != nil {
						a.status = *c.Code
					}
					if c.Kind == "" {
						c.Kind = "text/html; charset=utf-8"
					}
					a.header.Set("Content-Type", c.Kind)
					if c.Robots != "" {
						a.header.Set("X-Robots-Tag", c.Robots)
					}
					a.body = []byte(strings.Join(c.HTML, "\n"))
				} else if x, ok := c.There[address]; ok {
					a.status = int(x[0].(float64))
					a.body, _ = base64.StdEncoding.DecodeString(x[1].(string))
					if len(x) > 2 {
						if pad := int(x[2].(float64)); pad > len(a.body) {
							a.body = append(a.body, make([]byte, pad-len(a.body))...)
						}
					}
					a.body = a.body[:min(int64(len(a.body)), limit)]
				}
				return a
			}}
			var now, was []string
			for _, f := range checker.Check(context.Background(), c.At).Findings {
				now = append(now, plain(string(f.Level), f.Check, f.Found))
			}
			for _, f := range said[c.Name] {
				was = append(was, plain(f[0], f[1], f[2]))
			}
			if !slices.Equal(now, was) {
				for _, x := range now {
					if !slices.Contains(was, x) {
						t.Errorf("this package: %s", x)
					}
				}
				for _, x := range was {
					if !slices.Contains(now, x) {
						t.Errorf("the script:   %s", x)
					}
				}
			}
		})
	}
}

// Over a real connection: a redirect, a packed page, a link that is gone.
func TestOverHTTP(t *testing.T) {
	s := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		switch r.URL.Path {
		case "/":
			http.Redirect(w, r, "/home", http.StatusFound)
		case "/home":
			w.Header().Set("Content-Type", "text/html; charset=iso-8859-1")
			w.Write([]byte("<html lang=fr><title>Caf\xe9 du port</title><a href=/gone>x</a><a href='mailto:a@b.example'>y</a>"))
		default:
			http.NotFound(w, r)
		}
	}))
	defer s.Close()
	r := new(Checker).Check(context.Background(), s.URL)
	out := r.String()
	if r.Ready() || !r.Read {
		t.Errorf("ready %v, read %v", r.Ready(), r.Read)
	}
	for _, want := range []string{"/home in ", "'Café du port'", "/gone (404)", "MEND  description"} {
		if !strings.Contains(out, want) {
			t.Errorf("%q isn't in\n%s", want, out)
		}
	}
	s.Close()
	if r := new(Checker).Check(context.Background(), s.URL); r.Read || r.Ready() {
		t.Errorf("a server that is off: %+v", r)
	}
}
