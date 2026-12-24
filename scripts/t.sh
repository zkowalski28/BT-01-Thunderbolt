#!/bin/bash
# t.sh <scenario>: run one game test and print its digest
cd /c/NO-Agentic-Framework; timeout 400 .cache/tools/no-agentic.exe run "C:/BlueThunder/${T:-tests/v26}/$1.scenario.jsonc" --digest 2>&1 | grep -v "Runner:\|Framework:\|Artifact\|Mirrored\|state:" | cut -c1-500
echo "RUN $(ls -t .agentic/runs | head -1)"
