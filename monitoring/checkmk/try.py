"""Run in a Checkmk site: makes a host with two rules through the site's own API and reads both services."""
import json
import subprocess
import sys
import time
import urllib.request

SITE, SECRET = sys.argv[1:3]
API = f"http://localhost:5000/{SITE}/check_mk/api/1.0"


def ask(method, path, body=None, **more):
    r = urllib.request.Request(API + path, method=method, data=json.dumps(body).encode() if body is not None else None,
                               headers={"Authorization": f"Bearer cmkadmin {SECRET}", "Content-Type": "application/json", "Accept": "application/json", **more})
    try:
        with urllib.request.urlopen(r, timeout=110) as a:
            return json.loads(a.read() or b"{}")
    except urllib.error.HTTPError as e:
        sys.exit(f"{method} {path}: {e.code} {e.read()[:900]}")


ask("POST", "/domain-types/host_config/collections/all", {"folder": "/", "host_name": "site", "attributes": {"ipaddress": "127.0.0.1", "tag_agent": "no-agent"}})
for value in ({"url": "https://launchyay.com", "name": "good", "links": 3}, {"url": "http://localhost:8123", "name": "shut", "ignore": ["own links"]}):
    ask("POST", "/domain-types/rule/collections/all", {"ruleset": "active_checks:launch_readiness", "folder": "/", "properties": {"disabled": False}, "value_raw": repr(value), "conditions": {}})
ask("POST", "/domain-types/activation_run/actions/activate-changes/invoke", {"redirect": False, "sites": [SITE], "force_foreign_changes": True}, **{"If-Match": "*"})
want = {"Launch readiness good": "0", "Launch readiness shut": "2"}
for _ in range(40):
    time.sleep(5)
    out = subprocess.run(["lq", "GET services\nFilter: host_name = site\nColumns: description state has_been_checked plugin_output perf_data\n"], capture_output=True, text=True).stdout
    rows = {x.split(";")[0]: x.split(";", 4) for x in out.splitlines()}
    if all(n in rows and rows[n][2] == "1" for n in want):
        break
print(out)
sys.exit(any(rows.get(n, ["", ""])[1] != s for n, s in want.items()))
