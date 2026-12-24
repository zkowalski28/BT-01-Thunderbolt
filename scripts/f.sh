#!/bin/bash
while [ -e /c/BlueThunder/.cache/pause ]; do sleep 3; done # another thread has asked for the game or Unity
# f.sh <test> ...: up to four tests without pictures side by side; waits for its turn
cd /c/BlueThunder; W=$(pwd -W); a=(); for s in "$@"; do a+=("$W/${T:-tests/v26}/$s.scenario.jsonc"); done
for try in $(seq 40); do bash tools/wait.sh 600 > /dev/null; o=$(cd ../NO-Agentic-Framework; NO_AGENTIC_BATCH_MAX=4 timeout 570 .cache/tools/no-agentic.exe batch "${a[@]}" --headless 2>&1); echo "$o" | grep -q "session.lock" && { sleep 7; continue; }; break; done
echo "$o" | grep -E "^(PASS|FAIL|INCON)|FAIL|error:|refus" | sort -u | cut -c1-230; echo "$o" | grep -oE "[0-9]{8}-[0-9]{6}-batch" | head -1
