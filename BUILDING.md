# Build Capture it! for Windows x64

Use PowerShell 7, Git, a .NET SDK that can target .NET 10, and Visual Studio Build Tools with MSVC x64, CMake tools for C++ and the Windows SDK. The first build uses Git, NuGet, `curl.exe` and `tar.exe` to fetch dependencies. Run the commands from the repository root.

## Release packages

```powershell
pwsh -NoProfile -File .\publish.ps1
```

| Output | Contents |
| --- | --- |
| `dist\CaptureIt-win-x64.zip` | Extractable folder with the app, .NET desktop runtime, native bridge, FFmpeg, FFprobe, fonts, notices and a quick start guide |
| `dist\CaptureIt.exe` | Single-file app that extracts its runtime, native bridge, FFmpeg, fonts and notices on first launch |

Use `.\publish.ps1 -ZipOnly` to build only the archive. Both packages require the NVIDIA driver on the target machine. The ZIP can run directly from its extracted folder. The single-file build extracts to `%TEMP%\.net\CaptureIt` by default so the app can open the font files and launch FFmpeg by path.

The packaging environment used .NET SDK 11.0.100, .NET runtime 10.0.15 and MSVC 14.52. The SDK can report NETSDK1244 for the single-file extraction mode. Development and release restores use separate NuGet lock files.

## Development and checks

Run `.\build.ps1` for a development build in `app\`. To test a packaged build, extract the ZIP and run these commands from its inner `CaptureIt` directory on a machine with an NVIDIA driver.

```powershell
foreach ($check in '--ui-test', '--ui-test-ko', '--test-unavailable') {
    $process = Start-Process .\CaptureIt.exe -ArgumentList $check -Wait -PassThru
    if ($process.ExitCode) { throw "$check failed" }
}
```

- `--ui-test` renders the menus at 100% through 200% scaling, exercises keyboard and mouse input and writes PNGs and a layout log to `results\ui`. The test uses example output paths and leaves saved preferences alone.
- `--ui-test-ko` runs the same checks in Korean. Both tests check language switching. Use separate working directories to keep both image sets.
- `--test-unavailable` selects an invalid display and checks that capture stops before recording begins. See `results\unavailable.txt`.

Neither check establishes that the driver grants access to real desktop frames. See the [compatibility note](README.md) and [third-party notices](THIRD-PARTY.md).
