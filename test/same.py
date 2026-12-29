#!/usr/bin/env python3
"""Holds check_page.py against what it said of each made-up page in cases.json. Nothing goes out to the web.

    python3 test/same.py          is it still the same? 1 when it isn't
    python3 test/same.py --write  a rule changed on purpose: write what it says now into said.json, and change vscode/check.js with it
"""
import base64
import json
import pathlib
import sys
from email.message import Message

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
import check_page  # noqa: E402


def said(case):
    there = case.get("there", {})

    def get(url, limit=3_000_000):
        if url == case["at"]:
            head = Message()
            head["Content-Type"] = case.get("kind", "text/html; charset=utf-8")
            if case.get("robots"):
                head["X-Robots-Tag"] = case["robots"]
            return case.get("code", 200), url, head, "\n".join(case["html"]).encode()
        code, body, pad = (there.get(url, [404, ""]) + [0])[:3]
        return code, url, Message(), base64.b64decode(body).ljust(pad, b"\0")[:limit]

    check_page.get = get
    out, _ = check_page.look(case["at"], 25)
    return [[x["level"], x["check"], x["found"].split(" in 0.0 s")[0]] for x in out]


cases = json.loads((HERE / "cases.json").read_text(encoding="utf-8"))
now = {c["name"]: said(c) for c in cases}
line = lambda x: json.dumps(x, ensure_ascii=False)  # noqa: E731
text = "{\n" + ",\n".join(line(n) + ": [\n" + ",\n".join(" " + line(f) for f in s) + "]" for n, s in now.items()) + "\n}\n"
if "--write" in sys.argv:
    (HERE / "said.json").write_text(text, encoding="utf-8")
was = json.loads((HERE / "said.json").read_text(encoding="utf-8"))
other = [n for n in {**was, **now} if was.get(n) != now.get(n)]
for n in other:
    print(f"{n}:", *[f"  {'now' if f in now.get(n, []) else 'was'} {f}" for f in was.get(n, []) + now.get(n, []) if (f in was.get(n, [])) != (f in now.get(n, []))], sep="\n")
print(f"{len(now)} pages, {len(other)} other than before")
sys.exit(1 if other else 0)
