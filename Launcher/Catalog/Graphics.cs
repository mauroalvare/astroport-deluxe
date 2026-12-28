using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Astroport.Text;
using Astroport.Ui;

namespace Astroport;

public static partial class Options
{
    private static readonly Say Image = new("Picture");
    private static readonly Say Lighting = new("Lighting");
    private static readonly Say Motion = new("Smoothness");
    private static readonly Say Scenery = new("Scenery detail");

    private static readonly Say Lots = new("Changes them a lot");
    private static readonly Say Little = new("Barely changes them");

    private static readonly int[] SizeOrder = [9, 3, 2, 1, 0, 10, 8, 5, 4, 6, 7, AppSettings.SixteenByTenIndex];

    private static int[] Sizes(Session s) => SizeOrder.Where(i =>
        i != AppSettings.SixteenByTenIndex || i == s.Settings.Size || HardwareDetector.DisplayOffers(s.Pc, i)).ToArray();

    private static string SizeName(int size)
    {
        var preset = AppSettings.ResolutionPresets[size];
        return $"{preset.Width}\u00a0×\u00a0{preset.Height}";
    }

    private static Choice SizeChoice(Session s, int size)
    {
        var aspect = AppSettings.GetAspectRatio(size);
        Say line = size == AppSettings.SixteenByTenIndex ? new Say("16:10, with a thin bar above and below")
            : aspect == 21 ? new Say("21:9 ultrawide") : aspect == 32 ? new Say("32:9 ultrawide") : (Say)"16:9";
        if (HardwareDetector.ResolutionExceedsDisplay(s.Pc, size))
            line = new Say($"{line}. Larger than this screen");
        return new Choice(SizeName(size), line);
    }

    private static string UpscalerName(int value) => value switch { 1 => "NVIDIA DLSS", 2 => "AMD FSR", 3 => "Intel XeSS", _ => new Say("The game's own") };

    private static readonly (int Value, Say Name, Say Line)[] Dlss =
    [
        (3, new("DLAA"), new("Full resolution, nothing is enlarged. The sharpest and the heaviest.")),
        (0, new("Quality"), new("Very close to DLAA and noticeably lighter.")),
        (1, new("Balanced"), new("Some softness in motion, more frames.")),
        (2, new("Performance"), new("For 4K screens or cards with little headroom.")),
    ];

    /// <summary>Position in the saved list -> what the player reads. From nvsdk_ngx_defs.h of the DLSS SDK 310.9.16.</summary>
    private static readonly (int Value, Say Name, Say Line)[] Models =
    [
        (0, new("Automatic"), new("DLSS picks by quality: K in DLAA, Quality and Balanced, M in Performance.")),
        (4, "K", new("The best picture according to NVIDIA.")),
        (3, "J", new("Close to K. May leave less trail behind moving things, with more flicker.")),
        (6, "M", new("The one DLSS uses in Performance.")),
        (5, "L", new("The one DLSS uses in Ultra Performance.")),
    ];

    private static readonly (int Value, Say Name, Say Line)[] OldModels =
    [
        (1, "E", new("Old model NVIDIA no longer recommends.")),
        (2, "F", new("Old model NVIDIA no longer recommends.")),
    ];

    /// <summary>What each model takes of a frame, in milliseconds: DLAA at 3440 x 1440 on a GeForce RTX 5070 Ti, the same still
    /// scene, 28/12/2026. It was timed on the card itself, turning among the four in a single session.</summary>
    private static readonly Dictionary<int, double> ModelTime = new() { [4] = 1.0, [3] = 1.0, [6] = 3.1, [5] = 3.9 };

    private static IEnumerable<(int Value, Say Name, Say Line)> ModelsFor(Session s) =>
        Models.Concat(OldModels.Where(m => m.Value == s.Settings.DlssPreset))
            .Select(m => ModelTime.TryGetValue(m.Value, out var ms) ? (m.Value, m.Name, new Say($"{m.Line} It takes {ms:0.0} ms of each frame.")) : m);

    private const int FsrFrames = 100;
    private static readonly Say NoFsr = new("Its files are missing from this installation.");

    private static readonly Say NeedsRtx40 = new("Needs a GeForce RTX 40 or newer.");
    private static readonly Say NeedsDlss = new("Works only with NVIDIA DLSS as the upscaler.");

