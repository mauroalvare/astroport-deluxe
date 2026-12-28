using System.Diagnostics;
using System.Text.RegularExpressions;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Astroport.Text;
using Astroport.Ui;
using Avalonia.Threading;

namespace Astroport;

/// <summary>Where the player is between opening the launcher and playing. Home shows one of these at a time.</summary>
public enum Stage { Rest, Choose, Checking, Found, Working, Opening, Playing, Trouble }

/// <summary>Chooses the copy, prepares the game and its shaders, opens it and explains what went wrong.</summary>
public sealed partial class Journey
{
    private readonly Session _s;
    private readonly DispatcherTimer _tick;
    private CancellationTokenSource? _stop;
    private Func<(double Fraction, TimeSpan? Left, Say Line)>? _measure;
    private bool _ending;

    public Stage Stage { get; private set; }
    public Say Title { get; private set; }
    public Say Line { get; private set; }
    /// <summary>0 to 1; the eclipse on Home closes with it.</summary>
    public double Progress { get; private set; }
    public TimeSpan? Left { get; private set; }
    public GameInfo? Copy { get; private set; }
    public Trouble? Trouble { get; private set; }
    /// <summary>What can be done while the launcher works; null when it has to be left alone.</summary>
    public (Say Word, Action Act)? Stop { get; private set; }
    public (Say Word, Action Act)? Skip { get; private set; }

    public bool Busy => Stage is Stage.Checking or Stage.Working or Stage.Opening or Stage.Playing;
    public bool Playing => Stage is Stage.Opening or Stage.Playing;
    /// <summary>Closing the launcher now would leave the game half prepared.</summary>
    public bool Fragile => Stage == Stage.Working && Stop is null;

    /// <summary>Only the progress moved.</summary>
    public event Action? Ticked;

    internal Journey(Session session)
    {
        _s = session;
        _tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _tick.Tick += (_, _) => Measure();
    }

