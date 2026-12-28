using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Astroport.Text;
using Astroport.Ui;

namespace Astroport;

public static partial class Options
{
    private static readonly Say Copy = new("Your copy of the game");
    private static readonly Say ShaderWord = new("Shaders");
    private static readonly Say Fixing = new("If something fails");
    private static readonly Say Versions = new("Versions of Astroport Deluxe");

    private static readonly Say FirstSet = new("The game has to be prepared first.");
    private static Say NeedsGame(Session s) => s.Journey.Busy ? s.Journey.Playing ? new("Close the game first.") : new("Wait until the current task ends.")
        : s.Loaded && !s.Install.IsInstalled ? FirstSet : default;
    private static Say Free(Session s) => s.Journey.Playing ? new("Close the game first.") : s.Journey.Busy ? new("Wait until the current task ends.") : default;

    public static readonly Option[] Installing =
    [
        new()
        {
            Id = "copy", Room = Room.Install, Group = Copy, Kind = Kind.Action,
            Name = new("Where it is"),
            Line = new("Nothing chosen yet."),
            LineNow = s => s.Settings.GameDumpPath is { Length: > 0 } path ? (Say)path : default,
            Detail = () => new("The launcher reads the game from here and never writes in it. If the folder changes its place or its name, choose it again: your progress is kept elsewhere."),
            Also = "dump folder path zar pkg disk", Button = new("Change"), Do = s => Shell.Current.Begin(s.Journey.Choose), Closed = Free,
        },
        new()
        {
            Id = "install-folder", Room = Room.Install, Group = Copy, Kind = Kind.Action,
            Name = new("Folder of the launcher"),
            Line = new("Your progress, the shaders and the prepared game."),
            LineNow = s => s.Disk is { } disk ? new Say($"It takes {Text.Say.Size(disk.Used)}. {Text.Say.Size(disk.Free)} free on the disk.") : default,
            Detail = () => new("To move it to another place, close the launcher, move the whole folder and press Repair here once."),
            Also = "space disk move", Button = new("Open"), Do = s => Desktop.Open(s.Root),
        },

        new()
        {
            Id = "shader-mode", Linux = false, Room = Room.Install, Group = ShaderWord, Kind = Kind.Segments,
            Name = new("Preparation"),
            Line = new("Done once, so the game does not stutter while you play."),
            Detail = () => new("Normal takes about two minutes and covers almost everything you will see. Advanced adds the rest of the levels: it takes longer, uses more disk and is worth it on a slow processor."),
            Also = "stutter compile cache", Fps = new("Fewer sudden drops"),
            Choices = _ => [new(new Say("Normal|shaders")), new(new Say("Advanced|shaders"))],
            Read = s => s.ShaderPrepMode, Write = (s, v) => s.ShaderPrepMode = (int)v,
        },
        new()
        {
            Id = "shader-now", Linux = false, Room = Room.Install, Group = ShaderWord, Kind = Kind.Action,
            Name = new("Prepare now"),
            Line = new("Otherwise it is done the next time you press Play."),
            LineNow = s => s.Shaders switch
            {
                ShaderState.Ready => new Say("Ready for these settings."),
                ShaderState.Checking => new Say("Checking…"),
                ShaderState.Missing => new Say("Some are missing for these settings."),
                ShaderState.Off => new Say("The shader cache is off, in Advanced."),
                _ => default,
            },
            Button = new("Prepare"), Do = s => Shell.Current.Begin(() => _ = s.Journey.ShadersAsync()),
            Closed = s => NeedsGame(s) is { Empty: false } no ? no : s.Shaders == ShaderState.Off ? new("The shader cache is off, in Advanced.") : default,
        },

        new()
        {
            Id = "repair", Room = Room.Install, Group = Fixing, Kind = Kind.Action,
            Name = new("Repair"),
            Line = new("Prepares the game again from your copy, in about a minute."),
            Detail = () => new("The first thing to try if the game does not open. It keeps your progress, your settings and the shaders."),
            Also = "fix", Button = new("Repair"), Do = s => Shell.Current.Begin(() => _ = s.Journey.RepairAsync(false)), Closed = NeedsGame,
        },
        new()
        {
            Id = "rebuild", Room = Room.Install, Group = Fixing, Kind = Kind.Action,
            Name = new("Start from scratch"),
            Line = Here.Linux ? new("Also deletes the shaders, which are made again while you play.") : new("Also deletes the shaders, which are prepared again."),
            Detail = () => new("For when Repair was not enough. It keeps your progress and your settings."),
            Also = "rebuild", Button = new("Rebuild"), Closed = NeedsGame,
            Do = s => Ask.Open(new("Rebuild the game?"),
                Here.Linux ? new("It is made again from your copy. Your progress and your settings stay.")
                    : new("The shaders are deleted and prepared again: about four minutes in all. Your progress and your settings stay."),
                new("Rebuild"), () => Shell.Current.Begin(() => _ = s.Journey.RepairAsync(true))),
        },
        new()
        {
            Id = "records", Room = Room.Install, Group = Fixing, Kind = Kind.Action,
            Name = new("Save a report"),
            Line = new("One file to attach when you ask for help."),
            Detail = () => new("It gathers what the launcher and the game wrote the last time. It has no game files, and your user name is taken out of the paths."),
            Also = "logs support zip", Button = new("Save"), Do = s => Records.Save(s),
        },
        new()
        {
            Id = "uninstall", Room = Room.Install, Group = Fixing, Kind = Kind.Action,
            Name = new("Remove the prepared game"),
            Line = new("Your copy and your progress are not touched."),
            Also = "uninstall delete", Button = new("Remove"), Closed = NeedsGame,
            Do = s => Ask.Open(new("Remove the prepared game?"),
                new("To play again you will have to prepare it, which takes a few minutes. Your copy, your progress and your settings stay where they are."),
                new("Remove"), () => Shell.Current.Begin(() => _ = s.Journey.RemoveAsync())),
        },

        new()
        {
            Id = "update", Room = Room.Install, Group = Versions, Kind = Kind.Action,
            Name = new("Update"),
            Line = new($"You have {Desktop.Version}."),
            LineNow = s => s.Updates.Line,
            Also = "update version", Button = new("Look"), ButtonNow = s => s.Updates.Word, Do = s => s.Updates.Act(),
            Closed = s => s.Updates.Managed ? new("RecompLauncher takes care of the updates.") : default,
        },
        new()
        {
            Id = "update-auto", Room = Room.Install, Group = Versions, Kind = Kind.Segments,
            Name = new("New versions"),
            Line = new("They are looked for when the launcher opens."),
            Detail = () => new("Installed by themselves, they come down while you do something else and are put in place when the launcher closes. They never interrupt the game, and your progress, your settings and the shaders stay."),
            Also = "automatic update auto",
            Choices = _ => [new(new Say("Do not look")), new(new Say("Tell me")), new(new Say("Install"))],
            Shown = s => !s.Updates.Managed, Read = s => !s.AutoCheckUpdates ? 0 : s.AutoInstallUpdates ? 2 : 1,
            Write = (s, v) => { s.AutoCheckUpdates = v > 0; if (v > 0) s.AutoInstallUpdates = v > 1; },
        },
        new()
        {
            Id = "versions", Room = Room.Install, Group = Versions, Kind = Kind.Action,
            Name = new("Earlier versions"),
            Line = new("Go back to another one if this fails."),
            Also = "history downgrade rollback", Button = new("See"), Shown = s => !s.Updates.Managed, Do = _ => VersionsPage.Open(),
        },
    ];
}
