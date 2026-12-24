#!/bin/bash
# show.sh <out.png> <cols> <name>...: one sheet of the pictures of the newest run of each named test
S="C:/Temp/bt"; o=$1; c=$2; shift 2; d=$S/show_$$; mkdir -p $d; R=/c/NO-Agentic-Framework/.agentic/runs
for k in "$@"; do r=$(ls -dt $R/*-batch/m?-$k $R/*-$k 2>/dev/null | head -1); for p in $r/shots/*.png $r/*/shots/*.png; do [ -f "$p" ] && cp "$p" "$d/${k}_$(basename $p)"; done; done
pwsh -NoProfile -File $S/sheet.ps1 -d $d -o $o -pat '*.png' -cols $c -w $((1800/c))
