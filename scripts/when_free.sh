#!/bin/bash
# when_free.sh <command...>: runs it once no game and no Unity has run for half a minute
# 6632: a dead Unity of 24 December that cannot be closed; drop the exception after the next restart of the PC
n=0; while [ $n -lt 3 ]; do if tasklist | grep -vE "^Unity.exe +6632 " | grep -qiE "NuclearOption.exe|^Unity.exe"; then n=0; else n=$((n+1)); fi; sleep 10; done; exec "$@"
