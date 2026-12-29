# Launch Readiness

Looks at a home page the way a stranger, a chat app and a search engine get it, and says what to mend before a launch or after a deploy.

```sh
docker run --rm ghcr.io/launchyay/launch-readiness https://example.com
```

A site on your own machine:

```sh
docker run --rm --network host ghcr.io/launchyay/launch-readiness http://localhost:3000
```

- `MEND` hurts a launch: a missing share picture, a `noindex` left from staging, a `robots.txt` that keeps Google out, an empty page without scripts, broken links.
- `LOOK` needs your judgment.
- `COULDN'T READ` says nothing about the page: it didn't answer, or it turns programs away.

It ends with 0 when there is nothing to mend, 1 when there is and 2 when the page couldn't be read, so a build can stop on it. `--json` gives the same as data, `--links 60` opens more of the site's own links.

It only reads: your page, its picture, its `robots.txt`, its icon and its own links. No account and no key, and nothing goes to us. The image runs as a user without rights and holds Python and one script.

In a pipeline it takes its settings as a [Woodpecker plugin](https://github.com/LaunchYay/launch-readiness/blob/main/container/docs.md).

Made by [LaunchYay](https://launchyay.com), a launch platform where founders launch their products together every Tuesday. The check is for any page, launched anywhere. MIT licence.
