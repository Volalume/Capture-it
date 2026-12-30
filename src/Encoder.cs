using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Globalization;

sealed class Settings
{
    public int Codec, Rate, Resolution, Format, Track;
    public int Mbps = 20, Qp = 21, Preset = 4, KeySeconds = 2, Lookahead = 0, Fps = 60, Kbps = 192;
    public bool Aq, Desktop, Mic, UseKorean;
    public string Movies = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
    public string Pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
    public string Pattern = "'Capture it' yyyy-MM-dd HH-mm-ss-fff";
    public int[] Keys = [7, 8, 9];
    public static readonly string[] Codecs = ["H.264", "HEVC", "AV1"], Rates = ["CQP", "CBR", "VBR"],
        Sizes = ["Original", "1920 x 1080", "1280 x 720", "2560 x 1440", "3840 x 2160"], Formats = ["MKV", "MP4"];
    public Settings Copy() => (Settings)MemberwiseClone();
    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CaptureIt", "settings.json");
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = true };
    public static Settings Load()
    {
        try
        {
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json)!;
            if (s.Codec is >= 0 and < 3 && s.Rate is >= 0 and < 3 && s.Resolution is >= 0 and < 5 &&
               s.Format is 0 or 1 && s.Fps is >= 1 and <= 240 && s.Keys.Length == 3 &&
               s.Keys.All(k => k is >= 0 and <= 12 || (k is >= 0x10001 and <= 0x10fff && (k & 255) != 0)) && s.Movies != null && s.Pictures != null && s.Pattern != null) return s;
        }
        catch (Exception ex) when (ex is IOException or JsonException or NullReferenceException or UnauthorizedAccessException) { }
        return new();
    }
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(this, Json));
        File.Move(FilePath + ".tmp", FilePath, true);
    }
    public string Destination(bool image)
    {
        var folder = image ? Pictures : Movies;
        if (!Path.IsPathFullyQualified(folder)) throw new IOException(L("Enter an absolute path.", "절대 경로를 입력하세요."));
        string name = DateTime.Now.ToString(Pattern, CultureInfo.InvariantCulture);
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || string.IsNullOrWhiteSpace(name)) throw new IOException(L("Check the filename format.", "파일 이름 형식을 확인하세요."));
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, name + (image ? ".png" : Format == 0 ? ".mkv" : ".mp4"));
    }
}
readonly record struct SoundFormat(int Rate, int Channels, int Bits, int Float)
{
    public int Align => Channels * Bits / 8;
}

// A streaming Matroska input preserves QPC timestamps across the FFmpeg pipe.
// No temporary image files, generated replacement video frames or CFR padding.
sealed class PipeMux
{
    readonly Stream output;
    static byte[] Be(long n, int size = 8)
    {
        byte[] b = new byte[8]; BinaryPrimitives.WriteInt64BigEndian(b, n); return b[(8 - size)..];
    }
    static byte[] Element(int id, params byte[][] body)
    {
        int size = body.Sum(x => x.Length);
        return [.. Be(id, id > 0xffffff ? 4 : id > 65535 ? 3 : id > 255 ? 2 : 1), .. Be(0x10000000 | size, 4), .. body.SelectMany(x => x)];
    }
    static byte[] Number(int id, long n) => Element(id, Be(n, n < 256 ? 1 : n < 65536 ? 2 : 4));
    static byte[] Text(int id, string s) => Element(id, Encoding.ASCII.GetBytes(s));
    public PipeMux(Stream pipe, int width, int height, int fps, SoundFormat[] audio)
    {
        output = pipe;
        output.Write(Element(0x1a45dfa3, Number(0x4286, 1), Number(0x42f7, 1), Number(0x42f2, 4),
            Number(0x42f3, 8), Text(0x4282, "matroska"), Number(0x4287, 4), Number(0x4285, 2)));
        output.Write([0x18, 0x53, 0x80, 0x67, 1, 255, 255, 255, 255, 255, 255, 255]);
        output.Write(Element(0x1549a966, Number(0x2ad7b1, 100000), Text(0x4d80, "Capture it!"), Text(0x5741, "Capture it!")));
        byte[] bitmap = new byte[40];
        BitConverter.GetBytes(40).CopyTo(bitmap, 0);
        BitConverter.GetBytes(width).CopyTo(bitmap, 4);
        BitConverter.GetBytes(-height).CopyTo(bitmap, 8);
        bitmap[12] = 1; bitmap[14] = 32;
        var tracks = new List<byte[]>{Element(0xae,Number(0xd7,1),Number(0x73c5,1),Number(0x83,1),
            Text(0x86,"V_MS/VFW/FOURCC"),Element(0x63a2,bitmap),Number(0x23e383,1000000000/fps),
            Element(0xe0,Number(0xb0,width),Number(0xba,height)))};
        foreach (var a in audio)
        {
            int n = tracks.Count + 1;
            tracks.Add(Element(0xae, Number(0xd7, n), Number(0x73c5, n), Number(0x83, 2),
                Text(0x86, a.Float != 0 ? "A_PCM/FLOAT/IEEE" : "A_PCM/INT/LIT"),
                Element(0xe1, Element(0xb5, Be(BitConverter.DoubleToInt64Bits(a.Rate))), Number(0x9f, a.Channels), Number(0x6264, a.Bits))));
        }
        output.Write(Element(0x1654ae6b, tracks.ToArray()));
    }
    public void Write(int track, long time100ns, ReadOnlySpan<byte> data)
    {
        // One finite cluster per packet, all relative timestamps zero.
        Span<byte> h = stackalloc byte[27];
        BinaryPrimitives.WriteUInt32BigEndian(h, 0x1f43b675);
        BinaryPrimitives.WriteInt32BigEndian(h[4..], 0x10000000 | (19 + data.Length));
        h[8] = 0xe7; h[9] = 0x88;
        BinaryPrimitives.WriteInt64BigEndian(h[10..], Math.Max(0, time100ns / 1000));
        h[18] = 0xa3;
        BinaryPrimitives.WriteInt32BigEndian(h[19..], 0x10000000 | (4 + data.Length));
        h[23] = (byte)(0x80 | track); h[24] = h[25] = 0; h[26] = 0x80;
        output.Write(h); output.Write(data);
    }
}

