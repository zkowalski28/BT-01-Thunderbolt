#!/bin/bash
# build.sh <tag>: mesh tool, bake, plugin and Unity build, one after the other; stops at the first that fails
cd "$(dirname "$0")/.." || exit 1; set -o pipefail
(cd tools/meshtool && dotnet build -c Release > ../../.cache/mt_$1.log 2>&1) || { grep -E "error" .cache/mt_$1.log | sort -u | cut -c1-250; exit 1; }
dotnet tools/meshtool/bin/Release/net10.0-windows/meshtool.dll bake "${OBJ:-C:/BlueThunder/source/blue_thunder.obj}" "$(pwd -W)/baked" > .cache/bake_$1.log 2>&1 || { tail -5 .cache/bake_$1.log; exit 1; }
grep -E "^total" .cache/bake_$1.log
(cd plugin && dotnet build -c Release -o ../.cache/pluginbuild_$1 > ../.cache/pl_$1.log 2>&1) || { grep -E "error" .cache/pl_$1.log | sort -u | cut -c1-250; exit 1; }
mkdir -p next/plugin40; cp .cache/pluginbuild_$1/BlueThunder_Pontoons.dll next/plugin40/
while [ -e .cache/pause ]; do sleep 3; done
bash tools/u.sh All 80 > .cache/u_$1.log 2>&1; grep -iE "error|^OK |FAIL|near |DEAD|FLAT|OVERLAP" .cache/u_$1.log | cut -c1-220
