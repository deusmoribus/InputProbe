namespace InputProbe.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        AppServices.LoadSettings();
        Application.Run(new MainForm());
    }
}
