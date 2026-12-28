using System.Diagnostics;

namespace Astroport;

/// <summary>What the launcher asks of the desktop: open a folder, a page, a shortcut.</summary>
internal static class Desktop
{
    /// <summary>"1.0.0": the version of this program.</summary>
    public static string Version { get; } = typeof(Desktop).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "1.0.0";
    public static readonly string BasedOn = "1.2.41";
    public const string Repository = "mauroalvare/astroport-deluxe";
    public const string Home = "https://github.com/" + Repository;
    public const string Original = "https://github.com/imnotsharingmyname/pcportastrobot";
    public const string Donate = "https://ko-fi.com/justhappyguy";

    /// <summary>Opens a folder, a file or a web page with the program the player uses for it.</summary>
    public static void Open(string target)
    {
        try
        {
            if (!target.StartsWith("http", StringComparison.Ordinal) && !Directory.Exists(target) && !File.Exists(target)) Directory.CreateDirectory(target);
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) { Log.Write($"could not open {target}: {ex.Message}"); }
    }

    /// <summary>Opens the folder with this file selected.</summary>
    public static void Show(string file)
    {
        if (!OperatingSystem.IsWindows()) { Open(Path.GetDirectoryName(file)!); return; }
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{file}\"") { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { Log.Write($"could not show {file}: {ex.Message}"); }
    }
}
