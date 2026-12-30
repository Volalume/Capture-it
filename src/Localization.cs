global using static Localization;
using static ImGuiNET.ImGui;

internal static class Localization
{
    internal static volatile bool Korean;
    internal static string L(string english, string korean) => Korean ? korean : english;
}

sealed partial class Ui
{
    string[] displaySizes = [];

    void SetLanguage(bool korean)
    {
        Korean = s.UseKorean = korean;
        tabs = [L("Capture", "녹화"), L("Video", "비디오"), L("Output", "출력"), L("Audio", "오디오"), L("Hotkeys", "단축키")];
        tracks = [L("Mix into one track", "한 트랙에 믹스"), L("Separate tracks", "입력별로 분리")];
        keyLabels = [L("Start / stop recording", "녹화 시작 / 중지"), L("Pause / resume", "일시 정지 / 계속"), L("Screenshot", "스크린샷")];
        sizes = Settings.Sizes.Select((v, i) => i == 0 ? L("Original", "원본") : v.Replace(" x ", " × ")).ToArray();
        descriptions = displaySizes.Select((size, i) => $"{L("Display", "모니터")} {i + 1}   ·   {size}").ToArray();
        toast = "";
    }

    void LanguageMenu(float bar)
    {
        At(10, bar - 94);
        SetNextItemWidth(D(140));
        bool open = BeginCombo("##language", L("English", "한국어"), ImGuiNET.ImGuiComboFlags.NoArrowButton);
        if (!open)
        {
            LineText(V(122, bar - 94), GetFrameHeight(), "\ue071", Muted, 4);
            return;
        }
        bool selected = Korean;
        if (Selectable("English", !Korean)) selected = false;
        if (Selectable("한국어", Korean)) selected = true;
        EndCombo();
        if (selected == Korean) return;

        CancelBinding();
        SetLanguage(selected);
        if (testing) return;
        try
        {
            // Switching languages must not commit pending changes on the settings pages.
            var saved = Settings.Load();
            saved.UseKorean = selected;
            saved.Save();
        }
        catch (Exception ex) { Failure(ex.Message); }
    }
}