    private void Enter(Stage stage, Say title = default, Say line = default)
    {
        Stage = stage;
        (Title, Line) = (title, line);
        if (stage is not (Stage.Working or Stage.Checking)) { _tick.Stop(); _measure = null; Stop = Skip = null; Left = null; }
        // Preparing the game can leave a gigabyte waiting to be collected: the game needs it more.
        if (stage == Stage.Playing) Task.Run(() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true));
        if (stage != Stage.Trouble) Trouble = null;
        _s.Raise();
    }

    private void Watch(Func<(double, TimeSpan?, Say)> measure) { _measure = measure; Measure(); _tick.Start(); }

    private void Measure()
    {
        if (_measure is null) return;
        (Progress, Left, Line) = _measure();
        Ticked?.Invoke();
    }

    public void Fail(Trouble trouble)
    {
        Log.Write($"problem: {trouble.What} [{trouble.Technical}]");
        Stage = Stage.Trouble;
        Trouble = trouble;
        _tick.Stop();
        _measure = null;
        Stop = Skip = null;
        _s.Raise();
    }

    /// <summary>Back to Home as it always is.</summary>
    public void Rest() { Progress = 0; Copy = null; Enter(Stage.Rest); }

    // ---------- The copy of the game ----------

    public void Choose() { if (!Busy) { Progress = 0; Enter(Stage.Choose); } }

    public async void Check(string path)
    {
        if (Busy) return;
        path = path.Trim().Trim('"').Trim();
        // The player may point at eboot.bin itself.
        if (string.Equals(Path.GetFileName(path), "eboot.bin", StringComparison.OrdinalIgnoreCase)) path = Path.GetDirectoryName(path)!;
        _stop = new CancellationTokenSource();
        var token = _stop.Token;
        Progress = 0;
        Stop = (new("Cancel"), () => _stop?.Cancel());
        Enter(Stage.Checking, new("Looking at the copy"), default);
        (int Percent, long Done, long All) at = default;
        Watch(() => (at.Percent / 100.0, null, at.All > 0 ? new($"{Say.Size(at.Done)} of {Say.Size(at.All)}") : default));
        try
        {
            var info = await Task.Run(() => new GameValidator().ValidateGameDumpAsync(path, new InlineProgress<ArchiveProgress>(p => at = (p.Percent, p.ProcessedBytes, p.TotalBytes)), token), token);
            if (token.IsCancellationRequested) { Enter(Stage.Choose); return; }
            if (!info.IsValid) { Fail(Troubles.Copy(info)); return; }
            if (Here.Linux && !Directory.Exists(path)) { Fail(new(new("On Linux the copy has to be a folder"), new("Extract the game first and choose the folder that has eboot.bin."), Remedy.Choose)); return; }
            Copy = info;
            Progress = 0;
            Enter(Stage.Found);
        }
        catch (OperationCanceledException) { Enter(Stage.Choose); }
        catch (Exception ex) { Fail(Troubles.Copy(new GameInfo { ValidationError = ex.Message })); }
    }

    /// <summary>"01.019.000" without the remark the checker adds.</summary>
    public static string Number(GameInfo info) => info.Version.Split(' ')[0];

    // ---------- The launcher's own files ----------

    /// <summary>Downloads them again when some are gone. The launcher closes, puts them in place and opens again.</summary>
    public async Task DownloadAsync()
    {
        if (Busy) return;
        var stop = _stop = new CancellationTokenSource();
        (Progress, Skip) = (0, null);
        Stop = (new("Cancel"), () => { stop.Cancel(); _s.Updates.Pause(); });
        Enter(Stage.Working, new("Downloading the files"));
        Watch(() => (_s.Updates.Part, null, _s.Updates.Downloading ? default : _s.Updates.Line));
        var ready = await _s.Updates.AgainAsync(stop.Token);
        if (stop.IsCancellationRequested && !ready) { Rest(); return; }
        if (ready) { Rest(); _s.Updates.Restart(); return; }
        Fail(new(new("Files of the launcher are missing"), _s.Updates.Problem.Empty ? new("GitHub did not answer. Check the connection and try again.") : _s.Updates.Problem, Remedy.Download));
    }

    // ---------- Preparing the game ----------

    public Task PrepareAsync() => Copy is { } copy
        ? BuildAsync(copy.Path, new("Preparing the game"), progress => _s.Installer.SetupAsync(copy.Path, progress), features =>
        {
            _s.Settings.GameDumpPath = copy.Path;
            _s.Settings.GameVersion = features.Version;
            _s.Settings.GameTitleId = features.TitleId;
            _s.Settings.FirstRunComplete = true;
#if !DEBUGSHOTS
            _ = Task.Run(() => InstallationManager.TryCreateDesktopLauncherShortcut(_s.Root));
#endif
        })
        : Task.CompletedTask;

    public Task RepairAsync(bool all)
    {
        if (Busy) return Task.CompletedTask;
        if (!GameSource.Exists(_s.Settings.GameDumpPath)) { Fail(Troubles.BeforePlay(_s) ?? new(new("Your copy of the game was not found"), new("Choose where it is now."), Remedy.Choose)); return Task.CompletedTask; }
        return BuildAsync(_s.Settings.GameDumpPath!, all ? new("Rebuilding the game") : new("Repairing the game"), async progress =>
        {
            void Percent(int p) => progress.Report((p, ""));
            _s.Installer.ProgressChanged += Percent;
            try { if (all) await _s.Installer.RebuildAsync(); else await _s.Installer.RepairAsync(); }
            finally { _s.Installer.ProgressChanged -= Percent; }
            return null!;
        }, _ => { });
    }

    private async Task BuildAsync(string dump, Say title, Func<IProgress<(int, string)>, Task<GameFeatures>> work, Action<GameFeatures> record)
    {
        if (Busy) return;
        if (Troubles.Gone(_s.Root) is { } gone) { Fail(gone); return; }
        Stop = Skip = null;
        Progress = 0;
        Enter(Stage.Working, title);
        var percent = 0;
        var since = Stopwatch.StartNew();
        // The conversion says nothing for about a minute: the progress keeps walking towards its end meanwhile.
        const double share = 0.36;
        Watch(() =>
        {
            var p = percent is >= 35 and < 80 ? 35 + 43 * (1 - Math.Exp(-since.Elapsed.TotalSeconds / 45)) : percent;
            return (Math.Max(Progress, p / 100 * share), null, percent switch
            {
                < 5 => new("Reading your copy"),
                < 15 => new("Linking its files"),
                < 35 => new("Opening the game's code"),
                < 80 => new("Turning it into a program for this PC"),
                _ => new("Adding the fixes"),
            });
        });
        try
        {
            _s.Save();
            await _s.CheckedAsync();
            if (_s.Game.IsGameRunning()) throw new InvalidOperationException("Astro Bot is currently running.");
            var features = await Task.Run(() => work(new InlineProgress<(int Percent, string Message)>(p => { if (p.Percent >= 35 && percent < 35) since.Restart(); percent = p.Percent; })));
            record(features);
            _s.Save();
            await _s.ReadInstallAsync();
        }
        catch (Exception ex)
        {
            Log.Write("setup: " + ex);
            await _s.ReadInstallAsync();
            Fail(Troubles.Setup(ex, _s));
            return;
        }
        await PassesAsync(share, false);
    }

    public async Task RemoveAsync()
    {
        if (Busy) return;
        Progress = 1;
        Enter(Stage.Working, new("Removing the prepared game"), new("Your copy and your progress stay."));
        Watch(() => (Math.Max(0, Progress - 0.02), null, Line));
        await _s.CheckedAsync();
        try { await Task.WhenAll(Task.Run(() => _s.Installer.UninstallAsync()), Task.Delay(900)); }
        catch (Exception ex) { Log.Write("remove: " + ex); Fail(Troubles.Setup(ex, _s)); return; }
        await DoneAsync();
    }

    /// <summary>The shaders by themselves, from Installation.</summary>
    public async Task ShadersAsync()
    {
        if (Busy) return;
        await PassesAsync(0, true);
    }

    private async Task PassesAsync(double from, bool asked)
    {
        Watch(() => (Progress, null, Line)); // the words of the task before end here
        Enter(Stage.Working, new("Preparing the shaders"), new("Seeing what is missing"));
        try
        {
            _s.Save();
            await _s.CheckedAsync();
            if (_s.Game.IsGameRunning()) { Fail(new(new("The game is still open"), new("Close it and try again."), Remedy.EndGame)); return; }
            var variables = await _s.Game.PreparationVariablesAsync(_s.Settings, _s.Pc);
            if (!ShaderPrep.CanPrepare(_s.RunHybrid, variables)) { await DoneAsync(); return; }
            var mode = ShaderPrep.EffectiveMode(ShaderPrep.ModeFromSetting(_s.Settings.ShaderPrepMode), variables);
            var (result, stopped) = await CompileAsync(_s.Game, variables, mode, asked, from, false);
            if (!stopped && result is not (ShaderPrep.Result.Done or ShaderPrep.Result.Cancelled) && asked) { Fail(Troubles.Shaders(result, Troubles.FreeSpace(_s) < 1L << 30)); return; }
        }
        catch (Exception ex)
        {
            Log.Write("shaders: " + ex);
            if (asked) { Fail(Troubles.Shaders(ShaderPrep.Result.Failed, Troubles.FreeSpace(_s) < 1L << 30)); return; }
        }
        await DoneAsync();
    }

    private async Task DoneAsync()
    {
        Rest();
        await _s.LoadAsync();
    }

    /// <summary>Runs the missing passes. The clock and the words come from the preparation itself.</summary>
    private async Task<(ShaderPrep.Result Result, bool Stopped)> CompileAsync(LauncherService game, Dictionary<string, string> variables, ShaderPrep.Mode mode, bool retry, double from, bool beforePlay)
    {
        var stop = _stop = new CancellationTokenSource();
        var left = false;
        var clock = Stopwatch.StartNew();
        var passes = await game.PendingShaderPassesAsync(variables, mode, retry);
        if (passes.Count == 0) return (ShaderPrep.Result.Done, false);
        var tracker = new ShaderPrepProgress(ShaderPrepProgress.WeightsFor(passes));
        Skip = beforePlay ? (new("Play now"), stop.Cancel) : null;
        Stop = beforePlay ? (new("Not now"), () => { left = true; stop.Cancel(); }) : (new("Continue later"), () => { left = true; stop.Cancel(); });
        Enter(Stage.Working, new("Preparing the shaders"));
        Watch(() =>
        {
            lock (tracker) return (Math.Max(Progress, from + (1 - from) * tracker.Fraction), tracker.Remaining(clock.Elapsed), Phase(tracker.Status));
        });
        var result = await game.PrepareShadersAsync(variables, null, stop.Token, tracker, () => clock.Elapsed, mode, retry);
        return (result, left);
    }

    internal static Say Phase(string status)
    {
        if (status.StartsWith("Compiling", StringComparison.Ordinal) && Count().Match(status) is { Success: true } a)
            return new($"Compiling shaders: {First(a)} of {Second(a)}");
        if (status.StartsWith("Building", StringComparison.Ordinal) && Count().Match(status) is { Success: true } b)
            return new($"Building effects: {First(b)} of {Second(b)}");
        if (status.StartsWith("Finishing", StringComparison.Ordinal)) return new("Finishing the ray tracing and saving");
        return status.StartsWith("Pass", StringComparison.Ordinal) ? new("Saving") : new("Starting the renderer");
    }

    private static long First(Match m) => long.Parse(m.Groups[1].Value);
    private static long Second(Match m) => long.Parse(m.Groups[2].Value);
    [GeneratedRegex(@"(\d+) of (\d+)")] private static partial Regex Count();

    // ---------- Playing ----------

    public async Task PlayAsync(bool sure = false)
    {
        if (Busy) return;
        if (!_s.Install.IsInstalled) { Choose(); return; }
        if (Troubles.BeforePlay(_s) is { } trouble) { Fail(trouble); return; }
        if (!sure && Troubles.Card(_s.Pc) is { } card)
        {
            Ask.Show(card.What, card.Then, [(new Say("All right"), null), (new Say("Try anyway"), () => _ = PlayAsync(true))]);
            return;
        }
        _ending = false;
        _s.Updates.Pause();
        _s.Save();
        Progress = 0;
        Enter(Stage.Opening, new("Opening the game"));
        var started = DateTime.UtcNow;
        LauncherService.PrepareBeforePlay = (game, variables, mode) => Dispatcher.UIThread.InvokeAsync(() => BeforePlayAsync(game, variables, mode));
        _s.Game.Started = () => Dispatcher.UIThread.Post(() => { if (Stage == Stage.Opening) DispatcherTimer.RunOnce(() => { if (Stage == Stage.Opening) Enter(Stage.Playing, new("The game is open")); }, TimeSpan.FromSeconds(2.5)); });
        try
        {
            await _s.CheckedAsync();
            var code = await Task.Run(() => _s.Game.LaunchGameAsync(_s.Settings, _s.Pc));
            if (code != 0 && !_ending) Fail(Troubles.Exit(_s, code, _s.Game.LastLaunchStartedUtc ?? started));
            else Rest();
        }
        catch (Exception ex)
        {
            if (_ending) Rest(); else Fail(Troubles.Start(ex, _s));
        }
        await _s.LoadAsync();
        if (!Busy) await _s.Updates.ResumeAsync();
    }

    private async Task<bool> BeforePlayAsync(LauncherService game, Dictionary<string, string> variables, ShaderPrep.Mode mode)
    {
        var stopped = false;
        try { (_, stopped) = await CompileAsync(game, variables, mode, false, 0, true); }
        catch (Exception ex) { Log.Write("shaders before playing: " + ex); }
        if (stopped) return false;
        Progress = 0;
        Enter(Stage.Opening, new("Opening the game"));
        return true;
    }

    /// <summary>Closes the game from here, for whoever cannot leave it (#628) or finds it frozen.</summary>
    public void AskEnd() => Ask.Open(new("Close the game?"), new("What was done since the last save is lost. The game saves when a level ends."),
        new("Close it"), End, new("Keep playing"));

    public async void End()
    {
        _ending = true;
        var alone = !Playing;
        try
        {
            await Task.Run(_s.Game.EndRunningGames);
            if (alone) { Rest(); await _s.LoadAsync(); }
        }
        catch (Exception ex) { _ending = false; Fail(Troubles.Start(ex, _s)); }
    }

