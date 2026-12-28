using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Avalonia.Threading;

namespace Astroport;

public enum ShaderState { Unknown, Checking, Ready, Missing, Off }

/// <summary>What the launcher knows: the settings, this PC, the installation and what is running.</summary>
public sealed class Session
{
    public static Session Current { get; private set; } = null!;

    public string Root { get; }
    public AppSettings Settings { get; private set; } = new();
    public HardwareInfo Pc { get; internal set; } = new();
    public HdrDisplayInfo? Hdr { get; private set; }
    public InstallationState Install { get; private set; } = new();
    public ShaderState Shaders { get; private set; }
    public DateTime? ShadersAt { get; private set; }
    public bool Loaded { get; private set; }
    public bool Playing => Journey.Playing;
    /// <summary>What the installation takes and what is left on its disk.</summary>
    public (long Used, long Free)? Disk { get; private set; }
    /// <summary>The controllers connected now.</summary>
    public IReadOnlyList<ControllerInfo> Pads { get; private set; } = [];
    public Journey Journey { get; private set; } = null!;
    public Updates Updates { get; private set; } = null!;

    /// <summary>The settings this PC would get today: every "recommended" in the launcher is read from here.</summary>
    public AppSettings Best { get; private set; } = new();

    public SettingsManager Store { get; }
    public LauncherService Game { get; }
    public InstallationManager Installer { get; }

    /// <summary>Something the pages show has changed. Raised on the interface thread.</summary>
    public event Action? Changed;

    /// <summary>Made in Meet: a timer created before the window system starts would leave it without a message loop.</summary>
    private DispatcherTimer? _save;
    private readonly Task<(HardwareInfo Pc, HdrDisplayInfo? Hdr)> _hardware;
    private readonly bool _fresh;

    public Session(string root)
    {
        Current = this;
        Root = root;
        Store = new SettingsManager(root);
        Game = new LauncherService(root);
        Installer = new InstallationManager(root, Store);
        Settings = Store.Load();
        _fresh = Store.IsNew;
        _hardware = Task.Run(() => (new HardwareDetector().DetectHardware(), OperatingSystem.IsWindows() ? HdrDisplay.Primary() : null));
        Text.Say.Use(Text.Tongue.Find(Settings.LauncherLanguage));
    }

    internal void Raise() => Changed?.Invoke();

    /// <summary>The PC is read while the window opens, so the first picture already has the right words.</summary>
    public void Meet()
    {
        _save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _save.Tick += (_, _) => Save();
        Journey = new Journey(this);
        Updates = new Updates(this);
        (Pc, Hdr) = _hardware.GetAwaiter().GetResult();
        Pc.SelectGpu(Settings.Gpu);
        Best = Profiles.BestFor(this);
        if (_fresh || Settings.ApplyBestOnStart)
        {
            Settings.ApplyBestOnStart = false;
            Profiles.Recommended(this).Apply(Settings, this);
        }
        Settings.NormalizeResolution();
        Resolve();
        Settings.Sanitize(Pc.SupportsDlss, Pc.SupportsFrameGeneration, Pc.SupportsReflex, Pc.MaxFrameGenMultiplier,
            FsrFrameGenInstalled, Pc.SupportsXess);
    }

    public async Task LoadAsync()
    {
        await ReadInstallAsync();
        if (Here.Linux) (Fsr, Sinks) = await Task.Run(() => (LauncherService.FsrReady(Root, Settings.Gpu), LauncherService.Sinks()));
        Loaded = true;
        Changed?.Invoke();
        await CheckShadersAsync();
    }

