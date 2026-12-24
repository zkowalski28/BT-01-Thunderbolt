#!/bin/bash
# t2.sh <a> <b>: two game tests side by side (the framework's own batch mode), verdict lines only
cd /c/NO-Agentic-Framework; a=(); for s in "$@"; do a+=("C:/BlueThunder/${T:-tests/agentic}/$s.scenario.jsonc"); done
timeout 560 .cache/tools/no-agentic.exe batch "${a[@]}" --resolution 1280x720 2>&1 | grep -v "Runner:\|Framework:\|Mirrored\|state:" | cut -c1-400
