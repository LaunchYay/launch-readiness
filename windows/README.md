# Launch Readiness for Windows

Type the address of your home page and see how a stranger, a chat app and a search engine get it: what to mend before you share the link, what to look at, and what is fine.

- No installer and no account. Unpack `LaunchReadiness.zip` anywhere and start `LaunchReadiness.exe`. To remove it, delete the folder.
- Windows 10 and 11. It uses the .NET Framework that comes with Windows.
- It looks at the title and description, the share picture (does it open, how large and heavy is it), robots.txt and noindex, the canonical address, the text without scripts, the phone view, the icon, links that lead to an error, and whether a visitor finds a price, terms, privacy and a way to reach you.
- A local server works too, such as `localhost:3000`, before anything is published.
- `Copy report` and `Save report` give the findings as text.
- From a command line: `LaunchReadiness.exe example.com` prints the report and ends with 0 (nothing to mend), 1 (something to mend) or 2 (the page couldn't be read).

It only reads: your page, its picture, its robots.txt, its icon and up to 25 of its own links. Nothing goes anywhere else, and it writes nothing to your computer unless you save a report.

The program isn't signed, so Windows can ask whether you trust it the first time. It is built on GitHub from the source in this folder; the release names the checksum.

Made by LaunchYay, https://launchyay.com, a launch platform where founders launch their products together every Tuesday. The check is for a launch anywhere. MIT licence.
Source: https://github.com/LaunchYay/launch-readiness
