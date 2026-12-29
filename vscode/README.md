# Launch Readiness

Looks at your home page the way a stranger, a chat app and a search engine get it, before you launch.

On the day of a launch most people meet a product as a link: in a chat, a list, a search result. What they see there comes from a few lines in the page's head and from the HTML that the server sends, and you can't judge that by looking at the site in your own browser.

## Use

Open the command palette and choose **Launch Readiness: Check a home page**. Give it a published page or your local server, such as `http://localhost:3000`. You get one list: what to mend, what to look at yourself, and what is fine.

## What it looks at

- the title and the description, and whether the title is still a template's
- the share picture: does it open, and how large and how heavy is it really
- `noindex`, in the page and in the headers
- a canonical address that points to another site or a test address (with `www` or without is the same site)
- whether `robots.txt` keeps Googlebot, Bingbot or OAI-SearchBot, the robot of ChatGPT's search, out of the page
- how much text the server sends without scripts
- the main heading, the phone view, the language, the icon
- the site's own links that answer with an error, and links to nowhere
- words that may be left from a template
- whether a visitor finds a price, the terms, the privacy page and a way to reach you

## What it sends

Only when you run the command: a request for the page you name, its share picture, its `robots.txt`, its icon and up to 25 of its own links (the setting `launchReadiness.links` changes that number). The share picture can stand on another host, such as an image service; then that host is asked for it too, and so is any host a page or link sends on to. Nothing goes to us, and nothing is kept but the last address you typed, in your own editor.

## For the agent in your editor

In VS Code the extension also offers the server of [LaunchYay](https://launchyay.com), a launch platform where founders launch their products together every Tuesday. It stands still until you start it under **MCP: List Servers** and sign in with your own account; then your agent can write your launch page with you and hand it in after your yes. The check itself needs no account and is for a launch anywhere.

The same check for the terminal and for a build: [launch-readiness](https://github.com/LaunchYay/launch-readiness). MIT licence.
