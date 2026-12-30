using System.Runtime.InteropServices;
using System.Diagnostics;

static class Native
{
    const string Dll = "cimgui";
    [DllImport(Dll)] public static extern int initNv();
    [DllImport(Dll)] public static extern void stopNv();
    [DllImport(Dll, CharSet = CharSet.Unicode, ExactSpelling = true)] public static extern int openSource(string name, out nint s);
    [DllImport(Dll)] public static extern void waitSource(nint source, long remaining100ns);
    [DllImport(Dll, EntryPoint = "audioOpen")] public static extern int soundFormat(int mic, nint unused, out int rate, out int channels, out int bits, out int fp);
    [DllImport(Dll)] public static extern int acquire(nint s, out Raw raw);
    [DllImport(Dll)] public static extern void freeFrame(nint data);
    [DllImport(Dll)] public static extern void closeSource(nint source);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(nint context);
    [DllImport(Dll, CharSet = CharSet.Unicode, ExactSpelling = true)] public static extern int createUi(int hidden, string assets);
    [DllImport(Dll)] public static extern nint uiFont(int slot);
    [DllImport(Dll)] public static extern int uiDpi();
    [DllImport(Dll)] public static extern nint windowHandle();
    [DllImport(Dll)] public static extern void listenKey(int enable);
    [DllImport(Dll)] public static extern int readKey();
    [DllImport(Dll)] public static extern void testLayout(int dpi, int width, int height);
    [DllImport(Dll)] public static extern int beginUi();
    [DllImport(Dll)] public static extern nint upload(nint data, int w, int h);
    [DllImport(Dll)] public static extern void endUi(nint ptr = 0, int stride = 0, int height = 0);
    [DllImport(Dll)] public static extern void destroyUi();
    [DllImport(Dll)] public static extern int bindKey(int i, int code);
    [DllImport(Dll)] public static extern int audioOpen(int mic, out nint endpoint, out int rate, out int channels, out int bits, out int fp);
    [DllImport(Dll)] public static extern int audioGet(nint e, out nint data, out int samples, out int flags, out long time);
    [DllImport(Dll)] public static extern int audioRelease(nint e, int samples);
    [DllImport(Dll)] public static extern void audioClose(nint e);
    [StructLayout(LayoutKind.Sequential)]
    public struct Raw
    {
        public nint Data;
        public long Bytes;
        public int Width, Height, Format, Flags;
        public long Qpc, Latency;
    }
    public static void Check(int result)
    {
        if (result == 0) return;
        throw new InvalidOperationException(result switch
        {
            -137 => L("NVAPI -137   The driver denied access to the display buffer.", "NVAPI -137   현재 권한으로 화면 읽기가 거부되었습니다."),
            -6 => L("NVAPI -6   Select a display connected directly to your NVIDIA GPU.", "NVAPI -6   NVIDIA에 직접 연결된 모니터를 선택하세요."),
            -2 => L("NVAPI -2   Could not load nvapi64.dll.", "NVAPI -2   nvapi64.dll을 로드하지 못했습니다."),
            -3 => L("NVAPI -3   The driver does not provide the frame read function.", "NVAPI -3   드라이버에서 읽기 함수를 제공하지 않습니다."),
            -10005 => L("NVAPI   Cannot verify the location or ownership of the returned memory.", "NVAPI   반환 메모리의 위치 또는 소유권을 확인할 수 없습니다."),
            _ => $"NVAPI / D3D11   {result} (0x{result:X8})"
        });
    }
}
sealed class Frame : IDisposable
{
    public readonly Native.Raw Raw;
    int references = 1;
    public unsafe ReadOnlySpan<byte> Data => new((void*)Raw.Data, Raw.Width * Raw.Height * 4);
    public long Time => Stopwatch.GetElapsedTime(0, Raw.Qpc).Ticks;
    public Frame(nint source)
    {
        Native.Check(Native.acquire(source, out Raw));
        long size = (long)Raw.Width * Raw.Height * 4;
        // V1 does not supply a stride. Restrict acceptance to familiar D3D
        // BGRA/BGRX layouts with exact page-rounded, tightly packed extent.
        if (Raw.Format is not (21 or 22) || Raw.Width is <= 0 or > 16384 || Raw.Height is <= 0 or > 16384 ||
           Raw.Width % 2 != 0 || Raw.Height % 2 != 0 || Raw.Bytes != ((size + 4095) & ~4095L))
        {
            Dispose();
            throw new InvalidDataException(L("Unverified buffer format", "미검증 버퍼 형식") + $" {Raw.Format}, {Raw.Width}x{Raw.Height}, {Raw.Bytes} B");
        }
    }
    public Frame Retain() { Interlocked.Increment(ref references); return this; }
    public void Dispose() { if (Interlocked.Decrement(ref references) == 0) Native.freeFrame(Raw.Data); }
    public void Save(string file)
    {
        using var image = new Bitmap(Raw.Width, Raw.Height, Raw.Width * 4, System.Drawing.Imaging.PixelFormat.Format32bppRgb, Raw.Data);
        using var stream = new FileStream(file, FileMode.CreateNew);
        image.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
    }
}
