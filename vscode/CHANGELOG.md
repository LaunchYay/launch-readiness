# Changes

## 1.1.3
- "No icon for the browser tab" is said only when `/favicon.ico` isn't there (404 or 410). When a server turns the check away, is slow or fails for a moment, it says that the icon couldn't be opened from here, and counts it nowhere.

## 1.1.2
- LaunchYay's new icon. The check is the same.

## 1.1.1
- A canonical address with `www` where the page has none, or the other way round, is the same site and no fault. So is one in capitals.
- "Lorem ipsum", TODO and FIXME are worth a look and no longer something to mend: a page can also write about them.

## 1.1.0
- Looks whether robots.txt keeps Google, Bing or ChatGPT's search out of the page, and whether the share picture is too heavy for WhatsApp.
- A page that turns the check away, or doesn't answer, is "couldn't be read" and no longer something to mend.
- "Home" in front of a name, the Spanish word "todo", John Doe in an example and a mail address that Cloudflare hides are no longer taken for faults.

## 1.0.0
The check as a command, and the server of LaunchYay for the agent in VS Code.
