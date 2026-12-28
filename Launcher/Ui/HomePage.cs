using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Astroport.Motion;
using Astroport.Text;

namespace Astroport.Ui;

/// <summary>Home: the name and Play, and in their place whatever the way to the game needs at that moment.</summary>
public sealed class HomePage : Panel, IPage
{
    private readonly Action<Room> _go;
    private StackPanel _now;
    private string _key = "";
    private Action _refresh = () => { };
    private Action? _tick;
    private Control? _first;
    public event Action<Lesson>? Teach { add { } remove { } }
    public Control Body => this;
    public IEnumerable<Control> Entrance => _now.Children;
    private static Session S => Session.Current;
    private static Journey J => Session.Current.Journey;

    public HomePage(Action<Room> go)
    {
        _go = go;
        _now = Stack();
        Children.Add(_now);
        Refresh();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        S.Changed += Refresh;
        J.Ticked += Tick;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        S.Changed -= Refresh;
        J.Ticked -= Tick;
    }

    private void Tick() => _tick?.Invoke();
    public void Arrive() => Dispatcher.UIThread.Post(() => _first?.Focus(), DispatcherPriority.Loaded);

    private void Refresh()
    {
        var key = J.Stage switch
        {
            Stage.Rest => S.Loaded && !S.Install.IsInstalled ? "empty" : "rest",
            Stage.Opening or Stage.Playing => "playing",
            Stage.Working or Stage.Checking => "work " + J.Title.English,
            Stage.Trouble => "trouble " + J.Trouble!.What.English,
            var other => other.ToString(),
        };
        if (key != _key)
        {
            var birth = _key.Length == 0;
            _key = key;
            var next = J.Stage switch
            {
                Stage.Choose => Choose(), Stage.Found => Found(), Stage.Trouble => Trouble(),
                Stage.Working or Stage.Checking => Work(), Stage.Opening or Stage.Playing => Playing(),
                _ => Rest(),
            };
            Swap(next, birth);
        }
        _refresh();
    }

    /// <summary>What was there leaves and what is needed now rises into its place.</summary>
    private void Swap(StackPanel next, bool birth)
    {
        var old = _now;
        _now = next;
        if (birth || !this.IsAttachedToVisualTree()) { Children.Clear(); Children.Add(next); return; }
        old.IsHitTestVisible = false;
        new Glide(1, 0.18, 1, v => old.Opacity = v).To(0, 0, () => Children.Remove(old));
        Children.Add(next);
        var index = 0;
        foreach (var part in next.Children)
        {
            var shift = new TranslateTransform();
            part.RenderTransform = shift;
            var one = part;
            new Glide(0, 0.5, 1, v => { one.Opacity = v; shift.Y = (1 - v) * 20; }).To(1, 0.10 + 0.045 * index++);
        }
        Arrive();
    }

