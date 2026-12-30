using System.Diagnostics;


static class Diagnostics
{
    public static int Measure(int samples)
    {
        Directory.CreateDirectory("results");
        using var log = new StreamWriter("results/measure.txt") { AutoFlush = true };
        log.WriteLine($"OS {Environment.OSVersion.Version} / .NET {Environment.Version} / QPC {Stopwatch.Frequency}");
        Task.Run(() =>
        {
            for (int i = 0; i < 2; i++)
            {
                int hr = Native.soundFormat(i, 0, out int rate, out int channels, out int bits, out int fp);
                log.WriteLine($"WASAPI {(i == 0 ? "loopback" : "microphone")} format only: hr=0x{hr:X8} rate={rate} channels={channels} bits={bits} float={fp}");
            }
        }).GetAwaiter().GetResult();
        int code = Native.initNv();
        log.WriteLine($"NvAPI_Initialize={code}");
        if (code != 0) return 1;
        int success = 0;
        try
        {
            foreach (var screen in Screen.AllScreens)
            {
                int st = Native.openSource(screen.DeviceName, out var source);
                log.WriteLine($"{screen.DeviceName} open={st} requested={samples}");
                if (st != 0) continue;
                Frame? previous = null;
                int unique = 0, actual = 0;
                double[] times = new double[samples];
                long started = Stopwatch.GetTimestamp();
                try
                {
                    for (int i = 0; i < samples; i++)
                    {
                        var next = new Frame(source);
                        if (i == 0) log.WriteLine($"CPU-readable width={next.Raw.Width} height={next.Raw.Height} format={next.Raw.Format} allocation={next.Raw.Bytes}");
                        if (previous == null || !previous.Data.SequenceEqual(next.Data)) unique++;
                        previous?.Dispose(); previous = next;
                        times[i] = Stopwatch.GetElapsedTime(0, next.Raw.Latency).TotalMilliseconds;
                        actual++;
                    }
                    double duration = Stopwatch.GetElapsedTime(started).TotalSeconds;
                    Array.Sort(times);
                    log.WriteLine($"reads={actual} changes={unique} read_fps={actual / duration:F2} unique_fps={unique / duration:F2} mean_ms={times.Average():F3} p95_ms={times[(int)(samples * .95)]:F3}");
                    success++;
                }
                catch (Exception ex) { log.WriteLine($"completed={actual} {ex.Message}"); }
                finally { previous?.Dispose(); Native.closeSource(source); }
            }
        }
        finally { Native.stopNv(); }
        return success > 0 ? 0 : 2;
    }

    // Exercises the same UI worker using a deliberately nonexistent output.
    // This test must fail before creating a recording or starting audio.
    public static int CheckUnavailable()
    {
        string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var settings = new Settings { Movies = dir, Desktop = true, Mic = true };
        Native.Check(Native.initNv());
        try
        {
            using var worker = new Capture();
            worker.Start(@"\\.\DISPLAY_INVALID", settings, true);
            bool stopped = SpinWait.SpinUntil(() => !worker.Running, 5000);
            bool pass = stopped && !worker.Ready && !worker.Active && worker.Fps == 0 && worker.Encoding == 0 &&
                      !Directory.Exists(dir) && worker.Status.Contains("NVAPI") &&
                      worker.TakeError() == worker.Status && worker.TakeError() == null;
            Directory.CreateDirectory("results");
            File.WriteAllText("results/unavailable.txt", $"pass={pass} status={worker.Status} capture={worker.Fps} encoded={worker.Encoding} createdDirectory={Directory.Exists(dir)}");
            return pass ? 0 : 1;
        }
        finally { Native.stopNv(); }
    }
}
