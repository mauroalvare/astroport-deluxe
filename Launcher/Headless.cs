using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;

namespace Astroport;

/// <summary>
/// The launcher's work without its window, for RecompLauncher and for scripts. Same arguments and exit codes as AstroHybrid:
/// --setup "copy", --play, --prepare-shaders [--force] [--normal|--advanced] [--retry], --remove-game. And --check, which tells what is here.
/// </summary>
internal static class Headless
{
    /// <summary>The exit code, or null when the arguments ask for the window.</summary>
    public static int? Run(string[] args)
    {
        if (args.Length == 0) return null;
        // Before anything else: a broken joystick driver may take this process down, and only this one.
        if (OperatingSystem.IsWindows() && args is ["--probe-legacy-controllers"]) return ControllerDetector.RunLegacyProbe();
        if (OperatingSystem.IsWindows() && args.Length >= 2 && args[0] == HdrCalibration.Argument) return HdrCalibration.Run(args);
        return args switch
        {
            ["--setup", var copy] => Setup(copy).GetAwaiter().GetResult(),
            ["--play"] => Play().GetAwaiter().GetResult(),
            ["--prepare-shaders", ..] => Shaders(args).GetAwaiter().GetResult(),
            ["--remove-game"] => Remove().GetAwaiter().GetResult(),
            ["--check"] => Check(),
            _ => null,
        };
    }

