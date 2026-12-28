using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Astroport.Text;

namespace Astroport;

/// <summary>A complete way to play: every graphics setting it touches, and how to know it is the one in use.</summary>
public sealed class Profile
{
    public required string Id { get; init; }
    public required Say Name { get; init; }
    public required Say Line { get; init; }
    public required Action<AppSettings, Session> Set { get; init; }
    public Func<Session, Say> Closed { get; init; } = _ => default;

    public void Apply(AppSettings s, Session session)
    {
        var fresh = new AppSettings();
        s.UpscaleAuto = true;
        s.DlssQuality = fresh.DlssQuality;
        s.DlssPreset = fresh.DlssPreset;
        s.Fixed1080p = s.Fixed1368p = s.Fixed4K = false;
        s.RenderScalePercent = fresh.RenderScalePercent;
        s.ModdedGraphics = [];
        s.FrameGenAuto = false;
        s.FrameGenMode = 0;
        s.FsrFrameGen = false;
        s.VSync = true;
        s.StrictVSync = false;
        s.Fullscreen = true;
        s.LowLatency = session.Pc.SupportsReflex;
        Set(s, session);
        session.Resolve(s);
    }

    public bool Matches(AppSettings s, Session session)
    {
        var mine = new AppSettings();
        Apply(mine, session);
        return mine.Lighting == s.Lighting && mine.Size == s.Size && mine.Upscale == s.Upscale && mine.DlssQuality == s.DlssQuality &&
               mine.DlssPreset == s.DlssPreset && mine.Fps == s.Fps && mine.FrameGenMode == s.FrameGenMode && mine.FsrFrameGen == s.FsrFrameGen &&
               !s.Fixed1080p && !s.Fixed1368p && !s.Fixed4K && (s.ModdedGraphics is null || s.ModdedGraphics.Values.All(v => v == 0));
    }
}

public static class Profiles
{
    private const int Fps30 = 0, Fps60 = 5;

    public static readonly Profile Quality = new()
    {
        Id = "quality",
        Name = new("Best quality"),
        Line = new("Ray-traced lighting and the sharpest picture, at a steady 30 FPS."),
        Set = (s, p) => { s.Size = Wide16(p.Pc); s.Lighting = 1; s.DlssQuality = 3; s.Fps = Fps30; },
    };

    public static readonly Profile Balanced = new()
    {
        Id = "balanced",
        Name = new("Balanced|profile"),
        Line = new("Faster lighting and up to 60 FPS, with a picture very close to the best."),
        Set = (s, p) => { s.Size = Wide16(p.Pc); s.Lighting = 0; s.DlssQuality = 0; s.Fps = Fps60; },
    };

    public static readonly Profile Performance = new()
    {
        Id = "performance",
        Name = new("Performance"),
        Line = new("The lightest: for cards with little headroom or for the steadiest 60 FPS."),
        Set = (s, p) =>
        {
            s.Size = Smaller(Wide16(p.Pc), p.Pc.SupportsDlss ? 1440 : 1080);
            s.Lighting = 0; s.DlssQuality = 2; s.Fps = Fps60;
        },
    };

    public static readonly Profile Ultrawide = new()
    {
        Id = "ultrawide",
        Name = new("Ultrawide"),
        Line = new("Best quality filling the whole ultrawide screen, without bars at the sides."),
        Closed = p => IsWide(p.Pc) ? default : new Say("Needs a 21:9 or 32:9 screen."),
        Set = (s, p) => { s.Size = HardwareDetector.RecommendResolution(p.Pc); s.Lighting = 1; s.DlssQuality = 3; s.Fps = Fps30; },
    };

    public static readonly Profile[] All = [Quality, Balanced, Performance, Ultrawide];

    public static bool IsWide(HardwareInfo pc) => AppSettings.GetAspectRatio(HardwareDetector.RecommendResolution(pc)) != 16;

    /// <summary>The one this PC gets: by generation and memory of the card, and by the shape of the screen.</summary>
    public static Profile Recommended(Session session)
    {
        var pc = session.Pc;
        var card = pc.SelectedGpu;
        var memory = card?.VramMb ?? 0;
        var strong = pc.RtxSeries >= 40 && memory >= 11000 || pc.RtxSeries == 30 && memory >= 11000;
        if (strong) return IsWide(pc) ? Ultrawide : Quality;
        if (pc.RtxSeries >= 20 || card?.Vendor == "AMD" && card.IsDiscrete && memory >= 11000) return Balanced;
        return Performance;
    }

    public static Profile? InUse(Session session) => All.FirstOrDefault(p => p.Closed(session).Empty && p.Matches(session.Settings, session));

    public static AppSettings BestFor(Session session)
    {
        var best = new AppSettings();
        Recommended(session).Apply(best, session);
        best.RumblePercent = 70;
        return best;
    }

    private static int Wide16(HardwareInfo pc)
    {
        var best = HardwareDetector.RecommendResolution(pc);
        var height = AppSettings.ResolutionPresets[best].Height;
        if (AppSettings.GetAspectRatio(best) == 16) return best;
        return Smaller(9, height);
    }

    /// <summary>The largest 16:9 size no taller than this.</summary>
    private static int Smaller(int size, int height)
    {
        int[] order = [9, 3, 2, 1, 0, 10];
        var limit = Math.Min(height, AppSettings.ResolutionPresets[size].Height);
        return order.First(i => AppSettings.ResolutionPresets[i].Height <= limit || i == 10);
    }
}
