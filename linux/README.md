# RecScreen for Linux

Ubuntu 优先的 x86-64 桌面版。面向 Ubuntu 22.04 及以上，以及使用 glibc 2.35 及以上的常见桌面发行版。与 Windows 版使用独立的界面、采集引擎、设置和打包流程。

## 运行

下载 [**RecScreen.AppImage**](https://github.com/guhaomine/RecScreen/releases/latest/download/RecScreen.AppImage)。只需这一个文件。在文件管理器的属性中允许作为程序执行，或在文件所在目录运行以下命令。

~~~sh
chmod +x RecScreen.AppImage
./RecScreen.AppImage
~~~

如果系统没有开放 FUSE，可以使用同一个文件运行。运行时会临时解包。

~~~sh
./RecScreen.AppImage --appimage-extract-and-run
~~~

- 内置 .NET 和 FFmpeg。需要正常的图形桌面、中文字体、标准 X11 客户端库、PulseAudio 客户端库和 VA-API 运行库。Ubuntu 精简安装可按需补充 libpulse0、libva2、libva-drm2、libxcb-xfixes0、libxext6 和 fonts-noto-cjk。
- Wayland 需要 XWayland 显示界面，需要系统提供 PipeWire、桌面门户和匹配桌面的 ScreenCast 后端。能否单独选择窗口、是否提供鼠标指针由桌面环境决定。通过 PulseAudio 或 PipeWire 的 PulseAudio 兼容服务录制声音。
- 录像默认保存在视频目录下的 RecScreen 文件夹。设置保存在用户配置目录的 RecScreen/settings.json。系统声音默认开启，麦克风默认关闭，录制窗口时仍会采集其他应用的系统声音。

## 录制

1. 点击 **选择录制区域**。X11 下可直接拖选、单击窗口，或单击空白桌面和屏幕边缘选择整屏。多显示器时将首页移到目标屏幕再选区。Wayland 下先在系统对话框授权一个屏幕或窗口，再在预览中拖选局部区域。
2. 拖动边角调整范围、拖动框内移动、方向键微调。Shift 加方向键每次移动 10 像素。右键重选，Esc 取消。最小区域为 64 × 64 像素。
3. 点击 **REC** 直接开始，或按 Enter 固定选区。固定后可再次点击 **调整** 或 **重选**。X11 的窗口跟随在手动调整范围后会切换到固定区域。
4. 控制条显示尺寸、有效时长和编码器。点击暂停或继续，完成后点击停止。保存成 MP4 后回到首页，可播放成片、打开文件夹或查看当前目录的录制记录。
5. X11 下在未被占用时可用全局 F9 选区、开始或结束，F10 暂停或恢复。全屏时可从任务栏恢复收起的控制条。Wayland 下快捷键仅在 RecScreen 窗口获得焦点时生效。

X11 的边框位于录制区域外。Wayland 无法可靠地在其他应用上定位相同的透传边框。通过 Wayland 共享屏幕时，开始录制会请求最小化控制条，可以从任务栏或 Alt+Tab 恢复。将指针停在控制条的尺寸上可以核对相对坐标。录制屏幕或固定区域时，范围内的浮窗和通知也会进入画面。

画质有标准、高清和超清三档，支持 24、30 和 60 FPS。硬件编码会探测 NVIDIA NVENC 和 VA-API，设备不支持时使用 CPU。暂停前的片段会先写入磁盘，结束后通过流复制合并。保存失败时请保留目标目录下的隐藏 .recscreen-* 文件夹，以便恢复片段。

## 从源码构建

在 Ubuntu x86-64 上安装 .NET 10 SDK，以及以下工具和开发库。首次编译会下载依赖并编译专用的 FFmpeg，后续复用 .work 缓存。

~~~sh
sudo apt-get install build-essential pkg-config nasm curl xz-utils squashfs-tools \
  libxcb1-dev libxcb-shm0-dev libxcb-xfixes0-dev libx11-dev libxext-dev \
  libpulse-dev libdrm-dev libva-dev libpipewire-0.3-dev libglib2.0-dev
cd linux
./start.sh
./build.sh
~~~

开发时运行 start.sh。正式交付只取 publish/RecScreen.AppImage。要兼容较早的发行版，请在 Ubuntu 22.04 上构建。请使用 Git 克隆或确保所有 .sh 脚本保留可执行权限。详见 [第三方组件说明](NOTICE.md)。

## English

Download [**RecScreen.AppImage**](https://github.com/guhaomine/RecScreen/releases/latest/download/RecScreen.AppImage) for x86-64 Linux, mark it executable and run it. The UI is in Simplified Chinese. Use the extraction option above if FUSE is unavailable. The app bundles .NET and FFmpeg and uses the desktop libraries, graphics drivers and audio services provided by the OS.

Select a region, window or display. On Wayland, choose a source in the system sharing dialog and crop it in the preview. Drag the handles to adjust, then use **REC**. **F9** starts or stops capture and **F10** pauses or resumes it. On Wayland these shortcuts require focus. Move the controls out of the captured area or minimize them to keep them out of the video. Stopping saves an MP4 and returns to the home screen.
