using System.Diagnostics;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Astroport.Text;
using Astroport.Ui;
using Avalonia.Threading;

namespace Astroport;

/// <summary>
/// New versions of Astroport Deluxe. A new one is found when the launcher opens, comes down while the player does something
/// else, and is put in place when the launcher closes. The game never waits for it: playing pauses the download.
/// </summary>
public sealed class Updates
{
    private enum Step { Rest, Looking, Downloading, Unpacking }

    private readonly Session _s;
    private readonly UpdateService _service;
    private CancellationTokenSource? _pause;
    private UpdateInfo? _paused;
    private Step _step;
    private double _part;
    private bool _asked, _none;
    private DateTime _looked;
    private Say _problem;

    internal Updates(Session session)
    {
        _s = session;
#if DEBUGSHOTS
        _service = new UpdateService(session.Root, Ui.Probe.Feed());
#else
        _service = new UpdateService(session.Root);
#endif
        Waiting = UpdateService.Ready(session.Root);
    }

    /// <summary>How much of the download is here, 0 to 1, and what stopped it.</summary>
    public double Part => _part;
    public Say Problem => _problem;
    public bool Downloading => _step == Step.Downloading;

    public bool Managed => UpdateService.IsManagedByRecompLauncher();
    /// <summary>A version that can be downloaded.</summary>
    public UpdateInfo? New { get; private set; }
    /// <summary>The version already here, which is put in place when the launcher closes.</summary>
    public string? Waiting { get; private set; }
    /// <summary>True the first time a new version opens.</summary>
    public bool Fresh { get; private set; }

    /// <summary>Said on Home, and only when there is something to do.</summary>
    public Say Notice => Waiting is not null ? new("Restart to finish updating")
        : _step == Step.Rest && New is { } info ? new($"Version {info.Version} is available") : default;

    public Say Line => _step switch
    {
        Step.Looking => new("Looking…"),
        Step.Downloading => new($"Downloading: {_part * 100:0} %"),
        Step.Unpacking => new("Unpacking…"),
        _ when !_problem.Empty => _problem,
        _ when Waiting is { } version => s_failed ? new($"Version {version} is ready, but another program is using its files. It is tried again when the launcher closes.")
            : new($"Version {version} is ready. It is put in place when the launcher closes."),
        _ when New is { } info => new($"Version {info.Version} is available, {Say.Size(info.FileSize)}."),
        _ when _none => new($"You have {Desktop.Version}. Nothing else has been published yet."),
        _ => _asked ? new($"You have {Desktop.Version}, the latest.") : default,
    };

    public Say Word => _step != Step.Rest ? new("Wait") : Waiting is not null ? new("Restart") : New is not null ? new("Update") : new("Look");

    public void Act()
    {
        if (_step != Step.Rest) return;
        if (Waiting is not null) Restart(); else if (New is { } info) Offer(info); else _ = LookAsync(false);
    }

    private void Set(Step step) { _step = step; _s.Raise(); }

    // ---------- Finding ----------

    /// <summary>Quiet is the launcher's own look, which says nothing when it fails and is not repeated for some hours.</summary>
    public async Task LookAsync(bool quiet)
    {
        if (Managed || _step != Step.Rest) return;
        if (quiet && (!_s.Settings.AutoCheckUpdates || DateTime.UtcNow - _looked < TimeSpan.FromHours(3))) return;
        _problem = default;
        Set(Step.Looking);
        try
        {
            var skipped = _s.Settings.IgnoredUpdateVersion;
            var (found, published) = await Task.Run(() => _service.LookAsync(Desktop.Version));
            if (found is not null && (quiet && !Above(found, skipped) || !Above(found, Waiting))) found = null;
            New = found;
            _none = !published;
            _asked = true;
            _looked = DateTime.UtcNow;
            Set(Step.Rest);
            if (found is not null && _s.Settings.AutoCheckUpdates && _s.Settings.AutoInstallUpdates && Above(found, skipped) && !_s.Playing) await InstallAsync(found);
        }
        catch (Exception ex)
        {
            Log.Write("update check: " + ex.Message);
            if (!quiet) _problem = new("GitHub did not answer. Check the connection and try again.");
            Set(Step.Rest);
        }
    }

    private static bool Above(UpdateInfo info, string? version) => version is not { Length: > 0 } || info.IsNewerThan(version);

    public Task<List<UpdateInfo>> HistoryAsync() => Task.Run(_service.HistoryAsync);

    private void Offer(UpdateInfo info) =>
        Ask.Show(new($"Version {info.Version}"), Notes(info), [(new Say("Update"), () => _ = InstallAsync(info)), (new Say("Later"), default(Action)), (new Say("Skip this one"), () => Skip(info))]);

