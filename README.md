# launch-readiness

[![NoLogin Verified](https://nologin.tools/badges/flat.svg)](https://nologin.tools/badge/launchyay-com-check "Verified by NoLoginTools.org")

Looks at your home page the way a stranger, a chat app and a search engine get it. One Python file, no install, no account.

On the day of a launch most people meet a product as a link: in a chat, a list, a search result. What they see there comes from a few lines in the page's head and from the HTML that the server sends, and you can't judge that by looking at the site in your own browser. Measure it, mend it, measure again.

Rather not use a terminal? The same check runs in your browser at [launchyay.com/check](https://launchyay.com/check), also without an account.

On Windows there is a small program with a window: [LaunchReadiness.zip](https://github.com/LaunchYay/launch-readiness/releases/download/windows-1.0.1/LaunchReadiness.zip), no installer, see [windows](https://github.com/LaunchYay/launch-readiness/tree/main/windows).

## Use

```sh
curl -O https://raw.githubusercontent.com/LaunchYay/launch-readiness/main/check_page.py
python3 check_page.py https://example.com
```

It works on a local server too, such as `http://localhost:3000`, before anything is published.

Installed with `pipx install launch-readiness`, or with conda by `conda install launchyay::launch-readiness`, it is one command: `launch-readiness https://example.com`. In Go, as a package and a command: [go](https://github.com/LaunchYay/launch-readiness/tree/main/go).

![The check on a page that isn't ready: seven things to mend, six to look at](https://raw.githubusercontent.com/LaunchYay/launch-readiness/main/demo/check.png)

`MEND` hurts a launch, `LOOK` needs your judgment, `OK` is fine. `COULDN'T READ` says nothing about the page: a site can turn programs away and still open for people.

- `--json` gives the same as data.
- `--links 60` opens more of the site's own links. Without it 25 are opened.
- It ends with 0 when there is nothing to mend, 1 when there is and 2 when the page couldn't be read, so a build can stop on it.

## What it looks at

- the title and the description, and whether the title is still a template's
- the share picture: does it open, and how large and how heavy is it really
- `robots.txt`: does it keep Googlebot, Bingbot or OAI-SearchBot, the robot of ChatGPT's search, out of the page
- `noindex`, in the page and in the headers
- a canonical address that points to another site or a test address (with `www` or without is the same site)
- how much text the server sends without scripts
- the main heading, the phone view, the language, the icon
- the site's own links that answer with an error, and links to nowhere
- words that may be left from a template
- whether a visitor finds a price, the terms, the privacy page and a way to reach you

It only reads, and sends nothing but the requests for your page, its picture, its `robots.txt`, its icon and its own links. It needs Python 3.8 or newer and nothing else.

## One set of rules

`check_page.py` has the rules. The extension in `vscode/` is the same check in JavaScript, the program in `windows/` in C# and the package in `go/` in Go. `python3 test/same.py` holds the script against what it said of some ninety made-up pages, and `node vscode/test/same.js` holds the extension against the script. `dotnet run --project windows/test -- test` does so for the program, `go test ./...` in `go/` for the package. Changed a rule on purpose? Change all four, and write the new answers with `python3 test/same.py --write`.

## In a coding agent

The same script comes as a skill that finds the line in your code behind each finding and mends it after your yes: [launchyay-mcp](https://github.com/LaunchYay/launchyay-mcp).

Made by [LaunchYay](https://launchyay.com), a launch platform where founders launch their products together every Tuesday. The check is for a launch anywhere.

MIT licence.
