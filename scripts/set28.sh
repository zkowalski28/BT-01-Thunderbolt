#!/bin/bash
# set28.sh: the short set for 2.8.0: only what that version changed.
main() {
cd /c/BlueThunder; python -I tools/headless.py; export T=tests/v28h
for p in "marlin_land weapons ai_four load_mixed" "damage nogear tether skip_sea"; do echo "== $p"; bash tools/f.sh $p; done
export T=tests/v28; echo "== cabin"; bash tools/b.sh cabin_day cabin_night
bash tools/u.sh Clash 200 > .cache/clash28.log; grep "CLASH " .cache/clash28.log | grep -v "TRIED\|turret (" | cut -c1-200
python -I tools/audit/twins.py UnityProject/Assets/Blueprinter/Mods/BlueThunder UnityProject/Assets | tail -1
echo DONE $(date +%T)
}
main; exit