    private static StackPanel Stack(params Control[] parts)
    {
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(18, 0, 0, 54) };
        stack.Children.AddRange(parts);
        return stack;
    }

    private static TextBlock Paragraph(string text, double top = 20)
    {
        var words = Look.Words(text.Replace("C++", "C\u2060+\u2060+"), 16.5, FontWeight.Medium, Look.Fill(Look.Cream, 0.86), true);
        words.LineHeight = 25;
        words.MaxWidth = 430;
        words.HorizontalAlignment = HorizontalAlignment.Left;
        words.Margin = new Thickness(2, top, 0, 0);
        return words;
    }

    private static TextBlock Small(string text, double top)
    {
        var words = Look.Words(text, 13.5, FontWeight.Medium, Look.Soft, true);
        words.MaxWidth = 430;
        words.HorizontalAlignment = HorizontalAlignment.Left;
        words.Margin = new Thickness(2, top, 0, 0);
        return words;
    }

    private static TextBlock Heading(string text, double size = 34)
    {
        var title = Look.Title(text, size);
        title.MaxWidth = 520;
        title.HorizontalAlignment = HorizontalAlignment.Left;
        return title;
    }

    private static StackPanel Buttons(double top, params Control?[] controls)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 24, Margin = new Thickness(0, top, 0, 0) };
        foreach (var control in controls) if (control is not null) line.Children.Add(control);
        return line;
    }

    private static Capsule Major(string words, Action act, double height = 54) { var b = new Capsule(words, true, height, height > 58 ? 19 : 16.5); b.Clicked += act; return b; }
    private static Capsule Second(string words, Action act) { var b = new Capsule(words, false, 54, 15.5); b.Clicked += act; return b; }
    private static TextLink Link(string words, Action act) { var b = new TextLink(words, 14.5); b.Clicked += act; return b; }

    // ---------- Ready to play ----------

    private StackPanel Rest()
    {
        var name = Look.Title("Astroport", 64, FontWeight.Bold);
        var second = Look.Title("Deluxe", 64);
        second.Foreground = Look.Fill(Look.Apricot);
        second.Margin = new Thickness(0, -6, 0, 0);
        var state = Paragraph("");
        var play = Major(new Say("Play"), () => _ = J.PlayAsync(), 62);
        var profile = Link("", () => _go(Room.Graphics));
        var last = Small("", 24);
        last.Foreground = Look.Faint;
        var notice = Link("", S.Updates.Act);
        var news = new TextLink(new Say($"New in {Desktop.Version}"), 13.5, Look.Soft);
        news.Clicked += () => { _go(Room.About); Shell.Current.Dive(About.News()); };
        var below = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22, Margin = new Thickness(2, 4, 0, 0), Children = { notice, news } };
        _first = play;
        _tick = null;
        _refresh = () =>
        {
            var used = Profiles.InUse(S);
            profile.Words = used is null ? new Say("Custom graphics") : new Say($"{used.Name} profile");
            var empty = S.Loaded && !S.Install.IsInstalled;
            profile.IsVisible = !empty;
            play.Words = empty ? new Say("Set up the game") : new Say("Play");
            state.Text = empty
                ? new Say("Your copy of the game still has to be prepared. It is done once and takes about three minutes.")
                : Picture(S.Settings) + (Say.Tongue.Tight ? "" : " ") + S.Shaders switch
                {
                    ShaderState.Missing => new Say("The shaders are prepared before starting: about two minutes, only once."),
                    ShaderState.Ready => new Say("Everything is ready."),
                    _ => "",
                };
            var saved = SaveShelf.Now(S);
            last.Text = empty || S.Settings.LastLaunched is not { } at ? "" : new Say($"Last played {Say.When(at)}.") + saved;
            last.IsVisible = last.Text.Length > 0;
            notice.IsVisible = !S.Updates.Notice.Empty;
            notice.Words = S.Updates.Notice;
            news.Words = S.Updates.Fresh ? new Say($"Updated to {Desktop.Version}: see what is new") : new Say($"New in {Desktop.Version}");
        };
        return Stack(name, second, state, Buttons(28, play, profile), last, below);
    }

    /// <summary>"3440 × 1440 with ray tracing and DLAA, up to 30 FPS."</summary>
    private static string Picture(AppSettings s)
    {
        s.ResolutionSize(out var w, out var h);
        var how = s.Upscale switch { 1 => s.DlssQuality == 3 ? "DLAA" : "DLSS", 2 => "FSR", 3 => "XeSS", _ => "" };
        var light = s.Lighting == 1;
        string[] fps = ["30", "35", "45", "50", "55", "60"];
        var limit = s.FrameGenMode != 0 || s.Fps >= fps.Length ? new Say("no FPS limit") : new Say($"up to {fps[s.Fps]}\u00a0FPS");
        if (s.FrameGenMode != 0) limit = new Say("frame generation");
        var with = light && how.Length > 0 ? new Say($" with ray tracing and {how}")
            : light ? new Say(" with ray tracing") : how.Length > 0 ? new Say($" with {how}") : default;
        string size = $"{w}\u00a0×\u00a0{h}", extra = with.Empty ? "" : with.ToString();
        return new Say($"{size}{extra}, {limit}.").ToString();
    }

    // ---------- The copy ----------

    private StackPanel Choose()
    {
        var folder = Major(new Say("Choose the folder"), async () => { if (await Pick(true) is { } path) J.Check(path); });
        var file = Second(new Say("Choose a file"), async () => { if (await Pick(false) is { } path) J.Check(path); });
        _first = folder;
        _refresh = () => { };
        _tick = null;
        var text = Paragraph(Here.Linux
            ? new Say("You need your own copy of Astro Bot for PlayStation 5, version 01.019 if possible: the folder of the extracted game, the one that has eboot.bin. You can also drag it here.")
            : new Say("You need your own copy of Astro Bot for PlayStation 5, version 01.019 if possible: the folder of the extracted game, the one that has eboot.bin, or a .zar file. You can also drag it here."), 18);
        var here = new StackPanel { Margin = new Thickness(0, 20, 0, 0), Spacing = 2, IsVisible = false };
        _ = Offer(here);
        return Stack(Heading(new Say("Where is the game?")), text, here, Here.Linux ? Buttons(26, folder) : Buttons(26, folder, file),
            Buttons(10, Link(new Say("Back"), J.Rest)));
    }

    /// <summary>The copies that are already in this PC, to choose with one click.</summary>
    private async Task Offer(StackPanel here)
    {
        var found = await Task.Run(() => Copies.Find(CancellationToken.None));
        if (found.Count == 0 || J.Stage != Stage.Choose) return;
        here.Children.Add(Small(new Say("Found in this PC"), 0));
        foreach (var path in found)
        {
            var link = new TextLink(path, 15, Look.Warm);
            link.Clicked += () => J.Check(path);
            here.Children.Add(link);
        }
        here.IsVisible = true;
        new Glide(0, 0.45, 1, v => here.Opacity = v).To(1);
        if (Hands.OnKeys) (here.Children[1] as Control)?.Focus();
    }

    private static async Task<string?> Pick(bool folder)
    {
        var storage = Shell.Current.StorageProvider;
        try
        {
            if (folder)
            {
                var chosen = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = new Say("The game's folder") });
                return chosen.Count > 0 ? chosen[0].TryGetLocalPath() : null;
            }
            string[] kinds = File.Exists(PackageReader.ToolPath(S.Root)) ? ["*.zar", .. GameSource.ImageExtensions.Select(e => "*" + e)] : ["*.zar"];
            var file = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = new Say("The game's file"), FileTypeFilter = [new FilePickerFileType(new Say("Copy of the game")) { Patterns = kinds }],
            });
            return file.Count > 0 ? file[0].TryGetLocalPath() : null;
        }
        catch (Exception ex) { Log.Write("choosing the copy: " + ex.Message); return null; }
    }

    private StackPanel Found()
    {
        var copy = J.Copy!;
        var version = Journey.Number(copy);
        var title = version.Length >= 6 ? "Astro Bot " + version[..6] : "Astro Bot";
        Say note = version == GameValidator.KnownBadVersion
            ? new("This version stops by itself while playing. It should be updated to 01.019 before going on.")
            : version.Length > 0 && version != GameFeatures.TestedVersion
                ? new("Everything here was tested with 01.019. With this one, what does not fit is turned off by itself.") : default;
        var disk = Path.GetPathRoot(Path.GetFullPath(S.Root)) ?? "";
        var text = Paragraph(new Say($"The copy is complete. It is only read, never changed. The game takes 4 GB in {disk}, where {Say.Size(Troubles.FreeSpace(S))} are free."), 16);
        var shaders = new Segments([new Say("Normal|shaders"), new Say("Advanced|shaders")], () => S.Settings.ShaderPrepMode, i => S.Change(s => s.ShaderPrepMode = i), 38, 14.5, 18) { Margin = new Thickness(0, 24, 0, 0) };
        var line = Small("", 10);
        var go = Major(new Say("Prepare"), () => _ = J.PrepareAsync());
        _first = go;
        _tick = null;
        _refresh = () =>
        {
            shaders.Refresh(true);
            line.Text = S.Settings.ShaderPrepMode == 1
                ? new Say("Shaders of every level: takes longer and uses more disk. Worth it on a slow processor.")
                : new Say("The shaders of almost everything you will see, in about two minutes. Recommended.");
        };
        var parts = new List<Control> { Heading(title), text };
        Say space = Troubles.FreeSpace(S) < 5L << 30 ? new("That is too little: about 5 GB are needed. Free up some space or move the launcher's folder to another disk.") : default;
        foreach (var said in new[] { space, note }.Where(n => !n.Empty)) { var warn = Small(said, 14); warn.Foreground = Look.Warm; parts.Add(warn); }
        if (!Here.Linux) parts.AddRange([shaders, line]);
        parts.AddRange([Buttons(28, go, Link(new Say("Choose another"), J.Choose))]);
        return Stack([.. parts]);
    }

    // ---------- Working ----------

    private StackPanel Work()
    {
        var percent = Look.Title("0 %", 64, FontWeight.Bold);
        var title = Heading(J.Title, 22);
        title.Margin = new Thickness(2, 6, 0, 0);
        var line = Paragraph("", 10);
        line.MinHeight = 25;
        var left = Small("", 4);
        left.MinHeight = 20;
        var actions = Buttons(24);
        (Say, Say) shown = ("?", default);
        void Actions()
        {
            var now = (J.Skip?.Word ?? default, J.Stop?.Word ?? default);
            if (now == shown) return;
            shown = now;
            actions.Children.Clear();
            _first = null;
            if (J.Skip is { } skip) actions.Children.Add(_first = Major(skip.Word, () => J.Skip?.Act()));
            if (J.Stop is { } stop) { var link = Link(stop.Word, () => J.Stop?.Act()); _first ??= link; actions.Children.Add(link); }
            actions.MinHeight = 54;
            Arrive();
        }
        _tick = () =>
        {
            percent.Text = $"{Math.Floor(J.Progress * 100):0} %";
            title.Text = J.Title;
            line.Text = J.Line;
            left.Text = J.Left is { } time ? Say.Remaining(time) : "";
        };
        _refresh = () => { Actions(); _tick(); };
        return Stack(percent, title, line, left, actions);
    }

    private StackPanel Playing()
    {
        var title = Heading(J.Title);
        var text = Paragraph("");
        var end = Link(new Say("Close the game"), J.AskEnd);
        var line = Buttons(16, end);
        _first = null;
        _tick = null;
        _refresh = () =>
        {
            title.Text = J.Title;
            text.Text = J.Stage == Stage.Opening ? new Say("The first picture takes a few seconds.")
                : new Say($"The launcher rests until it closes. {CentreKey()} opens the game's own menu, with the FPS, the cheats and the way out.");
        };
        return Stack(title, text, line);
    }

    private static string CentreKey() => S.Settings.ControlCentreKey is "Home" ? new Say("The Home key") : S.Settings.ControlCentreKey ?? "F9";

    // ---------- When something fails ----------

    private StackPanel Trouble()
    {
        var trouble = J.Trouble!;
        Capsule? main = trouble.Remedy switch
        {
            Remedy.Choose => Major(new Say("Choose the copy"), J.Choose),
            Remedy.Repair => Major(new Say("Repair"), () => _ = J.RepairAsync(false)),
            Remedy.Rebuild => Major(new Say("Rebuild"), () => _ = J.RepairAsync(true)),
            Remedy.Graphics => Major(new Say("Open Graphics"), () => { J.Rest(); _go(Room.Graphics); }),
            Remedy.Download => Major(new Say("Download again"), () => _ = J.DownloadAsync()),
            Remedy.EndGame => Major(new Say("Close the game"), J.End),
            Remedy.Again => Major(S.Install.IsInstalled ? new Say("Play again") : new Say("Try again"), () => _ = J.PlayAsync()),
            _ => null,
        };
        var back = main is null ? (Control)Major(new Say("All right"), J.Rest) : Second(new Say("Back to Home"), J.Rest);
        _first = main ?? back;
        _refresh = () => { };
        _tick = null;
        var parts = new List<Control> { Heading(trouble.What), Paragraph(trouble.Then, 16), Buttons(28, main, back) };
        if (trouble.Technical.Length > 0)
        {
            var report = Link(new Say("Save a report"), () => Records.Save(S));
            var code = Small(trouble.Technical.Length > 150 ? trouble.Technical[..150] + "…" : trouble.Technical, 0);
            code.Foreground = Look.Faint;
            code.FontSize = 12.5;
            parts.Add(Buttons(12, report));
            parts.Add(code);
        }
        return Stack([.. parts]);
    }
}
