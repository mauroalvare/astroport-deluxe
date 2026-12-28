using System.Globalization;
using System.Text;
using AstroHybrid.App.Services;
using Astroport.Text;

namespace Astroport;

/// <summary>The saved game and its copies, told by what is in them: bots and coins.</summary>
internal static class SaveShelf
{
    /// <param name="Slot">1 to 3, the place in the game's own title menu.</param>
    public sealed record Progress(int Slot, long Bots, long Coins);
    public sealed record Copy(string File, DateTime At, IReadOnlyList<Progress> Slots, bool Kept);

    private static string Memory(Session s) => Path.Combine(s.RunHybrid, "_sd_mem");
    private const string Apart = "kept";

    /// <summary>The image the game uses now: the newest of the user folders.</summary>
    public static string? Image(Session s)
    {
        try
        {
            return !Directory.Exists(Memory(s)) ? null : Directory.GetDirectories(Memory(s), "u*").SelectMany(u => Directory.GetFiles(u, "slot*.bin"))
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public static IReadOnlyList<Progress> Read(byte[] image)
    {
        var list = new List<Progress>();
        if (image.Length != SaveGuard.ImageSize) return list;
        int[] starts = [0, 0xC0000, 0x120000];
        for (var i = 0; i < starts.Length; i++)
        {
            var block = image.AsSpan(starts[i], SaveGuard.BlockSize);
            var end = block.IndexOf((byte)0);
            if (end <= 0) continue;
            var text = block[..end].ToArray();
            if (!SaveGuard.HasProgress(text)) continue;
            list.Add(new(i + 1, Number(text, "COUNT__RESCUED_BOTS_IN_ALL_WORLDS"), Number(text, "NumCoin")));
        }
        return list;
    }

    private static long Number(ReadOnlySpan<byte> block, string element)
    {
        var tag = Encoding.ASCII.GetBytes($"<{element}>");
        var at = block.IndexOf(tag);
        if (at < 0) return 0;
        long value = 0;
        for (var i = at + tag.Length; i < block.Length && block[i] is >= (byte)'0' and <= (byte)'9' && value < int.MaxValue; i++) value = value * 10 + (block[i] - '0');
        return value;
    }

    public static Say Describe(IReadOnlyList<Progress> slots)
    {
        if (slots.Count == 0) return new("Without progress yet.");
        Say One(Progress p) => slots.Count > 1 ? new($"Save {p.Slot}: {p.Bots} bots and {p.Coins} coins.")
            : new($"{p.Bots} bots and {p.Coins} coins.");
        return slots.Select(One).Aggregate((a, b) => a + b);
    }

    private static (string File, DateTime At, Say Line)? _now;
    /// <summary>The line of the option: read again only when the file changes.</summary>
    public static Say Now(Session s)
    {
        if (Image(s) is not { } file) return default;
        try
        {
            var at = File.GetLastWriteTime(file);
            if (_now is { } known && known.File == file && known.At == at && s.Settings.LauncherLanguage.Length >= 0) return known.Line;
            var line = Describe(Read(File.ReadAllBytes(file)));
            _now = (file, at, line);
            return line;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return default; }
    }

    public static IReadOnlyList<Copy> Copies(Session s)
    {
        var list = new List<Copy>();
        foreach (var (name, kept) in new[] { (SaveGuard.BackupFolder, false), (Apart, true) })
        {
            var folder = Path.Combine(Memory(s), name);
            if (!Directory.Exists(folder)) continue;
            foreach (var file in Directory.GetFiles(folder, "slot*.bin", SearchOption.AllDirectories))
            {
                try { list.Add(new(file, Stamp(file), Read(File.ReadAllBytes(file)), kept)); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Write($"save copy {file}: {ex.Message}"); }
            }
        }
        return [.. list.OrderByDescending(c => c.At)];
    }

    private static DateTime Stamp(string file)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        var dash = name.IndexOf('-');
        return dash > 0 && DateTime.TryParseExact(name[(dash + 1)..], "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : File.GetLastWriteTime(file);
    }

    /// <summary>A copy that the launcher never deletes by itself.</summary>
    public static bool Keep(Session s)
    {
        if (Image(s) is not { } image) return false;
        var folder = Path.Combine(Memory(s), Apart, Path.GetFileName(Path.GetDirectoryName(image)!));
        Directory.CreateDirectory(folder);
        File.Copy(image, Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(image)}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.bin"), true);
        return true;
    }

    /// <summary>Puts a copy back in use. What was in use is copied first.</summary>
    public static void Restore(Session s, Copy copy)
    {
        if (s.Game.IsGameRunning()) throw new InvalidOperationException(new Say("Close the game first."));
        // Read before anything is written: making the safety copy may delete the oldest one.
        var bytes = File.ReadAllBytes(copy.File);
        if (bytes.Length != SaveGuard.ImageSize) throw new InvalidDataException(new Say("That copy is damaged."));
        var user = Path.GetFileName(Path.GetDirectoryName(copy.File)!);
        var name = Path.GetFileNameWithoutExtension(copy.File);
        var target = Path.Combine(Memory(s), user, name[..name.IndexOf('-')] + ".bin");
        if (File.Exists(target)) SaveGuard.Backup(Memory(s), user, target, File.ReadAllBytes(target), DateTime.UtcNow);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var fresh = target + ".new";
        File.WriteAllBytes(fresh, bytes);
        if (!File.ReadAllBytes(fresh).AsSpan().SequenceEqual(bytes)) { File.Delete(fresh); throw new IOException(new Say("The disk did not keep the copy.")); }
        File.Move(fresh, target, true);
    }
}
