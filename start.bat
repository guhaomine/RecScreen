@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
call build.bat dev
if errorlevel 1 (
    popd
    exit /b 1
)
start "" /D "%CD%\bin\Debug" "%CD%\bin\Debug\RecScreen.Dev.exe"
set "result=%errorlevel%"
popd
exit /b %result%
