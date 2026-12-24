#!/bin/bash
# rest24.sh: what the short 2.4.0 set left out: pontoons, hoist, mines, smoke, Hornets, Skippers, whisper mode, loudspeaker, pods
main() {
cd /c/BlueThunder; python -I tools/headless.py; R=../NO-Agentic-Framework/.agentic/runs; export T=tests/v24h
for p in "hornet nowings whisper sea_floats" "hoist mine mine_friend smoke" "smoke_sam speaker skip_sea skip_land" "skip_range hover_land boost gp40" "load_mixed rearm_a ai_fight ai_gp" "sea_bare lift star fire"; do echo "== $p"; o=$(bash tools/f.sh $p); r=$R/$(echo "$o" | tail -1); echo "$o" | grep -E "FAIL|INCON|error"; for m in $r/m*.log; do grep -hE "^(PASS|FAIL|INCON|MEAS)" $m | cut -c1-70; done; for m in $r/m*/; do n=$(grep -c Exception $m/LogOutput.log); [ "$n" != 0 ] && echo "  ERRORS $n in $m"; done; done
export T=tests/v24
for p in "ears_floats hoist_look" "mine_look smoke_flat" "speaker hornet"; do echo "== $p"; bash tools/b.sh $p | grep -E "^(PASS|FAIL|INCON)|FAIL" | cut -c1-140; done
for q in two_smoke two_hoist two_mine two_skip two_star; do echo "== $q"; bash tools/wait.sh 600 >/dev/null; bash tools/t.sh $q 2>&1 | grep -E "^(PASS|FAIL|INCON)|FAIL|refused" | cut -c1-160; done; echo DONE $(date +%T)
}
main; exit
