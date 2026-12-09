namespace InputProbe.App;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        ApplicationConfiguration.Initialize();
        var args = Environment.GetCommandLineArgs();
        int selfTest = Array.IndexOf(args, "--selftest");
        // --selftest [log file]: open every page, then exit 0 or 1 (for CI; see MainForm.RunSelfTest).
        string? logPath = selfTest >= 0 && selfTest + 1 < args.Length ? args[selfTest + 1] : null;
        MainForm.SelfTesting = selfTest >= 0;
        var failures = new List<string>();

        // A UI error must not end the program: say what happened and carry on. Nothing is written to disk.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            if (MainForm.SelfTesting) { failures.Add(e.Exception.ToString()); return; }
            MessageBox.Show(e.Exception.GetType().Name + ": " + e.Exception.Message, "InputProbe", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        };
        Application.AddMessageFilter(new InputProbe.App.Ui.WheelUnderCursor());
        AppServices.LoadSettings();
        var form = new MainForm();
        if (args.Contains("--preview")) form.Shown += (_, _) => form.ShowPreview();
        if (MainForm.SelfTesting)
        {
            form.Opacity = 0; // painted into bitmaps, not on screen
            form.Shown += (_, _) => form.BeginInvoke(() =>
            {
                string log = "";
                try { log = form.RunSelfTest(); }
                catch (Exception ex) { failures.Add(ex.ToString()); }
                if (logPath != null)
                    File.WriteAllText(logPath, log + string.Join(Environment.NewLine, failures.Select(f => "FAIL " + f)));
                form.Close();
            });
        }
        Application.Run(form);
        return MainForm.SelfTesting && failures.Count > 0 ? 1 : 0;
    }
}
