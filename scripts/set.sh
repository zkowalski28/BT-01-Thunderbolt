#!/bin/bash
# set.sh: the whole test set. Flying and fighting tests run four at a time without pictures (tests/v24h), looking tests two at a time with pictures (tests/v24), two-player tests alone.
main() {
cd /c/BlueThunder; python -I tools/headless.py; R=../NO-Agentic-Framework/.agentic/runs; export T=tests/v24h
for p in "n_up n_hands n_ah n_land" "n_ah2 n_ah2_heavy boost n_tail" "weapons hornet nowings whisper" "speaker" "ai_fight ai_four ai_nogun_light ai_gp" "break_light break_heavy break_rest damage" "sea_floats hover_land hills lift" "load_heavy load_mixed rearm_a rearm_b" "fire fire_engine hoist drop_ours" "mine mine_friend smoke smoke_sam" "gp40 gp40_row n_up_heavy n_fast" "ai_light1 ai_light2 ai_light3 ai_light4" "skip_sea skip_land skip_range"; do o=$(bash tools/f.sh $p); r=$R/$(echo "$o" | tail -1); echo "$o" | grep -E "FAIL|INCON|error"; for m in $r/m*.log; do grep -hE "^(PASS|FAIL|INCON|MEAS)" $m | cut -c1-70; done; for m in $r/m*/; do n=$(grep -c Exception $m/LogOutput.log); [ "$n" != 0 ] && echo "  ERRORS $n in $m"; done; done
export T=tests/v24
for p in "detail portrait" "closeup hornet" "surfaces skids" "mine_look brass" "star covers" "hoist_look crew" "ears ears_floats" "cabin_day cabin_night" "cabin_move slime" "onlytip menu" "menu_empty menu_mirror" "screens look" "lamp lamps_night" "hvr paint_night" "boot nose" "nogear eyeball" "smoke_flat newlook" "skip_sea skip_range" "speaker boost" "distance"; do bash tools/b.sh $p; done
for q in two two_smoke two_hoist two_star two_fire two_mine two_skip; do for k in 1 2 3 4 5 6; do while [ -e .cache/pause ]; do sleep 3; done; bash tools/wait.sh 600 >/dev/null; o=$(bash tools/t.sh $q 2>&1); echo "$o" | grep -q "session.lock" && { sleep 8; continue; }; break; done; echo "$o" | grep -E "^(PASS|FAIL|INCON)|FAIL" | cut -c1-160; done; echo DONE
}
main; exit
