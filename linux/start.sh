#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
./native/build.sh
./codec.sh
dotnet build -c Debug -r linux-x64
out=bin/Debug/net10.0/linux-x64
cp .work/lib/*.so .work/codec/ffmpeg "$out/"
exec "$out/RecScreen" "$@"
