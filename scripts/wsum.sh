#!/bin/bash
# wsum.sh <batch> <m..>: records, plugin lines and a contact sheet of weapon tests
S="C:/Temp/bt"; B=$1; shift
for m in "$@"; do R=/c/NO-Agentic-Framework/.agentic/runs/$B/$m; echo "== $m"; grep -E "^t=.*(alive|ammo|name:|health)" $R/story.md | sed -E 's/MEASURED record *//; s/(truth.units.|own\.station\.)//g' | cut -c1-90 | paste -sd'|' ; grep "arsenal:\|Exception\|\] [A-Z].*Error" $R/LogOutput.log | sed 's/.*Systems\]//' | cut -c1-170 | uniq -c | head -${N:-22}; pwsh -NoProfile -File $S/sheet.ps1 -d "$(cd $R/shots; pwd -W)" -o $S/$m.png -pat '*.png' -cols ${C:-4} -w 480 2>&1 | tail -1 | cut -c1-500; done