    /// <summary>The first lines of what the release says, without its marks.</summary>
    internal static Say Notes(UpdateInfo info)
    {
        var lines = info.ReleaseNotes.Split('\n').Select(l => l.Trim().TrimStart('#', '*', '-', ' ').Replace("**", "").Replace("`", "")).Where(l => l.Length > 0 && !l.StartsWith('|') && !l.StartsWith('<')).ToArray();
        var text = "";
        foreach (var line in lines) { if (text.Length + line.Length > 420) break; text += (text.Length > 0 ? "\n" : "") + line; }
        return text.Length > 0 ? (Say)text : new($"{Say.Size(info.FileSize)}. Your progress and your settings stay.");
    }

    private void Skip(UpdateInfo info)
    {
        New = null;
        _s.Change(s => s.IgnoredUpdateVersion = info.Version);
    }

    // ---------- Downloading ----------

    public async Task InstallAsync(UpdateInfo info)
    {
        if (_step != Step.Rest) return;
        _problem = default;
        // The package, its files and the ones they replace, which stay until the next start.
        var room = info.FileSize * 5;
        if (Troubles.FreeSpace(_s) < room)
        {
            _problem = new($"There is no space for version {info.Version}. Free up {Say.Size(room)} and try again.");
            _s.Raise();
            return;
        }
        _pause = new CancellationTokenSource();
        _paused = null;
        _part = 0;
        Set(Step.Downloading);
        try
        {
            var stop = _pause.Token;
            await Task.Run(() => _service.PrepareAsync(info, part => Dispatcher.UIThread.Post(() => { if (_step == Step.Rest) return; _part = part; Set(part >= 1 ? Step.Unpacking : Step.Downloading); }), stop));
            Waiting = info.Version;
            New = null;
            // Who goes back to an earlier version does not want the later one again by itself.
            if (!info.IsNewerThan(Desktop.Version)) _s.Change(s => s.IgnoredUpdateVersion = Desktop.Version);
            Log.Write($"version {info.Version} downloaded");
        }
        catch (OperationCanceledException) when (_pause.IsCancellationRequested) { New = _paused = info; }
        catch (Exception ex)
        {
            Log.Write("update download: " + ex);
            New = info;
            _problem = new("The download was cut short. Next time it goes on from there.");
        }
        Set(Step.Rest);
    }

    /// <summary>A version the player chose by hand: put in place as soon as it is here.</summary>
    internal async Task ReplaceAsync(UpdateInfo info)
    {
        await InstallAsync(info);
        if (Waiting == info.Version) Restart();
    }

    /// <summary>The version in use once more, because some of its files are gone. True when it is here, ready to be put in place.</summary>
    internal async Task<bool> AgainAsync(CancellationToken stop)
    {
        _part = 0;
        while (_step != Step.Rest) await Task.Delay(100, CancellationToken.None);
        if (Waiting is not null) return true; // a new one brings them too
        try
        {
            var list = await HistoryAsync();
            if (!stop.IsCancellationRequested && (list.FirstOrDefault(i => i.Version == Desktop.Version) ?? list.FirstOrDefault(i => i.IsNewerThan(Desktop.Version))) is { } info)
                await InstallAsync(info);
        }
        catch (Exception ex) { Log.Write("download again: " + ex.Message); }
        if (Waiting is null) New = _paused = null;
        return Waiting is not null;
    }

    /// <summary>The game needs the disk and the connection more.</summary>
    internal void Pause() { if (_step == Step.Downloading) _pause?.Cancel(); }

    internal Task ResumeAsync() => _paused is { } info ? InstallAsync(info) : LookAsync(true);

    // ---------- Putting it in place ----------

    private static bool s_failed, s_again;

    internal void Restart()
    {
        if (_s.Journey.Busy || _s.Game.IsGameRunning()) { Ask.Tell(new("Not yet"), new("Close the game first.")); return; }
        s_again = true;
        Shell.Current.Close();
    }

    /// <summary>
    /// Puts the waiting version in place, before the window opens or after it closes. True when the launcher has to be opened
    /// again: the new version is there, or the player pressed Restart.
    /// </summary>
    internal static bool Finish(string root, bool closing)
    {
        var again = s_again;
        if (UpdateService.IsManagedByRecompLauncher() || UpdateService.Ready(root) is not { } version) return again;
        // Everything was moved and only this note was left.
        if (version == Desktop.Version && UpdateService.Missing(root).Length == 0) { UpdateService.Forget(root); return again; }
        if (new LauncherService(root).IsGameRunning()) return again;
        _ = AppPath.Executable; // read now: later the file has another place
        var done = UpdateService.Apply(root, Desktop.Version, Log.Write);
        s_failed = !done;
        return closing ? again : done;
    }

    internal static void Reopen(string[] args) =>
        Process.Start(new ProcessStartInfo(AppPath.Executable, args) { UseShellExecute = false, WorkingDirectory = AppPath.Directory })?.Dispose();

    /// <summary>The first start of a new version says so and deletes what the one before left. Then the next one is looked for.</summary>
    internal async Task StartAsync()
    {
        Fresh = await Task.Run(() => UpdateService.Sweep(_s.Root)) is { } came && came != Desktop.Version;
        if (Fresh) _s.Raise();
        await LookAsync(true);
    }
}