    private static IReadOnlyList<(int Value, Choice Choice)> FrameModes(Session s)
    {
        var list = new List<(int, Choice)> { (0, new Choice(new Say("Off|feature"), new Say("Every frame is drawn by the game."))) };
        var allowed = s.Pc.SupportsFrameGeneration || s.Settings.AllowRtx30FgOverride && s.Pc.SupportsDlss;
        string? closed = !allowed ? NeedsRtx40.ToString() : s.Settings.Upscale != 1 ? NeedsDlss.ToString() : null;
        var most = Math.Max(2, s.Pc.MaxFrameGenMultiplier);
        if (allowed)
        {
            if (most > 2) list.Add((1, new Choice(new Say("NVIDIA, dynamic"), new Say($"From 2x to {most}x, as needed to reach the target."), Closed: closed)));
            else list.Add((1, new Choice("NVIDIA 2x", new Say("One added frame, up to the target."), Closed: closed)));
            for (var m = 2; m <= most; m++)
                if (m > 2 || most > 2 || s.Settings.FrameGenMode == 2)
                    list.Add((m, new Choice(new Say($"NVIDIA, fixed {m}x"), new Say($"{m - 1} added for each real frame, always."), Closed: closed)));
        }
        else list.Add((1, new Choice("NVIDIA", "", Closed: closed)));
        list.Add((FsrFrames, new Choice("AMD FSR 2x", new Say("Works on any card and with any upscaler."),
            Closed: s.FsrFrameGenInstalled ? default : NoFsr)));
        return list;
    }

    private static readonly string[] Limits = ["30\u00a0FPS", "35\u00a0FPS", "45\u00a0FPS", "50\u00a0FPS", "55\u00a0FPS", "60\u00a0FPS"];

