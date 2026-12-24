#!/bin/bash
# set31.sh: the short set for 2.13.0: only what that version changed.
main() {
cd /c/BlueThunder; python -I tools/headless.py; export T=tests/v33h
for p in "ai_four n_land lift nogear" "damage weapons load_mixed rearm_a"; do echo "== $p"; bash tools/f.sh $p; done
export T=tests/v33; echo "== cabin"; bash tools/b.sh cabin_day fold; bash tools/b.sh covers eye; bash tools/t.sh two_fold
bash tools/u.sh Clash 200 > .cache/clash31.log; grep "CLASH " .cache/clash31.log | grep -v "TRIED\|turret (" | cut -c1-200
python -I tools/audit/twins.py UnityProject/Assets/Blueprinter/Mods/BlueThunder UnityProject/Assets | tail -1
echo DONE $(date +%T)
}
main; exit
