#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p .work/lib
flags=(-std=gnu11 -Wall -Wextra -Wno-unused-parameter -Werror=implicit-function-declaration -g -O2 -fPIC -shared)
cc "${flags[@]}" native/desktop.c -o .work/lib/librecdesktop.so $(pkg-config --cflags --libs x11 xext)
cc "${flags[@]}" native/portal.c -o .work/lib/librecportal.so $(pkg-config --cflags --libs gio-unix-2.0 libpipewire-0.3)
