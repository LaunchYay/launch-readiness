#!/bin/bash
# In a Checkmk site: lays the files in place and packs them. Usage: pack.sh REPOSITORY OUT
# Then try.py asks the site itself what comes of a rule.
set -e
R=$1 OUT=$2 N=launch_readiness
D=$OMD_ROOT/local/lib/python3/cmk_addons/plugins/$N
mkdir -p "$D/rulesets" "$D/server_side_calls" "$D/libexec"
cp "$R/monitoring/checkmk/rulesets/$N.py" "$D/rulesets/"
cp "$R/monitoring/checkmk/server_side_calls/$N.py" "$D/server_side_calls/"
install -m 755 "$R/monitoring/check_$N.py" "$D/libexec/check_$N"
cp "$R/check_page.py" "$D/libexec/"
SAID=$(mkp template "$N" 2>&1); echo "$SAID"
T=$(echo "$SAID" | grep -oE "/[^' ]+\.manifest\.temp" | head -1)
[ -f "$T" ] || T=$(find "$OMD_ROOT/tmp" "$OMD_ROOT/var" -name "$N*.manifest.temp" 2>/dev/null | head -1)
python3 - "$T" "$R/monitoring/checkmk/manifest.json" <<'P'
import ast, json, pprint, sys
t = ast.literal_eval(open(sys.argv[1]).read())
t.update(json.load(open(sys.argv[2])))
t["files"] = {"cmk_addons_plugins": t["files"]["cmk_addons_plugins"]}
open(sys.argv[1], "w").write(pprint.pformat(t))
P
mkp package "$T"
cp "$OMD_ROOT"/var/check_mk/packages_local/$N-*.mkp "$OUT/"
mkp list
