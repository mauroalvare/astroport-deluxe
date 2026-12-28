using Astroport.Text;
using Astroport.Ui;

namespace Astroport;

public static partial class Options
{
    private static readonly Say This = new("This version");
    private static readonly Say People = new("Who made it");
    private static readonly Say Places = new("Links");

    public static readonly Option[] AboutThis =
    [
        new()
        {
            Id = "news", Room = Room.About, Group = This, Kind = Kind.Action,
            Name = new("What is new"), Line = new($"What {Desktop.Version} adds to AstroHybrid {Desktop.BasedOn}."),
            Also = "changelog", Button = new("Read"), Do = _ => Shell.Current.Dive(About.News()),
        },
        new()
        {
            Id = "issue", Room = Room.About, Group = This, Kind = Kind.Action,
            Name = new("Tell about a problem"), Line = new("On GitHub. Attach the report from Installation."),
            Also = "bug error report issue help", Button = new("Open"), Do = _ => Desktop.Open(Desktop.Home + "/issues"),
        },
        new()
        {
            Id = "credits", Room = Room.About, Group = People, Kind = Kind.Action,
            Name = new("Credits"), Line = new("The original project, the emulators and everyone who helped."),
            Also = "authors", Button = new("Read"), Do = _ => Shell.Current.Dive(About.Credits()),
        },
        new()
        {
            Id = "licences", Room = Room.About, Group = People, Kind = Kind.Action,
            Name = new("Licences"), Line = new("Of each part this is built with."),
            Also = "license gpl notice", Button = new("Read"), Do = _ => Shell.Current.Dive(About.Licences()),
        },
        new()
        {
            Id = "donate", Room = Room.About, Group = People, Kind = Kind.Action,
            Name = new("Support the original author"), Line = new("imnotsharingmyname made the port this one starts from."),
            Detail = () => new("The donation goes straight to the author of AstroHybrid. Astroport Deluxe does not ask for money."),
            Also = "donate ko-fi", Button = new("Ko-fi"), Do = _ => Desktop.Open(Desktop.Donate),
        },
        new()
        {
            Id = "home-page", Room = Room.About, Group = Places, Kind = Kind.Action,
            Name = "Astroport Deluxe", Line = new("Code, versions and questions."), Also = "github web page", Button = new("Open"), Do = _ => Desktop.Open(Desktop.Home),
        },
        new()
        {
            Id = "original", Room = Room.About, Group = Places, Kind = Kind.Action,
            Name = "AstroHybrid", Line = new("The original project."), Also = "github pcportastrobot", Button = new("Open"), Do = _ => Desktop.Open(Desktop.Original),
        },
    ];
}

/// <summary>The pages to read inside About.</summary>
public static class About
{
    private static readonly Say NotSony = new("Not affiliated with or endorsed by Sony Interactive Entertainment, Team ASOBI, NVIDIA, AMD, Intel or the original project.");

    public static Say Summary => new($"Version {Desktop.Version}, based on AstroHybrid {Desktop.BasedOn}. An unofficial port of Astro Bot for PC, made by players. {NotSony}");

    private static ReadPage Page(Say title, params (Say Heading, Say Text)[] parts) =>
        new(title, parts.Select(p => (p.Heading.ToString(), p.Text.ToString())), new Lesson("Astroport Deluxe", Summary));

    public static ReadPage News() => Page(new("What is new"),
        ("1.0.1", new("If a file of the launcher is missing, for example because an antivirus took it, the launcher says which one and downloads it again.")),
        ("1.0.0", new($"Compared with AstroHybrid {Desktop.BasedOn}. Measured with a Ryzen 7 9700X and an RTX 5070 Ti (3.2 GHz) at 3440 × 1440, with ray tracing, DLAA and no FPS limit.")),
        (new("Faster"), new("Sky Garden went from 53 to 61 FPS, Hoover from 63 to 89 and the galaxy map from 89 to 108. The lowest moments improved too: from 41 to 43 in Sky Garden.")),
        (new("Fewer stops"), new("The shaders are prepared once, in about two minutes, and arriving at Sky Garden stops for 1 second instead of 3.")),
        (new("A new launcher"), new("Made from scratch, in ten languages, with every option explained. It can be used with the mouse, the keyboard or a controller, and it can close the game.")),
        (new("Picture"), new("HDR with its own calibration, no black sides in 21:9 and 32:9, twelve new settings for the detail of the world, and no more lines at the edges or burnt light.")),
        (new("Steadier"), new("The volcano, the cannons and the ship work at any number of FPS. A save in progress no longer shows as empty on the title. Several crashes are gone.")),
        (new("Known problems"), new("Crash Site at night does not hold 30 FPS with DLAA at 3440 × 1440 on 16 GB cards: use DLSS Quality there. NVIDIA's frame generation ignores VSync. AMD and Intel cards could not be tested here.")));

    public static ReadPage Credits() => Page(new("Credits"),
        (new("The port"), new("Astroport Deluxe starts from AstroHybrid, by imnotsharingmyname and its contributors (github.com/imnotsharingmyname/pcportastrobot).")),
        (new("The engines"), new("AnyPS5 runs the code of the game and KytyPS5 draws it. Both are free software under the GPL-2.0.")),
        (new("Contributions in this version"), new(
            "LLMLevi: FSR, AMD frame generation and the shader cache. ODevStudio: program cache, pipelines and the DualSense speaker. Randomgamerw: physics fixes and the twelve settings for the detail of the world. saulob: four cheats. Majed-allababedi: Arabic text. xXJSONDeruloXx: a crash with many characters on screen. Xarishark: RecompLauncher. innateessence: level testing tools. GrimacingSoftly: fewer stutters.")),
        (new("Before this version"), new("mlmarcus (AMD frame generation, Switch motion), LeungZ9 (.zar files), GhostRuntime, faycal, Hammanek, Michaelunkai, danzig666, Craig, red-Geck0, moey424, Mücahit Püren, Zacharias Xenakis, WANG Kaixun, Ricardo, Lucas Sandim and Carl Quirion.")),
        (new("Astroport Deluxe"), new("mauroalvare, with the help of AI assistants for the code and the tests.")));

    public static ReadPage Licences() => Page(new("Licences"),
        (new("AnyPS5 and KytyPS5"), new("GPL-2.0. The exact source of this version, with every change, is linked in its release.")),
        ("AstroHybrid", new("Copyright © 2026 imnotsharingmyname. Its notice travels with this program, in the file NOTICE.")),
        (new("Launcher"), new("Avalonia, SkiaSharp and .NET (MIT), HarfBuzz (MIT), ANGLE (BSD). Fonts: Unbounded and Manrope (OFL 1.1).")),
        (new("In the game"), new("AMD FidelityFX SDK (MIT), ZstdSharp (MIT), ps5pkg, Intel XeSS and NVIDIA DLSS under their own terms. The full texts are in the folder licenses.")),
        (new("Marks"), new("Astro Bot and PlayStation are trademarks of Sony Interactive Entertainment. The game is not included: you need your own copy.")));
}
