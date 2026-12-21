#!/usr/bin/env bash
# Run inside a fresh container with only the packaged release and test scripts.
set -euo pipefail
[[ -f /.dockerenv && -f /release/RecScreen.AppImage ]] || exit 2
export DEBIAN_FRONTEND=noninteractive
apt-get update -qq
apt-get install -y --no-install-recommends ca-certificates python3 libicu-dev libssl-dev \
    libx11-6 libice6 libsm6 libxrandr2 libxi6 libxcursor1 libxext6 libxrender1 \
    libxcb-shm0 libxcb-xfixes0 libpulse0 libva2 libva-drm2 libdrm2 libfontconfig1 \
    xvfb openbox xdotool x11-apps x11-utils x11-xserver-utils xauth dbus-x11 \
    pulseaudio pulseaudio-utils ffmpeg fonts-noto-cjk
useradd -m -s /bin/bash tester
cd /home/tester
mkdir -p publish tests .work
install -m755 /release/RecScreen.AppImage publish/
install -m755 /checks/x11.sh tests/
chown tester .work
runuser -u tester -- env GITHUB_ACTIONS=true LC_ALL=C.UTF-8 dbus-run-session -- \
    xvfb-run -a -s '-screen 0 1366x768x24' ./tests/x11.sh --virtual
