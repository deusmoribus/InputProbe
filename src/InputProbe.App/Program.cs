namespace InputProbe.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        // A UI error must not end the program: say what happened and carry on. Nothing is written to disk.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
            MessageBox.Show(e.Exception.GetType().Name + ": " + e.Exception.Message, "InputProbe", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        Application.AddMessageFilter(new InputProbe.App.Ui.WheelUnderCursor());
        AppServices.LoadSettings();
        var form = new MainForm();
        if (Environment.GetCommandLineArgs().Contains("--preview")) form.Shown += (_, _) => form.ShowPreview();
        Application.Run(form);
    }
}
