using System.IO.Compression;
using AstroHybrid.App.Services;
using Astroport.Text;
using Astroport.Ui;

namespace Astroport;

/// <summary>Help for when something goes wrong: the report to attach and the programs that get in the way.</summary>
internal static class Records
{
    private static readonly string[] Files =
        ["setup.log", "setup-relinker.log", "shader-prep.log", "hybrid-run.out.log", "hybrid-run.err.log", "astrohybrid-debug.log"];
    private const long Whole = 32L << 20, Side = 8L << 20;

    public static async void Save(Session session)
    {
        try
        {
            var file = await Task.Run(() => Write(session.Root, session.Store.GetSettingsPath()));
            Ask.Tell(new("The report is ready"),
                new($"{Path.GetFileName(file)}, {Say.Size(new FileInfo(file).Length)}. Attach it when you describe what happened. It has no files of the game."),
                (new Say("Show it"), () => Desktop.Show(file)));
        }
        catch (Exception ex)
        {
            Log.Write("report: " + ex);
            Ask.Tell(new("The report could not be saved"), new($"Another program may have the record files open. {ex.Message}"));
        }
    }

    internal static string Write(string root, string settings)
    {
        var folder = Path.Combine(root, "Logs");
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, $"astroport-report-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        using var zip = ZipFile.Open(target, ZipArchiveMode.Create);
        foreach (var path in Files.Select(f => Path.Combine(folder, f)).Append(settings).Where(File.Exists)) Add(zip, path);
        return target;
    }

    /// <summary>A log that grew for hours is cut in the middle: its start and its end are what tell the story.</summary>
    internal static void Add(ZipArchive zip, string path)
    {
        using var from = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var to = zip.CreateEntry(Path.GetFileName(path), CompressionLevel.Fastest).Open();
        if (from.Length <= Whole) { from.CopyTo(to); return; }
        Part(from, to, Side);
        to.Write(System.Text.Encoding.UTF8.GetBytes($"\n--- {from.Length - 2 * Side} bytes left out here ---\n"));
        from.Position = from.Length - Side;
        Part(from, to, Side);
    }

    private static void Part(Stream from, Stream to, long count)
    {
        var buffer = new byte[1 << 16];
        while (count > 0 && from.Read(buffer, 0, (int)Math.Min(buffer.Length, count)) is > 0 and var read) { to.Write(buffer, 0, read); count -= read; }
    }

    private static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["wallpaper64"] = "Wallpaper Engine", ["wallpaper32"] = "Wallpaper Engine", ["webwallpaper64"] = "Wallpaper Engine", ["webwallpaper32"] = "Wallpaper Engine",
        ["lively"] = "Lively Wallpaper", ["livelywpf"] = "Lively Wallpaper", ["deskscapes"] = "DeskScapes", ["nvidia overlay"] = "NVIDIA", ["nvidia share"] = "NVIDIA",
        ["nvsphelper64"] = "NVIDIA", ["gameoverlayui"] = "Steam", ["gameoverlayui64"] = "Steam", ["discord"] = "Discord", ["rtss"] = "RivaTuner", ["obs64"] = "OBS", ["obs32"] = "OBS",
        ["overwolf"] = "Overwolf", ["medalencoder"] = "Medal",
    };

    public static async void Stutter()
    {
        var found = await Task.Run(ExternalStutterAdvisor.DetectCurrent);
        string Names(ExternalStutterAdvisory a) => string.Join(", ", a.DetectedSources.Select(s => Known.GetValueOrDefault(s, s)).Distinct());
        var parts = found.Select(a => a.Category switch
        {
            ExternalStutterCategory.AnimatedWallpaper => new Say($"{Names(a)}: a moving wallpaper takes up to a quarter of the card. Set it to pause when another program fills the screen."),
            ExternalStutterCategory.OverlayOrCapture => new Say($"{Names(a)}: if there are small regular jumps, turn off its panel over games and the background recording."),
            _ => new Say("Windows is in power saving: change it to Balanced in the power options."),
        }).ToArray();
        if (parts.Length == 0)
            Ask.Tell(new("Nothing found"), new("No open program is known to cause stutter. If the game still has it, prepare the shaders in Installation."));
        else
            Ask.Tell(new("This may be causing stutter"), string.Join("\n\n", parts.Select(p => p.ToString())));
    }
}
