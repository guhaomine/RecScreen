#!/usr/bin/env bash
# This drives only the disposable Xvfb screen in CI, never a user's desktop.
set -euo pipefail
cd "$(dirname "$0")/.."
[[ ${GITHUB_ACTIONS:-} == true && "$DISPLAY" == :* ]] || exit 2
export HOME=$(mktemp -d)
if [[ ${1:-} == --virtual ]]; then
    unset WAYLAND_DISPLAY
    export XDG_CONFIG_HOME="$HOME/.config" XDG_RUNTIME_DIR="$HOME/run" XDG_SESSION_TYPE=x11
elif [[ ${1:-} != --portal || ${XDG_SESSION_TYPE:-} != wayland ]]; then
    exit 2
fi
mkdir -p "$XDG_CONFIG_HOME/RecScreen" "$XDG_RUNTIME_DIR"
chmod 700 "$XDG_RUNTIME_DIR"
out="$HOME/Test Videos"
sound=true
if [[ $1 == --portal ]]; then sound=false; fi
printf '{"Sound":%s,"Hardware":false,"Countdown":0,"Folder":"%s"}\n' "$sound" "$out" > "$XDG_CONFIG_HOME/RecScreen/settings.json"
export APPIMAGE_EXTRACT_AND_RUN=1 RECSCREEN_TRACE=1
trap 'jobs -pr | xargs -r kill 2>/dev/null || true' EXIT
if [[ $1 == --virtual ]]; then
    pulseaudio --start --exit-idle-time=-1
    pactl load-module module-null-sink sink_name=testaudio
    pactl set-default-sink testaudio
fi
openbox >/dev/null 2>&1 &
sleep 0.5
xsetroot -solid '#315ac5'
xclock -digital -update 1 -geometry 320x140+260+200 &
./publish/RecScreen.AppImage &
app=$!
wait_for() {
    local title
    for i in {1..125}; do
        if title=$(xdotool search --onlyvisible --name 'RecScreen' getwindowname %@ | grep -E "$1" | head -n1) && [[ -n "$title" ]]; then
            echo "Window matched $title"
            sleep 0.45
            return
        fi
        if ! kill -0 "$app" 2>/dev/null; then wait "$app"; return 1; fi
        sleep .16
    done
    echo "Timed out waiting for $1"
    xwininfo -root -tree | grep -i recscreen || true
    xdotool search --onlyvisible --name 'RecScreen' getwindowname %@ || true
    return 1
}
wait_for '^RecScreen$'
xdotool key F9
wait_for '选择区域'
if [[ $1 == --virtual ]]; then
    xdotool mousemove 140 120 mousedown 1 sleep 0.12 mousemove 940 600 sleep 0.15 mouseup 1
fi
sleep .3
xdotool key Return
wait_for '待录'
toolbar=$(xdotool search --onlyvisible --name 'RecScreen' | tail -1)
xdotool key F9
if [[ $1 == --portal ]]; then
    sleep 2
    xdotool windowactivate --sync "$toolbar"
fi
wait_for 'CPU'
sleep 1.5
xdotool key F10
wait_for '已暂停'
sleep 3
xdotool key F10
wait_for 'CPU'
sleep 1.4
xdotool key F9
wait_for '^RecScreen$'
shopt -s nullglob
files=("$out"/*.mp4)
test "${#files[@]}" = 1
ffprobe -v error -show_entries stream=codec_name,width,height,duration,nb_frames -of json "${files[0]}" > .work/media.json
cat .work/media.json
python3 - "$1" <<'PY'
import json, sys
streams=json.load(open(".work/media.json"))["streams"]
video=next(s for s in streams if s["codec_name"]=="h264")
fps=int(video["nb_frames"])/float(video["duration"])
print(f"Measured {fps:.2f} fps")
assert 26.0 <= fps <= 31
if sys.argv[1]=="--virtual":
    assert (video["width"],video["height"]) == (800,480)
    assert 2 < float(video["duration"]) < 6.9
    audio=next(s for s in streams if s["codec_name"]=="aac")
    assert abs(float(video["duration"])-float(audio["duration"])) < 0.65
else:
    assert (video["width"],video["height"]) == (1280,720)
    assert 3 < float(video["duration"]) < 8.5
    assert len(streams)==1
PY
ffmpeg -v error -xerror -i "${files[0]}" -f null -
echo "$XDG_SESSION_TYPE recording with pause and resume passed"