sealed class Encoder : IDisposable
{
    readonly Process process = new();
    readonly Stream pipe;
    readonly PipeMux mux;
    readonly Task<string> errors;
    readonly Task progress;
    public int Encoded;
    public readonly string PathName;
    public Encoder(Settings s, int width, int height, SoundFormat[] audio, string path)
    {
        PathName = path;
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe"))
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true
        };
        void Add(params string[] args) { foreach (var arg in args) start.ArgumentList.Add(arg); }
        Add("-hide_banner", "-loglevel", "error", "-nostats", "-n", "-stats_period", "0.5", "-progress", "pipe:1",
            "-analyzeduration", "100000", "-probesize", "32768", "-f", "matroska", "-i", "pipe:0", "-map", "0:v:0");
        if (audio.Length == 2 && s.Track == 0)
        {
            Add("-filter_complex", "[0:a:0]aresample=48000:async=1000:first_pts=0[a];[0:a:1]aresample=48000:async=1000:first_pts=0[b];[a][b]amix=inputs=2:duration=longest[mix]", "-map", "[mix]");
        }
        else if (audio.Length > 0) Add("-map", "0:a", "-af", "aresample=48000:async=1000:first_pts=0");
        if (audio.Length > 0) Add("-c:a", "aac", "-ac", "2", "-b:a", s.Kbps + "k");
        // NVENC BGRA on the tested Ada GPU yields limited-range BT.601 samples.
        string filter = "setparams=colorspace=smpte170m:range=limited";
        if (s.Resolution != 0)
        {
            string dim = Settings.Sizes[s.Resolution].Replace(" x ", ":");
            filter = $"scale={dim}:force_original_aspect_ratio=decrease:force_divisible_by=2,pad={dim}:(ow-iw)/2:(oh-ih)/2," + filter;
        }
        Add("-c:v", new[] { "h264_nvenc", "hevc_nvenc", "av1_nvenc" }[s.Codec], "-preset", "p" + s.Preset,
            "-force_key_frames", $"expr:gte(t,n_forced*{s.KeySeconds})", "-g", (s.Fps * s.KeySeconds).ToString(), "-rc", new[] { "constqp", "cbr", "vbr" }[s.Rate],
            "-vf", filter, "-pix_fmt", "bgra", "-colorspace:v", "smpte170m", "-color_range:v", "tv", "-fps_mode:v", "passthrough", "-enc_time_base:v", "1:10000", "-rc-lookahead", s.Lookahead.ToString());
        if (s.Aq) Add("-spatial-aq", "1");
        if (s.Rate == 0) Add("-qp", s.Qp.ToString(), "-b:v", "0");
        else Add("-b:v", s.Mbps + "M", "-maxrate", (s.Rate == 1 ? s.Mbps : s.Mbps * 2) + "M", "-bufsize", (s.Mbps * 2) + "M");
        if (s.Format == 1) Add("-movflags", "+faststart");
        Add(path);
        process.StartInfo = start;
        process.Start();
        pipe = process.StandardInput.BaseStream;
        errors = process.StandardError.ReadToEndAsync();
        progress = Task.Run(async () =>
        {
            while (await process.StandardOutput.ReadLineAsync() is string line)
                if (line.StartsWith("frame=") && int.TryParse(line.AsSpan(6), out int n)) Volatile.Write(ref Encoded, n);
        });
        mux = new(pipe, width, height, s.Fps, audio);
    }
    public void Push(int track, long time, ReadOnlySpan<byte> data) => mux.Write(track, time, data);
    public void Dispose()
    {
        try
        {
            pipe.Close();
            if (!process.WaitForExit(30000)) { process.Kill(); throw new TimeoutException(L("FFmpeg timed out while closing.", "FFmpeg 종료 지연")); }
            progress.GetAwaiter().GetResult();
            if (process.ExitCode != 0) throw new IOException(errors.GetAwaiter().GetResult().Trim());
        }
        finally { process.Dispose(); }
    }
}
