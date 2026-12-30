param([int]$Frames=1800)
$ErrorActionPreference = "Stop"
Push-Location $PSScriptRoot
try {
    $ff = ".\deps\ffmpeg-9.1-essentials_build\bin\ffmpeg.exe"
    $rows = foreach($codec in 'h264','hevc','av1') {
        $timer = [Diagnostics.Stopwatch]::StartNew()
        $log = & $ff -nostdin -hide_banner -nostats -loglevel error -progress pipe:1 -f lavfi -i 'testsrc2=size=2560x1440:rate=60' -frames:v $Frames -c:v "$($codec)_nvenc" -preset p4 -rc cbr -b:v 20M -g 120 -f null -
        if($LASTEXITCODE -ne 0 -or $log -notcontains "frame=$Frames"){throw "$codec failed"}
        $t = $timer.Elapsed.TotalSeconds
        [pscustomobject]@{Source='lavfi testsrc2 yuv420p'; Size='2560x1440'; Codec=$codec; Frames=$Frames; Seconds=$t; PipelineFPS=[Math]::Round($Frames/$t,2)}
    }
    $rows | Export-Csv -NoTypeInformation results/nvenc.csv
    $rows
} finally { Pop-Location }
