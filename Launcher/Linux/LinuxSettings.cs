using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using AstroHybrid.App.Services.Trophies;

namespace Astroport.Linux;

[JsonSerializable(typeof(LinuxSettings))]
internal sealed partial class LinuxJson : JsonSerializerContext;

/// <summary>
/// The settings as the original Linux launcher kept them, in ~/.config/astrohybrid/settings.json. They are read once, the first
/// time this launcher opens, and they are still what the game's arguments are made from.
/// </summary>
public sealed class LinuxSettings
{
    public string GamePath { get; set; } = "";
    public int Width { get; set; } = 1920;
    public int Height { get; set; } = 1080;
    public bool Fixed1080p { get; set; }
    public bool Fixed1368p { get; set; }
    public bool Fixed4K { get; set; }
    public int RenderScalePercent { get; set; } = 100;
    public int FpsLimit { get; set; } = 60;
    public bool Fullscreen { get; set; }
    /// <summary>Windowed size (WindowSizeOptions); 0, and a file without it, is Automatic.</summary>
    public int WindowSize { get; set; }
    public bool VSync { get; set; }
    public bool StrictVSync { get; set; }
    public string ControlCentreKey { get; set; } = "F9";
    public string ControlCentreButton { get; set; } = "guide";
    public bool Ultrawide { get; set; }
    public int GpuIndex { get; set; } = -1;
    public bool GameSpeed { get; set; } = true;
    public int GameSpeedPercent { get; set; } = 100;
    public bool PadMotion { get; set; } = true;
    /// <summary>"", "fsr3" or "fsr4"; "fsr" is the newest of the two that this PC can run.</summary>
    public string Fsr { get; set; } = "";
    public bool DirectAudio { get; set; } = true;
    public string AudioSink { get; set; } = "";
    public string ExtraEnv { get; set; } = "";

    // Graphics
    public string OverlayMode { get; set; } = "";
    public string PresentFilter { get; set; } = "bilinear";
    public int UltrawideSideFill { get; set; }
    public bool LowLatency { get; set; }

    // Controller
    public string ControllerPref { get; set; } = "auto";
    public int ControllerPrompts { get; set; }
    public int RumblePercent { get; set; } = 100;
    public bool RumbleSwitchBoost { get; set; }
    public bool TiltToggle { get; set; }
    public int TiltStrength { get; set; } = 100;
    public bool TiltInvertX { get; set; }
    public bool TiltInvertY { get; set; }
    public bool DsWirelessSpeaker { get; set; }
    public int DsSpeakerVolume { get; set; } = 100;
    public bool DsWirelessHaptics { get; set; }

    // Advanced
    public int Lighting { get; set; }
    public int Language { get; set; } = -1;
    public string Priority { get; set; } = "normal";
    public int CpPriority { get; set; }
    public bool HangWatchdog { get; set; }
    public bool ShaderCache { get; set; } = true;
    public bool DrawPrep { get; set; } = true;
    public bool SkipIntro { get; set; }
    public bool SkipToTitle { get; set; }

    // Gameplay cheats. Missing keys in an older settings file read as Off.
    public int CheatJumpHeight { get; set; }
    public int CheatInfiniteGlide { get; set; }
    public int CheatInfiniteHealth { get; set; }
    public int CheatMovementSpeed { get; set; }
    public int CheatCoinMultiplier { get; set; }
    public int CheatInfiniteAirJumps { get; set; }
    public int CheatNoClip { get; set; }
    public int CheatCoinMagnet { get; set; }
    public int CheatUnlockAllLevels { get; set; }
    public int CheatInfiniteTime { get; set; }
    public int CheatTimerMultiplier { get; set; } = 1;
    public int CheatOneHitKill { get; set; }

