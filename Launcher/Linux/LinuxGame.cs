using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using AstroHybrid.App.Services.Trophies;

namespace Astroport.Linux;

/// <summary>Prepares and runs the game on Linux through Tools/linux/astrohybrid.py, with the arguments the original launcher gave it.</summary>
public sealed class LinuxGame
{
    public string Root { get; }
    public string Script { get; }
    public string Hybrid => Path.Combine(Root, "Build", "RunHybrid");
    /// <summary>What the game and the tools write, line by line.</summary>
    public event Action<string>? Said;

    private Process? _process;

    public LinuxGame(string root)
    {
        Root = Path.GetFullPath(root);
        Script = Path.Combine(Root, "Tools", "linux", "astrohybrid.py");
    }

    /// <summary>The game's program, the renderer and what joins them are in place.</summary>
    public bool Prepared => new[] { "AstroBot", "libs/kyty_gpu.so", "libs/libAstroHybridHost.prx" }.All(f => File.Exists(Path.Combine(Hybrid, f)));

    internal VulkanDevices.DeviceCapabilities? FsrDeviceOverride { get; set; }
    internal FsrSupport.LibraryLoaderProbe? FsrLoaderProbeOverride { get; set; }

    public FsrInspection InspectFsr(int gpuIndex = -1) =>
        FsrSupport.Inspect(Root, Hybrid, gpuIndex, FsrDeviceOverride, FsrLoaderProbeOverride);

    /// <summary>The newest FSR this PC can run, or null.</summary>
    internal string? NewestFsr(int gpuIndex) => InspectFsr(gpuIndex) is var i && i.Fsr4.Ready ? "fsr4" : i.Fsr3.Ready ? "fsr3" : null;

    // ---------- The arguments ----------

    /// <summary>The picture's size, not the output's: a 16:10 output shows the game's 16:9 picture between bars.</summary>
    internal static string[] DisplayArguments(LinuxSettings settings, bool nativeUltrawide = false)
    {
        WindowSizeOptions.PictureSize(settings.Width, settings.Height, out var width, out var height);
        string[] display =
        [
            "--env", "KYTY_GPU_WIDTH", width.ToString(CultureInfo.InvariantCulture),
            "--env", "KYTY_GPU_HEIGHT", height.ToString(CultureInfo.InvariantCulture),
            "--env", "KYTY_GPU_FULLSCREEN", settings.Fullscreen ? "1" : "0",
        ];
        return nativeUltrawide
            ? [..display, "--env", "ASTROHYBRID_NATIVE_ULTRAWIDE", "1",
               "--env", PresentationOptions.SideFillVariable, PresentationOptions.SideFill(settings.UltrawideSideFill)]
            : display;
    }

    internal static string[] RumbleArguments(LinuxSettings settings)
    {
        var percent = Math.Clamp(settings.RumblePercent, 0, 200);
        var floor = settings.RumbleSwitchBoost ? Math.Min(255, 96 * percent / 100) : 0;
        return
        [
            "--env", "ASTROHYBRID_RUMBLE_SCALE", percent.ToString(CultureInfo.InvariantCulture),
            "--env", "ASTROHYBRID_RUMBLE_SWITCH_FLOOR", floor.ToString(CultureInfo.InvariantCulture),
        ];
    }

    internal static string[] TiltArguments(LinuxSettings settings)
    {
        var strength = Math.Clamp(settings.TiltStrength > 0 ? settings.TiltStrength : 100, 25, 200);
        return
        [
            "--env", "ASTROHYBRID_TILT_TOGGLE", settings.TiltToggle ? "1" : "0",
            "--env", "ASTROHYBRID_TILT_STRENGTH", strength.ToString(CultureInfo.InvariantCulture),
            "--env", "ASTROHYBRID_TILT_INVERT_X", settings.TiltInvertX ? "1" : "0",
            "--env", "ASTROHYBRID_TILT_INVERT_Y", settings.TiltInvertY ? "1" : "0",
        ];
    }

    // astrohybrid.py turns these into -skipIntro or -title, as Run-AstroHybrid.bat does on Windows.
    // Skip to World Map already skips the title screen, so it wins.
    internal static string[] IntroArguments(LinuxSettings settings) =>
        settings.SkipIntro ? ["--env", "ASTROHYBRID_SKIP_INTRO", "1"]
        : settings.SkipToTitle ? ["--env", "ASTROHYBRID_SKIP_TO_TITLE", "1"]
        : [];

