namespace InputProbe.Core;

/// <summary>
/// Where InputProbe keeps its settings and history. Normally %AppData%\InputProbe. In portable mode — a file named
/// "portable" (any extension or none) next to InputProbe.exe — the folder "InputProbe-data" next to the exe, so the
/// program leaves nothing behind on the PC once its folder is deleted.
/// </summary>
public static class DataFolder
{
    public const string PortableMarker = "portable";
    public const string PortableFolderName = "InputProbe-data";

    private static readonly Lazy<string> _root = new(() => Resolve(AppContext.BaseDirectory));

    public static string Root => _root.Value;

    public static bool IsPortable => Root.EndsWith(PortableFolderName, StringComparison.OrdinalIgnoreCase);

    /// <summary>The data folder for a program in <paramref name="exeFolder"/>.</summary>
    public static string Resolve(string exeFolder)
    {
        bool portable = Directory.Exists(exeFolder)
            && Directory.EnumerateFiles(exeFolder, PortableMarker + "*")
                        .Any(f => Path.GetFileNameWithoutExtension(f).Equals(PortableMarker, StringComparison.OrdinalIgnoreCase));
        return portable
            ? Path.Combine(exeFolder, PortableFolderName)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "InputProbe");
    }
}
