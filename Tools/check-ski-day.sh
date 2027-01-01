#!/bin/bash
# Launch the Mac player in three independent processes with throwaway saves.
set -euo pipefail
player="${1:?Pass the built app path}/Contents/MacOS/Alpenglow Season"
test -x "$player"
case "${2:-lan}" in
    online) flags=(-alpenglowOnline) ;;
    lan) flags=(-alpenglowPortraits) ;;
    *) echo 'Choose online or lan' >&2; exit 2 ;;
esac
mkdir -p "${TMPDIR:-/tmp}/Alpenglow"
session=$(mktemp -d "${TMPDIR:-/tmp}/Alpenglow/Three.XXXXXXXX")
export ALPENGLOW_PLAYTEST="${session##*/}"
echo "$session"
trap 'rm -f "$session/invite"' EXIT
pids=()
for i in 2 0 1; do
    ALPENGLOW_RIDER=$i "$player" -batchmode -screen-fullscreen 0 -screen-width 1024 -screen-height 640 \
        -logFile "$session/$i.log" -alpenglowBenchmark -alpenglowDay "${flags[@]}" -noaudio >"$session/$i.out" 2>&1 &
    pids+=("$!")
    if [[ "$i" == 2 ]]; then
        while [[ ! -s "$session/invite" ]]; do
            if ! kill -0 "${pids[0]}" 2>/dev/null; then echo 'Host failed to open a room' >&2; exit 1; fi
            sleep 1
        done
    fi
done
result=0
for pid in "${pids[@]}"; do wait "$pid" || result=1; done
for i in 0 1 2; do
    grep -E "^DAY role=$i helmet=True queue=True shared=True race=True .*ok=True" "$session/$i.log"
    grep '^Results .*correct=True' "$session/$i.log"
done
if [[ "${2:-lan}" == online ]]; then
    grep -q '^Duplicate seat rejected' "$session/0.log"
    grep -q '^Day host ready online=True' "$session/2.log"
    for i in 0 1 2; do grep -E '^Online checked through tick [0-9]+ linked=True' "$session/$i.log"; done
fi
test "$(grep -h '^Results ' "$session"/[012].log |sort -u|wc -l)" -eq 1
exit "$result"
