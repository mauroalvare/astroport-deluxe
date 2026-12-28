using System.Text;
using System.Text.RegularExpressions;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Astroport.Text;

namespace Astroport;

/// <summary>The one thing that usually solves a problem, offered as a button.</summary>
public enum Remedy { None, Choose, Repair, Rebuild, Graphics, EndGame, Again, Download }

/// <summary>What went wrong, in the player's words, and what to do. Technical keeps the original text for a report.</summary>
public sealed record Trouble(Say What, Say Then, Remedy Remedy = Remedy.None, string Technical = "");

internal static partial class Troubles
{
    private static readonly Say Report = new("If it happens again, save a report in Installation and attach it when you describe it.");

    // ---------- Before playing ----------

    public static Trouble? BeforePlay(Session s)
    {
        if (OperatingSystem.IsWindows() && GameSetup.DescribeTooLongGameFilePath(s.Root) is { } deep)
            return new(new("The launcher's folder is too deep"),
                new("Windows does not let the game open paths this long. Close the launcher and move its whole folder to a shorter place, such as C:\\Games."), Technical: deep);
        if (Gone(s.Root) is { } gone) return gone;
        string? broken;
        try { broken = GameSetup.DescribeBrokenGameLink(s.RunHybrid); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; } // the check failing is not a reason to stop
        if (broken is null) return null;
        return GameSource.Exists(s.Settings.GameDumpPath)
            ? new(new("The game's files are not where they were"),
                new("Repair puts them in place again. It takes about a minute and keeps your progress."), Remedy.Repair, broken)
            : new(new("Your copy of the game was not found"),
                new($"It was in {s.Settings.GameDumpPath}. If it is on a disk that is not connected, connect it and press Play again. If it was moved, choose its new place."), Remedy.Choose, broken);
    }

    /// <summary>The launcher's own files, as they came in the download.</summary>
    public static Trouble? Gone(string root)
    {
        if (!OperatingSystem.IsWindows() || UpdateService.Missing(root) is not { Length: > 0 } missing) return null;
        var names = string.Join(", ", missing.Take(3).Select(Path.GetFileName)) + (missing.Length > 3 ? "…" : "");
        Say what = new("Files of the launcher are missing");
        return UpdateService.IsManagedByRecompLauncher()
            ? new(what, new($"{names} is not there; the antivirus may have taken it. Allow the launcher's folder and extract the whole download again over it."), Technical: string.Join(", ", missing))
            : new(what, new($"Not there: {names}. An antivirus may have taken them: allow the launcher's folder first, then download them again. Your progress and settings stay."), Remedy.Download, string.Join(", ", missing));
    }

    public static Trouble? Card(HardwareInfo pc)
    {
        if (pc.SelectedGpu is not { SupportsMeshShaders: false } card) return null;
        return pc.FirstMeshShaderCapableGpu is { } other && !ReferenceEquals(other, card)
            ? new(new("The game cannot run on this card"),
                new($"{card.Name} lacks a function the game needs. {other.Name} has it: choose it in Graphics, or leave the card on Automatic."), Remedy.Graphics)
            : new(new("The game cannot run on this card"),
                new($"{card.Name} lacks a function the game needs (mesh shaders), and no setting can replace it. It takes an NVIDIA GTX 16 or RTX, an AMD RX 6000 or newer, or an Intel Arc."));
    }

    // ---------- Choosing the copy ----------

    /// <summary>The checker answers in English: each of its sentences has its own explanation here.</summary>
    public static Trouble Copy(GameInfo info)
    {
        var said = info.ValidationError ?? "";
        bool Has(string s) => said.Contains(s, StringComparison.OrdinalIgnoreCase);
        if (Has("does not appear to be Astro Bot"))
            return Choose(new("This is another game"), new("The folder has a different PlayStation 5 title. Astro Bot is usually called PPSA21567."), said);
        if (Has("too small"))
            return Choose(new("The copy is incomplete"), new("The main file of the game (eboot.bin) is much smaller than it should be. The copy has to be made again."), said);
        if (Has("eboot.bin not found"))
            return Choose(new("The game is not in this folder"), new("Choose the folder that has the file eboot.bin inside, next to the folders data, sce_module and sce_sys."), said);
        if (Has("Required directory") || Has("Neither a 'data'") || Has("No original .prx"))
            return Choose(new("The copy is incomplete"), new("One of the game's folders is missing: data, sce_module or sce_sys. The copy has to be made again."), said);
        if (Has("does not exist"))
            return Choose(new("That folder no longer exists"), new("If it is on another disk, check that it is connected."), said);
        if (Has("wrapped app0"))
            return Choose(new("The archive is packed one folder too deep"), new("The game's files have to be at the top of the .zar, not inside a folder called app0. It has to be packed again."), said);
        if (Has("ps5pkg") || Has("package reader"))
            return Choose(new("This version cannot read packages"), new("Choose the folder of the extracted game or a .zar file instead."), said);
        return Choose(new("The copy could not be read"), new("It may be damaged, or another program may be using it. Try again, or choose another one."), said);
    }

