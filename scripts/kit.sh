#!/bin/bash
# kit.sh <sheet.png> [open] views... : pictures of the new airframe alone
out=$1; shift; S=C:/Temp/bt; d=$(mktemp -d "$S/kXXXX")
dotnet /c/BlueThunder/tools/meshtool/bin/Release/net10.0-windows/meshtool.dll kit C:/BlueThunder/source/blue_thunder.obj $d "$@"
pwsh -NoProfile -File $S/sheet.ps1 -d $d -o $out -pat '*.png' -cols 2 -w 950
