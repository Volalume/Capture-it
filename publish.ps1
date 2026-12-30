# Build the native bridge and publish self-contained Windows x64 packages.
param([switch]$ZipOnly)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $stage = 'out/release-input'
    & ./build.ps1 -OutputDir $stage
    if ($LASTEXITCODE) { throw 'Build failed' }
    Copy-Item deps/ffmpeg-9.1-essentials_build/README.txt "$stage/FFmpeg-build.txt"

    dotnet restore src --locked-mode -p:ReleaseBundle=true
    if ($LASTEXITCODE) { throw 'Release restore failed' }
    $deps = Get-Content src/obj/project.assets.json -Raw | ConvertFrom-Json
    $packs = $deps.project.frameworks.PSObject.Properties.Value.downloadDependencies
    foreach ($pack in $packs) {
        if ($pack.name -notin 'Microsoft.NETCore.App.Runtime.win-x64','Microsoft.WindowsDesktop.App.Runtime.win-x64') { continue }
        $version = $pack.version.TrimStart('[').Split(',')[0]
        $name = $pack.name.ToLowerInvariant()
        $folder = $deps.packageFolders.PSObject.Properties.Name | ForEach-Object { Join-Path $_ "$name/$version" } |
            Where-Object { Test-Path $_ } | Select-Object -First 1
        if (!$folder) { throw "Missing runtime package $name" }
        Get-ChildItem -Path "$folder/LICENSE*","$folder/THIRD-PARTY-NOTICES*" -File | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination "$stage/$name-$($_.BaseName)-License.txt"
        }
    }

    $target = "out/publish-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory -Force dist | Out-Null
    if (!$ZipOnly) {
        dotnet publish src/CaptureIt.csproj --no-restore -c Release -p:ReleaseBundle=true -o "$target/single"
        if ($LASTEXITCODE) { throw 'Single-file publish failed' }
        $items = @(Get-ChildItem "$target/single" -Force)
        if ($items.Count -ne 1 -or $items[0].Name -ne 'CaptureIt.exe') { throw 'Unexpected single-file output' }
        Copy-Item "$target/single/CaptureIt.exe" dist/CaptureIt.exe -Force
        Get-FileHash dist/CaptureIt.exe -Algorithm SHA256 | Format-List Path,Hash
    }

    $app = "$target/CaptureIt"
    dotnet publish src/CaptureIt.csproj --no-restore -c Release -p:ReleaseBundle=true `
        -p:PublishSingleFile=false -p:IncludeAllContentForSelfExtract=false `
        -p:EnableCompressionInSingleFile=false -o $app
    if ($LASTEXITCODE) { throw 'Folder publish failed' }
    Copy-Item "$stage/ffprobe.exe",LICENSE,START-HERE.txt -Destination $app
    foreach ($file in @('CaptureIt.exe','CaptureIt.dll','coreclr.dll','hostfxr.dll','System.Windows.Forms.dll',
        'ImGui.NET.dll','cimgui.dll','ffmpeg.exe','ffprobe.exe','assets/Pretendard-Regular.otf',
        'assets/Pretendard-SemiBold.otf','assets/lucide.ttf','notices/THIRD-PARTY.md','notices/FFmpeg-LICENSE.txt')) {
        if (!(Test-Path "$app/$file" -PathType Leaf)) { throw "Missing package file $file" }
    }
    $zip = 'CaptureIt-win-x64.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory((Resolve-Path $app).Path,
        (Join-Path (Resolve-Path $target).Path $zip), [IO.Compression.CompressionLevel]::Optimal, $true)
    Copy-Item "$target/$zip" dist -Force
    Get-FileHash "dist/$zip" -Algorithm SHA256 | Format-List Path,Hash
} finally { Pop-Location }
