using System.Diagnostics;
using Avalonia;
using AstroHybrid.App.Services;

namespace Astroport;

internal static class Program
{
    internal static readonly long Started = Stopwatch.GetTimestamp();

    [STAThread]
    public static int Main(string[] args)
    {
        if (Headless.Run(args) is { } code) return code;
        Headless.Watch();
        var root = FindRoot();
        if (!Alone.Take(root)) return 0;
        // A version that came down the last time and could not be put in place at closing.
        if (Updates.Finish(root, false)) { Alone.Leave(); Updates.Reopen(args); return 0; }
        // Reading the PC starts before anything is drawn and runs beside the window's own start.
        _ = new Session(root);
        var end = Build().StartWithClassicDesktopLifetime(args);
        Session.Current.Settle();
        var again = Updates.Finish(root, true);
        Alone.Leave();
        if (again) Updates.Reopen(args);
        return end;
    }

    public static AppBuilder Build() => AppBuilder.Configure<App>().UsePlatformDetect().With(new Win32PlatformOptions { RenderingMode = Plain ? [Win32RenderingMode.Software] : [Win32RenderingMode.AngleEgl, Win32RenderingMode.Software] });

    /// <summary>For cards or programs that draw over the screen and upset the launcher (#110, #137).</summary>
    internal static bool Plain => Environment.GetEnvironmentVariable("ASTROHYBRID_SOFTWARE_RENDER") == "1" || Environment.GetCommandLineArgs().Contains("--software-render", StringComparer.OrdinalIgnoreCase);

    /// <summary>The first folder from the program upwards that holds what starts the game, else the program's own.</summary>
    internal static string FindRoot()
    {
        if (Environment.GetEnvironmentVariable("ASTROPORT_ROOT") is { Length: > 0 } chosen) return chosen;
        for (var folder = new DirectoryInfo(AppPath.Directory); folder is not null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, OperatingSystem.IsWindows() ? "Run-AstroHybrid.bat" : "Tools/linux/astrohybrid.py"))) return folder.FullName;
        return AppPath.Directory;
    }
}
