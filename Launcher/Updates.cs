using System.Net;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Astroport.Text;
using Astroport.Ui;
using Avalonia.Threading;

namespace Astroport;

/// <summary>New and earlier versions of Astroport Deluxe, told in one line and changed with one button.</summary>
public sealed class Updates
{
    private readonly Session _s;
    private readonly UpdateService _service;
    private UpdateState _state = new();
    private bool _asked, _quiet = true, _none;
    private Say _problem;

    internal Updates(Session session)
    {
        _s = session;
        _service = new UpdateService(session.Root, session.Store);
        _service.StateChanged += state => Dispatcher.UIThread.Post(() => { _state = state; _s.Raise(); });
    }

    public bool Managed => UpdateService.IsManagedByRecompLauncher();
    public bool Pending => _service.HasPendingUpdate;
    public UpdateInfo? New => _state.LatestUpdate;
    private bool Moving => _state.IsChecking || _state.IsDownloading || _state.IsInstalling;
    /// <summary>The files of the game are about to change: it is not the moment to open it.</summary>
    public bool Changing => Pending || Blocks(_state);
    internal static bool Blocks(UpdateState state) => state.IsDownloading || state.IsInstalling || state.IsReadyToRestart;

    /// <summary>Said on Home, and only when there is something to do.</summary>
    public Say Notice => Pending ? new("Restart to finish updating")
        : _state.IsDownloading || _state.IsInstalling ? Line
        : New is { } info ? new($"Version {info.Version} is available") : default;

    public Say Line
    {
        get
        {
            if (Pending) return new("Ready. The launcher restarts to finish.");
            if (_state.IsDownloading) return new($"Downloading: {_state.DownloadPercent:0} %");
            if (_state.IsInstalling) return new("Unpacking…");
            if (_state.IsChecking) return new("Looking…");
            if (!_problem.Empty) return _problem;
            if (New is { } info) return new($"Version {info.Version} is available, {Say.Size(info.FileSize)}.");
            if (_none) return new($"You have {Desktop.Version}. Nothing else has been published yet.");
            return _asked ? new($"You have {Desktop.Version}, the latest.") : default;
        }
    }

    public Say Word => Pending ? new("Restart") : Moving ? new("Wait") : New is not null ? new("Update") : new("Look");

    public void Act()
    {
        if (Pending) { Restart(); return; }
        if (Moving) return;
        if (New is { } info) Offer(info); else _ = LookAsync(false);
    }

    public async Task LookAsync(bool quiet)
    {
        if (Managed || Moving || quiet && !_s.Settings.AutoCheckUpdates) return;
        _quiet = quiet;
        _problem = default;
        var state = await _service.CheckForUpdatesAsync(!quiet);
        _asked = true;
        _none = false;
        if (state.ErrorMessage is { } error)
        {
            // Before the first release is public, GitHub answers that the page does not exist: that is not an error.
            _none = error.Contains("404") || error.Contains("no package for this platform");
            if (!_none && !_quiet) _problem = new("GitHub did not answer. Check the connection and try again.");
            Log.Write("update check: " + error);
        }
        _s.Raise();
    }

    private Say InTheWay() => _s.Journey.Busy || _s.Game.IsGameRunning() ? new("Close the game first.") : default;

    public void Offer(UpdateInfo info)
    {
        if (InTheWay() is { Empty: false } busy) { Ask.Tell(new("Not yet"), busy); return; }
        Ask.Show(new($"Version {info.Version}"), Notes(info), [(new Say("Update"), () => _ = InstallAsync(info)), (new Say("Later"), default(Action)), (new Say("Skip this one"), () => Skip(info))]);
    }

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
        _service.IgnoreVersion(info.Version);
        _state = new UpdateState { CurrentVersion = _state.CurrentVersion, IgnoredUpdate = info, IgnoredVersion = info.Version };
        _s.Raise();
    }

    public async Task InstallAsync(UpdateInfo info)
    {
        if (Moving) return;
        _problem = default;
        _s.Save();
        var done = await _service.DownloadUpdateAsync(info) && await _service.InstallUpdateAsync(info);
        if (!done)
        {
            var full = Troubles.FreeSpace(_s) < 2L << 30;
            _problem = full ? new("There is no space for the download. Free up 2 GB and try again.")
                : new("The download was cut short. Try again.");
            _state = new UpdateState { CurrentVersion = _state.CurrentVersion, LatestUpdate = info, UpdateAvailable = true };
        }
        _s.Raise();
    }

    public async void Restart()
    {
        if (InTheWay() is { Empty: false } busy) { Ask.Tell(new("Not yet"), busy); return; }
        _s.Save();
        try { await _service.RestartToApplyUpdateAsync(); }
        catch (Exception ex)
        {
            Log.Write("update restart: " + ex);
            Ask.Tell(new("The update could not be finished"), new("Download it again from Installation."));
        }
    }

    public Task<List<UpdateInfo>> HistoryAsync() => Task.Run(_service.GetReleaseHistoryAsync);
}
