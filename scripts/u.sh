#!/bin/bash
# u.sh <Method>: run one BlueThunderBuild method in Unity, printing only what matters
cd /c/BlueThunder && bash tools/wait.sh 500 && python /c/nuclear-option-modding/scripts/unity_batch.py "C:/BlueThunder/UnityProject" BlueThunderBuild.$1 --marker "[bt]" --timeout 5400 2>&1 | cut -c1-420 | awk '!s[$0]++' | head -${2:-120}
