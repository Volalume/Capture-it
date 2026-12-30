param([string]$OutputDir="app")
$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force -Path deps,$OutputDir,results | Out-Null
    function Get-SourceRevision([string]$Directory,[string]$Remote,[string]$Revision) {
        if(!(Test-Path "$Directory/.git")){
            git init --quiet $Directory
            if($LASTEXITCODE){throw "git init failed for $Directory"}
            git -C $Directory fetch --depth=1 $Remote $Revision
            if($LASTEXITCODE){throw "fetch failed for $Directory"}
            git -C $Directory checkout --quiet --detach FETCH_HEAD
        }
        if((git -C $Directory rev-parse HEAD) -ne $Revision){throw "Unexpected revision in $Directory"}
    }
    Get-SourceRevision deps/freetype https://github.com/freetype/freetype.git 42608f77f20749dd6ddc9e0536788eaad70ea4b5
    Get-SourceRevision deps/nvapi https://github.com/NVIDIA/nvapi.git 51e5aae4bc40c3ccd3fb7d4dfd94256e7bfc496e
    Get-SourceRevision deps/cimgui https://github.com/cimgui/cimgui.git 970c614802935f51f451aa21ae06e838bdcf9349
    git -C deps/cimgui submodule update --init --depth 1 imgui
    if($LASTEXITCODE){throw "Dear ImGui checkout failed"}
    $ff="ffmpeg-9.1-essentials_build"
    if(!(Test-Path deps/ff.zip)){
        curl.exe -fLSs --retry 3 "https://www.gyan.dev/ffmpeg/builds/packages/$ff.zip" -o deps/ff.zip
        if($LASTEXITCODE){throw "FFmpeg download failed"}
    }
    if((Get-FileHash deps/ff.zip).Hash -ne 'B9BBBB3ACECE000CBEEC994F856649354E52C773807841E78908374B24D658FD'){
        throw "FFmpeg SHA256 mismatch"
    }
    if(!(Test-Path "deps/$ff/bin/ffprobe.exe")){
        tar.exe -xf deps/ff.zip -C deps
        if($LASTEXITCODE){throw "FFmpeg extraction failed"}
    }
    dotnet restore src --locked-mode
    if($LASTEXITCODE){throw "NuGet restore failed"}
    .\native.cmd
    if($LASTEXITCODE){throw "MSVC build failed"}
    dotnet build src -c Release -o $OutputDir --no-restore
    if($LASTEXITCODE){throw ".NET build failed"}
    Copy-Item out/cimgui.dll,"deps/$ff/bin/ffmpeg.exe","deps/$ff/bin/ffprobe.exe" $OutputDir
    Copy-Item "deps/$ff/LICENSE" $OutputDir/FFmpeg-LICENSE.txt
    Copy-Item deps/nvapi/License.txt $OutputDir/NVAPI-License.txt
    Copy-Item deps/cimgui/imgui/LICENSE.txt $OutputDir/ImGui-License.txt
    Copy-Item deps/cimgui/LICENSE $OutputDir/cimgui-License.txt
    Write-Host "Ready: $PSScriptRoot\$OutputDir\CaptureIt.exe"
} finally { Pop-Location }
