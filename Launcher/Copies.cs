using System.Diagnostics;

namespace Astroport;

/// <summary>Looks for copies of the game in the usual places, so that most players only have to say yes.</summary>
internal static class Copies
{
    private static readonly string[] Names = ["PPSA21567", "PPSA21566", "PPSA21565", "astro bot", "astrobot", "astro_bot", "astro-bot"];
    private static readonly string[] Skip = ["windows", "program files", "program files (x86)", "programdata", "$recycle.bin", "system volume information", "node_modules", "appdata", "recovery"];

    /// <summary>Looks no longer than a moment and never deep: it must not keep a disk busy.</summary>
    public static List<string> Find(CancellationToken stop)
    {
        var clock = Stopwatch.StartNew();
        var found = new List<string>();
        var queue = new Queue<(string Folder, int Depth)>();
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach (var near in new[] { "Downloads", "Desktop", "Games", "Documents", "" }) queue.Enqueue((Path.Combine(home, near), 3));
        foreach (var drive in DriveInfo.GetDrives())
            try { if (drive is { IsReady: true, DriveType: DriveType.Fixed or DriveType.Removable }) queue.Enqueue((drive.RootDirectory.FullName, 3)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (queue.Count > 0 && clock.ElapsedMilliseconds < 2500 && found.Count < 3 && !stop.IsCancellationRequested)
        {
            var (folder, depth) = queue.Dequeue();
            if (!seen.Add(folder.TrimEnd('\\', '/')) || !Directory.Exists(folder)) continue;
            try
            {
                if (File.Exists(Path.Combine(folder, "eboot.bin")) && Directory.Exists(Path.Combine(folder, "sce_sys")) && Directory.Exists(Path.Combine(folder, "sce_module")))
                {
                    if (Ours(folder) || Ours(Path.GetDirectoryName(folder) ?? "")) found.Add(folder);
                    continue;
                }
                foreach (var file in Directory.EnumerateFiles(folder, "*.zar")) if (Ours(file)) found.Add(file);
                if (depth == 0) continue;
                foreach (var next in Directory.EnumerateDirectories(folder))
                {
                    var name = Path.GetFileName(next);
                    if (name.StartsWith('.') || Skip.Contains(name.ToLowerInvariant())) continue;
                    if ((File.GetAttributes(next) & FileAttributes.ReparsePoint) != 0) continue;
                    // A folder that carries the game's name is worth looking into, however deep.
                    if (Ours(next)) queue.Enqueue((next, Math.Max(depth - 1, 2))); else queue.Enqueue((next, depth - 1));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return found;
    }

    private static bool Ours(string path) => Names.Any(n => Path.GetFileName(path).Contains(n, StringComparison.OrdinalIgnoreCase));
}
