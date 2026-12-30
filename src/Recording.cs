using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

sealed class Recording : IDisposable
{
    readonly record struct Packet(int Track, long Time, Frame? Video, byte[]? Audio, int Length) : IDisposable
    {
        public void Dispose()
        {
            Video?.Dispose();
            if (Audio != null) ArrayPool<byte>.Shared.Return(Audio);
        }
    }
    readonly BlockingCollection<Packet> queue = new(128);
    readonly CancellationTokenSource stop = new();
    readonly List<Task> workers = new();
    readonly Encoder encoder;
    readonly Task writer;
    readonly object clock = new();
    long origin, pauseStart, cutoff;
    int pending;
    Exception? error;
    public int Encoded => Volatile.Read(ref encoder.Encoded);
    public string FileName => encoder.PathName;
    public bool Paused { get { lock (clock) return pauseStart != 0; } }
    public TimeSpan Elapsed { get { lock (clock) return TimeSpan.FromTicks(Math.Max(0, (pauseStart != 0 ? pauseStart : Now) - origin)); } }
    static long Now => Stopwatch.GetElapsedTime(0, Stopwatch.GetTimestamp()).Ticks;
    public void Toggle()
    {
        lock (clock)
        {
            if (pauseStart == 0) pauseStart = Now;
            else { cutoff = Now; origin += cutoff - pauseStart; pauseStart = 0; }
        }
    }
    long Timestamp(long t)
    {
        lock (clock) return origin == 0 || pauseStart != 0 || t < cutoff ? -1 : t - origin;
    }
    public Recording(Settings s, Frame first)
    {
        var formats = new List<SoundFormat>();
        try
        {
            foreach (bool microphone in new[] { false, true })
            {
                if (!(microphone ? s.Mic : s.Desktop)) continue;
                var ready = new TaskCompletionSource<SoundFormat>(TaskCreationOptions.RunContinuationsAsynchronously);
                int track = formats.Count + 2;
                workers.Add(Task.Factory.StartNew(() => Audio(microphone, track, ready), TaskCreationOptions.LongRunning));
                formats.Add(ready.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult());
            }
            encoder = new(s, first.Raw.Width, first.Raw.Height, formats.ToArray(), s.Destination(false));
            writer = Task.Factory.StartNew(Write, TaskCreationOptions.LongRunning);
            lock (clock) { origin = cutoff = first.Time; Video(first); }
        }
        catch { stop.Cancel(); Task.WaitAll(workers.ToArray()); throw; }
    }
    public void Check()
    {
        if (Volatile.Read(ref error) is Exception ex) throw new IOException(ex.Message, ex);
    }
    public bool Video(Frame f)
    {
        Check();
        long pts = Timestamp(f.Time);
        if (pts < 0) return true;
        if (Volatile.Read(ref pending) >= 3) return false;
        Interlocked.Increment(ref pending);
        var p = new Packet(1, pts, f.Retain(), null, 0);
        if (queue.TryAdd(p)) return true;
        Interlocked.Decrement(ref pending); p.Dispose(); return false;
    }
    void Write()
    {
        try
        {
            foreach (var p in queue.GetConsumingEnumerable())
            {
                using (p)
                {
                    if (p.Video is Frame f)
                    {
                        encoder.Push(1, p.Time, f.Data);
                        Interlocked.Decrement(ref pending);
                    }
                    else encoder.Push(p.Track, p.Time, p.Audio.AsSpan(0, p.Length));
                }
            }
        }
        catch (Exception ex) { Interlocked.CompareExchange(ref error, ex, null); }
    }
    unsafe void Audio(bool mic, int track, TaskCompletionSource<SoundFormat> ready)
    {
        nint endpoint = 0;
        try
        {
            Marshal.ThrowExceptionForHR(Native.audioOpen(mic ? 1 : 0, out endpoint, out int rate, out int channels, out int bits, out int fp));
            var format = new SoundFormat(rate, channels, bits, fp);
            ready.SetResult(format);
            long nextSample = 0;
            void Send(long pts, int samples, nint source)
            {
                int bytes = samples * format.Align;
                byte[] data = ArrayPool<byte>.Shared.Rent(bytes);
                if (source == 0) data.AsSpan(0, bytes).Clear();
                else new ReadOnlySpan<byte>((void*)source, bytes).CopyTo(data);
                var packet = new Packet(track, pts, null, data, bytes);
                if (!queue.TryAdd(packet)) { packet.Dispose(); throw new IOException(L("Audio queue overflow", "오디오 대기열 초과")); }
                nextSample = pts + samples * 10000000L / rate;
            }
            while (!stop.IsCancellationRequested)
            {
                int hr = Native.audioGet(endpoint, out nint ptr, out int samples, out int flags, out long time);
                Marshal.ThrowExceptionForHR(hr);
                if (samples == 0)
                {
                    // WASAPI loopback may provide no packets at all on a quiet endpoint.
                    // Supply PCM silence behind the clock to keep an audio mix advancing.
                    if (!mic && Timestamp(Now) - nextSample > 1500000)
                        Send(nextSample, rate / 100, 0);
                    Thread.Sleep(3); continue;
                }
                try
                {
                    long pts = Timestamp((flags & 4) == 0 ? time : Now - samples * 10000000L / rate);
                    if (pts < 0) continue;
                    Send(pts, samples, (flags & 2) != 0 ? 0 : ptr);
                }
                finally { Marshal.ThrowExceptionForHR(Native.audioRelease(endpoint, samples)); }
            }
        }
        catch (Exception ex)
        {
            ready.TrySetException(ex);
            Interlocked.CompareExchange(ref error, ex, null);
        }
        finally { if (endpoint != 0) Native.audioClose(endpoint); }
    }
    public void Dispose()
    {
        stop.Cancel(); Task.WaitAll(workers.ToArray()); queue.CompleteAdding();
        writer.GetAwaiter().GetResult();
        while (queue.TryTake(out var packet)) packet.Dispose();
        queue.Dispose(); stop.Dispose();
        encoder.Dispose();
        Check();
    }
}
