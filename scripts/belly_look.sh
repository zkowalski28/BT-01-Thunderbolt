# build the mesh tool and look at the laser nose and the belly turrets without a bake: pictures in .cache/belly
cd "$(dirname "$0")/.."; e=$(cd tools/meshtool && dotnet build -c Release -o ../../.cache/art/tool 2>&1 | grep " error " | sort -u | cut -c1-250); [ -n "$e" ] && { echo "$e"; exit 1; }
dotnet .cache/art/tool/meshtool.dll noseview "$(pwd -W)/baked/pieces.bin" "$(pwd -W)/.cache/belly" | grep laser
