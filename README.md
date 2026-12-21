# RecScreen

**Windows 和 Linux 单文件录屏工具。** 选择区域、窗口或全屏，调整范围后开始录制。停止时自动保存为 MP4，回到首页。

| 系统 | 下载最新版 | 首次运行 |
| --- | --- | --- |
| Windows x64 | [**RecScreen.exe**](https://github.com/guhaomine/RecScreen/releases/latest/download/RecScreen.exe) | 双击打开 |
| Linux x86-64 | [**RecScreen.AppImage**](https://github.com/guhaomine/RecScreen/releases/latest/download/RecScreen.AppImage) | 运行 `chmod +x RecScreen.AppImage`，再双击打开 |

每个平台只需下载一个文件。[Linux 使用说明](linux/README.md) · [版本记录](https://github.com/guhaomine/RecScreen/releases) · [English](README.en.md) · [问题反馈](https://github.com/guhaomine/RecScreen/issues/new/choose)

## Windows 使用说明

![RecScreen 首页，左侧选择录制区域，右侧调整声音、鼠标、画质和帧率](docs/preview.png)

适用于 Windows 10 2004 及以上版本和 Windows 11，均需 x64。下载后双击即可启动。录制文件、偏好设置和历史记录均保存在本机。

| 操作 | 默认快捷键 |
| --- | --- |
| 首页选区 → 待录时开始 → 录制中停止并保存 | **F9** |
| 暂停或恢复 | **F10** |
| 取消选区编辑或倒计时 | **Esc** |

## 开始录制

1. 双击 **RecScreen.exe** 打开首页。
2. 首页点击 **选择录制区域** 或按 **F9** 进入选区。拖动鼠标框选固定区域，单击应用窗口跟随窗口移动，点击屏幕边缘或空白桌面选择全屏。此时不会开始录制。
3. 松开鼠标后会出现蓝框和工具条。框内可正常操作应用。拖动工具条空白处移动范围，拖蓝框边角缩放。点击虚线框重选，点击铅笔精调。精调时可用方向键移动 2 像素，按住 Shift 每次移动 10 像素。Enter 确认，Esc 放弃更改。手动修改跟随窗口的范围后会切换为固定区域。
4. 用工具条右侧的扬声器和麦克风按钮确认音源。点击 **REC** 或在蓝框待录时按 **F9** 开始。默认倒计时 3 秒，期间按 Esc 或再按 F9 可回到蓝框。录制中按 **F10** 暂停或继续，再按 **F9** 停止并保存。
5. 保存完成后，程序关闭选区和录制控制条，自动回到首页。点击 **播放** 查看成片，或点击文件夹图标定位文件。需要复用范围时可手动点击 **恢复上次选区**。录像默认保存到 Windows 视频文件夹下的 RecScreen 目录。点击首页左下角路径打开目录，点击铅笔图标更换。右上角的录制记录列出最近 50 条录像。

### 选区与录制状态

![待录工具条，显示选区尺寸、画质、帧率、目标码率和 REC 按钮](docs/selection-toolbar.png)

蓝框表示待录或倒计时。工具条优先贴在框顶，空间不足时会移到框底或屏幕内。

![录制工具条，显示录制时长和暂停、停止按钮](docs/recording-toolbar.png)

红框表示正在录制，橙框表示已暂停。录制过程中锁定选区，边框允许点击穿透。工具条显示有效录制时长，暂停时停止计时。点减号收起为计时条，单击计时条或托盘图标可重新展开。

默认录制系统声音，麦克风默认关闭。程序使用 Windows 默认输入与播放设备。选择窗口时，系统声音仍包含其他应用的声音。

## 画质和兼容性

- 输出为 MP4，视频编码为 H.264。开启声音时写入 AAC 双声道音轨。
- 标准适合节省空间，高清适合日常操作，超清适合代码、表格、细线和快速变化的文字。录制小字时建议搭配 **原始尺寸**，在播放器里用 100% 比例查看。三档均保留用户指定的输出尺寸。
- 硬件编码使用可变码率，按实际输出像素和帧率计算。以 1920 × 1080、30 FPS 为例，标准、高清、超清的目标分别为 16、30、54 Mbps。实际文件大小取决于画面复杂度。关闭硬件编码时使用按质量分档的软件编码。
- 蓝框待录时，工具条显示画质和帧率。若设置了缩放，工具条会标出实际输出尺寸。小选区下可把鼠标悬停在尺寸上查看详情。
- 建议日常使用默认高清、30 FPS。录制快速运动可选 60 FPS。软件按画面变化减少重复帧，因此静止场景的平均帧率可能低于选定上限。
- 默认保持原始尺寸并优先硬件编码。高分辨率画面卡顿时，可在设置中将输出限制为 1080p 或 720p。遇到编码器错误时，可尝试关闭硬件编码。
- 面向 Windows 10 2004 及以上或 Windows 11 x64。需要 .NET Framework 4.8、Microsoft Visual C++ x64 运行库和 Media Foundation。若缺少相应组件，请从微软安装。部分受保护的内容可能显示黑屏。
- 固定选区限一台显示器，最小 64 × 64 像素。坐标和尺寸会对齐到偶数像素。跨屏窗口仅框选当前屏幕内的部分。跟随窗口时，最小化窗口会自动暂停，还原后自动继续。关闭目标窗口会提前结束录制。
- 偏好和历史记录在 `%LOCALAPPDATA%\RecScreen\settings.json`。退出后移除这个文件可恢复默认设置，不会删除 MP4。

## 开发和打包

在项目根目录双击对应的批处理文件，也可在终端运行以下命令。

| 命令 | 用途 | 输出文件 |
| --- | --- | --- |
| `.\start.bat` | 编译并启动开发版 RecScreen DEV | `bin\Debug\RecScreen.Dev.exe` |
| `.\build.bat` | 编译正式版 | `publish\RecScreen.exe` |

**发布时只需发送 `publish\RecScreen.exe`。** 两个版本都已内嵌录制引擎和 MIT 许可。首次录制时，程序自动将引擎和许可释放到对应用户配置目录下的 `runtime` 文件夹，后续校验后复用。清除缓存后会自动重建，无需联网或管理员权限。目标电脑仍需满足上面的运行环境要求。

构建使用 Windows 自带的 .NET Framework x64 编译器、curl、tar 和 certutil。首次构建从 NuGet 下载 ScreenRecorderLib 7.0.1，之后复用 `.deps` 中的缓存。每次构建都会验证依赖包和录制引擎的 SHA-256。

- 修改源码后，先保存录制并关闭开发版，再双击 `start.bat`。只编译开发版可运行 `.\build.bat dev`。
- 调试符号保存在 `.deps\RecScreen.Dev.pdb`。用支持 .NET Framework 的调试器附加到 `RecScreen.Dev.exe`，调试录制引擎时选择命令行含 `--worker` 的子进程。
- 开发版配置和历史单独保存在 `%LOCALAPPDATA%\RecScreen.Dev\settings.json`，录像默认保存到视频文件夹下的 `RecScreen.Dev`。正式版和开发版使用相同的默认全局快捷键，同时运行时可以在设置中更换其中一组。
- 主界面在 `src/MainWindow.cs`，样式在 `src/Theme.xaml`。录制流程和快捷键在 `src/Session.cs`，采集与编码在 `src/Engine.cs`。

## 测试

在项目根目录运行 `.\build.bat tests`，生成正式版并将测试工具编译到 `.deps`。再按需运行以下命令。

- `.\.deps\Render.exe` 离屏渲染主窗口、设置、历史和悬浮条。
- `.\.deps\Smoke.exe --1080p --60 --audio` 用专用图形窗口检查录制、暂停和恢复。测试中的播放设备采集音量为零，麦克风关闭。
- `.\.deps\Smoke.exe .\publish\RecScreen.exe` 使用实际交付的 EXE 录制静音测试窗口。将路径换为 `.\bin\Debug\RecScreen.Dev.exe` 可验证开发版。
- `.\.deps\Flow.exe` 检查边缘选全屏、选区二次编辑、取消、边框点击穿透、快捷键、暂停恢复及保存。默认录制测试图形内的区域，加 `--window` 检查跟随窗口。
- `.\.deps\Quality.exe q91 p0 p1 p2` 使用同一个 1280 × 720 测试窗口录制旧超清与新版三档。加 `--cpu` 检查软件编码。运行 `python tests/compare.py` 可比较小字、细线和动态文字的亮度峰值信噪比，需安装 Pillow 和 FFmpeg。

## 许可

RecScreen 应用代码采用 [MIT 许可](LICENSE)。Windows 版内嵌 [ScreenRecorderLib 7.0.1](https://github.com/sskodje/ScreenRecorderLib)，详见 [Windows 第三方许可](THIRD_PARTY_NOTICES.md)。Linux 版内含 FFmpeg 和 x264，详见 [Linux 第三方许可与源码说明](linux/NOTICE.md)。
