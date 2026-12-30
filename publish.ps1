# Build the native bridge and publish a self-contained Windows x64 bundle.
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
    dotnet publish src/CaptureIt.csproj --no-restore -c Release -p:ReleaseBundle=true -o $target
    if ($LASTEXITCODE) { throw 'Single-file publish failed' }
    $items = @(Get-ChildItem $target -Force)
    if ($items.Count -ne 1 -or $items[0].Name -ne 'CaptureIt.exe') { throw "Unexpected publish output in $target" }

    New-Item -ItemType Directory -Force dist | Out-Null
    Copy-Item "$target/CaptureIt.exe" dist/CaptureIt.exe -Force
    Get-FileHash dist/CaptureIt.exe -Algorithm SHA256 | Format-List Path,Hash
} finally { Pop-Location }
