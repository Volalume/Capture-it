using System.Numerics;
using ImGuiNET;
using static ImGuiNET.ImGui;

sealed partial class Ui
{
    static readonly string[] presets = ["P1", "P2", "P3", "P4", "P5", "P6", "P7"];
    string[] tracks = [];
    string[] keyLabels = [];
    string[] sizes = [];
    int editing = -1;
    int[] bound = [0, 0, 0];
    static int Chord(int k) => k is >= 1 and <= 12 ? 0x10300 | (111 + k) : k;
    static string KeyText(int raw)
    {
        int k = Chord(raw);
        if (k == 0) return L("Unassigned", "지정 안 함");
        var parts = new List<string>();
        if ((k & 512) != 0) parts.Add("Ctrl");
        if ((k & 256) != 0) parts.Add("Alt");
        if ((k & 1024) != 0) parts.Add("Shift");
        if ((k & 2048) != 0) parts.Add("Win");
        var vk = (Keys)(k & 255);
        parts.Add(vk switch
        {
            >= Keys.D0 and <= Keys.D9 => ((char)vk).ToString(),
            Keys.OemMinus => "-",
            Keys.Oemplus => "=",
            Keys.Oemcomma => ",",
            Keys.OemPeriod => ".",
            Keys.OemQuestion => "/",
            Keys.OemSemicolon => ";",
            Keys.OemOpenBrackets => "[",
            Keys.OemCloseBrackets => "]",
            Keys.OemBackslash or Keys.OemPipe => "\\",
            Keys.Oemtilde => "\u0060",
            Keys.PageUp => "PgUp",
            Keys.PageDown => "PgDn",
            Keys.Return => "Enter",
            Keys.PrintScreen => "PrtSc",
            _ => vk.ToString()
        });
        return string.Join(" + ", parts);
    }
    void Unbind() { if (!testing) for (int i = 0; i < 3; i++) Native.bindKey(i, 0); }
    void Bind(int[] keys)
    {
        if (testing) return;
        Unbind();
        for (int i = 0; i < 3; i++)
        {
            if (keys[i] != 0 && Native.bindKey(i, Chord(keys[i])) == 0)
            {
                Unbind();
                for (int j = 0; j < 3; j++) Native.bindKey(j, Chord(bound[j]));
                throw new InvalidOperationException(KeyText(keys[i]) + L(" is unavailable. Choose another shortcut.", " 키를 등록할 수 없습니다. 다른 조합을 선택하세요."));
            }
        }
        bound = (int[])keys.Clone();
    }
    void CancelBinding()
    {
        if (editing < 0) return;
        editing = -1; Native.listenKey(0);
        try { Bind(bound); } catch (Exception ex) { Failure(ex.Message); }
    }
    void HandleKey()
    {
        if (editing < 0) return;
        int key = Native.readKey();
        if (key == 0) return;
        int i = editing;
        CancelBinding();
        if (key == -1) return;
        if (key == -2) { s.Keys[i] = 0; return; }
        int vk = key & 255;
        if ((key & 0xf00) == 0 && vk is < 112 or > 135) { Notify(L("Include Ctrl, Alt or Shift in the shortcut.", "Ctrl, Alt, Shift 중 하나와 함께 누르세요.")); return; }
        if (Enumerable.Range(0, 3).Any(j => j != i && Chord(s.Keys[j]) == key)) { Notify(L("This shortcut is already in use.", "이미 지정된 단축키입니다.")); return; }
        s.Keys[i] = key;
    }
    void Apply(bool notify = true)
    {
        try
        {
            CancelBinding();
            if (!Path.IsPathFullyQualified(s.Movies) || !Path.IsPathFullyQualified(s.Pictures)) throw new IOException(L("Enter the full path for each output folder.", "저장 폴더의 전체 경로를 입력하세요."));
            var name = DateTime.Now.ToString(s.Pattern, System.Globalization.CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new FormatException(L("Check the filename format.", "파일 이름 형식을 확인하세요."));
            Bind(s.Keys);
            if (!testing) s.Save();
            if (notify) Notify(L("Settings saved.", "설정을 저장했습니다."));
        }
        catch (Exception ex) { Failure(ex.Message); }
    }
    sealed class Owner : IWin32Window { public nint Handle => Native.windowHandle(); }
    void Browse(ref string path, string title)
    {
        using var dialog = new FolderBrowserDialog { UseDescriptionForTitle = true, Description = title, SelectedPath = path };
        if (dialog.ShowDialog(new Owner()) == DialogResult.OK) path = dialog.SelectedPath;
    }
    bool advanced = true;
    float column, fieldWidth;
    void Row(string label)
    {
        AlignTextToFramePadding(); TextUnformatted(label); SameLine(D(178));
    }
    void Choice(string label, ref int value, string[] options)
    {
        Row(label); SetNextItemWidth(column);
        value = Math.Clamp(value, 0, options.Length - 1);
        var left = GetCursorScreenPos();
        if (BeginCombo("##" + label, options[value], ImGuiComboFlags.NoArrowButton))
        {
            for (int i = 0; i < options.Length; i++)
            {
                if (Selectable(options[i], value == i)) value = i;
                if (i == value) SetItemDefaultFocus();
            }
            EndCombo();
        }
        LineText(left + new Vector2(column - D(28), 0), GetFrameHeight(), "\ue071", Muted, 4);
    }
    void Number(string label, ref int value, int min, int max, string unit = "")
    {
        Row(label); PushID(label); SetNextItemWidth(D(145));
        if (InputInt("##number", ref value, 1, 5)) value = Math.Clamp(value, min, max);
        if (unit != "") { SameLine(0, D(10)); TextColored(Muted, unit); }
        PopID();
    }
    void Check(string title, string text, ref bool value)
    {
        Row(title);
        var left = GetCursorScreenPos();
        PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        PushStyleColor(ImGuiCol.ButtonHovered, Vector4.Zero);
        PushStyleColor(ImGuiCol.ButtonActive, Vector4.Zero);
        if (Button("##" + title, new Vector2(D(30) + Width(text), GetFrameHeight()))) value = !value;
        PopStyleColor(3);
        var p = left + new Vector2(0, MathF.Round((GetFrameHeight() - D(18)) / 2));
        var dl = GetWindowDrawList();
        dl.AddRectFilled(p, p + V(18, 18), Col(value ? Accent : Input), D(3));
        if (!value) dl.AddRect(p, p + V(18, 18), Col(IsItemHovered() ? TextColor : Dim), D(3));
        if (value) Ink(p, "\ue070", Bg, 4);
        LineText(left + V(28, 0), GetFrameHeight(), text, TextColor);
    }
    void Folder(string label, ref string value)
    {
        Row(label); SetNextItemWidth(fieldWidth - D(48));
        InputText("##" + label, ref value, 1024);
        SameLine(0, D(8));
        if (Action("folder" + label, "", "\ue246", 40, GetFrameHeight() / scale)) Browse(ref value, label + L(" folder", " 선택"));
        Tip(L("Choose folder", "폴더 선택"));
    }
    static void Subheading(string title)
    {
        Dummy(V(0, 2)); PushFont(Face(1)); TextUnformatted(title); PopFont();
    }
    float maxScroll, currentScroll;
    void OptionsPage(float x, float w, float bottom)
    {
        LineText(V(x, 0), D(68), tabs[tab], TextColor, 2);
        Rect(x, 65, w, 1 / scale, Rule);
        At(x, 86);
        BeginChild("options" + tab, V(w, bottom - 163));
        BeginDisabled(capture.Running);
        fieldWidth = Math.Min(D(520), GetContentRegionAvail().X - D(194));
        column = Math.Min(D(312), fieldWidth);
        PushStyleVar(ImGuiStyleVar.ItemSpacing, V(10, 12));
        switch (tab)
        {
            case 1:
                Choice(L("Codec", "코덱"), ref s.Codec, Settings.Codecs);
                Choice(L("Rate control", "비트레이트 제어"), ref s.Rate, Settings.Rates);
                if (s.Rate == 0) Number("QP", ref s.Qp, 0, 51);
                else Number(L("Bitrate", "비트레이트"), ref s.Mbps, 1, 250, "Mbps");
                int preset = s.Preset - 1;
                Choice(L("Preset", "프리셋"), ref preset, presets); s.Preset = preset + 1;
                Number(L("Keyframe interval", "키프레임 간격"), ref s.KeySeconds, 1, 10, L("sec", "초"));
                Dummy(V(0, 2));
                if (Action("advanced", L("Advanced", "고급 설정"), advanced ? "\ue071" : "\ue073", 128, 30, flat: true, face: 1)) advanced = !advanced;
                if (advanced)
                {
                    Number("Look-ahead", ref s.Lookahead, 0, 32, L("frames", "프레임"));
                    Check(L("Adaptive quantization", "적응형 양자화"), L("Spatial AQ", "공간 AQ"), ref s.Aq);
                    Tip(L("Adjust compression quality across the frame based on visual detail.", "영상의 복잡도에 맞춰 영역별 압축 품질을 조절합니다."));
                }
                break;
            case 2:
                Choice(L("Resolution", "해상도"), ref s.Resolution, sizes);
                Number(L("Frame rate", "프레임 레이트"), ref s.Fps, 1, 240, "FPS");
                Choice(L("Recording format", "녹화 형식"), ref s.Format, Settings.Formats);
                Subheading(L("Files", "파일 저장"));
                Folder(L("Recordings", "녹화 폴더"), ref s.Movies);
                Folder(L("Screenshots", "스크린샷 폴더"), ref s.Pictures);
                Row(L("Filename format", "파일 이름 형식")); SetNextItemWidth(fieldWidth);
                InputText("##filename", ref s.Pattern, 256);
                Tip(L("Use yyyy-MM-dd HH-mm-ss for the date and time.", "날짜와 시간은 yyyy-MM-dd HH-mm-ss 형식으로 입력하세요."));
                SetCursorPosX(D(178)); PushFont(Face(3));
                PushTextWrapPos(GetCursorPosX() + fieldWidth);
                try { TextColored(Muted, DateTime.Now.ToString(s.Pattern, System.Globalization.CultureInfo.InvariantCulture) + "." + Settings.Formats[s.Format].ToLowerInvariant()); }
                catch (FormatException) { TextColored(Warn, L("Check the filename format.", "파일 이름 형식을 확인하세요.")); }
                PopTextWrapPos(); PopFont();
                break;
            case 3:
                Check(L("Desktop audio", "데스크톱 오디오"), L("Default output device", "기본 출력 장치"), ref s.Desktop);
                Check(L("Microphone", "마이크"), L("Default input device", "기본 입력 장치"), ref s.Mic);
                Subheading(L("Recording", "녹음"));
                BeginDisabled(!s.Desktop && !s.Mic);
                Number(L("Audio bitrate", "오디오 비트레이트"), ref s.Kbps, 64, 320, "kbps");
                BeginDisabled(!s.Desktop || !s.Mic);
                Choice(L("Audio tracks", "녹음 트랙"), ref s.Track, tracks);
                EndDisabled(); EndDisabled();
                break;
            case 4:
                for (int i = 0; i < 3; i++)
                {
                    Row(keyLabels[i]);
                    if (Action("bind" + i, editing == i ? L("Press a key", "키를 누르세요") : KeyText(s.Keys[i]), "", Math.Min(285, fieldWidth / scale - 46), 34, selected: editing == i))
                    {
                        CancelBinding(); editing = i; Unbind(); Native.listenKey(1);
                    }
                    Tip(L("Press a key combination or Esc to cancel.", "키 조합을 누르거나 Esc로 취소하세요."));
                    SameLine(0, D(6));
                    if (Action("clear" + i, "", "\ue1b1", 34, 34, s.Keys[i] != 0, true)) { CancelBinding(); s.Keys[i] = 0; }
                    Tip(L("Clear", "지우기"));
                }
                break;
        }
        Dummy(V(0, 10)); PopStyleVar();
        maxScroll = GetScrollMaxY(); currentScroll = GetScrollY();
        EndDisabled(); EndChild();
        Rect(x, bottom - 70, w, 1 / scale, Rule);
        At(x + w - 132, bottom - 53);
        if (Action("save", L("Save settings", "설정 저장"), "", 132, 36, !capture.Running, face: 1)) Apply();
        if (capture.Running) LineText(V(x, bottom - 53), D(36), L("Stop preview to change settings.", "미리보기를 끄면 설정을 바꿀 수 있습니다."), Muted, 3);
    }
    internal record ErrorInfo(string Title, string Message, string Detail);
    internal static ErrorInfo Explain(string raw)
    {
        if (raw.StartsWith("NVAPI -137")) return new(L("Screen capture unavailable", "화면을 캡처할 수 없습니다."), L("The NVIDIA driver denied access to the display buffer.", "현재 권한으로 NVIDIA 화면 버퍼에 접근할 수 없습니다."), "NVAPI_INVALID_USER_PRIVILEGE (-137)");
        if (raw.StartsWith("NVAPI -6 ")) return new(L("Display unavailable", "모니터를 사용할 수 없습니다."), L("Select a display connected to your NVIDIA GPU.", "NVIDIA 그래픽 카드에 연결된 모니터를 선택하세요."), "NVAPI_NVIDIA_DEVICE_NOT_FOUND (-6)");
        if (raw.StartsWith("NVAPI -2 ")) return new(L("Could not start NVAPI", "NVAPI를 시작할 수 없습니다."), L("Check your NVIDIA graphics driver.", "NVIDIA 그래픽 드라이버를 확인하세요."), "NVAPI_LIBRARY_NOT_FOUND (-2)  ·  nvapi64.dll");
        if (raw.StartsWith("NVAPI -3 ")) return new(L("Screen capture unavailable", "화면을 캡처할 수 없습니다."), L("This driver does not support reading the display buffer.", "이 드라이버는 화면 읽기를 지원하지 않습니다."), "NVAPI_NO_IMPLEMENTATION (-3)");
        if (raw.StartsWith("NVAPI") || raw.StartsWith(L("Unverified", "미검증"))) return new(L("Screen capture unavailable", "화면을 캡처할 수 없습니다."), L("Check your monitor connection and graphics driver.", "모니터 연결과 그래픽 드라이버를 확인하세요."), raw);
        return new(L("Could not complete the action", "작업을 완료할 수 없습니다."), raw.Length > 100 ? L("Open Details for more information.", "자세한 오류 내용을 확인하세요.") : raw, raw.Length > 100 ? raw : "");
    }
    ErrorInfo? failure;
    bool openStats, openError, expanded, modalVisible;
    void Failure(string message) { failure = Explain(message); openError = true; expanded = false; }
    const string ErrorPopup = "##error", StatsPopup = "##stats";
    void Dialogs(float w, float h)
    {
        if (openError) { OpenPopup(ErrorPopup); openError = false; }
        if (openStats) { OpenPopup(StatsPopup); openStats = false; }
        PushStyleVar(ImGuiStyleVar.WindowPadding, V(22, 20));
        PushStyleVar(ImGuiStyleVar.WindowRounding, D(6));
        PushStyleColor(ImGuiCol.PopupBg, Surface);
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.AlwaysAutoResize;
        SetNextWindowPos(V(w / 2, h / 2), ImGuiCond.Always, new Vector2(.5f));
        if (BeginPopupModal(ErrorPopup, flags))
        {
            var info = failure!;
            PushFont(Face(2)); TextUnformatted(info.Title); PopFont();
            PushTextWrapPos(D(422)); TextColored(TextColor, info.Message); PopTextWrapPos();
            if (info.Detail != "")
            {
                if (Action("detail", expanded ? L("Hide details", "접기") : L("Details", "자세히"), expanded ? "\ue071" : "\ue073", 120, 30, flat: true)) expanded = !expanded;
                if (expanded)
                {
                    PushFont(Face(3));
                    if (info.Detail.Length > 100) BeginChild("log", V(400, 90));
                    PushTextWrapPos(GetCursorPosX() + D(398)); TextColored(Muted, info.Detail); PopTextWrapPos();
                    if (info.Detail.Length > 100) EndChild();
                    PopFont();
                }
            }
            SetCursorPosX(D(340));
            if (Action("ok", L("OK", "확인"), "", 82, 34) || IsKeyPressed(ImGuiKey.Escape) || IsKeyPressed(ImGuiKey.Enter)) CloseCurrentPopup();
            EndPopup();
        }
        SetNextWindowPos(V(w / 2, h / 2), ImGuiCond.Always, new Vector2(.5f));
        if (BeginPopupModal(StatsPopup, flags))
        {
            PushFont(Face(2)); TextUnformatted(L("Recording statistics", "녹화 통계")); PopFont(); Dummy(V(0, 5));
            void Stat(string label, string value)
            {
                TextColored(Muted, label); SameLine(D(200)); TextUnformatted(value);
            }
            bool sampled = capture.Sampled && capture.Ready;
            Stat(L("Unique frames", "고유 프레임"), sampled ? $"{capture.Unique:F1} FPS" : "—");
            Stat(L("Frame read time", "화면 읽기"), sampled ? $"{capture.ReadMs:F2} ms" : "—");
            Stat(L("Preview upload time", "미리보기 업로드 요청"), capture.Ready && uploaded != 0 ? $"{uploadMs:F2} ms" : "—");
            Tip(L("CPU time for the upload call. Excludes GPU completion time.", "CPU에서 측정한 업로드 호출 시간입니다. GPU 완료 대기는 포함하지 않습니다."));
            using (var frame = capture.Preview())
            {
                Stat(L("Frame size", "프레임 크기"), frame == null ? "—" : $"{frame.Raw.Width} × {frame.Raw.Height}");
                Stat(L("CPU buffer", "CPU 버퍼"), frame == null ? "—" : $"{frame.Raw.Bytes / 1048576.0:F2} MiB");
            }
            Stat(L("Codec", "코덱"), Settings.Codecs[s.Codec]); Stat(L("Target frame rate", "목표 프레임 레이트"), $"{s.Fps} FPS");
            SetCursorPosX(D(290));
            if (Action("closeStats", L("Close", "닫기"), "", 82, 34) || IsKeyPressed(ImGuiKey.Escape)) CloseCurrentPopup();
            EndPopup();
        }
        modalVisible = IsPopupOpen(ErrorPopup) || IsPopupOpen(StatsPopup);
        PopStyleColor(); PopStyleVar(2);
    }
}
