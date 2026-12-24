#!/bin/bash
# bt.sh [scenario...]: build, pack, then run each game test on the new build
cd /c/BlueThunder; bash tools/u.sh All 30 | grep -v "shell check: 21 sections, 0\|MAKE\|SHOTS" ; ls -la --time-style=+%T out | tail -1
for s in "$@"; do bash tools/t.sh $s; done
