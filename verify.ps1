param([string]$Directory = ("results/check-" + (Get-Date -Format yyyyMMdd-HHmmss)))
$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
    dotnet app/CaptureIt.dll --smoke
    if($LASTEXITCODE){throw "UI smoke test failed"}
    dotnet run --project tests/EncoderTest -c Release -- $Directory 640 360 120 18
    if($LASTEXITCODE){throw "Encoder test failed"}
    $report = foreach($i in 0..17){
        $ext=if($i -lt 9){"mkv"}else{"mp4"}
        $file=Join-Path $Directory ("test-{0:D2}.{1}" -f $i,$ext)
        $metadata = & .\app\ffprobe.exe -v error -count_frames -show_streams -show_format -of json $file | ConvertFrom-Json
        $stream=$metadata.streams[0]
        $audioCount=if(($i%3)-ne 0 -and $i%2){2}else{1}
        $expected=@("h264","hevc","av1")[$i%3]
        if($stream.codec_name -ne $expected -or $stream.nb_read_frames -ne 120 -or $metadata.streams.Count -ne ($audioCount+1)){
            throw "Unexpected streams in $file"
        }
        $times = (& .\app\ffprobe.exe -v error -select_streams v:0 -show_entries frame=pts_time -of json $file | ConvertFrom-Json).frames.pts_time
        $gap=[double]$times[60]-[double]$times[59]
        if([Math]::Abs($gap-0.066667) -gt 0.002 -or [Math]::Abs([double]$metadata.format.duration-2.05) -gt 0.05){throw "Timing error in $file"}
        & .\app\ffmpeg.exe -nostdin -v error -xerror -i $file -map 0 -f null -
        if($LASTEXITCODE){throw "Decode failed in $file"}
        [pscustomobject]@{File=(Split-Path $file -Leaf);Codec=$expected;RC=@("CQP","CBR","VBR")[[int][Math]::Floor($i/3)%3];Frames=$stream.nb_read_frames;AudioTracks=$audioCount;GapMs=[Math]::Round(1000*$gap,3);Seconds=$metadata.format.duration}
    }
    $report | Export-Csv (Join-Path $Directory verified.csv)
    $report | Format-Table
} finally { Pop-Location }
