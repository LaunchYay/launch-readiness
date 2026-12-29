# launch-readiness

Looks at your home page the way a stranger, a chat app and a search engine get it. One Python file, no install, no account.

On the day of a launch most people meet a product as a link: in a chat, a list, a search result. What they see there comes from a few lines in the page's head and from the HTML that the server sends, and you can't judge that by looking at the site in your own browser. Measure it, mend it, measure again.

## Use

```sh
curl -O https://raw.githubusercontent.com/LaunchYay/launch-readiness/main/check_page.py
python3 check_page.py https://example.com
```

It works on a local server too, such as `http://localhost:3000`, before anything is published. An answer looks like this:

```
MEND  title: still a default: 'Vite App'
MEND  description: no meta description
MEND  share picture: no og:image, so a shared link shows no picture
MEND  open to search engines: noindex is set
MEND  text without scripts: 1 words in the HTML that the server sends: if a script draws the rest, many readers never see it
MEND  phone: no viewport, so a phone shows the wide page made small
MEND  own links: http://localhost:3000/gone (404)
LOOK  main heading: 0 h1
LOOK  icon: no icon for the browser tab
LOOK  price: no link with 'pric' in it
LOOK  privacy: no link with 'privacy' in it
LOOK  terms: no link with 'terms' in it
LOOK  a way to reach you: no mail address, contact or support link
OK    page opens: http://localhost:3000 in 0.0 s, 0 KB of HTML
```

`MEND` hurts a launch, `LOOK` needs your judgment, `OK` is fine.

- `--json` gives the same as data.
- `--links 60` opens more of the site's own links. Without it 25 are opened.
- It ends with 0 when there is nothing to mend, 1 when there is and 2 when the page couldn't be read, so a build can stop on it.

## What it looks at

- the title and the description, and whether the title is still a template's
- the share picture: does it open, and how large is it really
- `noindex`, in the page and in the headers
- a canonical address that points to another host or a test address
- how much text the server sends without scripts
- the main heading, the phone view, the language, the icon
- the site's own links that answer with an error, and links to nowhere
- words left from a template
- whether a visitor finds a price, the terms, the privacy page and a way to reach you

It only reads, and sends nothing but the requests for your page, its picture and its own links. It needs Python 3.8 or newer and nothing else.

## In a coding agent

The same script comes as a skill that finds the line in your code behind each finding and mends it after your yes: [launchyay-mcp](https://github.com/LaunchYay/launchyay-mcp).

Made by [LaunchYay](https://launchyay.com), a launch platform where founders launch their products together every Tuesday. The check is for a launch anywhere.

MIT licence.
