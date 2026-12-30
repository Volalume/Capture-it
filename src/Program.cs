internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        // Also cover framework-hosted launches via dotnet CaptureIt.dll.
        Native.SetProcessDpiAwarenessContext(-4);
        Application.EnableVisualStyles();
        try
        {
            if (args is ["--test-unavailable"]) return Diagnostics.CheckUnavailable();
            if (args.Length == 2 && args[0] == "--measure") return Diagnostics.Measure(Math.Clamp(int.Parse(args[1]), 1, 1000000));
            if (args.Length != 0 && args is not ["--smoke"] && args is not ["--ui-test"]) return 2;
            return new Ui().Run(args.Length != 0, args is ["--ui-test"]);
        }
        catch (Exception e)
        {
            if (args.Length == 0) ShowError(e.Message);
            else Console.Error.WriteLine(e);
            return 1;
        }
    }

    internal static void ShowError(string message)
    {
        var error = Ui.Explain(message);
        TaskDialog.ShowDialog(new TaskDialogPage
        {
            Caption = "Capture it!",
            Heading = error.Title,
            Text = error.Message,
            Icon = TaskDialogIcon.Error,
            Expander = new TaskDialogExpander { Text = error.Detail, CollapsedButtonText = "자세히", ExpandedButtonText = "접기" },
            Buttons = { TaskDialogButton.OK }
        });
    }
}
