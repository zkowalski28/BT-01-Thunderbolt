#!/bin/bash
# snap.sh <name>: a copy of all our own sources as they are now, laid out like the project, so that a version's source zip matches its build
cd /c/BlueThunder; D=.cache/$1; [ -e "$D" ] && { echo "$D is there already"; exit 1; }
mkdir -p $D/tools/meshtool $D/tools/audit $D/plugin $D/UnityProject/Assets/Editor $D/UnityProject/Packages $D/.internal $D/tests $D/out
cp tools/meshtool/*.cs tools/meshtool/*.csproj $D/tools/meshtool/; cp plugin/*.cs plugin/*.csproj $D/plugin/; cp UnityProject/Assets/Editor/*.cs $D/UnityProject/Assets/Editor/; cp UnityProject/Assets/Editor/*.asmdef $D/UnityProject/Assets/Editor/ 2>/dev/null
cp UnityProject/Packages/manifest.json $D/UnityProject/Packages/; cp tools/*.sh tools/*.py $D/tools/; cp tools/audit/*.py $D/tools/audit/; cp .internal/SOURCE_README.md $D/.internal/; cp -r tests/v42 $D/tests/
echo "$D: $(find $D -type f | wc -l) files"
