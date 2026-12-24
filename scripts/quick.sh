#!/bin/bash
# quick.sh <tag>: plugin and Unity build without baking the model again
cd "$(dirname "$0")/.." || exit 1; set -o pipefail
(cd plugin && dotnet build -c Release -o ../.cache/pluginbuild_$1 > ../.cache/pl_$1.log 2>&1) || { grep -E "error" .cache/pl_$1.log | sort -u | cut -c1-250; exit 1; }
cp .cache/pluginbuild_$1/BlueThunder_Pontoons.dll next/plugin40/
bash tools/u.sh All 80 > .cache/u_$1.log 2>&1; grep -iE "error|^OK |FAIL|OVERLAP" .cache/u_$1.log | cut -c1-160
