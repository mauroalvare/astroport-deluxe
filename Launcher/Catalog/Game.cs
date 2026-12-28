using AstroHybrid.App.Models;
using AstroHybrid.App.Services.Trophies;
using Astroport.Text;
using Astroport.Ui;

namespace Astroport;

public static partial class Options
{
    private static readonly Say Opening = new("When it starts");
    private static readonly Say Tongues = new("Language");
    private static readonly Say Saves = new("Your progress");
    private static readonly Say Notices = new("Trophy notices");
    private static readonly Say Cheats = new("Cheats");

    /// <summary>The console's own list and order: the saved number is the position here.</summary>
    private static readonly Say[] Languages =
    [
        new("Japanese"), new("English (United States)"), new("French"), new("Spanish (Spain)"),
        new("German"), new("Italian"), new("Dutch"), new("Portuguese (Portugal)"),
        new("Russian"), new("Korean"), new("Chinese (traditional)"), new("Chinese (simplified)"),
        new("Finnish"), new("Swedish"), new("Danish"), new("Norwegian"), new("Polish"),
        new("Portuguese (Brazil)"), new("English (United Kingdom)"), new("Turkish"),
        new("Spanish (Latin America)"), new("Arabic"), new("French (Canada)"), new("Czech"),
        new("Hungarian"), new("Greek"), new("Romanian"), new("Thai"), new("Vietnamese"),
        new("Indonesian"), new("Ukrainian"),
    ];

    private static int[] LanguageOrder() => Enumerable.Range(0, Languages.Length).OrderBy(i => Finder.Plain(Languages[i])).Prepend(-1).ToArray();

    private static readonly int[] Speeds = [0, 1, 2, 3, 4, 5];

    private static bool Notes(Session s) => s.Settings.TrophyNotifications;

    private static readonly (CheatId Id, string Key, Say Name, Say Line)[] CheatWords =
    [
        (CheatId.InfiniteHealth, "health", new("Invincible"), new("Enemies cannot hurt you. Falls still count.")),
        (CheatId.OneHitKill, "one-hit", new("One hit is enough"), new("Enemies fall at once. Bosses keep their stages.")),
        (CheatId.InfiniteGlide, "glide", new("Endless hover"), new("Astro stays in the air while the button is held.")),
        (CheatId.InfiniteAirJumps, "air-jumps", new("Jump in mid-air"), new("Every press jumps again.")),
        (CheatId.JumpHeight, "jump", new("Higher jumps"), new("Gravity stays the same.")),
        (CheatId.MovementSpeed, "speed", new("Run faster"), new("On the ground and in the air. Enemies do not change.")),
        (CheatId.NoClip, "no-clip", new("Walk through walls"), new("Doors and obstacles too. The floor still holds.")),
        (CheatId.CoinMagnet, "magnet", new("Coin magnet"), new("Nearby coins come to you, each counted once.")),
        (CheatId.CoinMultiplier, "coins", new("More coins"), new("Multiplies the ones you pick up from now on.")),
        (CheatId.InfiniteTime, "time", new("No clock"), new("The timer of the time trials stops.")),
        (CheatId.TimerMultiplier, "more-time", new("Extra time"), new("For the time trials.")),
        (CheatId.UnlockAllLevels, "levels", new("Every level open"), new("Only while it is on; your progress is not changed. Needs a restart of the game.")),
    ];

    private static Say CheatClosed(Session s, CheatId id) => !s.Loaded || !s.Install.IsInstalled || CheatCatalog.IsSupported(id, s.Settings.GameTitleId, s.Settings.GameVersion) ? default
        : new("Not verified for this version of the game: it works with 01.019.");

    private static Say CheatWord(CheatId id, CheatChoice choice) => id == CheatId.TimerMultiplier && choice.Value == 1 ? new("Normal|time")
        : choice.Value == 0 ? new("Off|switch") : (Say)$"{choice.Saved.Replace('.', Text.Say.Tongue.Mark)}×";

