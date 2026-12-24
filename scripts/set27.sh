#!/bin/bash
# set23.sh: the short set for 2.4.0: only what that version changed. Without pictures four at a time, with pictures two at a time, then two players.
main() {
cd /c/BlueThunder; python -I tools/headless.py; R=../NO-Agentic-Framework/.agentic/runs; export T=tests/v27h
for p in "n_up n_land weapons n_tail" "damage break_light break_rest service" "nogear fire_engine ai_four split_heavy"; do echo "== $p"; bash tools/f.sh $p; done
export T=tests/v27
for p in "newlook nose" "cabin_day cabin_night" "surfaces skids" "paint_night star"; do echo "== $p"; bash tools/b.sh $p; done
for q in two; do echo "== $q"; bash tools/wait.sh 600 >/dev/null; bash tools/t.sh $q | tail -6; done
echo DONE $(date +%T)
}
main; exit
