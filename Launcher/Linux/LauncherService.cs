using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstroHybrid.App.Models;
using Astroport.Linux;

namespace AstroHybrid.App.Services;

/// <summary>Starts the game on Linux. Same members as the Windows one, so that the rest of the launcher is one and the same.</summary>
public sealed class LauncherService
{
    private readonly LinuxGame _game;
    private readonly string _logs;

    public LauncherService(string root)
    {
        _game = new LinuxGame(root);
        _logs = Path.Combine(root, "Logs");
    }

    internal DateTime? LastLaunchStartedUtc { get; private set; }
    internal Action? Started { get; set; }

    public async Task<int> LaunchGameAsync(AppSettings settings, HardwareInfo? pc = null)
    {
        var mine = LinuxSettings.From(settings);
        try { if (File.Exists(LinuxSettings.ExtraFile)) mine.ExtraEnv = File.ReadAllText(LinuxSettings.ExtraFile); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Directory.CreateDirectory(_logs);
        LastLaunchStartedUtc = DateTime.UtcNow;
        await using var log = TextWriter.Synchronized(new StreamWriter(new FileStream(Path.Combine(_logs, "hybrid-run.out.log"), FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true });
        void Write(string line) => log.WriteLine(line);
        _game.Said += Write;
        try { return await _game.PlayAsync(mine, Started); }
        finally { _game.Said -= Write; }
    }

    public bool IsGameRunning()
    {
        var open = _game.Running();
        open.ForEach(p => p.Dispose());
        return open.Count > 0;
    }

    internal void EndRunningGames() => _game.End();

    public static (bool Three, bool Four, bool Any) FsrReady(string root, int gpu)
    {
        var found = new LinuxGame(root).InspectFsr(gpu);
        return (found.Fsr3.Ready, found.Fsr4.Ready, found.AnyUpscalerReady);
    }

    public static IReadOnlyList<(string Name, string Label)> Sinks() => LinuxPc.Sinks();
    public static bool FsrFrameGenRuntimeAvailable(string root) => false;
    public static string? XessFolder(string root) => null;

    // The shaders are compiled by the renderer while the game opens: there is nothing to prepare before.
    internal static Func<LauncherService, Dictionary<string, string>, ShaderPrep.Mode, Task<bool>>? PrepareBeforePlay { get; set; }
    public Task<Dictionary<string, string>> PreparationVariablesAsync(AppSettings settings, HardwareInfo? pc) => Task.FromResult(new Dictionary<string, string>());
    internal Dictionary<string, string>? ReadLaunchEnvironment(IReadOnlyDictionary<string, string> variables) => null;
    public Task<IReadOnlyList<string>> PendingShaderPassesAsync(Dictionary<string, string> variables, ShaderPrep.Mode mode, bool retry) => Task.FromResult<IReadOnlyList<string>>([]);
    internal Task<ShaderPrep.Result> PrepareShadersAsync(Dictionary<string, string> variables, IProgress<string>? status, CancellationToken token,
        ShaderPrepProgress? tracker, Func<TimeSpan>? clock, ShaderPrep.Mode mode, bool retry) => Task.FromResult(ShaderPrep.Result.Done);
    internal Task<ShaderPrep.Result?> PrepareShadersIfNeededAsync(AppSettings settings, HardwareInfo? pc, bool force, ShaderPrepProgress? tracker, Func<TimeSpan>? clock,
        IProgress<string>? status, CancellationToken token, ShaderPrep.Mode? mode, bool retry) => Task.FromResult<ShaderPrep.Result?>(null);
}