    /// <summary>Everything the game is started with. Writes the executable for a fixed internal resolution when it is needed.</summary>
    internal List<string> Arguments(LinuxSettings s)
    {
        var aspect = !s.Ultrawide ? 16 : s.Width > 0 && s.Height > 0 && (double)s.Width / s.Height >= 3.0 ? 32 : 21;
        var executable = VariantName(s);
        var path = Path.Combine(Hybrid, executable);
        var native = s.Ultrawide && NativeUltrawidePatcher.HasNativeVideoOut(path, aspect);
        var fsr = InspectFsr(s.GpuIndex);
        var wanted = s.Fsr == "fsr" ? fsr.Fsr4.Ready ? "fsr4" : "fsr3" : s.Fsr;
        var status = fsr.StatusFor(wanted);

        if (s.Fixed4K) executable = RenderResolutionPatcher.CreateScaled4KVariant(path, s.RenderScalePercent, aspect);
        else if (s.Fixed1368p) executable = RenderResolutionPatcher.CreateFixed1368pVariant(path, aspect);
        else if (s.Fixed1080p) executable = RenderResolutionPatcher.CreateFixed1080pVariant(path, aspect);
        else if (s.Ultrawide)
        {
            try { executable = RenderResolutionPatcher.TryCreateUltrawideNativeVariant(path, status is { Ready: true } ? 67 : 100, aspect) ?? executable; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Said?.Invoke($"Ultrawide native scale skipped: {ex.Message}"); }
        }

        var all = new List<string> { Script, "run", "--hybrid", "--game", s.GamePath, "--exe", executable };
        void Env(string name, string value) => all.AddRange(["--env", name, value]);
        static string Bit(bool on) => on ? "1" : "0";
        static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        if (s.DirectAudio)
        {
            all.Add("--direct-audio");
            if (!string.IsNullOrWhiteSpace(s.AudioSink)) all.AddRange(["--audio-sink", s.AudioSink.Trim()]);
        }
        Env("APS5_HOST_IMPORT_MIB", "11264");
        Env("DISABLE_VK_LAYER_VALVE_steam_fossilize_1", "1");
        all.AddRange(DisplayArguments(s, native));
        WindowSizeOptions.RuntimeSize(s.WindowSize, s.Width, s.Height, out var windowWidth, out var windowHeight);
        Env(WindowSizeOptions.WidthVariable, Number(windowWidth));
        Env(WindowSizeOptions.HeightVariable, Number(windowHeight));
        Env("ASTROHYBRID_CONTROL_CENTRE_KEY", string.IsNullOrWhiteSpace(s.ControlCentreKey) ? "F9" : s.ControlCentreKey.Trim());
        var button = (s.ControlCentreButton ?? "").Trim().ToLowerInvariant();
        Env("ASTROHYBRID_CONTROL_CENTRE_BUTTON", button is "guide" or "touchpad" or "back" or "start" ? button : "guide");
        Env("ASTROHYBRID_FPS_LIMIT", s.FpsLimit > 0 ? Number(s.FpsLimit) : "unlimited");
        Env("KYTY_GPU_PRESENT_MODE", s.VSync ? s.StrictVSync ? "Fifo" : "Mailbox" : "Immediate");
        if (s.GameSpeed)
        {
            Env("ASTROHYBRID_GAME_SPEED", "1");
            if (s.GameSpeedPercent is > 0 and < 100) Env("ASTROHYBRID_GAME_SPEED_PERCENT", Number(s.GameSpeedPercent));
        }
        if (status is { Ready: true, DirectoryPath: { } folder })
        {
            Env("ASTROHYBRID_FSR", status.Mode);
            Env(status.Mode == "fsr3" ? "ASTROHYBRID_FSR3_PATH" : "ASTROHYBRID_FSR4_PATH", folder);
            Env("ASTROHYBRID_FSR_PATH", folder);
        }
        else
        {
            if (status is not null) Said?.Invoke($"FSR ({status.Mode}) unavailable: {status.Message} The game's own upscaling is used.");
            Env("ASTROHYBRID_FSR", "0");
        }
        // Frame generation does not work on Linux yet.
        Env("ASTROHYBRID_FSRFG", "0");
        Env("ASTROHYBRID_FSR_FG", "0");
        Env("ASTROHYBRID_PAD_MOTION", Bit(s.PadMotion));
        all.AddRange(TiltArguments(s));
        if (!string.IsNullOrWhiteSpace(s.OverlayMode)) Env("ASTROHYBRID_OVERLAY", s.OverlayMode);
        if (GameFeatures.Load(Hybrid) is { } game)
        {
            if (!string.IsNullOrWhiteSpace(game.TitleId)) Env("ASTROHYBRID_GAME_TITLE_ID", game.TitleId);
            if (!string.IsNullOrWhiteSpace(game.Version)) Env("ASTROHYBRID_GAME_VERSION", game.Version);
        }
        foreach (var (id, value) in s.Cheats()) Env(CheatCatalog.Get(id).EnvironmentVariable, CheatCatalog.SavedText(id, CheatCatalog.Sanitize(id, value)));
        if (s.GpuIndex >= 0) Env("KYTY_GPU_INDEX", Number(s.GpuIndex));
        all.AddRange(IntroArguments(s));
        // Off leaves the files where they are: on again, they are used as they were.
        Env("ASTROHYBRID_SHADER_CACHE", Bit(s.ShaderCache));
        if (!s.DrawPrep) Env("KYTY_DRAW_PREP", "off");
        Env("ASTROHYBRID_LOW_LATENCY", Bit(s.LowLatency));
        Env("ASTROHYBRID_PRESENT_FILTER", PresentationOptions.Filter(s.PresentFilter));
        if (!string.IsNullOrWhiteSpace(s.ControllerPref) && s.ControllerPref != "auto") Env("ASTROHYBRID_PAD_PREFER", s.ControllerPref);
        all.AddRange(RumbleArguments(s));
        Env("ASTROHYBRID_DS_WIRELESS_SPEAKER", Bit(s.DsWirelessSpeaker));
        Env("ASTROHYBRID_DS_SPEAKER_VOLUME", Number(Math.Clamp(s.DsSpeakerVolume, 0, 100)));
        Env("ASTROHYBRID_DS_WIRELESS_HAPTICS", Bit(s.DsWirelessHaptics));
        Env("APS5_PAD_TRIGGER_STATE", "1"); // The game needs it for L2/R2 on every pad (#463, #522, #534).
        if (s.Language >= 0) Env("ANYPS5_LANGUAGE", Number(s.Language));
        if (s.CpPriority > 0) Env("KYTY_CP_PRIORITY", Number(s.CpPriority));
        if (s.Priority != "normal") all.AddRange(["--priority", s.Priority]);
        foreach (var (name, value) in TrophyNotificationOptions.Environment(s.TrophyNotifications, s.TrophyNotificationPosition,
                     s.TrophyNotificationDuration, s.TrophyNotificationSize, s.TrophyNotificationSound, s.TrophyNotificationVolume)) Env(name, value);
        foreach (var line in s.ExtraEnv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (line[0] != '#' && line.IndexOf('=') is > 0 and var at) Env(line[..at].Trim(), line[(at + 1)..].Trim());
        return all;
    }

    /// <summary>True when the setup produced this runtime variant.</summary>
    public bool HasVariant(string name) =>
        File.Exists(Path.Combine(Hybrid, name));

    /// <summary>
    /// The variant the graphics choices ask for, falling back to one that exists.
    /// The Windows setup prefers a soft-assert build so a command-buffer overflow
    /// follows the engine's failure path; the same preference applies here.
    /// </summary>
    public string VariantName(LinuxSettings settings)
    {
        var nonRt = settings.Lighting == 0;
        var ultrawide = settings.Ultrawide;
        var superUltrawide = ultrawide && settings.Width > 0 && settings.Height > 0 &&
                             (double)settings.Width / settings.Height >= 3.0;
        var candidates = (nonRt, ultrawide, superUltrawide) switch
        {
            (true, true, true) => new[] { "AstroBot-NonRT-SuperUltrawide-SoftAssert", "AstroBot-NonRT-SuperUltrawide" },
            (true, true, false) => new[] { "AstroBot-NonRT-Ultrawide-SoftAssert", "AstroBot-NonRT-Ultrawide" },
            (false, true, true) => new[] { "AstroBot-SuperUltrawide" },
            (false, true, false) => new[] { "AstroBot-Ultrawide" },
            (true, false, _) => new[] { "AstroBot-NonRT-SoftAssert", "AstroBot-NonRT", "AstroBot" },
            _ => new[] { "AstroBot" },
        };

        foreach (var candidate in candidates)
        {
            if (HasVariant(candidate))
            {
                return candidate;
            }
        }

        if (ultrawide)
        {
            var ratioLabel = superUltrawide ? "32:9" : "21:9";
            throw new FileNotFoundException(
                $"The {ratioLabel} ultrawide executable ({candidates[0]}) is missing. Run setup again to build it, or turn off Ultrawide.");
        }

        return "AstroBot";
    }

    // ---------- Running ----------

    /// <summary>Starts the game and returns its exit code when it closes and its last line has arrived.</summary>
    public async Task<int> PlayAsync(LinuxSettings settings, Action? started = null)
    {
        if (Running().Count > 0) throw new InvalidOperationException("Astro Bot is currently running.");
        if (!Prepared) throw new FileNotFoundException("The prepared game is incomplete.");
        try { ControllerPrompts.Sync(Root, settings.ControllerPrompts, null, new[] { settings.GamePath }, line => Said?.Invoke(line)); }
        catch (Exception ex) { Said?.Invoke($"Controller prompts skipped: {ex.Message}"); }
        var arguments = Arguments(settings);
        // #526: back up the saves and keep a slot played with -skipIntro from reading as "NEW GAME" on the title.
        SaveGuard.Protect(Hybrid, line => Said?.Invoke(line));

        using var process = Start(arguments, line => { _lastOutput = DateTime.UtcNow; Said?.Invoke(line); });
        _process = process;
        try
        {
            if (settings.HangWatchdog) StartWatchdog();
            started?.Invoke();
            await process.WaitForExitAsync();
            return process.ExitCode;
        }
        finally
        {
            StopWatchdog();
            _process = null;
        }
    }

    /// <summary>One step of the preparation: "setup --game …". Throws with the tool's last words when it fails.</summary>
    public async Task ToolAsync(IEnumerable<string> arguments, Action<string>? line = null, CancellationToken token = default)
    {
        var last = "";
        var gate = new object(); // the two streams arrive at once
        using var process = Start([Script, .. arguments], text =>
        {
            lock (gate) { if (text.Trim().Length > 0) last = text.Trim(); line?.Invoke(text); Said?.Invoke(text); }
        });
        try { await process.WaitForExitAsync(token); }
        catch (OperationCanceledException) { Kill(process); throw; }
        if (process.ExitCode != 0) throw new InvalidOperationException(last.Length > 0 ? last : $"The preparation ended with code {process.ExitCode}.");
    }

    private Process Start(IEnumerable<string> arguments, Action<string> line)
    {
        var start = new ProcessStartInfo("python3") { WorkingDirectory = Root, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        start.Environment["PYTHONUNBUFFERED"] = "1";
        var process = new Process { StartInfo = start };
        process.OutputDataReceived += (_, e) => { if (e.Data is { } text) line(text); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is { } text) line(text); };
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private static void Kill(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { } // it left by itself
    }

    /// <summary>The games of this installation that are open, also those another launcher started.</summary>
    internal List<Process> Running()
    {
        var found = new List<Process>();
        if (!OperatingSystem.IsLinux()) return found;
        foreach (var folder in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(folder), out var id)) continue;
            try
            {
                if (File.ResolveLinkTarget(folder + "/exe", false)?.FullName is { } program && program.StartsWith(Hybrid + "/AstroBot", StringComparison.Ordinal))
                    found.Add(Process.GetProcessById(id));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { } // of another user, or gone
        }
        return found;
    }

    public void End()
    {
        foreach (var game in Running())
            using (game)
            {
                Kill(game);
                if (!game.WaitForExit(20000)) throw new InvalidOperationException("The game did not close.");
            }
    }

    // ---------- Freezes ----------

    private DateTime _lastOutput;
    private Timer? _watchdog;
    private bool _hangReported;

    private void StartWatchdog()
    {
        StopWatchdog();
        _hangReported = false;
        _lastOutput = DateTime.UtcNow;
        _watchdog = new Timer(_ => CheckHang(), null, TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(30));
    }

    private void StopWatchdog()
    {
        _watchdog?.Dispose();
        _watchdog = null;
    }

    /// <summary>
    /// Launcher-side equivalent of the Windows hang watchdog: when the runtime has
    /// produced no output for two minutes, write its stacks to Logs once.
    /// </summary>
    private void CheckHang()
    {
        var process = _process;
        if (_hangReported || process is null) return;
        try { if (process.HasExited) return; }
        catch (InvalidOperationException) { return; }

        if ((DateTime.UtcNow - _lastOutput).TotalSeconds < 120)
        {
            return;
        }

        _hangReported = true;
        var path = WriteHangReport(process);
        Said?.Invoke(path is null
            ? "Hang watchdog: the game stopped producing output and no report could be written."
            : $"Hang watchdog: no output for two minutes; report written to {path}");
    }

    private string? WriteHangReport(Process process)
    {
        try
        {
            Directory.CreateDirectory(Path.Combine(Root, "Logs"));
            var path = Path.Combine(Path.Combine(Root, "Logs"), $"hang-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            var report = new StringBuilder();
            report.AppendLine($"pid {process.Id} at {DateTime.Now:O}");

            var wchan = File.Exists($"/proc/{process.Id}/wchan")
                ? File.ReadAllText($"/proc/{process.Id}/wchan").Trim()
                : "?";
            report.AppendLine($"wchan: {wchan}");

            var tasks = Directory.Exists($"/proc/{process.Id}/task")
                ? Directory.GetDirectories($"/proc/{process.Id}/task")
                : Array.Empty<string>();
            report.AppendLine($"threads: {tasks.Length}");

            foreach (var task in tasks)
            {
                var tid = Path.GetFileName(task);
                var stackPath = Path.Combine(task, "stack");
                report.AppendLine($"-- thread {tid}");
                if (File.Exists(stackPath))
                {
                    try
                    {
                        report.AppendLine(File.ReadAllText(stackPath));
                    }
                    catch (UnauthorizedAccessException)
                    {
                        report.AppendLine("(stack needs root)");
                    }
                }
            }

            // gdb gives real backtraces when it is installed.
            try
            {
                var start = new ProcessStartInfo("gdb")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                start.ArgumentList.Add("-p");
                start.ArgumentList.Add(process.Id.ToString());
                start.ArgumentList.Add("-batch");
                start.ArgumentList.Add("-ex");
                start.ArgumentList.Add("thread apply all bt");
                report.AppendLine("-- gdb");
                report.AppendLine(CollectDebuggerOutput(start, TimeSpan.FromSeconds(10)));
            }
            catch (Exception exception)
            {
                report.AppendLine($"-- gdb diagnostics failed: {exception.Message}");
            }

            File.WriteAllText(path, report.ToString());
            return path;
        }
        catch
        {
            return null;
        }
    }

    // Capture both pipes concurrently: a full stderr pipe must not block gdb.
    // Keep waiting for output within the same deadline as the process exit.
    internal static string CollectDebuggerOutput(ProcessStartInfo start, TimeSpan timeout)
    {
        using var debugger = Process.Start(start);
        if (debugger is null) return "(could not start debugger)";

        var stdout = debugger.StandardOutput.ReadToEndAsync();
        var stderr = debugger.StandardError.ReadToEndAsync();
        var exit = debugger.WaitForExitAsync();
        var complete = Task.WhenAll(stdout, stderr, exit);
        if (!complete.Wait(timeout))
        {
            // In particular, do not leave a hung debugger attached to a game.
            try { if (!debugger.HasExited) debugger.Kill(entireProcessTree: true); }
            catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception)
            {
                return $"(debugger timed out; termination failed: {ex.Message})";
            }

            // Allow a short, bounded interval for termination and pipe drainage.
            // A descendant may have inherited a pipe, so never wait indefinitely.
            if (!complete.Wait(TimeSpan.FromSeconds(1)))
                return "(debugger timed out; output incomplete)";
            return "(debugger timed out)" + Environment.NewLine + stdout.Result + stderr.Result;
        }

        return $"(debugger exit {debugger.ExitCode})" + Environment.NewLine + stdout.Result + stderr.Result;
    }
}
