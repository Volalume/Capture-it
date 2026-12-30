using System.Diagnostics;
using System.Runtime.InteropServices;

static class EncoderTest
{
    static void Main(string[] args)
    {
        if (args.Length != 5) throw new ArgumentException("Expected output path, width, height, frame count and run count.");
        Test(args[0], int.Parse(args[1]), int.Parse(args[2]), int.Parse(args[3]), int.Parse(args[4]));
    }
    public static void Test(string directory, int width, int height, int count, int runs)
    {
        Directory.CreateDirectory(directory);
        byte[] bgra = new byte[width * height * 4];
        float[] sound = new float[735 * 8];
        using var report = new StreamWriter(Path.Combine(directory, "pipeline.csv"));
        report.AutoFlush = true;
        report.WriteLine("source,width,height,codec,rc,format,frames,seconds,fps,write_ms,write_p95_ms");
        for (int i = 0; i < runs; i++)
        {
            var s = new Settings { Codec = i % 3, Rate = i / 3 % 3, Format = i / 9 % 2, Track = i % 2 };
            int n = i % 3;
            SoundFormat[] audio = runs == 1 ? [] : runs == 18
                ? (n == 0 ? [new(44100, 8, 32, 1)] : [new(44100, 8, 32, 1), new(48000, 1, 32, 1)])
                : Enumerable.Repeat(new SoundFormat(48000, 2, 32, 1), n == 0 ? 1 : 2).ToArray();
            string file = Path.Combine(directory, $"test-{i:D2}." + Settings.Formats[s.Format].ToLowerInvariant());
            var t = Stopwatch.StartNew();
            var e = new Encoder(s, width, height, audio, file);
            double[] latency = new double[count];
            using (e)
            {
                for (int f = 0; f < count; f++)
                {
                    // Moving bars with a red upper half and blue lower half for orientation checks.
                    int x = f % width;
                    for (int y = 0; y < height; y++)
                    {
                        int off = (y * width + x) * 4;
                        bgra[off + (y < height / 2 ? 2 : 0)] = 255;
                        bgra[off + 1] = (byte)f;
                        bgra[off + 3] = 255;
                    }
                    long pts = (f + (f >= count / 2 ? 3L : 0)) * 10000000 / 60;
                    long a = Stopwatch.GetTimestamp();
                    e.Push(1, pts, bgra);
                    latency[f] = Stopwatch.GetElapsedTime(a).TotalMilliseconds;
                    for (int j = 0; j < audio.Length; j++)
                    {
                        Array.Clear(sound);
                        if (f % 30 == 0) sound[j] = 0.1f;
                        e.Push(2 + j, pts, MemoryMarshal.AsBytes(sound.AsSpan(0, audio[j].Rate / 60 * audio[j].Channels)));
                    }
                }
            }
            t.Stop();
            if (e.Encoded != count) throw new Exception($"Expected {count} frames, found {e.Encoded}");
            Array.Sort(latency);
            report.WriteLine(FormattableString.Invariant($"synthetic-bgra,{width},{height},{Settings.Codecs[s.Codec]},{Settings.Rates[s.Rate]},{Settings.Formats[s.Format]},{count},{t.Elapsed.TotalSeconds:F3},{count / t.Elapsed.TotalSeconds:F2},{latency.Average():F3},{latency[(int)(count * .95)]:F3}"));
        }
    }
}
