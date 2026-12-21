#!/usr/bin/env bash
# Runs in an isolated CI desktop with no physical outputs or input devices.
set -euo pipefail
cd "$(dirname "$0")/.."
[[ ${GITHUB_ACTIONS:-} == true && ${1:-} == --headless ]] || exit 2
export XDG_RUNTIME_DIR=$(mktemp -d) XDG_CURRENT_DESKTOP=sway XDG_SESSION_TYPE=wayland
export XDG_CONFIG_HOME="$XDG_RUNTIME_DIR/config"
export WLR_BACKENDS=headless WLR_RENDERER=pixman WLR_LIBINPUT_NO_DEVICES=1
export WAYLAND_DISPLAY=wayland-1
unset DISPLAY
mkdir -p "$XDG_CONFIG_HOME/xdg-desktop-portal-wlr"
mkdir -p "$XDG_CONFIG_HOME/xdg-desktop-portal"
printf '[preferred]\ndefault=wlr\norg.freedesktop.impl.portal.ScreenCast=wlr\n' > "$XDG_CONFIG_HOME/xdg-desktop-portal/portals.conf"
printf '[screencast]\noutput_name=HEADLESS-1\nchooser_type=none\n' > "$XDG_CONFIG_HOME/xdg-desktop-portal-wlr/config"
echo 'output * bg #4c7eff solid_color' > "$XDG_CONFIG_HOME/sway.conf"
trap 'jobs -pr | xargs -r kill 2>/dev/null || true' EXIT
sway -c "$XDG_CONFIG_HOME/sway.conf" &
pipewire &
sleep 1
wireplumber &
sleep 2
socket=$(find "$XDG_RUNTIME_DIR" -type s -name 'wayland-*' | head -n1)
test -n "$socket"
export WAYLAND_DISPLAY=${socket##*/}
export SWAYSOCK=$(find "$XDG_RUNTIME_DIR" -type s -name 'sway-ipc*' | head -n1)
dbus-update-activation-environment WAYLAND_DISPLAY XDG_CURRENT_DESKTOP XDG_SESSION_TYPE XDG_RUNTIME_DIR XDG_CONFIG_HOME
backend=$(dpkg -L xdg-desktop-portal-wlr | grep '/xdg-desktop-portal-wlr$' | grep '^/usr/lib' | head -n1)
"$backend" -l DEBUG &
sleep 1
/usr/libexec/xdg-desktop-portal &
sleep 2
# wlroots may only deliver frames after damage. Change an unobtrusive part of
# the virtual display while leaving the known-color test patch untouched.
(while sleep 0.25; do
    swaymsg -q "output HEADLESS-1 bg #4c7eff solid_color"
done) &
RECSCREEN_TRACE=1 timeout 35s python3 -u tests/portal.py