    private static Option Cheat((CheatId Id, string Key, Say Name, Say Line) c)
    {
        var info = CheatCatalog.Get(c.Id);
        var toggle = info.Kind == CheatKind.Toggle;
        return new Option
        {
            Id = "cheat-" + c.Key, Room = Room.Game, Group = Cheats, Kind = toggle ? Kind.Switch : Kind.Picker, Name = c.Name, Line = c.Line,
            Detail = c.Id == CheatId.UnlockAllLevels ? null : () => new($"{c.Line} F10 also changes it while you play, only for that session."),
            Also = "cheat " + info.Label, Closed = s => CheatClosed(s, c.Id),
            Values = toggle ? null : _ => info.Choices.Select(x => x.Value).ToArray(),
            Choices = toggle ? null : _ => info.Choices.Select(x => new Choice(CheatWord(c.Id, x))).ToArray(),
            Read = s => s.GetCheat(c.Id), Write = (s, v) => s.SetCheat(c.Id, (int)v), Best = _ => CheatCatalog.OffValue(c.Id),
        };
    }

    public static readonly Option[] Game =
    [
        new()
        {
            Id = "start", Room = Room.Game, Group = Opening, Kind = Kind.Segments,
            Name = new("Go to"),
            Line = new("Where the game opens."),
            Detail = () => new("From the beginning shows the logos and the opening. Title goes straight to the menu where the save is chosen. Map skips both and continues the last save in the galaxy map."),
            Also = "skip intro title map",
            Choices = _ => [new(new Say("Beginning")), new(new Say("Title")), new(new Say("Map"))],
            Read = s => s.SkipIntro ? 2 : s.SkipToTitle ? 1 : 0, Write = (s, v) => { s.SkipIntro = v == 2; s.SkipToTitle = v == 1; },
        },
        new()
        {
            Id = "game-speed", Room = Room.Game, Group = Opening, Kind = Kind.Picker,
            Name = new("Speed of the game"),
            Line = new("Slower gives more time to react."),
            Detail = () => new("Everything in the level slows down together: Astro, the enemies and the platforms. It does not change the frames per second."),
            Also = "slow motion accessibility", Values = _ => Speeds,
            Choices = _ => [new("100 %"), new("95 %"), new("90 %"), new("85 %"), new("80 %"), new("75 %")],
            Read = s => s.Speed, Write = (s, v) => s.Speed = (int)v,
        },

        new()
        {
            Id = "language", Room = Room.Game, Group = Tongues, Kind = Kind.Picker,
            Name = new("Language of the game"),
            Line = new("Texts and voices, if your copy has them."),
            Also = "language english", Values = _ => LanguageOrder(),
            Choices = _ => LanguageOrder().Select(i => i < 0 ? new Choice(new Say("Automatic"), new Say("The language of the PC.")) : new Choice(Languages[i])).ToArray(),
            Read = s => s.Language, Write = (s, v) => s.Language = (int)v, Best = _ => -1,
        },
        new()
        {
            Id = "launcher-language", Room = Room.Game, Group = Tongues, Kind = Kind.Picker,
            Name = new("Language of the launcher"),
            Line = new("It changes at once."),
            Also = "language english",
            Choices = _ => [new(new Say("Automatic"), new Say($"The language of the PC: {Tongue.OfThePc.Name}.")), .. Tongue.All.Select(t => new Choice(t.Name))],
            Read = s => Array.FindIndex(Tongue.All, t => t.Code == s.LauncherLanguage) + 1, Best = _ => 0,
            Write = (s, v) => { s.LauncherLanguage = v > 0 ? Tongue.All[(int)v - 1].Code : ""; Text.Say.Use(Tongue.Find(s.LauncherLanguage)); },
        },

        new()
        {
            Id = "saves", Room = Room.Game, Group = Saves, Kind = Kind.Action,
            Name = new("Saved game"),
            Line = new("The game saves by itself. The launcher keeps the last five copies."),
            LineNow = s => SaveShelf.Now(s),
            Detail = () => new("A copy is made every time you press Play, before the game opens. From here you can go back to any of them, or keep one apart."),
            Also = "save backup restore", Button = new("Copies"), Do = _ => Shell.Current.Dive(SavesPage.Make()),
        },
        new()
        {
            Id = "trophies", Room = Room.Game, Group = Saves, Kind = Kind.Action,
            Name = new("Trophies"),
            Line = new("The ones you have and the ones left."),
            Detail = () => new("They are earned while you play and stay on this PC. They have nothing to do with a PlayStation account."),
            Also = "trophy platinum achievements", Button = new("See"), Do = _ => TrophiesPage.Open(),
            Closed = s => s.Loaded && !s.Install.IsInstalled ? new Say("The game has to be prepared first.") : default,
        },

        new()
        {
            Id = "notices", Room = Room.Game, Group = Notices,
            Name = new("Tell me when I earn one"),
            Line = new("A card slides in over the game."),
            Also = "trophy notification", Read = s => s.TrophyNotifications ? 1 : 0, Write = (s, v) => s.TrophyNotifications = v > 0,
        },
        new()
        {
            Id = "notice-place", Room = Room.Game, Group = Notices, Kind = Kind.Picker,
            Name = new("Place"), Line = new("In which corner it appears."), Shown = Notes,
            Choices = _ => [new(new Say("Top right")), new(new Say("Top left")), new(new Say("Top centre")),
                new(new Say("Bottom right")), new(new Say("Bottom left")), new(new Say("Bottom centre"))],
            Read = s => Position(TrophyNotificationOptions.PositionKeys, s.TrophyNotificationPosition), Write = (s, v) => s.TrophyNotificationPosition = TrophyNotificationOptions.PositionKeys[(int)v],
        },
        new()
        {
            Id = "notice-size", Room = Room.Game, Group = Notices, Kind = Kind.Segments,
            Name = new("Size"), Line = new("150 % reads well from a sofa."), Shown = Notes,
            Values = _ => TrophyNotificationOptions.Sizes, Choices = _ => TrophyNotificationOptions.Sizes.Select(v => new Choice($"{v} %")).ToArray(),
            Read = s => TrophyNotificationOptions.NormalizeSize(s.TrophyNotificationSize), Write = (s, v) => s.TrophyNotificationSize = (int)v,
        },
        new()
        {
            Id = "notice-time", Room = Room.Game, Group = Notices, Kind = Kind.Amount,
            Name = new("Time on screen"), Line = new("Then it leaves by itself."), Shown = Notes,
            Range = (TrophyNotificationOptions.MinDuration, TrophyNotificationOptions.MaxDuration, 1), Amount = v => $"{v:0} s",
            Read = s => TrophyNotificationOptions.NormalizeDuration(s.TrophyNotificationDuration), Write = (s, v) => s.TrophyNotificationDuration = (int)v,
        },
        new()
        {
            Id = "notice-volume", Room = Room.Game, Group = Notices, Kind = Kind.Amount,
            Name = new("Chime"), Line = new("0 % leaves it silent."), Shown = Notes, Also = "sound volume",
            Range = (0, 100, TrophyNotificationOptions.VolumeStep), Amount = v => $"{v:0} %",
            Read = s => s.TrophyNotificationSound ? TrophyNotificationOptions.NormalizeVolume(s.TrophyNotificationVolume) : 0,
            Write = (s, v) => { s.TrophyNotificationSound = v > 0; if (v > 0) s.TrophyNotificationVolume = (int)v; },
        },

        new()
        {
            Id = "notice-try", Room = Room.Game, Group = Notices, Kind = Kind.Action,
            Name = new("See one now"), Line = new("With the place, size, time and chime chosen above."), Shown = Notes, Also = "preview test",
            Button = new("Show"), Do = NoticePreview.Open,
        },

        .. CheatWords.Select(Cheat),
        new()
        {
            Id = "cheats-off", Room = Room.Game, Group = Cheats, Kind = Kind.Action,
            Name = new("Play clean"), Line = new("Turns every cheat off at once."),
            Button = new("Turn off"), Shown = s => CheatCatalog.All.Any(c => !CheatCatalog.IsOff(c.Id, s.Settings.GetCheat(c.Id))),
            Do = s => s.Change(v => { foreach (var cheat in CheatCatalog.All) v.SetCheat(cheat.Id, CheatCatalog.OffValue(cheat.Id)); }),
        },
    ];
}