    private static (SettingsManager Store, AppSettings Settings) Open(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, "Build"));
        var store = new SettingsManager(root);
        return (store, store.Load());
    }

    private static HardwareInfo Pc(AppSettings settings)
    {
        var pc = new HardwareDetector().DetectHardware();
        pc.SelectGpu(settings.Gpu);
        settings.Sanitize(pc.SupportsDlss, pc.SupportsFrameGeneration, pc.SupportsReflex, pc.MaxFrameGenMultiplier, supportsXess: pc.SupportsXess);
        return pc;
    }

    private static async Task<int> Setup(string copy)
    {
        var root = Program.FindRoot();
        var log = Path.Combine(root, "Logs", "setup.log");
        void Note(string line) => File.AppendAllText(log, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {line}\r\n");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(log)!);
            var features = await new InstallationManager(root).SetupAsync(copy, new InlineProgress<(int Percent, string Message)>(p =>
            {
                Note($"{p.Percent,3}% {p.Message}");
                // RecompLauncher shows these lines while it sets the game up.
                Tell(string.Format(CultureInfo.InvariantCulture, "progress {0:0.00} {1}", Math.Clamp(p.Percent, 0, 100) / 100.0, p.Message));
            }));
            var (store, settings) = Open(root);
            settings.FirstRunComplete = true;
            settings.ApplyBestOnStart = true;
            settings.GameDumpPath = copy;
            settings.GameVersion = features.Version;
            settings.GameTitleId = features.TitleId;
            store.Save(settings);
            return 0;
        }
        catch (Exception ex) { try { Note("FAILED: " + ex); } catch (IOException) { } return 2; }
    }

    private static async Task<int> Play()
    {
        var root = Program.FindRoot();
        // RecompLauncher follows this process, not the game it starts.
        if (OperatingSystem.IsWindows() && !HeadlessProcessLifetime.TryAttach(out var problem)) Log.Write("Could not attach headless process lifetime job: " + problem);
        try
        {
            var (_, settings) = Open(root);
            // The settings as they are: a later start of the window must not replace them with the recommended ones.
            settings.ApplyBestOnStart = false;
            if (string.Equals(Environment.GetEnvironmentVariable("RECOMPLAUNCHER_MODE"), "bigpicture", StringComparison.OrdinalIgnoreCase)) settings.Fullscreen = true;
            return await new LauncherService(root).LaunchGameAsync(settings, Pc(settings));
        }
        catch (Exception ex)
        {
            Log.Write("--play: " + ex);
            if (ex is GameInstanceException) try { Console.Error.WriteLine(ex.Message); } catch (IOException) { }
            return 2;
        }
    }

    private static async Task<int> Shaders(string[] args)
    {
        var root = Program.FindRoot();
        try
        {
            bool force = args.Contains("--force"), retry = args.Contains("--retry");
            ShaderPrep.Mode? asked = args.Contains("--advanced") ? ShaderPrep.Mode.Advanced : args.Contains("--normal") ? ShaderPrep.Mode.Normal : null;
            var (_, settings) = Open(root);
            settings.ApplyBestOnStart = false;
            var pc = Pc(settings);
            var game = new LauncherService(root);
            var variables = await game.PreparationVariablesAsync(settings, pc);
            var mode = asked ?? ShaderPrep.EffectiveMode(ShaderPrep.ModeFromSetting(settings.ShaderPrepMode), variables);
            var folder = Path.Combine(root, "Build", "RunHybrid");
            var lists = force ? ShaderPrep.ListSettings(folder, mode) : await game.PendingShaderPassesAsync(variables, mode, retry);
            Tell($"Shader preparation ({ShaderPrep.ModeName(mode)}): {(lists.Count == 0 ? "nothing pending" : string.Join(", ", lists))}");
            var tracker = new ShaderPrepProgress(ShaderPrepProgress.WeightsFor(lists));
            var clock = Stopwatch.StartNew();
            string? last = null;
            var status = new InlineProgress<string>(text =>
            {
                if (text == last) return;
                last = text;
                lock (tracker) Tell(string.Format(CultureInfo.InvariantCulture, "[{0,6:0}s] {1,3:0}% {2} ({3})", clock.Elapsed.TotalSeconds, tracker.Fraction * 100, text, ShaderPrepProgress.FormatRemaining(tracker.Remaining(clock.Elapsed))));
            });
            var result = await game.PrepareShadersIfNeededAsync(settings, pc, force, tracker, () => clock.Elapsed, status, CancellationToken.None, mode, retry);
            Tell(result is null ? "Shader caches are already prepared." : $"Shader preparation: {result} in {clock.Elapsed.TotalSeconds:0} s");
            Tell(ShaderPrep.Describe(folder, variables, game.ReadLaunchEnvironment(variables), mode));
            return result switch { null or ShaderPrep.Result.Done => 0, ShaderPrep.Result.NoList => 3, ShaderPrep.Result.AdvancedFailed => 4, _ => 1 };
        }
        catch (Exception ex) { Log.Write("--prepare-shaders: " + ex); return 1; }
    }

    private static async Task<int> Remove()
    {
        try { await new InstallationManager(Program.FindRoot()).UninstallAsync(); return 0; }
        catch (Exception ex) { Log.Write("--remove-game: " + ex); return 2; }
    }

    /// <summary>What this installation has, one thing per line, for scripts and for the package's own test. Changes nothing.</summary>
    private static int Check()
    {
        var root = Program.FindRoot();
        var install = new InstallationManager(root).GetInstallationStateAsync().GetAwaiter().GetResult();
        Tell("Astroport Deluxe " + Desktop.Version);
        Tell("Folder: " + root);
        Tell("Game: " + (install.IsInstalled ? "ready" : "not prepared"));
#if !WINDOWS
        var fsr = new Linux.LinuxGame(root).InspectFsr();
        Tell("Renderer: " + (fsr.RuntimeSupported ? "FSR supported" : "FSR not supported, " + fsr.RuntimeMessage));
        Tell($"FSR 3.1: {fsr.Fsr3.State}, {fsr.Fsr3.Message}");
        Tell($"FSR 4.1: {fsr.Fsr4.State}, {fsr.Fsr4.Message}");
#endif
        return 0;
    }

    /// <summary>To whoever listens; nobody may.</summary>
    private static void Tell(string line) { try { Console.Out.WriteLine(line); Console.Out.Flush(); } catch (IOException) { } }

    // ---------- When the launcher itself fails ----------

    public static void Watch()
    {
        TaskScheduler.UnobservedTaskException += (_, e) => { Error(e.Exception); e.SetObserved(); };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception ex) { Error(ex); Fell(ex); } };
    }

    internal static void Error(Exception ex)
    {
        try
        {
            var folder = Path.Combine(Session.Current?.Root ?? Program.FindRoot(), "Logs");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "astrohybrid-error.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    internal static void Fell(Exception ex)
    {
        if (!OperatingSystem.IsWindows()) { Console.Error.WriteLine(ex); return; }
        MessageBoxW(0, new Text.Say($"The launcher had to close: {ex.Message}\n\nOpen it again. The details are in the folder Logs, in astrohybrid-error.log."), "Astroport Deluxe", 0x10);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int MessageBoxW(nint owner, string text, string title, uint kind);
}
