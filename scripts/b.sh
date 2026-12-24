#!/bin/bash
while [ -e /c/BlueThunder/.cache/pause ]; do sleep 3; done # another thread has asked for the game or Unity
# b.sh <a> [b] ...: game tests in batches of two, waiting for whoever holds the test lock. Prints verdicts and the run folder of each test.
cd /c/BlueThunder; export T=${T:-tests/v26}
while [ $# -gt 0 ]; do
  set2=("$1"); shift; [ $# -gt 0 ] && { set2+=("$1"); shift; }
  for try in $(seq 1 40); do
    bash tools/wait.sh 600 >/dev/null; out=$(bash tools/t2.sh "${set2[@]}" 2>&1)
    if echo "$out" | grep -q "session.lock\|already running\|holds .*lock"; then sleep 7; continue; fi; break
  done
  echo "$out" | grep -E "^(PASS|FAIL|INCONCLUSIVE|MEASURED) |t=.*(FAIL|INCON)|^batch|refused|expected" | cut -c1-230
  echo "$out" | grep -oE "runs.[0-9]+-[0-9]+-batch.m[12]-[A-Za-z0-9_]+" | sort -u | tr '\\' '/' | sed 's/^/RUN /'
done
