@echo off
setlocal
cd /d "%~dp0"
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSROOT=%%i"
call "%VSROOT%\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
if not exist out mkdir out
cl /nologo /O2 /EHsc /std:c++20 /utf-8 /MT /Ideps\nvapi /DPROBE native\source.cpp deps\nvapi\amd64\nvapi64.lib user32.lib dxgi.lib d3d11.lib advapi32.lib /Fo:out\ /Fe:out\probe.exe || exit /b 1

set "PATH=%VSROOT%\Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin;%VSROOT%\Common7\IDE\CommonExtensions\Microsoft\CMake\Ninja;%PATH%"
if not exist out\ft\freetype.lib (
    cmake -S deps\freetype -B out\ft -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_POLICY_DEFAULT_CMP0091=NEW -DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded -DFT_DISABLE_ZLIB=ON -DFT_DISABLE_BZIP2=ON -DFT_DISABLE_PNG=ON -DFT_DISABLE_BROTLI=ON -DFT_DISABLE_HARFBUZZ=ON -DCMAKE_POLICY_VERSION_MINIMUM=3.5 || exit /b 1
    cmake --build out\ft --parallel 6 || exit /b 1
)
set "IM=deps\cimgui\imgui"
cl /nologo /MP6 /O2 /EHsc /std:c++20 /utf-8 /MT /LD /DNDEBUG /DIMGUI_ENABLE_STB_TRUETYPE /DIMGUI_ENABLE_FREETYPE /Ideps\freetype\include /DIMGUI_DISABLE_OBSOLETE_FUNCTIONS /Ideps\nvapi /I%IM% native\source.cpp native\audio.cpp native\window.cpp %IM%\misc\freetype\imgui_freetype.cpp out\ft\freetype.lib deps\cimgui\cimgui.cpp %IM%\imgui.cpp %IM%\imgui_demo.cpp %IM%\imgui_draw.cpp %IM%\imgui_tables.cpp %IM%\imgui_widgets.cpp %IM%\backends\imgui_impl_win32.cpp %IM%\backends\imgui_impl_dx11.cpp deps\nvapi\amd64\nvapi64.lib user32.lib dxgi.lib d3d11.lib advapi32.lib dwmapi.lib d3dcompiler.lib gdi32.lib ole32.lib uuid.lib /Fo:out\ /Fe:out\cimgui.dll || exit /b 1
cl /nologo /O2 /EHsc /std:c++20 /utf-8 /MT native\transfer.cpp dxgi.lib d3d11.lib /Fo:out\ /Fe:out\transfer.exe || exit /b 1
