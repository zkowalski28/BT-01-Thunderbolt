#!/bin/bash
# wait.sh [seconds]: returns once no game is running, or fails after the given time
for i in $(seq 1 $(( ${1:-400} / 4 ))); do tasklist 2>/dev/null | grep -qi "NuclearOption.exe" || exit 0; sleep 4; done; echo "a game is still running"; exit 1