    internal async Task ReadInstallAsync()
    {
        Install = await Task.Run(() => Installer.GetInstallationStateAsync());
        // A game already prepared in this folder, for example by the original launcher, is used as it is.
        if (Install.IsInstalled) Settings.FirstRunComplete = true;
        try { Disk = (Install.InstallSizeBytes, new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Root))!).AvailableFreeSpace); }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) { Disk = null; }
    }

    public async Task FindPadsAsync()
    {
        try { Pads = await Task.Run(() => new ControllerDetector().DetectControllers().Where(p => p.IsConnected).ToArray()); }
        catch (Exception ex) { Log.Write("controllers: " + ex.Message); }
        Changed?.Invoke();
    }

    public bool XessInstalled => _xess ??= LauncherService.XessFolder(Root) != null;
    private bool? _xess;
    public bool FsrFrameGenInstalled => _fsr ??= LauncherService.FsrFrameGenRuntimeAvailable(Root);
    private bool? _fsr;
    /// <summary>Which FSR this installation and this card have. On Windows all of them come in the renderer.</summary>
    public (bool Three, bool Four, bool Any) Fsr { get; private set; } = (true, true, true);
    /// <summary>The sound outputs, on Linux.</summary>
    public IReadOnlyList<(string Name, string Label)> Sinks { get; private set; } = [];
    public string RunHybrid => Path.Combine(Root, "Build", "RunHybrid");

    /// <summary>Every change of a setting passes here: applied, kept consistent, shown and saved.</summary>
    public void Change(Action<AppSettings> change)
    {
        change(Settings);
        Resolve();
        _save?.Stop();
        _save?.Start();
        Changed?.Invoke();
    }

    public void Save()
    {
        _save?.Stop();
        try { Store.Save(Settings); } catch (Exception ex) { Log.Write("settings not saved: " + ex.Message); }
    }

    /// <summary>"Automatic" choices follow the card and the resolution, and impossible pairs never reach the game.</summary>
    internal void Resolve() => Resolve(Settings);

    internal void Resolve(AppSettings s)
    {
        s.Ultrawide = AppSettings.GetAspectRatio(s.Size) != 16;
        if (s.UpscaleAuto) s.Upscale = HardwareDetector.RecommendUpscaler(Pc, s.Size, XessInstalled);
        if (s.FrameGenAuto)
        {
            var off = s.FrameGenMode == 0;
            s.FrameGenMode = s.Upscale == 1 && Pc.RtxSeries >= 40 ? 1 : 0;
            if (off && s.FrameGenMode != 0) s.FrameGenTarget = Pc.RtxSeries < 50 ? 2 : Pc.RefreshRate >= 120 ? 4 : Pc.RefreshRate >= 90 ? 3 : 2;
        }
        if (s.Upscale != 1) s.FrameGenMode = 0;
        if (s.FrameGenMode != 0) s.FsrFrameGen = false;
    }

    private Task _check = Task.CompletedTask;
    /// <summary>The first look at the shaders after an update also brings the game's executables up to date: closing waits for it.</summary>
    internal void Settle() { try { _check.Wait(TimeSpan.FromSeconds(60)); } catch (AggregateException) { } }
    /// <summary>For what changes the same files.</summary>
    internal async Task CheckedAsync() { try { await _check; } catch (Exception ex) { Log.Write("shader check: " + ex.Message); } }

    public async Task CheckShadersAsync()
    {
        // On Linux the renderer compiles them while the game opens.
        if (!Install.IsInstalled || Journey.Busy || Here.Linux) { Shaders = ShaderState.Unknown; Changed?.Invoke(); return; }
        Shaders = ShaderState.Checking;
        try
        {
            var check = Task.Run(async () =>
            {
                if (Game.IsGameRunning()) return (ShaderState.Unknown, null);
                var variables = await Game.PreparationVariablesAsync(Settings, Pc);
                if (!ShaderPrep.CanPrepare(RunHybrid, variables)) return (ShaderState.Off, null);
                var mode = ShaderPrep.EffectiveMode(ShaderPrep.ModeFromSetting(Settings.ShaderPrepMode), variables);
                var needed = ShaderPrep.Needed(RunHybrid, variables, Game.ReadLaunchEnvironment(variables), mode);
                return (needed ? ShaderState.Missing : ShaderState.Ready, (DateTime?)null);
            });
            _check = check;
            (Shaders, ShadersAt) = await check;
        }
        catch (Exception ex)
        {
            Log.Write("shader state unknown: " + ex.Message);
            Shaders = ShaderState.Unknown;
        }
        Changed?.Invoke();
    }
}

internal static class Log
{
    public static void Write(string line)
    {
        try
        {
            var folder = Path.Combine(Session.Current?.Root ?? AppPath.Directory, "Logs");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "astrohybrid-debug.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {line}\n");
        }
        catch { }
    }
}
