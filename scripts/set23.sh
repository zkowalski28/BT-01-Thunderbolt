#!/bin/bash
# set23.sh: the short set for 2.3.0: only what that version changed. Without pictures four at a time, with pictures two at a time, then two players.
main() {
cd /c/BlueThunder; python -I tools/headless.py; R=../NO-Agentic-Framework/.agentic/runs; export T=tests/v23h
for p in "n_up n_land weapons ai_fight" "split_heavy split_boost load_mixed rearm_a" "decoy_sam decoy_off n_tail fire" "decoy_sam decoy_off damage nogear"; do echo "== $p"; bash tools/f.sh $p; done
export T=tests/v23
for p in "service decoy_look" "closeup newlook" "detail portrait" "covers menu_split" "cabin_day menu" "nose split_look"; do echo "== $p"; bash tools/b.sh $p; done
for q in two; do echo "== $q"; bash tools/wait.sh 600 >/dev/null; bash tools/t.sh $q | tail -6; done
echo DONE $(date +%T)
}
main; exit
