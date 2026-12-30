# Launch Readiness for Go

Looks at your home page the way a stranger, a chat app and a search engine get it, and says what to mend before you share the link: a `noindex` left behind, a `robots.txt` that keeps search engines out, a share picture that doesn't open, a title still from a template, a page that is empty without scripts, links that end in an error.

```sh
go install github.com/LaunchYay/launch-readiness/go/cmd/launch-readiness@latest
launch-readiness http://localhost:3000
```

It ends with 0 when there is nothing to mend, 1 when there is and 2 when the page couldn't be read, so a build can stop on it. `-json` prints the same as data, `-links 60` opens more of the page's own links.

In your own program or test:

```go
r := new(readiness.Checker).Check(ctx, server.URL)
if !r.Ready() {
	t.Error(r)
}
```

The rules are those of `check_page.py` one folder up. The tests hold this package against what that script says of some ninety made-up pages.

The same check in a browser, without an account: [launchyay.com/check](https://launchyay.com/check). Made by [LaunchYay](https://launchyay.com), a launch platform where founders launch their products together every Tuesday. MIT licence.
