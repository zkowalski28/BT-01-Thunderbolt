#!/bin/bash
# final_when_free.sh: the last checks of a build, started once nobody is playing (three free looks in a row)
cd /c/BlueThunder; n=0
while [ $n -lt 2 ]; do if tasklist | grep -vE "^Unity.exe +6632 " | grep -qiE "NuclearOption.exe|^Unity.exe"; then n=0; else n=$((n+1)); fi; sleep 12; done
bash tools/u.sh Clash 200 > .cache/clash41.log 2>&1
F=$(grep -o "[A-Z]:.*batch-Clash[^ ]*log" .cache/clash41.log | head -1); grep "CLASH.*_mount" "$F" | grep -v TRIED | cut -c1-160
python -I tools/audit/twins.py UnityProject/Assets/Blueprinter/Mods/BlueThunder UnityProject/Assets | tail -1
T=tests/v42 bash tools/b_first.sh mid_jam modded_mid w_a w_b w_c w_d w_e w_f w_g w_h2 w_i glass_nowt lamp menu_cannon tether dazzler dazzler_off > .cache/final41.log 2>&1
grep -E "^(MEAS|INCO|PASS|FAIL)|^t=.*(FAIL|INCON)" .cache/final41.log | cut -c1-240
T=tests/v42 bash tools/t.sh two_lamp >> .cache/final41.log 2>&1; tail -4 .cache/final41.log | cut -c1-240
