using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Astroport.Text;
using Astroport.Ui;

namespace Astroport;

public static partial class Options
{
    private static readonly Say OldPicture = new("Picture");
    private static readonly Say Sound = new("Sound");
    private static readonly Say Invented = new("Frame generation");
    private static readonly Say ByHand = new("HDR by hand");
    private static readonly Say Machine = new("Processor and shaders");
    private static readonly Say Rules = new("Rules of the game");
    private static readonly Say Doctor = new("Diagnosis");

    private static bool HdrOn(Session s) => HdrOptions.ClampMode(s.Settings.HdrMode) != HdrOptions.Off;
    private static readonly double[] Blacks = [-1, 0, 0.005, 0.01, 0.02, 0.05, 0.1, 0.2, 0.5];
    private static readonly string[] Priorities = ["normal", "abovenormal", "high"];

    private static Say NvidiaFrames(Session s) => s.Settings.FrameGenMode >= 2 && s.Settings.FrameGenTarget == 0 ? default
        : new("Works with a fixed NVIDIA frame generation and no target.");

    public static readonly Option[] Advanced =
    [
        new()
        {
            Id = "dlss-old", Linux = false, Room = Room.Advanced, Group = OldPicture, Kind = Kind.Segments,
            Name = new("Old DLSS models"),
            Line = new("NVIDIA no longer recommends E and F."),
            Detail = () => new("They belong to the previous generation of DLSS: lighter, softer and with more trail behind moving things. The current ones are chosen in Graphics."),
            Also = "preset e f dlss model", Shown = s => s.Settings.Upscale == 1 && s.Pc.SupportsDlss,
            Choices = _ => [new(new Say("Not used")), new("E"), new("F")],
            Read = s => s.DlssPreset is 1 or 2 ? s.DlssPreset : 0, Write = (s, v) => s.DlssPreset = (int)v, Best = _ => 0,
        },
        new()
        {
            Id = "present-filter", Room = Room.Advanced, Group = OldPicture, Kind = Kind.Picker,
            Name = new("When the picture is shrunk"),
            Line = new("Only counts if the game draws larger than the screen."),
            Also = "downscaling filter bilinear area box",
            Choices = _ => [new(new Say("Smooth"), new Say("The usual one.")), new(new Say("Average by area"), new Say("Steadier fine lines.")), new(new Say("Simple average"), new Say("Between the other two."))],
            Read = s => PresentationOptions.FilterIndex(s.PresentFilter), Write = (s, v) => s.PresentFilter = PresentationOptions.FilterIndex((int)v),
        },
        new()
        {
            Id = "fsr-skip", Linux = false, Room = Room.Advanced, Group = OldPicture,
            Name = new("Rest FSR at full size"),
            Line = new("When there is nothing to enlarge, the game's own filter is used."),
            Fps = new("A few more"), Picture = new("Slightly softer"), Also = "fsr native bypass",
            Shown = s => s.Settings.Upscale == 2, Read = s => s.FsrSkip1To1 ? 1 : 0, Write = (s, v) => s.FsrSkip1To1 = v > 0,
        },
        new()
        {
            Id = "view-cache", Linux = false, Room = Room.Advanced, Group = OldPicture,
            Name = new("Reuse DLSS and XeSS images"),
            Line = new("Experimental. Saves a little work on each frame."),
            Fps = Little, Also = "cache image views", Shown = s => s.Settings.Upscale is 1 or 3, Read = s => s.UpscalerViewCache ? 1 : 0, Write = (s, v) => s.UpscalerViewCache = v > 0,
        },

        new()
        {
            Id = "fg-rtx30", Linux = false, Room = Room.Advanced, Group = Invented,
            Name = new("Try NVIDIA's on older cards"),
            Line = new("Needs an extra program made by others. NVIDIA does not support it."),
            Also = "rtx 20 30 override", Shown = s => s.Pc.SupportsDlss && !s.Pc.SupportsFrameGeneration, Read = s => s.AllowRtx30FgOverride ? 1 : 0, Write = (s, v) => s.AllowRtx30FgOverride = v > 0,
        },
        new()
        {
            Id = "fg-fit", Linux = false, Room = Room.Advanced, Group = Invented,
            Name = new("Fit to the screen"),
            Line = new("Experimental. Uses the largest multiple the screen can show."),
            Also = "dlssg display fit hz", Shown = s => s.Settings.FrameGenMode != 0, Closed = NvidiaFrames, Read = s => s.DlssgDisplayFit ? 1 : 0, Write = (s, v) => s.DlssgDisplayFit = v > 0,
        },
        new()
        {
            Id = "fg-cap", Linux = false, Room = Room.Advanced, Group = Invented,
            Name = new("Stay under the screen's Hz"),
            Line = new("Experimental. Avoids uneven motion on G-Sync screens."),
            Also = "dlssg cap refresh", Shown = s => s.Settings.FrameGenMode != 0, Closed = NvidiaFrames, Read = s => s.DlssgDisplayCap ? 1 : 0, Write = (s, v) => s.DlssgDisplayCap = v > 0,
        },

        new()
        {
            Id = "hdr-peak", Linux = false, Room = Room.Advanced, Group = ByHand, Kind = Kind.Amount,
            Name = new("Brightest point"),
            Line = new("In small areas, such as the Sun. The calibration sets it."),
            Also = "peak nits", Shown = HdrOn, Range = (350, HdrOptions.MaxPeak, 50), Amount = v => v < HdrOptions.MinPeak ? Auto : $"{v:0}",
            Read = s => s.HdrPeak < HdrOptions.MinPeak ? 350 : s.HdrPeak, Write = (s, v) => s.HdrPeak = v < HdrOptions.MinPeak ? 0 : (int)v, Best = _ => 350,
        },
        new()
        {
            Id = "hdr-full", Linux = false, Room = Room.Advanced, Group = ByHand, Kind = Kind.Amount,
            Name = new("Brightness of a white screen"),
            Line = new("Lower than the previous one on OLED screens."),
            Also = "full frame nits", Shown = HdrOn, Range = (75, 2000, 25), Amount = v => v < HdrOptions.MinFullFrame ? Auto : $"{v:0}",
            Read = s => s.HdrFullFrame < HdrOptions.MinFullFrame ? 75 : s.HdrFullFrame, Write = (s, v) => s.HdrFullFrame = v < HdrOptions.MinFullFrame ? 0 : (int)v, Best = _ => 75,
        },
        new()
        {
            Id = "hdr-black", Linux = false, Room = Room.Advanced, Group = ByHand, Kind = Kind.Picker,
            Name = new("Darkest point"),
            Line = new("Automatic asks the screen."),
            Also = "black level", Shown = HdrOn, Values = _ => Enumerable.Range(0, Blacks.Length).ToArray(),
            Choices = _ => Blacks.Select(b => new Choice(b < 0 ? Auto : b == 0 ? new Say("0, pure black") : Decimal(b, "0.###") + " nits")).ToArray(),
            Read = s => s.HdrBlack < 0 ? 0 : Array.IndexOf(Blacks, Blacks.Skip(1).OrderBy(b => Math.Abs(b - s.HdrBlack)).First()), Write = (s, v) => s.HdrBlack = Blacks[(int)v],
        },

        new()
        {
            Id = "direct-audio", Windows = false, Room = Room.Advanced, Group = Sound,
            Name = new("Straight to the output"),
            Line = new("Skips the programs that change the sound, such as JamesDSP, and their delay."),
            Also = "audio pipewire direct latency", Read = s => Extras(s).DirectAudio ? 1 : 0, Write = (s, v) => Extras(s).DirectAudio = v > 0,
        },
        new()
        {
            Id = "audio-sink", Windows = false, Room = Room.Advanced, Group = Sound, Kind = Kind.Picker,
            Name = new("Output"),
            Line = new("The speakers or headphones of the game."),
            Also = "audio sink speakers headphones", Shown = s => Extras(s.Settings).DirectAudio,
            Values = s => Enumerable.Range(0, Outputs(s).Count).ToArray(),
            Choices = s => Outputs(s).Select(o => new Choice(o.Name.Length == 0 ? new Say("The one of the desktop") : o.Label)).ToArray(),
            Read = s => Math.Max(0, Outputs(Session.Current).FindIndex(o => o.Name == Extras(s).AudioSink)), Write = (s, v) => Extras(s).AudioSink = Outputs(Session.Current)[(int)v].Name,
        },
        new()
        {
            Id = "priority", Room = Room.Advanced, Group = Machine, Kind = Kind.Segments,
            Name = new("Priority over other programs"),
            Line = new("High can slow down everything else."),
            Fps = new("Only with other programs open"), Also = "priority cpu",
            Choices = _ => [new(new Say("Normal")), new(new Say("Above")), new(new Say("High"))],
            Read = s => Position(Priorities, s.Priority), Write = (s, v) => s.Priority = Priorities[(int)v],
        },
        new()
        {
            Id = "cp-priority", Room = Room.Advanced, Group = Machine, Kind = Kind.Segments,
            Name = new("Priority of the thread that feeds the card"),
            Line = new("It is the busiest of the game."),
            Also = "command processor cp thread", Values = _ => [0, 1, 2],
            Choices = _ => [new(new Say("Normal")), new(new Say("Above")), new(new Say("Highest"))],
            Read = s => s.CpPriority, Write = (s, v) => s.CpPriority = (int)v,
        },
        new()
        {
            Id = "draw-prep", Linux = false, Room = Room.Advanced, Group = Machine,
            Name = new("Even out the threads that draw"),
            Line = new("Saves around 1.2 ms per frame when other programs are running."),
            Fps = new("Some more with a busy processor"), Also = "draw prep tuning cp spin", Read = s => s.DrawPrepTuning ? 1 : 0, Write = (s, v) => s.DrawPrepTuning = v > 0,
        },
        new()
        {
            Id = "draw-parallel", Windows = false, Room = Room.Advanced, Group = Machine,
            Name = new("Prepare the drawing in parallel"),
            Line = new("Turn it off only to find where a fault comes from."),
            Fps = new("Fewer when off"), Also = "draw prep threads", Read = s => s.DrawPrepTuning ? 1 : 0, Write = (s, v) => s.DrawPrepTuning = v > 0,
        },
        new()
        {
            Id = "staging", Linux = false, Room = Room.Advanced, Group = Machine, Kind = Kind.Segments,
            Name = new("Send data ahead of time"),
            Line = new("On can freeze the game on RTX 50 cards."),
            Also = "async vulkan staging submit", Values = _ => [-1, 0, 1],
            Choices = _ => [new(new Say("Automatic")), new(new Say("Off")), new(new Say("On"))],
            Read = s => s.AsyncVulkanStaging is { } on ? on ? 1 : 0 : -1, Write = (s, v) => s.AsyncVulkanStaging = v < 0 ? null : v > 0,
        },
        new()
        {
            Id = "shader-cache", Room = Room.Advanced, Group = Machine,
            Name = new("Keep the shaders on disk"),
            Line = new("Without it, the game stutters every time something new appears."),
            Fps = new("Far fewer drops when on"), Also = "cache", Read = s => s.ShaderCache ? 1 : 0, Write = (s, v) => s.ShaderCache = v > 0,
        },

        new()
        {
            Id = "physics", Linux = false, Room = Room.Advanced, Group = Rules,
            Name = new("Physics fixes"),
            Line = new("Everything behaves the same at any number of FPS."),
            Detail = () => new("The game was made to run at 60 FPS. Without these fixes, at 30 some objects do not move as they should and a few places cannot be passed. The scenery detail in Graphics also needs them."),
            Also = "physics havok", Read = s => s.PhysicsFixes ? 1 : 0, Write = (s, v) => s.PhysicsFixes = v > 0,
        },
        new()
        {
            Id = "real-speed", Room = Room.Advanced, Group = Rules,
            Name = new("Keep the real speed"),
            Line = new("Off, the game slows down when the FPS drop."),
            Also = "game speed", Read = s => s.RealSpeed ? 1 : 0, Write = (s, v) => s.RealSpeed = v > 0,
        },

        new()
        {
            Id = "stutter", Linux = false, Room = Room.Advanced, Group = Doctor, Kind = Kind.Action,
            Name = new("Look for causes of stutter"),
            Line = new("Checks whether another open program could be getting in the way."),
            Also = "stutter hitch wallpaper overlay discord", Button = new("Check"), Do = _ => Records.Stutter(),
        },
        new()
        {
            Id = "watchdog", Room = Room.Advanced, Group = Doctor,
            Name = new("Record freezes"),
            Line = new("Turn it on only to report one: it takes around 1.8 ms per frame."),
            Fps = new("Fewer while on"), Also = "hang watchdog freeze crash", Read = s => s.HangWatchdog ? 1 : 0, Write = (s, v) => s.HangWatchdog = v > 0,
        },
        new()
        {
            Id = "own-variables", Windows = false, Room = Room.Advanced, Group = Doctor, Kind = Kind.Action,
            Name = new("Variables of your own"),
            Line = new("A file with one per line, to try what has no option."),
            Also = "environment env kyty anyps5", Button = new("Open"), Do = _ => OpenVariables(),
        },
        new()
        {
            Id = "log-folder", Room = Room.Advanced, Group = Doctor, Kind = Kind.Action,
            Name = new("Record files"),
            Line = new("What the launcher and the game write down while they work."),
            Also = "logs folder", Button = new("Open"), Do = s => Desktop.Open(Path.Combine(s.Root, "Logs")),
        },
    ];

    private static readonly Say Auto = new("Automatic");

    /// <summary>The outputs of this PC, the desktop's own first. One that was saved and is not connected stays in the list.</summary>
    private static List<(string Name, string Label)> Outputs(Session s)
    {
        var list = new List<(string Name, string Label)> { ("", "") };
        list.AddRange(s.Sinks);
        var saved = Extras(s.Settings).AudioSink;
        if (!list.Any(o => o.Name == saved)) list.Add((saved, saved));
        return list;
    }

    private static void OpenVariables()
    {
#if !WINDOWS
        var file = Linux.LinuxSettings.ExtraFile;
        if (!File.Exists(file))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "# One NAME=value per line. The game gets them after everything the launcher sets.\n");
        }
        Desktop.Open(file);
#endif
    }
}
