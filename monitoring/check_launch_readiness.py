#!/usr/bin/env python3
"""Monitoring check for Nagios, Icinga, Checkmk and all that read their plugins.

It tells you when your public page stops being ready for visitors: a noindex or a robots.txt that slipped
in with a release, a share picture that is gone, an own link that leads to an error, an empty page.

Needs Python 3.8 or later and check_page.py from the same repository, in this folder or the one above.

  0 OK        nothing to mend
  1 WARNING   something to mend
  2 CRITICAL  the page is gone, or search engines are kept out (choose others with --critical)
  3 UNKNOWN   the page couldn't be read from here, which says nothing about it
"""
import argparse
import os
import re
import sys
import time

HERE = os.path.dirname(os.path.realpath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
CRITICAL = "page opens,open to search engines,robots.txt"
WORDS = ("OK", "WARNING", "CRITICAL", "UNKNOWN")


def names(text):
    """The names in a list with commas, in small letters."""
    return {x.strip().lower() for x in text.split(",") if x.strip()}


def judge(results, critical, ignore, look_too=False):
    """The state (0 to 3), what is said of it, and how much there is of each kind."""
    left = [x for x in results if x["check"].lower() not in ignore]
    mend = [x for x in left if x["level"] == "mend"]
    look = [x for x in left if x["level"] == "look"]
    unread = [x for x in left if x["level"] == "unread"]
    said = mend + (look if look_too else [])
    if any(x["check"].lower() in critical for x in mend):
        state = 2
        said.sort(key=lambda x: x["check"].lower() not in critical)
    elif said:
        state = 1
    elif any(x["check"] == "page opens" for x in unread):
        state, said = 3, [x for x in unread if x["check"] == "page opens"]
    else:
        state = 0
    return state, said, {"mend": len(mend), "look": len(look), "unread": len(unread)}


def clean(text, most=300):
    """One line without the sign that begins the numbers."""
    text = re.sub(r"\s+", " ", str(text)).replace("|", "/").strip()
    return text if len(text) <= most else text[: most - 1] + "…"


def main(argv=None):
    a = argparse.ArgumentParser(description="Is your page still ready for visitors and search engines?")
    a.add_argument("-u", "--url", required=True, help="the page to look at")
    a.add_argument("-l", "--links", type=int, default=10, metavar="N", help="open at most N own links (10)")
    a.add_argument("-c", "--critical", default=CRITICAL, metavar="NAMES", help=f"what is CRITICAL and not WARNING ({CRITICAL})")
    a.add_argument("-i", "--ignore", default="", metavar="NAMES", help="leave these checks out, such as 'own links,title'")
    a.add_argument("--look", action="store_true", help="warn also of what is only worth a look")
    try:
        o = a.parse_args(argv)
    except SystemExit as e:  # argparse ends with 2, which would be CRITICAL
        return 3 if e.code else 0
    try:
        import check_page
    except ImportError:
        print("LAUNCH READINESS UNKNOWN - check_page.py isn't in this folder")
        return 3
    url = o.url if re.match(r"https?://", o.url) else "https://" + o.url
    began = time.time()
    try:
        results, _ = check_page.look(url, max(0, o.links))
    except Exception as e:  # a fault of ours is no fault of the page
        print(f"LAUNCH READINESS UNKNOWN - the check itself failed: {clean(type(e).__name__ + ': ' + str(e))}")
        return 3
    state, said, n = judge(results, names(o.critical), names(o.ignore), o.look)
    first = "; ".join(f"{x['check']}: {x['found']}" for x in said) or f"{url} is ready"
    print(f"LAUNCH READINESS {WORDS[state]} - {clean(first)} | time={time.time() - began:.2f}s;;;0 mend={n['mend']};;;0 look={n['look']};;;0")
    for x in results:
        print(clean(f"{x['level'].upper()} {x['check']}: {x['found']}"))
    return state


if __name__ == "__main__":
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except AttributeError:
        pass
    sys.exit(main())
