param([ValidateRange(10,86400)][int]$Seconds=300)
$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
    $dir="results/soak-"+(Get-Date -Format yyyyMMdd-HHmmss)
    New-Item -ItemType Directory -Path $dir | Out-Null
    $timer=[Diagnostics.Stopwatch]::StartNew()
    & .\app\ffmpeg.exe -hide_banner -nostdin -nostats -loglevel error -progress "$dir/progress.log" -re -f lavfi -i 'testsrc2=size=2560x1440:rate=60' -f lavfi -i 'anullsrc=sample_rate=48000' -t $Seconds -c:v hevc_nvenc -preset p4 -rc cbr -b:v 6M -c:a aac -fps_mode:v passthrough -n "$dir/soak.mkv"
    if($LASTEXITCODE){throw "Encode failed"}
    "wall_seconds=$($timer.Elapsed.TotalSeconds)" | Set-Content "$dir/soak.txt"
    & .\app\ffprobe.exe -v error -count_packets -show_entries 'format=duration,size:stream=codec_name,nb_read_packets' "$dir/soak.mkv" | Add-Content "$dir/soak.txt"
    if($LASTEXITCODE){throw "Probe failed"}
    & .\app\ffmpeg.exe -nostdin -v error -xerror -i "$dir/soak.mkv" -map 0 -f null -
    if($LASTEXITCODE){throw "Decode failed"}
    Get-Content "$dir/soak.txt"
} finally {Pop-Location}
