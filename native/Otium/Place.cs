using System.Runtime.InteropServices;

namespace Otium;

/// Where this copy of the app lives and keeps its things. The copy from the Microsoft Store has a folder of its own, given by Windows, and a port of
/// its own, so it can stand beside a copy from the installer without the two sharing one library or one engine. The same holds for the copy that
/// `native/local.py` makes to try a version before anybody gets it: a file named local.txt beside the app tells it that it is that one.
public static partial class Place
{
    static readonly string family = Family();
    public static bool Store => family != "";
    public static readonly bool Local = File.Exists(Path.Combine(AppContext.BaseDirectory, "local.txt"));
    public static readonly string Port = Environment.GetEnvironmentVariable("EH_PORT") ?? (Store ? "8766" : Local ? "8767" : "8765");
    public static readonly string Home = Environment.GetEnvironmentVariable("EH_HOME") ?? (Store
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", family, "LocalState", "Library")
        : Local ? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "library"))
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Otium"));

    static string Family()
    {
        var n = 256; var name = new char[n];
        return GetCurrentPackageFamilyName(ref n, name) == 0 ? new string(name, 0, n - 1) : "";          // an error here only means: not from the Store
    }
    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial int GetCurrentPackageFamilyName(ref int length, [Out] char[] name);
}
