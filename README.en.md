# RecScreen

**A single-file screen recorder for Windows and Linux.** Choose a region, window or display and adjust the frame before recording. Stopping saves an MP4 and returns you to the home screen.

| Platform | Latest download | First launch |
| --- | --- | --- |
| Windows x64 | [**RecScreen.exe**](https://github.com/guhaomine/RecScreen/releases/latest/download/RecScreen.exe) | Double-click the file |
| Linux x86-64 | [**RecScreen.AppImage**](https://github.com/guhaomine/RecScreen/releases/latest/download/RecScreen.AppImage) | Run `chmod +x RecScreen.AppImage`, then open the file |

Download only the file for your platform. [Linux guide](linux/README.md#english) · [Releases](https://github.com/guhaomine/RecScreen/releases) · [简体中文](README.md) · [Report an issue](https://github.com/guhaomine/RecScreen/issues/new/choose)

## Windows guide

![RecScreen home screen with the area picker, audio controls and video settings](docs/preview.png)

The interface is in Simplified Chinese. Recordings, settings and recent recording history stay on your PC.

## Record a clip

1. Open **RecScreen.exe**. Click **选择录制区域** or press **F9** to select an area. Drag a rectangle for a fixed region, click an application window to follow it, or click a screen edge or empty desktop to select the display.
2. Check the blue frame. Drag the toolbar to move the region, drag an edge or corner to resize it, or use the pencil to fine-tune it. In edit mode, the arrow keys move by 2 pixels, or 10 with Shift. Press **Enter** to apply or **Esc** to cancel. Editing a tracked window's bounds switches to a fixed region.
3. Check the speaker and microphone buttons. System audio is on by default and may include other apps. The microphone is off by default.
4. Click **REC** or press **F9**. Press **Esc** during the three-second countdown to return to the frame. Press **F10** to pause or resume and **F9** to stop and save.
5. RecScreen returns home after saving. Click **播放** to play the clip or the folder icon to locate it. The default folder is **Videos → RecScreen**. Use **恢复上次选区** to reuse your last selection.

![Selection bar with dimensions, quality, frame rate, target bitrate and audio toggles](docs/selection-toolbar.png)

The blue frame marks a selection or countdown. While recording, the frame turns red, stays locked and lets clicks pass through. An orange frame means recording is paused. The timer excludes pauses. Minimize the toolbar to a timer and click it to expand it again.

![Recording bar with elapsed time, pause and stop](docs/recording-toolbar.png)

## Quality and compatibility

- MP4 with H.264 video and optional AAC stereo audio. Choose 24, 30 or 60 FPS. Static scenes may use fewer frames.
- Keep the original resolution for small text. **标准** saves space, **高清** is the default, and **超清** preserves more detail. At 1080p and 30 FPS the hardware encoder targets 16, 30 and 54 Mbps respectively. Actual bitrate depends on the scene.
- Hardware encoding is on by default. Try a 1080p or 720p output cap if recording is slow, or disable hardware encoding if the encoder fails.
- Fixed regions use one display, with a minimum of 64 × 64 pixels. A tracked window pauses capture when minimized, resumes it when restored and ends it when closed. Protected content may appear black.
- Requires x64 Windows 10 version 2004 or later or Windows 11, .NET Framework 4.8, the Microsoft Visual C++ x64 runtime and Media Foundation.
- Preferences and the last 50 recordings are indexed in `%LOCALAPPDATA%\RecScreen\settings.json`. The first recording extracts the bundled engine and its license into the local `runtime` cache. It can be recreated offline.

## Build on Windows

Run these commands from the repository root or double-click the two batch files. The first build downloads ScreenRecorderLib 7.0.1 from NuGet. The build checks SHA-256 hashes for both the package and x64 library. It uses the Windows .NET Framework compiler, curl, tar and certutil.

| Command | Result |
| --- | --- |
| `.\start.bat` | Build and launch `bin\Debug\RecScreen.Dev.exe` |
| `.\build.bat` | Build the standalone `publish\RecScreen.exe` |
| `.\build.bat dev` | Build the debug executable without starting it |
| `.\build.bat tests` | Build the release and compile the test tools into `.deps` |

Close the running development version before rebuilding it. The development profile uses `%LOCALAPPDATA%\RecScreen.Dev` and a separate video folder. Debug symbols are in `.deps\RecScreen.Dev.pdb`. The recording worker runs with the `--worker` argument.

## Test

After `.\build.bat tests`, use an interactive Windows desktop for capture tests.

- `.\.deps\Smoke.exe .\publish\RecScreen.exe` records a silent test window using the release executable and exercises pause, resume and save.
- `.\.deps\Render.exe` renders UI previews offscreen.
- `.\.deps\Flow.exe` tests selection, editing, shortcuts and saving. Add `--window` to test window tracking.
- `.\.deps\Quality.exe q91 p0 p1 p2` records reference charts. Compare them with `python tests/compare.py` using Pillow and FFmpeg.

## License

RecScreen application code is available under the [MIT License](LICENSE). See [Windows third-party notices](THIRD_PARTY_NOTICES.md) for ScreenRecorderLib and [Linux third-party notices](linux/NOTICE.md) for FFmpeg, x264 and their source archives.