    // Trophies
    public bool TrophyNotifications { get; set; } = TrophyNotificationOptions.DefaultEnabled;
    public string TrophyNotificationPosition { get; set; } = TrophyNotificationOptions.DefaultPosition;
    public int TrophyNotificationDuration { get; set; } = TrophyNotificationOptions.DefaultDuration;
    public int TrophyNotificationSize { get; set; } = TrophyNotificationOptions.DefaultSize;
    public bool TrophyNotificationSound { get; set; } = TrophyNotificationOptions.DefaultSound;
    public int TrophyNotificationVolume { get; set; } = TrophyNotificationOptions.DefaultVolume;

    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "astrohybrid");
    /// <summary>Where this launcher keeps its settings: beside the ones of the original, which stay as they were.</summary>
    public static string NewFile => Path.Combine(Folder, "astroport.json");
    private static string OldFile => Path.Combine(Folder, "settings.json");
    /// <summary>One NAME=value per line, for whoever tries things that have no option.</summary>
    public static string ExtraFile => Path.Combine(Folder, "extra.env");

    /// <summary>The settings of the original launcher as this one keeps them, or null when there are none.</summary>
    public static AppSettings? Import()
    {
        try
        {
            if (!File.Exists(OldFile)) return null;
            var old = JsonSerializer.Deserialize(File.ReadAllText(OldFile), LinuxJson.Default.LinuxSettings);
            if (old is null) return null;
            if (old.ExtraEnv.Trim().Length > 0 && !File.Exists(ExtraFile)) File.WriteAllText(ExtraFile, old.ExtraEnv.Trim() + "\n");
            return old.ToApp();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private static readonly int[] Limits = [30, 35, 45, 50, 55, 60, 0];
    private static readonly string[] Overlays = ["", "fps", "compact", "full"];
    private static readonly string[] Pads = ["auto", "ps", "xbox", "switch", "generic"];

    private static int At<T>(T[] list, T value, int otherwise) => Array.IndexOf(list, value) is >= 0 and var i ? i : otherwise;

    /// <summary>The size this launcher lists that is closest to a saved one, of the same shape.</summary>
    internal static int SizeOf(int width, int height, bool wide)
    {
        var sizes = AppSettings.ResolutionPresets;
        var exact = Array.FindIndex(sizes, p => p.Width == width && p.Height == height);
        if (exact >= 0) return exact;
        if (width <= 0 || height <= 0) return AppSettings.DefaultResolutionIndex;
        var shape = !wide ? 16 : (double)width / height >= 3 ? 32 : 21;
        return Enumerable.Range(0, sizes.Length).Where(i => sizes[i].AspectRatio == shape && i != AppSettings.SixteenByTenIndex)
            .OrderBy(i => Math.Abs((long)sizes[i].Width * sizes[i].Height - (long)width * height)).First();
    }

    public AppSettings ToApp()
    {
        var s = new AppSettings
        {
            GameDumpPath = GamePath.Length > 0 ? GamePath : null, FirstRunComplete = GamePath.Length > 0,
            Size = SizeOf(Width, Height, Ultrawide), Ultrawide = Ultrawide, Fullscreen = Fullscreen, WindowSize = WindowSizeOptions.Normalize(WindowSize),
            Fixed1080p = Fixed1080p, Fixed1368p = Fixed1368p, Fixed4K = Fixed4K, RenderScalePercent = RenderScalePercent,
            Fps = At(Limits, FpsLimit, 5), VSync = VSync, StrictVSync = StrictVSync, Gpu = GpuIndex, LowLatency = LowLatency,
            Upscale = Fsr is "fsr3" or "fsr4" ? 2 : 0, UpscaleAuto = false, FsrVersion = Fsr == "fsr4" ? 1 : Fsr == "fsr3" ? 2 : 0,
            Overlay = At(Overlays, OverlayMode, 0), UltrawideSideFill = PresentationOptions.SideFillIndex(UltrawideSideFill),
            PresentFilter = At(PresentationOptions.FilterValues, PresentationOptions.Filter(PresentFilter), 0),
            Controller = At(Pads, ControllerPref, 0), ControllerPrompts = ControllerPrompts == 1 ? 1 : 0,
            ControlCentreKey = ControlCentreKey, ControlCentreButton = ControlCentreButton,
            RumblePercent = Math.Clamp(RumblePercent, 0, 200), Rumble = RumbleSetting.ToLegacyIndex(Math.Clamp(RumblePercent, 0, 200)), SwitchBoost = RumbleSwitchBoost,
            MotionControls = PadMotion, TiltToggle = TiltToggle, TiltStrength = TiltStrength, TiltInvertX = TiltInvertX, TiltInvertY = TiltInvertY,
            DualSenseSpeaker = DsWirelessSpeaker, DualSenseSpeakerVolume = DsSpeakerVolume,
            RealSpeed = GameSpeed, Speed = Math.Clamp((100 - GameSpeedPercent) / 5, 0, 5),
            Lighting = Lighting == 1 ? 1 : 0, Language = Language, Priority = Priority, CpPriority = CpPriority, HangWatchdog = HangWatchdog,
            ShaderCache = ShaderCache, DrawPrepTuning = DrawPrep, SkipIntro = SkipIntro, SkipToTitle = SkipToTitle,
            TrophyNotifications = TrophyNotifications, TrophyNotificationPosition = TrophyNotificationPosition, TrophyNotificationDuration = TrophyNotificationDuration,
            TrophyNotificationSize = TrophyNotificationSize, TrophyNotificationSound = TrophyNotificationSound, TrophyNotificationVolume = TrophyNotificationVolume,
            Linux = new LinuxExtras { DirectAudio = DirectAudio, AudioSink = AudioSink, WirelessHaptics = DsWirelessHaptics },
        };
        foreach (var (id, value) in Cheats()) s.SetCheat(id, CheatCatalog.Sanitize(id, value));
        return s;
    }

    public static LinuxSettings From(AppSettings s)
    {
        s.ResolutionSize(out var width, out var height);
        var extras = s.Linux ?? new LinuxExtras();
        return new LinuxSettings
        {
            GamePath = s.GameDumpPath ?? "", Width = width, Height = height, Ultrawide = AppSettings.GetAspectRatio(s.Size) != 16,
            Fullscreen = s.Fullscreen, WindowSize = s.WindowSize, Fixed1080p = s.Fixed1080p, Fixed1368p = s.Fixed1368p, Fixed4K = s.Fixed4K, RenderScalePercent = s.RenderScalePercent,
            FpsLimit = Limits[Math.Clamp(s.Fps, 0, Limits.Length - 1)], VSync = s.VSync, StrictVSync = s.StrictVSync, GpuIndex = s.Gpu, LowLatency = s.LowLatency,
            // Automatic takes the newest that is installed and that the card can run: LinuxGame knows which.
            Fsr = s.Upscale != 2 ? "" : s.FsrVersion switch { 1 => "fsr4", 2 => "fsr3", _ => "fsr" },
            OverlayMode = Overlays[Math.Clamp(s.Overlay, 0, 3)], UltrawideSideFill = s.UltrawideSideFill, PresentFilter = s.PresentFilterMode,
            ControllerPref = Pads[s.Controller is >= 0 and < 5 ? s.Controller : 0], ControllerPrompts = s.ControllerPrompts,
            ControlCentreKey = s.ControlCentreKey, ControlCentreButton = s.ControlCentreButton,
            RumblePercent = s.EffectiveRumblePercent, RumbleSwitchBoost = s.SwitchBoost,
            PadMotion = s.MotionControls, TiltToggle = s.TiltToggle, TiltStrength = s.TiltStrength, TiltInvertX = s.TiltInvertX, TiltInvertY = s.TiltInvertY,
            DsWirelessSpeaker = s.DualSenseSpeaker, DsSpeakerVolume = s.DualSenseSpeakerVolume, DsWirelessHaptics = extras.WirelessHaptics,
            GameSpeed = s.RealSpeed, GameSpeedPercent = 100 - 5 * Math.Clamp(s.Speed, 0, 5),
            Lighting = s.Lighting, Language = s.Language, Priority = s.Priority, CpPriority = s.CpPriority, HangWatchdog = s.HangWatchdog,
            ShaderCache = s.ShaderCache, DrawPrep = s.DrawPrepTuning, SkipIntro = s.SkipIntro, SkipToTitle = s.SkipToTitle,
            DirectAudio = extras.DirectAudio, AudioSink = extras.AudioSink,
            CheatJumpHeight = s.CheatJumpHeight, CheatInfiniteGlide = s.CheatInfiniteGlide, CheatInfiniteHealth = s.CheatInfiniteHealth, CheatMovementSpeed = s.CheatMovementSpeed,
            CheatCoinMultiplier = s.CheatCoinMultiplier, CheatInfiniteAirJumps = s.CheatInfiniteAirJumps, CheatNoClip = s.CheatNoClip, CheatCoinMagnet = s.CheatCoinMagnet,
            CheatUnlockAllLevels = s.CheatUnlockAllLevels, CheatInfiniteTime = s.CheatInfiniteTime, CheatTimerMultiplier = s.CheatTimerMultiplier, CheatOneHitKill = s.CheatOneHitKill,
            TrophyNotifications = s.TrophyNotifications, TrophyNotificationPosition = s.TrophyNotificationPosition, TrophyNotificationDuration = s.TrophyNotificationDuration,
            TrophyNotificationSize = s.TrophyNotificationSize, TrophyNotificationSound = s.TrophyNotificationSound, TrophyNotificationVolume = s.TrophyNotificationVolume,
        };
    }

    internal (CheatId Id, int Value)[] Cheats() =>
    [
        (CheatId.JumpHeight, CheatJumpHeight), (CheatId.InfiniteGlide, CheatInfiniteGlide), (CheatId.InfiniteHealth, CheatInfiniteHealth), (CheatId.MovementSpeed, CheatMovementSpeed),
        (CheatId.CoinMultiplier, CheatCoinMultiplier), (CheatId.InfiniteAirJumps, CheatInfiniteAirJumps), (CheatId.NoClip, CheatNoClip), (CheatId.CoinMagnet, CheatCoinMagnet),
        (CheatId.UnlockAllLevels, CheatUnlockAllLevels), (CheatId.InfiniteTime, CheatInfiniteTime), (CheatId.TimerMultiplier, CheatTimerMultiplier), (CheatId.OneHitKill, CheatOneHitKill),
    ];
}
