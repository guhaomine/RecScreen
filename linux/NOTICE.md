# RecScreen for Linux

The RecScreen application code is provided under the MIT license in LICENSE.

The AppImage includes an independent FFmpeg executable. RecScreen runs it as a separate process over pipes. The FFmpeg build includes x264 and uses the GPL v2 or later build configuration. The exact source archives for FFmpeg, x264 and nv-codec-headers, the GPL text and the build script are in `usr/share/doc/RecScreen/FFmpeg/` inside this image. Run `./RecScreen.AppImage --appimage-extract` to inspect them. To rebuild the executable offline, put the three archives in `.work/codec/source/` relative to `codec.sh` and run that script on a build host with the required development libraries.

- [FFmpeg](https://ffmpeg.org/) · [x264](https://www.videolan.org/developers/x264.html) · [nv-codec-headers](https://github.com/FFmpeg/nv-codec-headers)
- [Avalonia](https://github.com/AvaloniaUI/Avalonia) · [SkiaSharp](https://github.com/mono/SkiaSharp) · [HarfBuzzSharp](https://github.com/mono/SkiaSharp)
- [.NET runtime](https://github.com/dotnet/runtime) · [AppImage Type 2 runtime](https://github.com/AppImage/type2-runtime)

The application uses the X11, PulseAudio, GLib, PipeWire and graphics interfaces of the host desktop. No Windows recording engine is included.

The following components are licensed under the MIT terms reproduced in the adjacent LICENSE file, with their respective copyright holders.

- Avalonia · Copyright 2013–2026 © The AvaloniaUI Project
- MicroCom.Runtime · Copyright 2021 © Nikita Tsukanov
- Tmds.DBus.Protocol · Copyright © Tom Deseyn

The notices for .NET, SkiaSharp and HarfBuzzSharp are in the corresponding package directories next to this file.
