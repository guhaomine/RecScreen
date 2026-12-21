#!/usr/bin/env bash
# Build on Ubuntu 22.04 x86-64 to keep the minimum glibc requirement at 2.35.
set -euo pipefail
cd "$(dirname "$0")"
[[ $(uname -sm) == 'Linux x86_64' ]] || { echo 'Use a Linux x86-64 build host.' >&2; exit 1; }
./native/build.sh
./codec.sh
mkdir -p publish
stage=$(mktemp -d "$PWD/.work/build-XXXXXXXX")
trap 'rm -rf -- "$stage"' EXIT
app="$stage/RecScreen.AppDir"
bin="$app/usr/bin"
licenses="$app/usr/share/doc/RecScreen"
mkdir -p "$bin" "$licenses/FFmpeg"
dotnet publish -r linux-x64 -c Release --self-contained -o "$bin"
cp .work/lib/*.so .work/codec/ffmpeg "$bin/"
strip --strip-debug "$bin/librecdesktop.so" "$bin/librecportal.so"
cp AppRun RecScreen.desktop RecScreen.svg "$app/"
chmod +x "$app/AppRun"
ln -s RecScreen.svg "$app/.DirIcon"
cp ../LICENSE "$licenses/"
cp .work/codec/source/* codec.sh "$licenses/FFmpeg/"
cp NOTICE.md "$licenses/"
packages="${NUGET_PACKAGES:-$HOME/.nuget/packages}"
for name in microsoft.netcore.app.runtime.linux-x64 skiasharp.nativeassets.linux harfbuzzsharp.nativeassets.linux; do
    mkdir -p "$licenses/$name"
    find "$packages/$name" -maxdepth 2 -type f \( -iname 'license.txt' -o -iname 'third-party-notices.txt' \) \
        -exec cp '{}' "$licenses/$name/" \;
done
# Bundle the exact version of the portable, statically linked Type 2 runtime.
runtime=.work/runtime-x86_64
sha=617aa77314d57c8b8e4fae9c3f0b35af7b30d5529cb69e98f64f92510ed98a46
if ! echo "$sha  $runtime" | sha256sum -c --status 2>/dev/null; then
    curl -fsSL --retry 3 -H 'Accept: application/octet-stream' \
        https://api.github.com/repos/AppImage/type2-runtime/releases/assets/657374641 -o "$runtime"
    echo "$sha  $runtime" | sha256sum -c
fi
ldd "$bin/ffmpeg"
mksquashfs "$app" "$stage/root.squashfs" -all-root -noappend -no-progress -comp zstd -b 1M
cat "$runtime" "$stage/root.squashfs" > "$stage/RecScreen.AppImage"
chmod +x "$stage/RecScreen.AppImage"
mv -f "$stage/RecScreen.AppImage" publish/RecScreen.AppImage
sha256sum publish/RecScreen.AppImage