    private static Trouble Choose(Say what, Say then, string technical) => new(what, then, Remedy.Choose, technical);

    // ---------- Preparing the game ----------

    public static Trouble Setup(Exception error, Session s)
    {
        var said = error.Message;
        bool Has(string t) => said.Contains(t, StringComparison.OrdinalIgnoreCase);
        if (Has("currently running")) return new(new("The game is still open"), new("Close it and try again."), Remedy.EndGame, said);
        if (Has("runtime files are missing"))
            return new(new("Files of the launcher are missing"), new("Extract the whole download again over this folder. If they disappear, the antivirus may be keeping them: look in its history and allow the folder."), Technical: said);
        if (Has("cannot be read:"))
            return new(new("The copy is encrypted or changed"), new("The main file of the game (eboot.bin) cannot be used. The copy has to be made again, with the game updated to 01.019."), Remedy.Choose, said);
        if (Has("too deep for the game"))
            return Has("dump is too deep")
                ? new(new("The copy's folder is too deep"), new("Windows does not let the game open paths this long. Move the copy to a shorter place, such as C:\\Games\\PPSA21567, and choose it again."), Remedy.Choose, said)
                : new(new("The launcher's folder is too deep"), new("Windows does not let the game open paths this long. Close the launcher and move its whole folder to a shorter place, such as C:\\Games."), Technical: said);
        if (Has("relinker failed"))
            return new(new("The game could not be converted"), new($"The copy may be damaged, or the antivirus may have stopped the program that converts it. Allow the launcher's folder in the antivirus and try again. {Report}"), Remedy.Repair, said);
        if (error is IOException && Full(s) || Has("not enough space") || Has("espacio en disco"))
            return new(new("The disk is full"), new($"Free up some space and try again: about 5 GB are needed. There are {Say.Size(FreeSpace(s))} left."), Remedy.Again, said);
        if (Has("dump folder or ZArchive is missing"))
            return new(new("Your copy of the game was not found"), new("If it is on a disk that is not connected, connect it. If it was moved, choose its new place."), Remedy.Choose, said);
        if (error is UnauthorizedAccessException)
            return new(new("The launcher was not allowed to write"), Here.Linux ? new("Move its folder to a place of your own, such as your home folder.")
                : new("The folder may be protected. Move it to a place of your own, such as C:\\Games, and not inside Program Files."), Technical: said);
        return new(new("The game could not be prepared"), new($"Try again. {Report}"), Remedy.Repair, said);
    }

#if DEBUGSHOTS
    internal static long? Pretended = long.TryParse(Environment.GetEnvironmentVariable("ASTROPORT_FREE"), out var free) ? free : null;
    internal static long FreeSpace(Session s) => Pretended ?? Free(s);
#else
    internal static long FreeSpace(Session s) => Free(s);
#endif
    private static long Free(Session s) { try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(s.Root))!).AvailableFreeSpace; } catch { return 0; } }
    private static bool Full(Session s) => FreeSpace(s) < 1L << 30;

    public static Trouble Shaders(ShaderPrep.Result result, bool full) => full
        ? new(new("The disk is full"), new("The shaders need about 1 GB. Free up some space and prepare them again."))
        : result switch
        {
            ShaderPrep.Result.NoList => new(new("The list of shaders is missing"), new("It comes with the launcher. Extract the whole download again over this folder.")),
            ShaderPrep.Result.AdvancedFailed => new(new("The advanced part could not be finished"), new("The normal shaders are ready, so the game can be played. The rest will be prepared while you play.")),
            _ => new(new("The shaders could not be prepared"), new($"The game can still be played, with some stutter the first time. Update the driver of the graphics card and try again. {Report}")),
        };

    // ---------- Starting ----------

    public static Trouble Start(Exception error, Session s)
    {
        var said = error.Message;
        if (error is GameInstanceException busy)
        {
            if (busy.CanEnd) return new(new("The game is already open"), new("If it does not answer, it can be closed from here. What was done since the last save is lost."), Remedy.EndGame, said);
            if (said.Contains("log files")) return new(new("Another program is using the game's records"), new("Close whatever has files of the Logs folder open and press Play again."), Remedy.Again, said);
            return new(new("Windows is still closing the game"), new("A driver has not let go of it yet. Wait a moment and try again. If it goes on, restart Windows."), Remedy.Again, said);
        }
        if (error is FileNotFoundException)
            return new(new("Files of the launcher are missing"), new("Extract the whole download again over this folder and then use Repair."), Remedy.Repair, said);
        return new(new("The game could not be started"), new($"Try Repair. {Report}"), Remedy.Repair, said);
    }

    // ---------- After the game stopped ----------

    public static Trouble Exit(Session s, int code, DateTime startedUtc)
    {
        var hex = $"0x{unchecked((uint)code):X8}";
        foreach (var name in new[] { "hybrid-run.err.log", "hybrid-run.out.log" })
        {
            try
            {
                var path = Path.Combine(s.Root, "Logs", name);
                if (!File.Exists(path) || File.GetLastWriteTimeUtc(path) < startedUtc) continue;
                if (FromLog(Sample(path), s.Settings.GameVersion) is { } found) return found with { Technical = Join($"{code} ({hex})", found.Technical) };
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        var trouble = FromCode(code, s.RunHybrid);
        return trouble with { Technical = Join($"{code} ({hex})", trouble.Technical) };
    }

    private static string Join(string a, string b) => b.Length == 0 ? a : a + ": " + b;
    private static readonly Say Stopped = new("The game stopped");

    internal static Trouble FromCode(int code, string runHybrid)
    {
        switch (unchecked((uint)code))
        {
            case 0xC0000135:
                if (Gone(Path.GetFullPath(Path.Combine(runHybrid, "..", ".."))) is { } gone) return gone;
                string[] needed = ["kyty_gpu.dll", "astrohybrid_host.dll", Path.Combine("libs", "libkernel.prx"), Path.Combine("libs", "libc.prx")];
                var missing = needed.Where(f => !File.Exists(Path.Combine(runHybrid, f))).ToArray();
                return missing.Length > 0
                    ? new(new("Files of the launcher are missing"), new($"{string.Join(", ", missing)} is not there; the antivirus may have taken it. Allow the launcher's folder and extract the whole download again over it."))
                    : new(new("A part of Windows is missing"), new("Install the Microsoft Visual C++ 2015-2022 Redistributable (x64) and update the driver of the graphics card."));
            case 0xC0000139:
                return new(new("There are files from different versions"), new("Extract the download into a new folder and copy your progress there: the folder Build\\RunHybrid\\_sd_mem."));
            case 0xC0000005 or 0xC0000409 or 321:
                return new(Stopped, new($"Open it again: your progress up to the last save is there. If it stops in the same place, try Repair. {Report}"), Remedy.Again);
            default:
                return new(Stopped, new($"Open it again: your progress up to the last save is there. {Report}"), Remedy.Again);
        }
    }

    internal static Trouble? FromLog(string text, string? version)
    {
        bool Has(string s) => text.Contains(s, StringComparison.OrdinalIgnoreCase);
        if (Has("could not reserve") && Has("guest direct memory"))
            return new(new("The PC ran out of memory to share"),
                Here.Linux ? new("The game reserves 13.5 GB when it opens. Close heavy programs or add swap space.") : new("The game reserves 13.5 GB when it opens. Close heavy programs and let Windows manage the paging file: search for “View advanced system settings”, Performance, Advanced, Virtual memory. Then restart."), Remedy.Again);
        if (Has("VK_ERROR_DEVICE_LOST") || Has("ErrorDeviceLost"))
        {
            var set = FixedResolution().IsMatch(text);
            return new(new("The graphics card stopped answering"),
                (set ? new Say("Set the resolution in the scene back to the game's own in Graphics.") : default) + new Say($"Turn off frame generation and close programs that draw over the game. If it is overclocked, bring it back to normal. {Report}"),
                Remedy.Graphics, Hang().Match(text) is { Success: true } hang ? hang.Value.Trim() : "");
        }
        if (Has("ErrorOutOfDeviceMemory") || Has("failed to create image") || Has("allocate sparse image memory failed"))
            return new(new("The graphics card ran out of memory"),
                new("In Graphics, choose the Performance profile or lower the textures, and close other programs that use the card, such as the browser."), Remedy.Graphics);
        if (Has("has no mesh shaders") || Has("no VK_EXT_mesh_shader") || Has("VK_EXT_mesh_shader without the meshShader feature") ||
            (Has("VK_EXT_mesh_shader") || Has("meshShader")) && (Has("does not support") || Has("not supported") || Has("missing") || Has("failed")))
            return new(new("The card or its driver cannot run the game"),
                new("Update the driver first. The game needs an NVIDIA GTX 16 or RTX, an AMD RX 6000 or newer, or an Intel Arc. On a laptop with two cards, choose the powerful one in Graphics."), Remedy.Graphics);
        if (NotMade().Match(text) is { Success: true } made)
            return new(Stopped, new($"This version cannot draw something that appeared there. {Report} Say in which level it was."), Remedy.None, made.Value.Trim());
        if (NoFunction().Match(text) is { Success: true } function)
            return new(Stopped, new($"The game asked the console for something this version does not have yet. {Report}"), Remedy.None, function.Groups[1].Value);
        if (Audio().Match(text) is { Success: true } audio)
            return new(new("The sound could not start"), new($"Choose another output in the sound settings of the system, or set it to stereo, and open the game again. {Report}"), Remedy.Again, audio.Value.Trim());
        if (Has("param.json or param.sfo not found"))
            return new(new("Your copy of the game was not found"), new("It was moved, renamed or is on a disk that is not connected. Connect it, or choose its new place."), Remedy.Choose);
        if (Has("ObjectDefinitionContext") || Has("Duplicated definition name") || Has("Xml.cpp:") && Has("is broken and failed to load"))
            return (version ?? "").StartsWith(GameValidator.KnownBadVersion, StringComparison.Ordinal)
                ? new(new("This version of the game is known to stop"), new("Yours is 01.007. The copy has to be updated to 01.019 and chosen again."), Remedy.Choose)
                : new(Stopped, new($"One of the game's files could not be read. Check that your copy is version 01.019 and complete. {Report}"), Remedy.Choose);
        if (Fatal().Match(text) is { Success: true } fatal)
            return new(Stopped, new($"Open it again: your progress up to the last save is there. {Report}"), Remedy.Again,
                string.Join("; ", fatal.Groups.Cast<Group>().Skip(1).Where(g => g.Success && g.Value.Trim().Length > 0).Select(g => g.Value.Trim())));
        return null;
    }

    /// <summary>The start and the end of a log that may have several gigabytes.</summary>
    internal static string Sample(string path)
    {
        const int part = 128 * 1024;
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var head = new byte[(int)Math.Min(file.Length, part)];
        file.ReadExactly(head);
        // A log redirected by PowerShell is UTF-16; the parts are cut on whole characters.
        var words = head is [0xFF, 0xFE, ..] ? Encoding.Unicode : Encoding.UTF8;
        if (file.Length <= part) return words.GetString(head);
        var tail = new byte[(int)Math.Min(file.Length - part, part) & ~1];
        file.Position = file.Length - tail.Length;
        file.ReadExactly(tail);
        return words.GetString(head) + "\n" + words.GetString(tail);
    }

    [GeneratedRegex(@"AstroBot[\w.-]*-Fixed(1080p|1368p|4K)[\w.-]*\.exe", RegexOptions.IgnoreCase)] private static partial Regex FixedResolution();
    [GeneratedRegex(@"likely hang\s+([^\r\n]+)")] private static partial Regex Hang();
    [GeneratedRegex(@"Not implemented\s*\(([^)\r\n]+)\)\s*in\s+([^\r\n]+)")] private static partial Regex NotMade();
    [GeneratedRegex(@"what\(\):\s+(\S[^\r\n]*?) not implemented")] private static partial Regex NoFunction();
    [GeneratedRegex(@"sceAudioPropagationSystemQueryMemory failed\s*:\s*(0x[0-9a-fA-F]+)")] private static partial Regex Audio();
    [GeneratedRegex(@"FATAL:\s*([^\r\n]+)(?:\r?\n\s*rip\s+([^\r\n]+))?(?:\r?\n\s*((?:read|write) of [^\r\n]+|guest assert/break[^\r\n]*))?")] private static partial Regex Fatal();
}
