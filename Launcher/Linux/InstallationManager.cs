using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AstroHybrid.App.Models;
using Astroport.Linux;

namespace AstroHybrid.App.Services;

/// <summary>Prepares, repairs and removes the game on Linux. Same members as the Windows one.</summary>
public sealed class InstallationManager(string root, SettingsManager? store = null)
{
    private readonly SettingsManager _store = store ?? new SettingsManager(root);
    private readonly LinuxGame _game = new(root);

    public event Action<int>? ProgressChanged;

    public Task<InstallationState> GetInstallationStateAsync()
    {
        var settings = _store.Load();
        var state = new InstallationState
        {
            InstallPath = _game.Hybrid, GameDumpPath = settings.GameDumpPath, GameVersion = settings.GameVersion, GameTitleId = settings.GameTitleId,
            IsInstalled = _game.Prepared, IsValid = _game.Prepared,
        };
        if (state.IsInstalled)
        {
            state.InstalledAt = File.GetLastWriteTime(Path.Combine(_game.Hybrid, "AstroBot"));
            // The copy is linked, not copied: the links are not followed.
            var here = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var folder in new[] { "Run", "RunHybrid", "elf-input" })
                if (new DirectoryInfo(Path.Combine(root, "Build", folder)) is { Exists: true } build) state.InstallSizeBytes += build.EnumerateFiles("*", here).Sum(f => f.Length);
        }
        return Task.FromResult(state);
    }

    /// <summary>The steps of astrohybrid.py and how much of the work each one ends.</summary>
    private static readonly (string Says, int At)[] Steps =
        [("== unwrapping eboot", 6), ("== unwrapping sce_module", 18), ("== relinking", 36), ("== done", 80), ("== variants written", 96)];

    public async Task<GameFeatures> SetupAsync(string copy, IProgress<(int Percent, string Message)>? progress = null)
    {
        if (!Directory.Exists(copy)) throw new InvalidOperationException("On Linux the copy has to be the extracted folder of the game.");
        var logs = Path.Combine(root, "Logs");
        Directory.CreateDirectory(logs);
        await using var log = TextWriter.Synchronized(new StreamWriter(Path.Combine(logs, "setup.log")) { AutoFlush = true });
        var at = 2;
        void Told(string line)
        {
            log.WriteLine(line);
            foreach (var (says, to) in Steps) if (line.StartsWith(says, StringComparison.Ordinal)) at = Math.Max(at, to);
            progress?.Report((at, line));
        }
        progress?.Report((at, ""));
        await _game.ToolAsync(["setup", "--game", copy], Told);
        await _game.ToolAsync(["setup", "--hybrid", "--game", copy], Told);
        progress?.Report((100, ""));
        return Read(copy);
    }

    private static GameFeatures Read(string copy)
    {
        var features = new GameFeatures { TitleId = "PPSA21567", SetupAt = DateTime.Now };
        try
        {
            using var param = JsonDocument.Parse(File.ReadAllText(Path.Combine(copy, "sce_sys", "param.json")));
            if (param.RootElement.TryGetProperty("contentVersion", out var version)) features.Version = version.GetString() ?? "";
            if (param.RootElement.TryGetProperty("titleId", out var title)) features.TitleId = title.GetString() ?? "";
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return features;
    }

    public async Task<bool> RepairAsync()
    {
        var settings = _store.Load();
        if (settings.GameDumpPath is not { Length: > 0 } copy) throw new InvalidOperationException("The saved game dump folder is missing.");
        var features = await SetupAsync(copy, new InlineProgress<(int Percent, string Message)>(p => ProgressChanged?.Invoke(p.Percent)));
        (settings.GameVersion, settings.GameTitleId) = (features.Version, features.TitleId);
        _store.Save(settings);
        return true;
    }

    public async Task<bool> RebuildAsync()
    {
        foreach (var made in new[] { Path.Combine(root, "Build", "elf-input"), Path.Combine(_game.Hybrid, "_PipelineCache") }) Delete(made);
        return await RepairAsync();
    }

    /// <summary>Removes what the preparation made. The copy, the progress and what came in the download stay.</summary>
    public Task UninstallAsync()
    {
        foreach (var made in new[] { "app0", "libs" }) Delete(Path.Combine(_game.Hybrid, made));
        foreach (var folder in new[] { _game.Hybrid, Path.Combine(root, "Build", "Run") })
            if (Directory.Exists(folder)) foreach (var file in Directory.GetFiles(folder, "AstroBot*")) File.Delete(file);
        // Made first and copied to the other: only the progress inside is not made again.
        foreach (var made in new[] { "app0", "libs" }) Delete(Path.Combine(root, "Build", "Run", made));
        Delete(Path.Combine(root, "Build", "elf-input"));
        var settings = _store.Load();
        settings.FirstRunComplete = false;
        _store.Save(settings);
        return Task.CompletedTask;
    }

    /// <summary>A link to a folder goes as a link; inside a folder, the links go and what they point to stays.</summary>
    private static void Delete(string folder)
    {
        if (new DirectoryInfo(folder) is { Exists: true, LinkTarget: null } real) real.Delete(true);
        else if (new FileInfo(folder).LinkTarget is not null) File.Delete(folder);
    }

    /// <summary>In the menu of programs, where Linux desktops look for them.</summary>
    public static void TryCreateDesktopLauncherShortcut(string root)
    {
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "applications");
            Directory.CreateDirectory(folder);
            static string Quoted(string path) => "\"" + path.Replace("\\", "\\\\\\\\").Replace("\"", "\\\\\"").Replace("$", "\\\\$").Replace("`", "\\\\`").Replace("%", "%%") + "\"";
            File.WriteAllText(Path.Combine(folder, "astroport-deluxe.desktop"),
                $"[Desktop Entry]\nType=Application\nName=Astroport Deluxe\nExec={Quoted(Path.Combine(root, "AstroHybrid"))}\nPath={root}\nIcon={Path.Combine(root, "astroport.png")}\nCategories=Game;\nTerminal=false\n");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // only a convenience
    }
}