#if DEBUGSHOTS
    /// <summary>Development only: shows a stage without doing its work.</summary>
    internal void Pretend(string stage, double at)
    {
        _tick.Stop();
        switch (stage)
        {
            case "choose": Rest(); Choose(); break;
            case "found": Copy = new GameInfo { IsValid = true, Path = "x", Version = at > 0 ? "01.007.000 (Known Buggy)" : "01.019.000", TitleId = "PPSA21567" }; Enter(Stage.Found); break;
            case "setup": Progress = at; Enter(Stage.Working, new("Preparing the game"), new("Turning it into a program for this PC")); Left = null; break;
            case "shaders":
                Skip = (new("Play now"), () => { }); Stop = (new("Not now"), () => { });
                Progress = at; Enter(Stage.Working, new("Preparing the shaders"), Phase("Building pipelines: 684 of 1242")); Left = TimeSpan.FromSeconds(70 * (1 - at)); break;
            case "opening": Enter(Stage.Opening, new("Opening the game")); break;
            case "playing": Enter(Stage.Playing, new("The game is open")); break;
            case "trouble":
                string[] logs = ["VK_ERROR_DEVICE_LOST", "could not reserve guest direct memory", "ErrorOutOfDeviceMemory", "param.json or param.sfo not found", "FATAL: guest assert"];
                Fail(Troubles.FromLog(logs[(int)at], null)! with { Technical = "321 (0x00000141): graphics pipeline 0x3f21" }); break;
            case "copy": Fail(Troubles.Copy(new GameInfo { ValidationError = "eboot.bin not found in x" })); break;
            default: Rest(); break;
        }
        Ticked?.Invoke();
    }
#endif
}
