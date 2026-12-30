using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ImGuiNET;
using static ImGuiNET.ImGui;

sealed partial class Ui
{
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] static extern bool AreDpiAwarenessContextsEqual(nint first, nint second);
    [DllImport("user32.dll")] static extern nint GetWindowDpiAwarenessContext(nint window);
    [DllImport("user32.dll")] static extern nint SendMessageW(nint window, uint message, nint wparam, nint lparam);
    static readonly string[] pages = ["Capture", "Settings", "Output", "Audio", "Hotkeys"];
    void Render(string? file = null)
    {
        int k = Native.beginUi();
        if (k < 0) throw new InvalidOperationException(k == -2 ? L("Could not load the interface fonts.", "화면 글꼴을 불러올 수 없습니다.") : L("Could not display the application window.", "화면을 표시할 수 없습니다."));
        DrawFrame(k, file);
    }
    void DrawFrame(int k, string? file)
    {
        if (Native.uiDpi() != dpi) { dpi = Native.uiDpi(); Style(dpi); }
        HandleKey();
        if (!testing && !openError && !modalVisible && editing < 0)
        {
            if ((k & 1) != 0) Toggle();
            if ((k & 2) != 0) capture.Pause();
            if ((k & 4) != 0) Shot();
        }
        if (testing)
        {
            for (int f = 0; f < 4; f++)
            {
                float digit = Width("0", f);
                for (int n = 1; n <= 9; n++) if (Width(n.ToString(), f) != digit) throw new Exception("Digit widths differ");
            }
        }
        Draw();
        if (file == null) { Native.endUi(); return; }
        var size = GetIO().DisplaySize;
        int width = (int)size.X, height = (int)size.Y;
        using var bmp = new Bitmap(width, height, PixelFormat.Format32bppRgb);
        var data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, bmp.PixelFormat);
        try { Native.endUi(data.Scan0, data.Stride, height); } finally { bmp.UnlockBits(data); }
        if (bmp.GetPixel(2, 2).R == 0) throw new Exception("D3D11 UI readback failed");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        bmp.Save(file, ImageFormat.Png);
    }
    void Tests(bool all)
    {
        string dir = all ? "results/ui" : "results";
        Directory.CreateDirectory(dir);
        var hwnd = Native.windowHandle();
        using var log = new StreamWriter(dir + "/layout.txt") { AutoFlush = true };
        log.WriteLine($"PerMonitorV2={AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(hwnd), -4)}");
        Render();
        log.WriteLine($"Initial dpi={GetDpiForWindow(hwnd)} size={GetIO().DisplaySize}");
        if (all)
        {
            Render(dir + "/Actual.png");
            foreach (var screen in Screen.AllScreens)
            {
                var r = screen.WorkingArea;
                SetWindowPos(hwnd, 0, r.Left + 8, r.Top + 8, Math.Min(960, r.Width - 16), Math.Min(620, r.Height - 16), 0x14);
                Render();
                log.WriteLine($"Moved to {screen.DeviceName} {screen.Bounds.Size}, window={GetDpiForWindow(hwnd)} atlas={dpi}");
                if (dpi != GetDpiForWindow(hwnd)) throw new Exception("Monitor DPI mismatch");
            }
        }
        foreach (int d in all ? new[] { 96, 120, 144, 168, 192 } : new[] { 96 })
        {
            int width = 1040 * d / 96, height = 680 * d / 96;
            Native.testLayout(d, width, height);
            Render();
            var dim = GetIO().DisplaySize;
            log.WriteLine($"Requested {d}, rendered {dpi}, client {dim}, font {Face(0).FontSize}");
            if (dpi != d || dim.X != width || dim.Y != height) throw new Exception("Layout mismatch");
            for (tab = 0; tab < 5; tab++)
            {
                Render();
                Render(dir + "/" + pages[tab] + (all ? "-" + d : "") + ".png");
            }
            tab = 0;
            if (!all) break;
            foreach (var size in new[] { (1920, 1080), (2560, 1440), (3840, 2160) })
            {
                var cw = Math.Min(width, size.Item1 - 16 * d / 96);
                var ch = Math.Min(height, size.Item2 - 96 * d / 96);
                Native.testLayout(d, cw, ch);
                Render();
                log.WriteLine($"Test area {size.Item1}x{size.Item2} at {d} DPI -> {GetIO().DisplaySize}");
                if (ch < height || cw < width) Render($"{dir}/Fit-{size.Item1}-{d}.png");
            }
        }
        if (!all) return;
        Native.testLayout(120, 1300, 850);
        tab = 0; Render(); openStats = true; Render(); Render(dir + "/Stats.png");
        SendMessageW(hwnd, 0x100, 27, 1); Render(); SendMessageW(hwnd, 0x101, 27, 1); Render();
        if (modalVisible) throw new Exception("Escape did not close stats");
        Failure("NVAPI -137"); Render(); Render(dir + "/Error.png"); expanded = true; Render(); Render(dir + "/ErrorDetails.png");
        SendMessageW(hwnd, 0x100, 27, 1); Render(); SendMessageW(hwnd, 0x101, 27, 1); Render();
        if (modalVisible) throw new Exception("Escape did not close error");
        log.WriteLine("Escape closed stats and error");
        tab = 4; editing = 0; Native.listenKey(1);
        SendMessageW(hwnd, 0x100, 0x79, 1); Render(); SendMessageW(hwnd, 0x101, 0x79, 1); Render();
        if (KeyText(s.Keys[0]) != "F10") throw new Exception("Key capture failed");
        log.WriteLine("Direct binding F10 succeeded");
        Native.testLayout(96, 738, 418);
        tab = 1; Render(); Render(); Render(dir + "/Compact.png");
        log.WriteLine($"Compact video settings max scroll={maxScroll}");
        if (maxScroll == 0) throw new Exception("Short window must scroll");
        GetIO().AddMousePosEvent(D(460), D(185)); Render();
        GetIO().AddMouseWheelEvent(0, -4); Render(); Render(dir + "/Scrolled.png");
        log.WriteLine($"Wheel scroll={currentScroll}");
        if (currentScroll <= 0) throw new Exception("Wheel scroll failed");
        tab = 0; focusNav = true; Render(); Render();
        log.WriteLine($"Nav before Tab={focusedNav}");
        GetIO().AddKeyEvent(ImGuiKey.Tab, true); Render();
        GetIO().AddKeyEvent(ImGuiKey.Tab, false); Render(); Render();
        log.WriteLine($"Nav after Tab={focusedNav}");
        if (focusedNav == 0)
        {
            GetIO().AddKeyEvent(ImGuiKey.Tab, true); Render();
            GetIO().AddKeyEvent(ImGuiKey.Tab, false); Render(); Render();
            log.WriteLine($"Nav after second Tab={focusedNav}");
        }
        if (focusedNav != 1) throw new Exception("Tab navigation failed");
        GetIO().AddKeyEvent(ImGuiKey.Space, true); Render();
        GetIO().AddKeyEvent(ImGuiKey.Space, false); Render(); Render();
        if (tab != 1) throw new Exception("Space activation failed");
        log.WriteLine("Space activated video");
        Native.testLayout(120, 1300, 850);
        Render();
        void Click(float x, float y)
        {
            GetIO().AddMousePosEvent(D(x), D(y)); Render();
            GetIO().AddMouseButtonEvent(0, true); Render();
            GetIO().AddMouseButtonEvent(0, false); Render();
        }
        Click(70, 215);
        if (tab != 3) throw new Exception("Sidebar hit test failed");
        Click(370, 102); Click(370, 148);
        if (!s.Desktop || !s.Mic) throw new Exception("Audio checkbox failed");
        Render(dir + "/AudioEnabled.png");
        Click(70, 89);
        if (tab != 0) throw new Exception("Capture tab hit test failed");
        Click(368, 606); Click(511, 606);
        if (capture.Running || toast != "") throw new Exception("Disabled controls activated");
        log.WriteLine("Mouse hit tests on navigation, audio inputs and disabled controls passed");
        log.WriteLine("Tabular digits verified on four text faces, button label widths checked at all test scales");
        bool original = Korean;
        SetLanguage(!original);
        Render();
        if (tabs[0] != (original ? "Capture" : "녹화") || s.UseKorean == original) throw new Exception("Language switch failed");
        SetLanguage(original);
        Render();
        log.WriteLine($"Language switch passed, restored {L("English", "Korean")}");
        log.WriteLine("PASS");
    }
    public int Run(bool smoke, bool all, bool testKorean)
    {
        testing = smoke;
        if (testing) s = new Settings { UseKorean = testKorean, Movies = @"D:\Recordings", Pictures = @"D:\Screenshots" };
        Korean = s.UseKorean;
        Native.Check(Native.initNv());
        bool created = false;
        try
        {
            Detect();
            if (Native.createUi(smoke ? 1 : 0, Path.Combine(AppContext.BaseDirectory, "assets")) == 0) throw new Exception(L("Could not display the application window.", "화면을 표시할 수 없습니다."));
            created = true;
            if (smoke) { Tests(all); return 0; }
            try { Bind(s.Keys); } catch (Exception e) { Notify(e.Message); }
            string last = "";
            while (true)
            {
                if (capture.TakeError() is string error) Failure(error);
                if (last != capture.Status)
                {
                    last = capture.Status;
                    if (last.StartsWith(L("Saved", "저장 완료"))) Notify(L("Recording saved.", "녹화 파일을 저장했습니다."));
                }
                int k = Native.beginUi();
                if (k == -1) break;
                if (k < 0) throw new Exception(k == -2 ? L("Could not load the interface fonts.", "화면 글꼴을 불러올 수 없습니다.") : L("Could not display the application window.", "화면을 표시할 수 없습니다."));
                DrawFrame(k, null);
                Thread.Sleep(10);
            }
            return 0;
        }
        finally
        {
            capture.Dispose();
            if (created) { Unbind(); Native.destroyUi(); }
            Native.stopNv();
        }
    }
}
