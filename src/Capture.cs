using System.Diagnostics;

sealed class Capture : IDisposable
{
    Task? worker;
    string? pendingError;
    public string? TakeError() => Interlocked.Exchange(ref pendingError, null);
    volatile bool stop;
    volatile Recording? session;
    volatile Frame? latest;
    volatile bool startRequested, stopRequested;
    public volatile string Status = "";
    public volatile string Details = "";
    public volatile int Dropped;
    public volatile float Fps, Encoding, ReadMs, Unique;
    public bool Running => worker is { IsCompleted: false };
    public bool Active => session != null || startRequested;
    public bool Paused => session?.Paused == true;
    public TimeSpan Elapsed => session?.Elapsed ?? TimeSpan.Zero;
    public bool RecordingNow => session != null;
    public volatile bool Sampled;
    public bool Ready => latest != null && Running;
    readonly object gate = new();
    public Frame? Preview() { lock (gate) return latest?.Retain(); }
    public void Start(string monitor, Settings settings, bool record)
    {
        if (Running) { if (record) startRequested = true; return; }
        stop = false;
        startRequested = record; stopRequested = false;
        Sampled = false; Status = ""; Details = "";
        Dropped = 0; Fps = Unique = Encoding = ReadMs = 0;
        worker = Task.Factory.StartNew(() => Loop(monitor, settings), TaskCreationOptions.LongRunning);
    }
    public void StopRecording() { stopRequested = true; startRequested = false; }
    public void Pause() => session?.Toggle();
    public void Stop() { stop = true; }
    void Finish()
    {
        var rec = session; session = null;
        if (rec == null) return;
        Status = L("Saving file...", "파일 저장 중...");
        rec.Dispose();
        Status = L("Saved   ", "저장 완료   ") + rec.FileName;
    }
    void Loop(string monitor, Settings settings)
    {
        nint source = 0;
        string? failure = null;
        try
        {
            Native.Check(Native.openSource(monitor, out source));
            long then = Stopwatch.GetTimestamp(), due = then;
            int reads = 0, unique = 0, previousCount = 0;
            long latency = 0, lastVideo = 0;
            bool refresh = false;
            var s = settings;
            long step = Stopwatch.Frequency / s.Fps;
            while (!stop)
            {
                if (stopRequested) { Finish(); stopRequested = false; previousCount = 0; Encoding = 0; }
                session?.Check();

                long remaining = due - Stopwatch.GetTimestamp();
                if (remaining > 0)
                {
                    Native.waitSource(source, Math.Clamp(Stopwatch.GetElapsedTime(0, remaining).Ticks, 1, 200000));
                    continue;
                }
                using var f = new Frame(source);
                reads++; latency += f.Raw.Latency;
                if (latest == null)
                {
                    Status = "";
                    Details = $"{f.Raw.Width} x {f.Raw.Height}   /   D3D {f.Raw.Format}   /   CPU   /   {f.Raw.Bytes:N0} B";
                }
                else if (f.Raw.Width != latest.Raw.Width || f.Raw.Height != latest.Raw.Height || f.Raw.Format != latest.Raw.Format)
                    throw new InvalidOperationException(L("The display format changed. Restart capture.", "디스플레이 형식이 변경되었습니다. 다시 시작하세요."));
                bool changed = latest == null || !latest.Data.SequenceEqual(f.Data);
                if (changed)
                {
                    unique++;
                    lock (gate) { latest?.Dispose(); latest = f.Retain(); }
                }
                if (startRequested && session == null)
                {
                    session = new Recording(s, f); startRequested = false; lastVideo = f.Raw.Qpc; refresh = false;
                    Status = "";
                }
                else if (session != null)
                {
                    // An occasional fresh read on static scenes bounds the final still's
                    // duration error. Only actual content changes count toward Unique FPS.
                    if (session.Paused) refresh = true;
                    else if (changed || refresh || f.Raw.Qpc - lastVideo >= Stopwatch.Frequency)
                    {
                        if (session.Video(f)) { lastVideo = f.Raw.Qpc; refresh = false; }
                        else { Dropped++; refresh = true; }
                    }
                }
                long now = Stopwatch.GetTimestamp();
                due += step;
                if (now >= due + step)
                {
                    int missed = (int)((now - due) / step);
                    Dropped += missed; due += missed * step;
                }
                float seconds = (float)Stopwatch.GetElapsedTime(then, now).TotalSeconds;
                if (seconds >= 1)
                {
                    Fps = reads / seconds; Unique = unique / seconds;
                    ReadMs = (float)(latency * 1000.0 / Stopwatch.Frequency / reads);
                    int n = session?.Encoded ?? 0;
                    Encoding = Math.Max(0, n - previousCount) / seconds;
                    Sampled = true; then = now; previousCount = n; reads = unique = 0; latency = 0;
                }
            }
            Status = L("Preview stopped", "미리보기 종료");
        }
        catch (Exception ex) { failure = ex.Message; }
        finally
        {
            startRequested = false;
            lock (gate) { latest?.Dispose(); latest = null; }
            try { Finish(); }
            catch (Exception ex) { failure = failure == null ? ex.Message : failure + Environment.NewLine + ex.Message; }
            Native.closeSource(source);
            if (failure != null)
            {
                Status = failure;
                Interlocked.Exchange(ref pendingError, failure);
            }
        }
    }
    public void Dispose() { stop = true; worker?.GetAwaiter().GetResult(); }
}