    public static readonly Option[] Graphics =
    [
        new()
        {
            Id = "resolution", Room = Room.Graphics, Group = Image, Kind = Kind.Picker,
            Name = new("Resolution"),
            Line = new("The size of the picture sent to the screen."),
            Detail = () => Here.Linux ? new("The one of your screen looks best. A smaller one gives more FPS and a softer picture.")
                : new("The one of your screen looks best. If you need more frames, lower the DLSS or FSR quality first: it costs less sharpness than a smaller resolution."),
            Fps = Lots, Picture = new("Sharper when higher"), Also = "size 4k 1440p 1080p ultrawide 21:9 32:9",
            Values = Sizes, Choices = s => Sizes(s).Select(i => SizeChoice(s, i)).ToArray(),
            Read = s => s.Size, Write = (s, v) => s.Size = (int)v,
        },
        new()
        {
            Id = "fullscreen", Room = Room.Graphics, Group = Image,
            Name = new("Full screen"),
            Line = new("Off, the game opens in a window."),
            Detail = () => new("Full screen gives the most even frames. In a window it is easier to switch to other programs. Alt + Enter changes it while you play."),
            Also = "window borderless", Read = s => s.Fullscreen ? 1 : 0, Write = (s, v) => s.Fullscreen = v > 0,
        },
        new()
        {
            Id = "window", Room = Room.Graphics, Group = Image, Kind = Kind.Picker,
            Name = new("Window size"),
            Line = new("The picture keeps its shape and fits inside."),
            Shown = s => !s.Settings.Fullscreen,
            Choices = s =>
            {
                s.Settings.ResolutionSize(out var w, out var h);
                return Enumerable.Range(0, WindowSizeOptions.Count).Select(i => new Choice(i == 0 ? new Say("Automatic") : WindowSizeOptions.Label(i, w, h).Replace(" x ", " × "))).ToArray();
            },
            Read = s => WindowSizeOptions.Normalize(s.WindowSize), Write = (s, v) => s.WindowSize = (int)v, Best = _ => 0,
        },
        new()
        {
            Id = "upscaler", Room = Room.Graphics, Group = Image, Kind = Kind.Picker,
            Name = new("Upscaling"),
            Line = new("Who turns the game's picture into your resolution."),
            Detail = () => Here.Linux ? new("The game draws fewer pixels and a technique rebuilds the rest. FSR works on every card.")
                : new("The game draws fewer pixels and a technique rebuilds the rest. DLSS gives the best result on GeForce RTX cards; FSR works on all of them, and XeSS is made for Intel Arc."),
            Fps = Lots, Picture = Here.Linux ? new("FSR is sharper than the game's own") : new("DLSS and XeSS are sharper than the game's own"), Also = "dlss fsr xess upscaler upscaling nvidia amd intel",
            Values = s => Here.Linux ? [2, 0] : new[] { -1 }.Concat(s.Pc.SupportsDlss ? [1] : Array.Empty<int>()).Append(2).Concat(s.Pc.SupportsXess && s.XessInstalled ? [3] : Array.Empty<int>()).Append(0).ToArray(),
            Choices = s =>
            {
                if (Here.Linux) return [new("AMD FSR", new Say("Works on every card."), Closed: s.Fsr.Any ? default : NoFsr), new(new Say("The game's own"), new Say("The softest picture."))];
                var auto = UpscalerName(HardwareDetector.RecommendUpscaler(s.Pc, s.Settings.Size, s.XessInstalled));
                var list = new List<Choice> { new(new Say("Automatic"), new Say($"The best for this card: {auto}.")) };
                if (s.Pc.SupportsDlss) list.Add(new("NVIDIA DLSS", new Say("The sharpest on GeForce RTX.")));
                list.Add(new("AMD FSR", new Say("Works on every card.")));
                if (s.Pc.SupportsXess && s.XessInstalled) list.Add(new("Intel XeSS", s.Pc.XessXmx ? new Say("Accelerated by this card.") : new Say("Its general version, for any brand.")));
                list.Add(new(new Say("The game's own"), new Say("The softest picture.")));
                return list;
            },
            Read = s => s.UpscaleAuto && !Here.Linux ? -1 : s.Upscale,
            Write = (s, v) => { s.UpscaleAuto = v < 0; if (v >= 0) s.Upscale = (int)v; },
            // The one Automatic would take is as good when it was chosen by hand.
            Best = s => Here.Linux || !s.Settings.UpscaleAuto && s.Settings.Upscale == s.Best.Upscale ? s.Best.Upscale : -1,
        },
        new()
        {
            Id = "dlss", Linux = false, Room = Room.Graphics, Group = Image, Kind = Kind.Picker,
            Name = new("DLSS quality"),
            Line = new("How much of the picture is drawn and how much is rebuilt."),
            Detail = () => new("The first thing to lower when you need more frames: from DLAA to Quality the difference is hard to see while playing."),
            Fps = Lots, Picture = new("Sharper towards DLAA"), Also = "dlaa quality performance",
            Shown = s => s.Settings.Upscale == 1 && s.Pc.SupportsDlss,
            Values = _ => Dlss.Select(d => d.Value).ToArray(), Choices = _ => Dlss.Select(d => new Choice(d.Name, d.Line)).ToArray(),
            Read = s => s.DlssQuality, Write = (s, v) => s.DlssQuality = (int)v,
            Clash = s => s.Settings.DlssQuality == 3 && s.Settings.Fixed1080p
                ? new Say("DLAA over a fixed 1080p picture looks softer than Quality: leave Internal resolution on Automatic.") : default,
        },
        new()
        {
            Id = "dlss-model", Linux = false, Room = Room.Graphics, Group = Image, Kind = Kind.Picker,
            Name = new("DLSS model"),
            Line = new("The neural network that rebuilds the picture."),
            LineNow = s => ModelsFor(s).FirstOrDefault(m => m.Value == s.Settings.DlssPreset).Line,
            Detail = () => new("NVIDIA ships several and Automatic already uses the right one for each quality. Try another only if something bothers you, such as a trail behind what moves. The times are from an RTX 5070 Ti at 3440 × 1440 and change with the card."),
            Fps = new("M and L lower them"), Picture = new("Small differences in motion"), Also = "preset k j l m transformer",
            Shown = s => s.Settings.Upscale == 1 && s.Pc.SupportsDlss,
            Values = s => ModelsFor(s).Select(m => m.Value).ToArray(),
            Choices = s => ModelsFor(s).Select(m => new Choice(m.Name, m.Line, m.Value == 0)).ToArray(),
            Read = s => s.DlssPreset, Write = (s, v) => s.DlssPreset = (int)v,
        },
        new()
        {
            Id = "fsr-version", Room = Room.Graphics, Group = Image, Kind = Kind.Picker,
            Name = new("FSR version"),
            Line = new("Automatic uses the newest your card can run."),
            Picture = new("FSR 4 is the sharpest"), Shown = s => s.Settings.Upscale == 2,
            Values = _ => Here.Linux ? [0, 1, 2] : [0, 1, 2, 3],
            Choices = s =>
            [
                new(new Say("Automatic|version or card")), new("FSR 4", new Say("Radeon RX 6000 or newer."), Closed: s.Fsr.Four ? default : NoFsr),
                new("FSR 3.1", new Say("Any card."), Closed: s.Fsr.Three ? default : NoFsr), .. Here.Linux ? Array.Empty<Choice>() : [new("FSR 2.3", new Say("Any card. The oldest."))],
            ],
            Read = s => s.FsrVersion, Write = (s, v) => s.FsrVersion = (int)v,
        },
        new()
        {
            Id = "fsr-sharpness", Linux = false, Room = Room.Graphics, Group = Image, Kind = Kind.Amount,
            Name = new("FSR sharpness"),
            Line = new("Emphasises edges. Too much leaves halos."),
            Fps = Little, Shown = s => s.Settings.Upscale == 2, Range = (0, 100, 5), Amount = v => $"{v:0} %",
            Read = s => PresentationOptions.ClampFsrSharpnessPercent(s.FsrSharpnessPercent), Write = (s, v) => s.FsrSharpnessPercent = (int)v,
        },
        new()
        {
            Id = "internal", Room = Room.Graphics, Group = Image, Kind = Kind.Picker,
            Name = new("Internal resolution"),
            Line = new("The size the scene is drawn at before it is enlarged."),
            Detail = () => new("Automatic lets the game raise and lower it by itself. A fixed size avoids those changes; a lower one helps cards that struggle."),
            Fps = Lots, Picture = new("Softer when lower"), Also = "render scale 1368p 1080p",
            Values = _ => [RenderProfiles.Dynamic, RenderProfiles.Fixed4K, RenderProfiles.Fixed1368p, RenderProfiles.Fixed1080p],
            Choices = _ =>
            [
                new(new Say("Automatic|version or card"), new Say("The game adjusts it.")),
                new(new Say("My own scale"), new Say("A share of the full size, chosen below.")),
                new(new Say("Fixed 1368p"), new Say("A step lower, always the same.")),
                new(new Say("Fixed 1080p"), new Say("The lightest.")),
            ],
            Read = s => RenderProfiles.Index(s.Fixed1080p, s.Fixed1368p, s.Fixed4K),
            Write = (s, v) => { s.Fixed1080p = (int)v == RenderProfiles.Fixed1080p; s.Fixed1368p = (int)v == RenderProfiles.Fixed1368p; s.Fixed4K = (int)v == RenderProfiles.Fixed4K; },
        },
        new()
        {
            Id = "scale", Room = Room.Graphics, Group = Image, Kind = Kind.Amount,
            Name = new("Scale"),
            Line = new("Share of the full size that is drawn."),
            LineNow = s =>
            {
                var aspect = AppSettings.GetAspectRatio(s.Settings.Size);
                var size = RenderResolutionPatcher.Scaled4KRenderSize(Math.Clamp(s.Settings.RenderScalePercent, 50, 100), aspect);
                return new($"The scene is drawn at {size.Width} × {size.Height}.");
            },
            Fps = Lots, Shown = s => s.Settings.Fixed4K, Range = (50, 100, 5), Amount = v => $"{v:0} %",
            Read = s => Math.Clamp(s.RenderScalePercent, 50, 100), Write = (s, v) => s.RenderScalePercent = (int)v,
        },
        new()
        {
            Id = "sides", Room = Room.Graphics, Group = Image, Kind = Kind.Segments,
            Name = new("Sides of 16:9 scenes"),
            Line = new("Some scenes were made for a narrower screen."),
            Detail = () => new("Automatic fills the sides when the scene allows it. Black always leaves the two bars."),
            Shown = s => AppSettings.GetAspectRatio(s.Settings.Size) != 16, Also = "bars ultrawide",
            Choices = _ => [new(new Say("Automatic")), new(new Say("Black"))],
            Read = s => PresentationOptions.SideFillIndex(s.UltrawideSideFill), Write = (s, v) => s.UltrawideSideFill = (int)v,
        },
        new()
        {
            Id = "hdr", Linux = false, Room = Room.Graphics, Group = Image, Kind = Kind.Segments,
            Name = "HDR",
            Line = new("Brighter lights and deeper darks on HDR screens."),
            Detail = () => new("Automatic turns it on when Windows is showing HDR on the game's screen. Calibrate it once so the game knows how bright your screen gets. RTX HDR of the NVIDIA App has to stay off for this game: it would convert the picture twice."),
            Picture = new("More contrast and range"), Also = "nits brightness oled",
            Values = _ => [HdrOptions.Off, HdrOptions.Automatic, HdrOptions.On],
            Choices = _ => [new(new Say("Off")), new(new Say("Automatic")), new(new Say("On"))],
            Read = s => HdrOptions.ClampMode(s.HdrMode), Write = (s, v) => s.HdrMode = (int)v,
            Clash = s => HdrOptions.ClampMode(s.Settings.HdrMode) == HdrOptions.On && s.Hdr?.HdrOn != true
                ? new Say("HDR is off in Windows for this screen: turn it on in Settings > System > Display.")
                : HdrTuning.Doubled(s) ? new Say("Windows Auto HDR is on for the game too, and the picture would be converted twice: turn it off in Settings > System > Display > Graphics.") : default,
        },
        new()
        {
            Id = "hdr-calibrate", Linux = false, Room = Room.Graphics, Group = Image, Kind = Kind.Action,
            Name = new("Calibrate HDR"),
            Line = new("Three quick screens to find how bright yours gets."),
            Button = new("Calibrate"), Do = s => HdrTuning.Start(s),
            Shown = s => HdrOptions.ClampMode(s.Settings.HdrMode) != HdrOptions.Off,
            Closed = s => s.Hdr?.HdrOn == true ? default : new Say("Needs HDR turned on in Windows."),
        },
        new()
        {
            Id = "hdr-white", Linux = false, Room = Room.Graphics, Group = Image, Kind = Kind.Amount,
            Name = new("Brightness of menus"),
            Line = new("Also of mid-tones. 300 is the game's own."),
            Shown = s => HdrOptions.ClampMode(s.Settings.HdrMode) != HdrOptions.Off, Range = (HdrOptions.MinPaperWhite, HdrOptions.MaxPaperWhite, 10), Amount = v => $"{v:0} nits",
            Read = s => HdrOptions.EffectivePaperWhite(s.HdrPaperWhite), Write = (s, v) => s.HdrPaperWhite = (int)v,
        },
        new()
        {
            Id = "gpu", Room = Room.Graphics, Group = Image, Kind = Kind.Picker,
            Name = new("Graphics card"),
            Line = new("Which one draws the game."),
            Detail = () => new("Automatic takes the most powerful one. Choose by hand only if the game starts on the wrong card."),
            Shown = s => s.Pc.Gpus.Count > 1, Also = "gpu nvidia amd intel",
            Values = s => Enumerable.Range(-1, s.Pc.Gpus.Count + 1).ToArray(),
            Choices = s => s.Pc.Gpus.Select(g => new Choice(CardName(g.Name), g.IsIntegrated ? new Say("Built into the processor.") : new Say("Dedicated card.")))
                .Prepend(new Choice(new Say("Automatic|version or card"), new Say("The most powerful one."))).ToArray(),
            Read = s => s.Gpu, Write = (s, v) => { s.Gpu = (int)v; Session.Current.Pc.SelectGpu((int)v); },
        },

        new()
        {
            Id = "lighting", Room = Room.Graphics, Group = Lighting, Kind = Kind.Segments,
            Name = new("Type of lighting"),
            Line = new("The original one uses ray tracing."),
            Detail = () => new("Ray tracing is the lighting the game was made with: softer shadows and light that bounces. The fast one looks very similar in most levels and leaves much more room for frames."),
            Fps = new("Fast gives many more"), Picture = new("Ray tracing is more faithful"), Also = "ray tracing rt rtx",
            Choices = _ => [new(new Say("Fast")), new(new Say("Ray tracing"))],
            Read = s => s.Lighting, Write = (s, v) => s.Lighting = (int)v,
        },

        new()
        {
            Id = "limit", Room = Room.Graphics, Group = Motion, Kind = Kind.Picker,
            Name = new("FPS limit"),
            Line = new("It starts at 30 and can be raised."),
            Detail = () => new("30 is not the most the game can do: it is what stays steady in 83 of the 85 levels measured. With an RTX 5070 Ti, ray tracing and DLAA at 3440 × 1440, 60 also holds in Hoover, Icebergs, Enemy Bird, Rotating and the map. Above 85, some jumps fall short."),
            Fps = new("Sets the ceiling"), Also = "fps cap 60 120 unlimited",
            Choices = _ => Limits.Select(l => new Choice(l)).Append(new Choice(new Say("No limit"))).ToArray(),
            Read = s => s.Fps, Write = (s, v) => s.Fps = (int)v,
            Closed = s => s.Settings.FrameGenMode != 0 ? new Say("NVIDIA frame generation sets it from its own target.") : default,
        },
        new()
        {
            Id = "frames", Linux = false, Room = Room.Graphics, Group = Motion, Kind = Kind.Picker,
            Name = new("Frame generation"),
            Line = new("Adds invented frames between the real ones."),
            Detail = () => new("Motion looks smoother, but the controls do not answer any faster and the score can shimmer in quick movements. It helps on 120 Hz screens or faster, with at least 45 real frames."),
            Fps = new("Doubles the ones you see, or more"), Picture = new("Small flaws in motion"), Also = "frame gen dlss-g fsr fg multi x2 x3 x4",
            Values = s => FrameModes(s).Select(m => m.Value).ToArray(), Choices = s => FrameModes(s).Select(m => m.Choice).ToArray(),
            Read = s => s.FrameGenMode != 0 ? s.FrameGenMode : s.FsrFrameGen ? FsrFrames : 0,
            Write = (s, v) => { s.FrameGenAuto = false; s.FsrFrameGen = (int)v == FsrFrames; s.FrameGenMode = (int)v == FsrFrames ? 0 : (int)v; },
        },
        new()
        {
            Id = "frames-target", Linux = false, Room = Room.Graphics, Group = Motion, Kind = Kind.Picker,
            Name = new("Target on screen"),
            Line = new("Counting real and added frames."),
            Detail = () => new("Keep it at or below the refresh rate of your screen: above it, motion gets uneven."),
            Shown = s => s.Settings.FrameGenMode != 0, Values = _ => [2, 3, 4, 5, 6, 1, 0],
            Choices = _ => [new("60 FPS"), new("90 FPS"), new("120 FPS"), new("144 FPS"), new("165 FPS"), new("50 FPS"), new(new Say("No target"), new Say("As fast as it can."))],
            Read = s => s.FrameGenTarget, Write = (s, v) => s.FrameGenTarget = (int)v,
            Best = s => s.Pc.RtxSeries >= 50 && s.Pc.RefreshRate >= 120 ? 4 : s.Pc.RtxSeries >= 50 && s.Pc.RefreshRate >= 90 ? 3 : 2,
        },
        new()
        {
            Id = "vsync", Room = Room.Graphics, Group = Motion, Kind = Kind.Segments,
            Name = "VSync",
            Line = new("Avoids the picture breaking in horizontal strips."),
            Detail = () => new("On keeps the picture whole without slowing the game. Strict waits for every refresh of the screen: the most even, with a little more delay. NVIDIA frame generation ignores it."),
            Also = "tearing vertical gsync freesync mailbox fifo",
            Choices = _ => [new(new Say("Off")), new(new Say("On")), new(new Say("Strict"))],
            Read = s => !s.VSync ? 0 : s.StrictVSync ? 2 : 1, Write = (s, v) => { s.VSync = v > 0; s.StrictVSync = v > 1; },
        },
        new()
        {
            Id = "reflex", Room = Room.Graphics, Group = Motion,
            Name = "NVIDIA Reflex",
            Line = new("The controls answer sooner."),
            Detail = () => new("It shortens the time between pressing a button and seeing it on the screen. NVIDIA frame generation always turns it on; with AMD's it does not run."),
            Fps = Little, Also = "latency input lag", Shown = s => s.Pc.SupportsReflex,
            Read = s => s.LowLatency ? 1 : 0, Write = (s, v) => s.LowLatency = v > 0,
            Clash = s => s.Settings.LowLatency && s.Settings.FsrFrameGen ? new Say("AMD frame generation is on, so Reflex stays off.") : default,
        },
        new()
        {
            Id = "overlay", Room = Room.Graphics, Group = Motion, Kind = Kind.Picker,
            Name = new("Performance on screen"),
            Line = new("F2 shows and hides it while you play."),
            Also = "fps counter overlay", Fps = Little,
            Choices = _ => [new(new Say("Off")), new(new Say("Only FPS")), new(new Say("Summary"), new Say("FPS, processor, card and memory.")), new(new Say("Everything"), new Say("With graphs and the time of each part."))],
            Read = s => s.Overlay, Write = (s, v) => s.Overlay = (int)v,
        },
    ];

    /// <summary>"NVIDIA GeForce RTX 5070 Ti" without the marks lawyers like.</summary>
    public static string CardName(string name) => name.Replace("(R)", "").Replace("(TM)", "").Replace("NVIDIA GeForce", "GeForce").Replace("  ", " ").Trim();
}
