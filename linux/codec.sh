#!/usr/bin/env bash
# Build a private FFmpeg executable. The UI talks to it over pipes.
set -euo pipefail
cd "$(dirname "$0")"
base="$PWD/.work/codec"
src="$base/source"
prefix="$base/install"
mkdir -p "$src" "$prefix"
stamp=$(sha256sum codec.sh | cut -d' ' -f1)
if [[ -x "$base/ffmpeg" && -f "$base/stamp" && $(cat "$base/stamp") == "$stamp" ]]; then exit 0; fi

fetch() {
    local dest="$src/${1##*/}"
    if ! echo "$2  $dest" | sha256sum --check --status 2>/dev/null; then
        curl --fail --silent --show-error --location --retry 3 "$1" -o "$dest"
        echo "$2  $dest" | sha256sum --check
    fi
    tar xf "$dest" -C "$base"
}

fetch https://deb.debian.org/debian/pool/main/x/x264/x264_0.164.3095+gitbaee400.orig.tar.gz \
    8b237e94b08c196a1da22f2f25875f10be4cff3648df4eeff21e00da8f683fc2
fetch https://ffmpeg.org/releases/ffmpeg-7.1.4.tar.xz \
    71f4aac3573ed9060489cb62526a6c7dda815ae10993789611acd7be9fa9fbf4
fetch https://github.com/FFmpeg/nv-codec-headers/archive/refs/tags/n12.1.14.0.tar.gz \
    2fefaa227d2a3b4170797796425a59d1dd2ed5fd231db9b4244468ba327acd0b

export PKG_CONFIG_PATH="$prefix/lib/pkgconfig:${PKG_CONFIG_PATH:-}"
jobs=${JOBS:-$(nproc)}
cd "$base/x264-0.164.3095+gitbaee400"
./configure --prefix="$prefix" --disable-cli --enable-static --enable-pic --disable-opencl --bit-depth=8
make -s -j"$jobs"
make -s install
cp COPYING "$src/x264-COPYING"
cd "$base/nv-codec-headers-n12.1.14.0"
make -s PREFIX="$prefix" install
cd "$base/ffmpeg-7.1.4"
./configure --disable-autodetect --disable-everything --disable-debug --disable-doc \
    --disable-network --disable-ffplay --disable-ffprobe \
    --enable-gpl --enable-libx264 --enable-libpulse --enable-libxcb --enable-libxcb-shm \
    --enable-libxcb-xfixes --enable-ffnvcodec --enable-nvenc --enable-vaapi --enable-libdrm \
    --enable-indev=xcbgrab,pulse --enable-protocol=file,pipe \
    --enable-demuxer=rawvideo,concat,mov --enable-muxer=mp4,null \
    --enable-encoder=libx264,aac,h264_nvenc,h264_vaapi --enable-decoder=rawvideo,pcm_s16le,pcm_f32le,h264,aac \
    --enable-parser=h264,aac --enable-bsf=h264_mp4toannexb,aac_adtstoasc \
    --enable-filter=scale,crop,format,aresample,amix,hwupload,fps,pad,trim,atrim,setpts,asetpts
make -s -j"$jobs" ffmpeg
./ffmpeg -hide_banner -devices 2>&1 | grep x11grab
./ffmpeg -hide_banner -devices 2>&1 | grep pulse
./ffmpeg -hide_banner -encoders 2>&1 | grep -E 'libx264|h264_vaapi|h264_nvenc'
cp COPYING.GPLv2 "$src/ffmpeg-COPYING"
cp ffmpeg "$base/ffmpeg"
printf '%s\n' "$stamp" > "$base/stamp"
