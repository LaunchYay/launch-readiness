---
name: Launch Readiness
description: Check the page you just deployed for a missing share picture, noindex, a closed robots.txt, broken links and more
author: LaunchYay
tags: [website, seo, deploy, check, open graph, broken links]
icon: https://raw.githubusercontent.com/LaunchYay/launch-readiness/main/vscode/icon.png
containerImage: ghcr.io/launchyay/launch-readiness
containerImageUrl: https://github.com/LaunchYay/launch-readiness/pkgs/container/launch-readiness
url: https://github.com/LaunchYay/launch-readiness
---

Looks at a page the way a stranger, a chat app and a search engine get it, right after you deployed it. The step fails when there is something to mend, such as:

- a title that is still a template's, or no description
- a share picture that is missing, too small or doesn't open
- a `noindex` left from staging, or a `robots.txt` that keeps Googlebot, Bingbot or OAI-SearchBot out
- a canonical address that points to a test host
- an empty page for whoever doesn't run scripts
- links of the site itself that lead to an error

It only reads. It asks for your page, its picture, its `robots.txt`, its icon and its own links, and sends nothing else anywhere. No account and no key.

## Settings

| Settings Name | Default | Description |
| ------------- | ------- | ----------- |
| `url`         | _none_  | The page to look at. Required. |
| `links`       | `25`    | How many of the site's own links to open. |
| `fail`        | `true`  | Whether the step fails when there is something to mend, or when the page couldn't be read. With `false` it only says so. |

## Example

After the step that deploys:

```yaml
steps:
  - name: launch-readiness
    image: ghcr.io/launchyay/launch-readiness:1
    settings:
      url: https://example.com
```

Only warn, and open more links:

```yaml
steps:
  - name: launch-readiness
    image: ghcr.io/launchyay/launch-readiness:1
    settings:
      url: https://staging.example.com
      links: 60
      fail: false
```

## What it says

`MEND` hurts whoever meets your page as a link or a search result. `LOOK` needs your judgment and never fails the step. `COULDN'T READ` says nothing about the page itself: it didn't answer, or it turns programs away.

The same check runs in a terminal with nothing but Python: [launch-readiness](https://github.com/LaunchYay/launch-readiness). It is made by [LaunchYay](https://launchyay.com), where founders launch their products together every Tuesday, and it is for any page, launched anywhere.
