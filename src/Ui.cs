using ImGuiNET;
using System.Numerics;
using System.Diagnostics;
using static ImGuiNET.ImGui;

sealed partial class Ui
{
    Settings s = Settings.Load();
    readonly Capture capture = new();
    string[] tabs = [];
    static readonly string[] symbols = ["\ue348", "\ue0d4", "\ue0dc", "\ue1aa", "\ue283"];
    static readonly Vector4 Bg = Rgb(0x191919), Side = Rgb(0x202020), Surface = Rgb(0x252525),
        Input = Rgb(0x2b2b2b), Hover = Rgb(0x343434), Active = Rgb(0x3b3b3b), Rule = Rgb(0x383838),
        TextColor = Rgb(0xe8e8e8), Muted = Rgb(0xababab), Dim = Rgb(0x7f7f7f), Accent = Rgb(0x8bca24),
        Red = Rgb(0xe5484d), Warn = Rgb(0xe5a44b);
    static Vector4 Rgb(int n) => new Vector4(n >> 16, (n >> 8) & 255, n & 255, 255) / 255f;
    static uint Col(Vector4 c) => ColorConvertFloat4ToU32(c);
    static ImFontPtr Face(int idx) => new(Native.uiFont(idx));
    static float scale;
    static float D(float logical) => MathF.Round(logical * scale);
    static Vector2 V(float x, float y) => new(D(x), D(y));
    static Vector2 Snap(Vector2 v) => new(MathF.Round(v.X), MathF.Round(v.Y));
    static void At(float x, float y) => SetCursorPos(V(x, y));
    static void Ink(Vector2 pos, string text, Vector4 color, int face = 0)
    {
        var f = Face(face);
        GetWindowDrawList().AddText(f, f.FontSize, Snap(pos), Col(color), text);
    }
    static float Width(string text, int face = 0)
    {
        PushFont(Face(face)); var width = CalcTextSize(text).X; PopFont(); return width;
    }
    static void LineText(Vector2 left, float height, string text, Vector4 color, int face = 0)
    {
        var p = left + new Vector2(0, (height - Face(face).FontSize) * .5f);
        Ink(p, text, color, face);
    }
    static void Rect(float x, float y, float w, float h, Vector4 c, float r = 0)
    {
        var p = GetWindowPos();
        GetWindowDrawList().AddRectFilled(p + V(x, y), p + V(x + w, y + h), Col(c), D(r));
    }
    static void Tip(string text)
    {
        if (IsItemHovered(ImGuiHoveredFlags.DelayNormal | ImGuiHoveredFlags.AllowWhenDisabled))
            SetTooltip(text);
    }
    // An ImGui button retains navigation, focus and mouse semantics. Its contents
    // are drawn as a single measured group, independent of the label language.
    bool Action(string id, string label, string icon, float width, float height = 34, bool enabled = true,
        bool flat = false, bool primary = false, bool selected = false, bool alignLeft = false, int face = 0)
    {
        var fill = primary ? Rgb(0xc53239) : selected ? Active : flat ? Vector4.Zero : Input;
        var fg = !enabled ? Dim : primary ? Vector4.One : TextColor;
        if (!enabled) BeginDisabled();
        PushStyleColor(ImGuiCol.Button, fill);
        PushStyleColor(ImGuiCol.ButtonHovered, primary ? Rgb(0xd83b40) : Hover);
        PushStyleColor(ImGuiCol.ButtonActive, primary ? Rgb(0xa32b33) : Active);
        bool result = Button("##" + id, V(width, height));
        PopStyleColor(3);
        var pos = GetItemRectMin(); var size = GetItemRectSize();
        if (testing && Width(label, face) + (icon != "" ? D(27) : 0) > size.X + 1) throw new Exception("Button overflow " + id + " " + label);
        var gap = label.Length > 0 && icon.Length > 0 ? D(9) : 0;
        var iw = icon == "" ? 0 : primary ? D(12) : Width(icon, 4);
        float tx = alignLeft ? D(14) : MathF.Round((size.X - Width(label, face) - iw - gap) * .5f);
        var p = pos + new Vector2(tx, 0);
        if (selected) GetWindowDrawList().AddRectFilled(pos + V(0, 9), pos + V(3, height - 9), Col(Accent), D(2));
        if (primary)
        {
            var center = Snap(p + new Vector2(iw / 2, size.Y / 2));
            if (icon == "stop") GetWindowDrawList().AddRectFilled(center - V(5, 5), center + V(5, 5), Col(fg), D(1));
            else GetWindowDrawList().AddCircleFilled(center, D(5), Col(fg), 32);
        }
        else if (icon != "") LineText(p, size.Y, icon, !enabled ? Dim : selected ? Accent : flat ? Muted : fg, 4);
        if (label != "") LineText(p + new Vector2(iw + gap, 0), size.Y, label, fg, face);
        if (!enabled) EndDisabled();
        return result;
    }
    static void Style(int dpi)
    {
        scale = dpi / 96f;
        var st = GetStyle();
        st.WindowPadding = V(10, 8); st.WindowBorderSize = 0; st.WindowRounding = 0;
        st.FramePadding = V(10, 7); st.ItemSpacing = V(8, 8); st.ItemInnerSpacing = V(6, 5);
        st.FrameRounding = D(4); st.PopupRounding = D(5); st.ScrollbarSize = D(11);
        st.ScrollbarRounding = D(4); st.GrabMinSize = D(10); st.IndentSpacing = D(18);
        st.PopupBorderSize = 1; st.ChildBorderSize = 0; st.DisabledAlpha = .52f;
        st.SeparatorTextPadding = V(0, 4);
        var c = st.Colors;
        c[(int)ImGuiCol.WindowBg] = Bg; c[(int)ImGuiCol.PopupBg] = Surface; c[(int)ImGuiCol.ChildBg] = Vector4.Zero;
        c[(int)ImGuiCol.Text] = TextColor; c[(int)ImGuiCol.TextDisabled] = Muted;
        c[(int)ImGuiCol.Border] = Rule; c[(int)ImGuiCol.Separator] = Rule;
        c[(int)ImGuiCol.FrameBg] = c[(int)ImGuiCol.Button] = Input;
        c[(int)ImGuiCol.ButtonHovered] = c[(int)ImGuiCol.FrameBgHovered] = c[(int)ImGuiCol.HeaderHovered] = Hover;
        c[(int)ImGuiCol.ButtonActive] = c[(int)ImGuiCol.FrameBgActive] = c[(int)ImGuiCol.HeaderActive] = c[(int)ImGuiCol.Header] = Active;
        c[(int)ImGuiCol.CheckMark] = c[(int)ImGuiCol.NavCursor] = Accent;
        c[(int)ImGuiCol.TextSelectedBg] = new Vector4(.38f, .58f, .12f, .52f);
        c[(int)ImGuiCol.ModalWindowDimBg] = new Vector4(0, 0, 0, .57f);
        c[(int)ImGuiCol.ScrollbarBg] = Vector4.Zero;
        c[(int)ImGuiCol.ScrollbarGrab] = Rgb(0x4a4a4a); c[(int)ImGuiCol.ScrollbarGrabHovered] = Rgb(0x636363);
    }
    string[] monitors = [], descriptions = [];
    int index, tab, dpi;
    bool testing, focusNav;
    int focusedNav = -1;
    string toast = "";
    long messageTime;
    void Notify(string text) { toast = text; messageTime = Environment.TickCount64; }
    void Detect()
    {
        var screens = Screen.AllScreens;
        monitors = screens.Select(x => x.DeviceName).ToArray();
        displaySizes = screens.Select(x => $"{x.Bounds.Width} × {x.Bounds.Height}").ToArray();
        SetLanguage(s.UseKorean);
        int unavailable = -6;
        for (int i = 0; i < monitors.Length; i++)
        {
            int st = Native.openSource(monitors[i], out var src);
            if (st == 0) { Native.closeSource(src); index = i; return; }
            if (st != -6) unavailable = st;
        }
        Native.Check(unavailable);
    }
    void Toggle()
    {
        if (capture.Active) capture.StopRecording(); else capture.Start(monitors[index], s.Copy(), true);
    }
    void Shot()
    {
        try
        {
            using var frame = capture.Preview();
            if (frame == null) { Notify(L("Start preview first.", "미리보기를 먼저 켜세요.")); return; }
            var file = s.Destination(true); frame.Save(file); Notify(L("Screenshot saved.", "스크린샷을 저장했습니다."));
        }
        catch (Exception e) { Failure(e.Message); }
    }
    void Draw()
    {
        var size = GetIO().DisplaySize;
        float w = size.X / scale, h = size.Y / scale, bar = h - 36;
        const float side = 160;
        SetNextWindowPos(Vector2.Zero); SetNextWindowSize(size);
        PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        Begin("Capture it!", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoScrollWithMouse);
        PopStyleVar();
        Rect(0, 0, side, bar, Side);
        var draw = GetWindowDrawList();
        LineText(V(18, 0), D(64), "\ue256", TextColor, 4);
        draw.AddCircleFilled(V(27, 32), D(3), Col(Red), 20);
        LineText(V(45, 0), D(64), "Capture it!", TextColor, 2);
        focusedNav = -1;
        for (int i = 0; i < 5; i++)
        {
            if (testing && focusNav && i == 0) { SetKeyboardFocusHere(); focusNav = false; }
            At(10, 70 + i * 42);
            if (Action("nav" + i, tabs[i], symbols[i], 140, 38, flat: true, selected: tab == i, alignLeft: true, face: tab == i ? 1 : 0))
            {
                CancelBinding(); tab = i; toast = "";
            }
            if (IsItemFocused()) focusedNav = i;
        }
        LanguageMenu(bar);
        At(10, bar - 50);
        if (Action("openFolder", L("Recordings", "녹화 폴더"), "\ue246", 140, 36, flat: true, alignLeft: true))
        {
            try
            {
                if (!Path.IsPathFullyQualified(s.Movies)) throw new IOException(L("Check the recordings folder path.", "녹화 폴더 경로를 확인하세요."));
                Directory.CreateDirectory(s.Movies);
                Process.Start(new ProcessStartInfo(s.Movies) { UseShellExecute = true });
            }
            catch (Exception ex) { Failure(ex.Message); }
        }
        if (tab == 0) Dashboard(side + 22, w - side - 44, bar);
        else OptionsPage(side + 24, w - side - 48, bar);
        Footer(w, bar);
        if (toast != "" && Environment.TickCount64 - messageTime < 3200)
        {
            var tw = Math.Min(w - 32, Width(toast) / scale + 32);
            Rect((w - tw) / 2, bar - 106, tw, 36, Active, 4);
            LineText(V((w - tw) / 2 + 16, bar - 106), D(36), toast, TextColor);
        }
        Dialogs(w, h);
        End();
    }
    nint texture;
    long uploaded;
    float uploadMs;
    void Dashboard(float left, float width, float bottom)
    {
        At(left, 16);
        BeginDisabled(capture.Running);
        SetNextItemWidth(D(260));
        if (BeginCombo("##monitor", "", ImGuiComboFlags.NoArrowButton))
        {
            for (int i = 0; i < descriptions.Length; i++)
            {
                if (Selectable(descriptions[i], index == i)) { index = i; uploaded = 0; }
                if (i == index) SetItemDefaultFocus();
            }
            EndCombo();
        }
        float field = GetFrameHeight();
        LineText(V(left + 11, 16), field, "\ue120", Muted, 4);
        LineText(V(left + 38, 16), field, descriptions[index], TextColor);
        LineText(V(left + 231, 16), field, "\ue071", Muted, 4);
        EndDisabled();
        At(left + width - 154, 16);
        if (Action("preview", capture.Running ? L("Stop preview", "미리보기 끄기") : L("Start preview", "미리보기 켜기"), capture.Running ? "\ue0bf" : "\ue0be", 154, field / scale, !capture.Active))
        {
            if (capture.Running) capture.Stop(); else capture.Start(monitors[index], s.Copy(), false);
        }
        float top = 66, low = bottom - 76, ph = low - top;
        Rect(left, top, width, ph, Rgb(0x0b0b0b), 3);
        using var frame = capture.Preview();
        if (frame != null)
        {
            if (uploaded != frame.Raw.Qpc)
            {
                var start = Stopwatch.GetTimestamp();
                texture = Native.upload(frame.Raw.Data, frame.Raw.Width, frame.Raw.Height);
                uploadMs = (float)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                uploaded = frame.Raw.Qpc;
            }
            var area = V(width, ph);
            var dims = new Vector2(frame.Raw.Width, frame.Raw.Height);
            var scaled = Snap(dims * Math.Min(area.X / dims.X, area.Y / dims.Y));
            var pt = Snap(V(left, top) + (area - scaled) * .5f);
            if (texture != 0) GetWindowDrawList().AddImage(texture, pt, pt + scaled);
        }
        else
        {
            var center = V(left + width / 2, top + ph / 2);
            string text = capture.Running ? L("Connecting…", "연결 중…") : L("Preview is off", "미리보기 꺼짐");
            Ink(center - new Vector2(Width("\ue120", 5) / 2, D(34)), "\ue120", Dim, 5);
            Ink(center + new Vector2(-Width(text) / 2, D(12)), text, Muted);
        }
        float y = bottom - 57;
        At(left, y);
        if (Action("record", capture.Active ? L("Stop recording", "녹화 중지") : L("Start recording", "녹화 시작"), capture.Active ? "stop" : "rec", 162, 38, primary: true, face: 1)) Toggle();
        Tip(KeyText(s.Keys[0]));
        At(left + 172, y);
        if (Action("pause", capture.Paused ? L("Resume", "계속") : L("Pause", "일시 정지"), capture.Paused ? "\ue13f" : "\ue131", 100, 38, capture.RecordingNow)) capture.Pause();
        Tip(KeyText(s.Keys[1]));
        At(left + 282, y);
        if (Action("shot", L("Screenshot", "스크린샷"), "\ue068", 126, 38, capture.Ready)) Shot();
        Tip(KeyText(s.Keys[2]));
        for (int i = 0; i < 2; i++)
        {
            bool enabled = i == 0 ? s.Desktop : s.Mic;
            string name = i == 0 ? L("Desktop audio", "데스크톱 오디오") : L("Microphone", "마이크");
            At(left + width - 84 + i * 44, y);
            if (Action("source" + i, "", i == 0 ? (enabled ? "\ue1aa" : "\ue1ab") : (enabled ? "\ue11b" : "\ue11c"), 40, 38, !capture.Running, !enabled))
            {
                if (i == 0) s.Desktop = !s.Desktop; else s.Mic = !s.Mic;
                Apply(false);
            }
            Tip(enabled ? L("Disable " + name, name + " 끄기") : L("Enable " + name, name + " 켜기"));
        }
    }
    void Footer(float w, float y)
    {
        Rect(0, y, w, 36, Side); Rect(0, y, w, 1 / scale, Rule);
        var elapsed = capture.Elapsed;
        string timer = $"{(long)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        LineText(V(20, y), D(36), capture.Paused ? "\ue084" : capture.RecordingNow ? "\ue348" : "\ue08b", capture.RecordingNow ? Red : Muted, 4);
        LineText(V(47, y), D(36), timer, TextColor, 1);
        void Value(float x, string name, string value)
        {
            Rect(x - 16, y + 12, 1 / scale, 12, Active);
            LineText(V(x, y), D(36), name, Muted, 3);
            LineText(V(x + Width(name, 3) / scale + 10, y), D(36), value, TextColor, 3);
        }
        bool ready = capture.Ready && capture.Sampled;
        Value(139, L("Capture", "캡처"), ready ? $"{capture.Fps:F1} FPS" : "— FPS");
        Value(285, L("Encoding", "인코딩"), ready && capture.RecordingNow ? $"{capture.Encoding:F1} FPS" : "— FPS");
        Value(438, L("Dropped", "드롭"), capture.Ready ? capture.Dropped.ToString() : "—");
        if (capture.RecordingNow && w >= 760) LineText(V(548, y), D(36), capture.Paused ? L("Paused", "일시 정지") : L("Recording", "녹화 중"), capture.Paused ? Warn : Red, 1);
        At(w - 116, y + 3);
        if (Action("stats", L("Statistics", "통계"), "\ue06c", 104, 30, flat: true, face: 3)) openStats = true;
    }
}
