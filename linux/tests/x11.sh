#!/usr/bin/env bash
# This drives only the disposable Xvfb screen in CI, never a user's desktop.
set -euo pipefail
cd "$(dirname "$0")/.."
[[ ${GITHUB_ACTIONS:-} == true && ${1:-} == --virtual && "$DISPLAY" == :* ]] || exit 2
export HOME=$(mktemp -d)
export XDG_CONFIG_HOME="$HOME/.config" XDG_RUNTIME_DIR="$HOME/run" XDG_SESSION_TYPE=x11
mkdir -p "$XDG_CONFIG_HOME/RecScreen" "$XDG_RUNTIME_DIR"
chmod 700 "$XDG_RUNTIME_DIR"
out="$HOME/Test Videos"
printf '{"Hardware":false,"Countdown":0,"Folder":"%s"}\n' "$out" > "$XDG_CONFIG_HOME/RecScreen/settings.json"
unset WAYLAND_DISPLAY
export APPIMAGE_EXTRACT_AND_RUN=1
trap 'jobs -pr | xargs -r kill 2>/dev/null || true' EXIT
pulseaudio --start --exit-idle-time=-1
pactl load-module module-null-sink sink_name=testaudio
pactl set-default-sink testaudio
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
ffmpeg -loglevel error -f x11grab -video_size 1366x768 -i "$DISPLAY" -frames:v 1 -y .work/home.png
xdotool key F9
wait_for '^RecScreen .+'
xdotool mousemove 140 120 mousedown 1 sleep 0.12 mousemove 940 600 sleep 0.15 mouseup 1
sleep .3
xdotool key Return
wait_for '待录'
xdotool key F9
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
ffprobe -v error -show_entries stream=codec_name,width,height,duration -of json "${files[0]}" > .work/media.json
cat .work/media.json
python3 - <<'PY'
import json
streams=json.load(open(".work/media.json"))["streams"]
video=next(s for s in streams if s["codec_name"]=="h264")
assert (video["width"],video["height"]) == (800,480)
assert 2 < float(video["duration"]) < 6.9
audio=next(s for s in streams if s["codec_name"]=="aac")
assert abs(float(video["duration"])-float(audio["duration"])) < 0.65
PY
ffmpeg -v error -xerror -i "${files[0]}" -f null -
echo 'X11 recording with pause and resume passed'
