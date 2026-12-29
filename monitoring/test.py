"""python3 monitoring/test.py : the states, without the network but for a small server of its own."""
import contextlib
import http.server
import io
import os
import sys
import threading

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_launch_readiness as c

GOOD = """<!doctype html><html lang="en"><head><title>Acme makes invoices</title><link rel="icon" href="/i.png">
<meta name="viewport" content="width=device-width"><meta name="description" content="Acme makes invoices for small shops, sends them and tells you who has paid, so that you never look it up.">
</head><body><h1>Invoices</h1><p>""" + "word " * 60 + """ $5</p><a href="/privacy">Privacy</a> <a href="/terms">Terms</a> <a href="mailto:a@acme.test">Mail</a>{}</body></html>"""
PAGES = {
    "/good": GOOD.format(""),
    "/noindex": GOOD.format("").replace("<title>", '<meta name="robots" content="noindex"><title>'),
    "/link": GOOD.format('<a href="/gone">Gone</a>'),
    "/privacy": "x", "/terms": "x",
}


class Site(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        page = PAGES.get(self.path)
        self.send_response(200 if page else 404)
        self.send_header("Content-Type", "text/html; charset=utf-8")
        self.end_headers()
        self.wfile.write((page or "not here").encode())

    def log_message(self, *a):
        pass


def run(*argv):
    out = io.StringIO()
    with contextlib.redirect_stdout(out), contextlib.redirect_stderr(io.StringIO()):
        code = c.main(list(argv))
    return code, out.getvalue()


server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Site)
threading.Thread(target=server.serve_forever, daemon=True).start()
base = f"http://127.0.0.1:{server.server_port}"
picture = "share picture"  # the pages here have none

tests = [
    ("good", ["-u", base + "/good", "-i", picture], 0, "OK"),
    ("no picture is a warning or a look, never critical", ["-u", base + "/good"], None, ""),
    ("noindex", ["-u", base + "/noindex", "-i", picture], 2, "open to search engines"),
    ("noindex, when not critical", ["-u", base + "/noindex", "-i", picture, "-c", ""], 1, "WARNING"),
    ("noindex, left out", ["-u", base + "/noindex", "-i", picture + ",Open to search engines"], 0, "OK"),
    ("broken link", ["-u", base + "/link", "-i", picture], 1, "/gone (404)"),
    ("broken link not opened", ["-u", base + "/link", "-i", picture, "-l", "0"], 0, "OK"),
    ("page gone", ["-u", base + "/none"], 2, "page opens"),
    ("wrong use", [], 3, ""),
]
wrong = 0
for name, argv, code, words in tests:
    got, out = run(*argv)
    first = out.split("\n")[0]
    ok = (got == code if code is not None else got in (0, 1)) and words in first and (not argv or first.count("|") == 1)
    wrong += not ok
    print("ok   " if ok else "WRONG", name, "->", got, first[:170])
assert c.judge([{"level": "unread", "check": "page opens", "found": "timed out"}], c.names(c.CRITICAL), set())[0] == 3
assert c.judge([{"level": "unread", "check": "icon", "found": "x"}], set(), set())[0] == 0
sys.exit(1 if wrong else 0)
