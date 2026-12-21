@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
for /f "tokens=2 delims=:" %%C in ('chcp') do set "oldCP=%%C"
chcp 65001 >nul
set "mode=%~1"
call :build
set "result=%errorlevel%"
if not "%result%"=="0" (
    echo 构建失败。若程序正在运行，请先保存录制并关闭对应版本后重试。
    if not defined CI pause
)
if defined oldCP chcp %oldCP% >nul
popd
exit /b %result%

:build
set "output=publish"
set "name=RecScreen.exe"
set "flags=/optimize+"
if /i "%mode%"=="dev" (
    set "output=bin\Debug"
    set "name=RecScreen.Dev.exe"
    set "flags=/optimize- /define:DEBUG /debug:full /pdb:.deps\RecScreen.Dev.pdb"
) else if defined mode if /i not "%mode%"=="tests" (
    echo 用法：build.bat [dev^|tests]
    exit /b 1
)
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "csc=%fx%\csc.exe"
if not exist "%csc%" (
    echo 请安装 .NET Framework 4.8，使用 64 位 Windows 构建。
    exit /b 1
)
if not exist "%output%\" mkdir "%output%" || exit /b 1
if not exist ".deps\srl\" mkdir ".deps\srl" || exit /b 1
set "engine=.deps\srl\build\x64\ScreenRecorderLib.dll"
call :restore || exit /b 1

set "common=/nologo /platform:x64 /codepage:65001 /win32manifest:src\app.manifest /lib:"%fx%\WPF""
set "common=%common% /r:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll,System.Xaml.dll"
set "common=%common% /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,%engine%"
set "ui=/win32icon:src\RecScreen.ico /resource:src\Theme.xaml,theme /resource:src\RecScreen.ico,icon"
echo 正在编译 %name% ...
"%csc%" %common% %flags% %ui% /target:winexe /out:"%output%\%name%" ^
    /resource:LICENSE,RecScreen.LICENSE.txt ^
    /resource:%engine%,ScreenRecorderLib.dll ^
    /resource:.deps\srl\LICENSE,ScreenRecorderLib.LICENSE.txt src\*.cs
if errorlevel 1 exit /b 1
echo 已生成 "%CD%\%output%\%name%"
if /i "%mode%"=="tests" goto tests
exit /b 0

:restore
set "hash=5032DB2821316391FE0322739D658BD8CE4EF059B02542E97B09FA1E47C04E84"
if exist ".deps\srl.zip" (
    call :verify ".deps\srl.zip" %hash% && goto extract
)
echo 正在从 NuGet 下载 ScreenRecorderLib 7.0.1 ...
"%SystemRoot%\System32\curl.exe" -fSL --retry 2 -o ".deps\srl.zip" "https://api.nuget.org/v3-flatcontainer/screenrecorderlib/7.0.1/screenrecorderlib.7.0.1.nupkg" || exit /b 1
call :verify ".deps\srl.zip" %hash% || goto checksumError
:extract
"%SystemRoot%\System32\tar.exe" -xf ".deps\srl.zip" -C ".deps\srl" build/x64/ScreenRecorderLib.dll LICENSE || exit /b 1
call :verify "%engine%" 6DFA784166A1DAD4E83E74D278E7CFEB92E3CC514170A5508E7209A0769BCFD2 || goto checksumError
exit /b 0

:verify
"%SystemRoot%\System32\certutil.exe" -hashfile "%~1" SHA256 | "%SystemRoot%\System32\findstr.exe" /i /x /l /c:"%~2" >nul
exit /b %errorlevel%

:checksumError
echo 录制引擎 SHA-256 校验失败，已停止构建。
exit /b 1

:tests
echo 正在编译测试工具 ...
copy /y "%engine%" ".deps\ScreenRecorderLib.dll" >nul || exit /b 1
"%csc%" %common% /target:exe /out:.deps\Smoke.exe src\Engine.cs tests\Smoke.cs || exit /b 1
"%csc%" %common% /target:exe /out:.deps\Quality.exe src\Engine.cs tests\Quality.cs || exit /b 1
"%csc%" %common% %ui% /target:exe /out:.deps\Render.exe /main:RecScreen.Render src\*.cs tests\Render.cs || exit /b 1
"%csc%" %common% %ui% /target:exe /out:.deps\Flow.exe /main:RecScreen.MainWindow src\*.cs tests\*.cs || exit /b 1
exit /b 0
