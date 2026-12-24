#!/bin/bash
# make24.sh <tag>: build, clash check, same-name check, pictures
cd "$(dirname "$0")/.." || exit 1
bash tools/build.sh $1 > .cache/build$1.log 2>&1; cut -c1-200 .cache/build$1.log; grep -q "^OK " .cache/build$1.log || exit 1
bash tools/u.sh Clash 200 > .cache/clash$1.log 2>&1; grep "CLASH " .cache/clash$1.log | grep -v "TRIED\|turret (" | cut -c1-160
python -I tools/audit/twins.py UnityProject/Assets/Blueprinter/Mods/BlueThunder UnityProject/Assets | tail -2
bash tools/b.sh covers closeup detail portrait | cut -c1-140; date +%T
