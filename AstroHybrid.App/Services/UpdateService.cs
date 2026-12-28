using System;
using System.Collections.Generic;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AstroHybrid.App.Models;

namespace AstroHybrid.App.Services
{
    /// <summary>
    /// New versions of Astroport Deluxe: found on GitHub, downloaded, checked and put in place.
    /// Nothing of the installation changes until Apply, which only moves files inside the same disk: it takes an
    /// instant, it works while this launcher runs, and if it is cut short the next start goes on from there.
    /// </summary>
    public sealed partial class UpdateService
    {
        // Our own releases: the original project's would replace this build with theirs.
        internal const string Repository = "mauroalvare/astroport-deluxe";
        /// <summary>In every package: its version in the first line, then its files, one per line.</summary>
        internal const string ListName = "package.txt";
        private const long MaxPackage = 2L << 30;

        private readonly string _root;
        private readonly HttpClient _http;

        public UpdateService(string root, HttpClient? http = null)
        {
            _root = root;
            _http = http ?? new HttpClient();
            // Every request has its own limit: one for all would cut the download on a slow connection.
            _http.Timeout = Timeout.InfiniteTimeSpan;
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("Astroport-Deluxe");
        }

        internal static bool IsManagedByRecompLauncher() =>
            string.Equals(Environment.GetEnvironmentVariable("RECOMPLAUNCHER"), "1", StringComparison.Ordinal);

        internal static string LauncherName => OperatingSystem.IsWindows() ? "AstroHybrid.exe" : "AstroHybrid";

        private static string Folder(string root) => Path.Combine(root, "Build", "launcher", "update");
        private static string ReadyFolder(string root) => Path.Combine(Folder(root), "ready");
        private static string ReadyFile(string root) => Path.Combine(Folder(root), "ready.txt");
        private static string DoneFile(string root) => Path.Combine(Folder(root), "done.txt");

        // ---------- Finding ----------

        /// <summary>
        /// The newest version above <paramref name="current"/>, or null. A pre-release is offered only to who already
        /// uses one. Published is false while the project has not released anything for this system.
        /// </summary>
        public async Task<(UpdateInfo? New, bool Published)> LookAsync(string current, CancellationToken token = default)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(TimeSpan.FromSeconds(40));
            string json;
            try { json = await GitHubReleaseFeed.FetchAsync(_http, Repository, !OperatingSystem.IsWindows(), limit.Token); }
            // Nothing published yet, or not public.
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound) { return (null, false); }
            var all = Read(json);
            bool early = all.Any(r => r.IsPrerelease && UpdateInfo.CompareVersions(r.Version, current) == 0);
            UpdateInfo? best = null;
            foreach (var release in all)
                if ((early || !release.IsPrerelease) && release.IsNewerThan(best?.Version ?? current)) best = release;
            return (best, all.Count > 0);
        }

        public async Task<List<UpdateInfo>> HistoryAsync()
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            return Read(await GitHubReleaseFeed.HistoryAsync(_http, Repository, limit.Token));
        }

        private static List<UpdateInfo> Read(string json)
        {
            var list = new List<UpdateInfo>();
            foreach (var release in JsonSerializer.Deserialize(json, CoreJson.Default.ListGitHubRelease) ?? new List<GitHubRelease>())
            {
                var version = release.TagName.TrimStart('v', 'V');
                if (release.Draft || !Numbers().IsMatch(version)) continue;
                var asset = release.Assets.FirstOrDefault(a => GitHubReleaseFeed.Fits(a.Name, !OperatingSystem.IsWindows()) && a.Size is > 0 and < MaxPackage);
                if (asset is null) continue;
                list.Add(new UpdateInfo
                {
                    Version = version, ReleaseName = release.Name ?? version, ReleaseNotes = release.Body ?? "", PublishedAt = release.PublishedAt,
                    DownloadUrl = asset.BrowserDownloadUrl, FileName = asset.Name, FileSize = asset.Size,
                    Sha256 = GitHubReleaseFeed.Digest(asset.Digest), IsPrerelease = release.Prerelease,
                });
            }
            return list;
        }

        [GeneratedRegex(@"^\d+\.\d+\.\d+(\.\d+)?(-[A-Za-z0-9.]+)?$")] private static partial Regex Numbers();

        // ---------- Downloading ----------

        /// <summary>Downloads a version and unpacks it beside the installation. A cut download goes on where it was left.</summary>
        public async Task PrepareAsync(UpdateInfo info, Action<double>? progress = null, CancellationToken token = default)
        {
            if (info.FileName.Length == 0 || Path.GetFileName(info.FileName) != info.FileName || info.FileName.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
                throw new InvalidDataException("Invalid package name");
            if (info.FileSize is <= 0 or >= MaxPackage) throw new InvalidDataException("Invalid package size");
            if (!info.DownloadUrl.StartsWith("https://github.com/" + Repository + "/releases/download/", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The package is not from this project");
            if (info.Sha256.Length != 64) throw new InvalidDataException("The package has no checksum");

            var downloads = Path.Combine(Folder(_root), "download");
            Directory.CreateDirectory(downloads);
            var part = Path.Combine(downloads, info.Sha256[..16] + ".part");
            foreach (var other in Directory.GetFiles(downloads)) if (other != part) File.Delete(other);

            await DownloadAsync(info, part, progress, token);
            string hash;
            await using (var stream = File.OpenRead(part)) hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, token));
            if (!hash.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(part);
                throw new InvalidDataException("The download does not match its checksum");
            }
            progress?.Invoke(1);
            await Task.Run(() => Unpack(info, part), CancellationToken.None);
            File.Delete(part);
        }

        private async Task DownloadAsync(UpdateInfo info, string part, Action<double>? progress, CancellationToken token)
        {
            var have = File.Exists(part) ? new FileInfo(part).Length : 0;
            if (have == info.FileSize) return;
            if (have > info.FileSize) { File.Delete(part); have = 0; }

            // A connection that goes silent is a cut one: the limit starts again with every piece that arrives.
            using var silence = CancellationTokenSource.CreateLinkedTokenSource(token);
            var patience = TimeSpan.FromSeconds(45);
            silence.CancelAfter(patience);
            using var request = new HttpRequestMessage(HttpMethod.Get, info.DownloadUrl);
            if (have > 0) request.Headers.Range = new RangeHeaderValue(have, null);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, silence.Token);
            response.EnsureSuccessStatusCode();
            if (response.StatusCode != HttpStatusCode.PartialContent) have = 0; // the server sends it whole
            await using var source = await response.Content.ReadAsStreamAsync(silence.Token);
            await using var target = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read);
            var buffer = new byte[1 << 17];
            double told = -1;
            int count;
            while ((count = await source.ReadAsync(buffer, silence.Token)) > 0)
            {
                silence.CancelAfter(patience);
                have += count;
                if (have > info.FileSize) throw new InvalidDataException("The download is larger than published");
                await target.WriteAsync(buffer.AsMemory(0, count), CancellationToken.None);
                var now = (double)have / info.FileSize;
                if (now - told < 0.005 && have < info.FileSize) continue;
                progress?.Invoke(told = now);
            }
            if (have != info.FileSize) throw new IOException("The download was cut short");
        }

        // What belongs to the player: a package that brings any of it is not one of ours.
        private static readonly string[] Player = { "Build/RunHybrid/app0/", "Build/RunHybrid/_", "Build/astrohybrid-settings", "Build/launcher/", "Logs/" };
        private static bool IsPlayers(string name) => Player.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase));

        private void Unpack(UpdateInfo info, string package)
        {
            var ready = ReadyFolder(_root);
            Forget(_root);
            Directory.CreateDirectory(ready);
            try
            {
                if (info.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) ZipFile.ExtractToDirectory(package, ready);
                else
                {
                    using var file = File.OpenRead(package);
                    using var plain = new GZipStream(file, CompressionMode.Decompress);
                    TarFile.ExtractToDirectory(plain, ready, false);
                }
                var from = PackageRoot(ready);
                if (!File.Exists(Path.Combine(from, LauncherName))) throw new InvalidDataException("The package has no launcher");
                var list = Path.Combine(from, ListName);
                var said = File.Exists(list) ? File.ReadLines(list).FirstOrDefault() ?? "" : "";
                // A package that carries another version than its release would be downloaded again at every start.
                if (said.Split(' ')[^1] != info.Version) throw new InvalidDataException($"The package says \"{said}\" and its release {info.Version}");
                if (Names(from).FirstOrDefault(IsPlayers) is { } name) throw new InvalidDataException("The package would replace the player's files: " + name);
                // From here on the version is complete.
                File.WriteAllLines(ReadyFile(_root), new[] { info.Version, Path.GetRelativePath(ready, from) });
            }
            catch { Forget(_root); throw; }
        }

        /// <summary>The folder with the files, also when the package wraps them in one.</summary>
        public static string PackageRoot(string folder)
        {
            var inside = Directory.GetDirectories(folder);
            return inside.Length == 1 && Directory.GetFiles(folder).Length == 0 ? inside[0] : folder;
        }

        private static IEnumerable<string> Names(string folder) =>
            Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(folder, f).Replace('\\', '/'));

        // ---------- Putting it in place ----------

        /// <summary>The version downloaded and complete that waits for Apply, or null.</summary>
        public static string? Ready(string root)
        {
            try { return File.Exists(ReadyFile(root)) ? File.ReadLines(ReadyFile(root)).FirstOrDefault() : null; }
            catch (Exception ex) when (IsBusy(ex)) { return null; }
        }

        /// <summary>
        /// Moves the waiting version into the installation, and the files it replaces to a folder that Sweep empties.
        /// Windows lets a program in use be moved, so this works with the launcher open; the game must be closed.
        /// When a file cannot be moved, everything goes back to where it was and the version keeps waiting.
        /// </summary>
        public static bool Apply(string root, string current, Action<string>? log = null)
        {
            if (Ready(root) is null) return false;
            FileStream? alone = null;
            var moves = new List<(string From, string To)>();
            string version = "?";
            try
            {
                // Two launchers of the same folder never do this at once.
                alone = Patiently(() => new FileStream(Path.Combine(Folder(root), "lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
                var lines = File.Exists(ReadyFile(root)) ? File.ReadAllLines(ReadyFile(root)) : Array.Empty<string>();
                if (lines.Length < 2) return false;
                version = lines[0];
                var from = Path.GetFullPath(Path.Combine(ReadyFolder(root), lines[1]));
                var target = Path.GetFullPath(root);
                var old = Path.Combine(Folder(root), "old", DateTime.UtcNow.Ticks.ToString());
                void Move(string a, string b)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(b)!);
                    Patiently(() => { File.Move(a, b); return true; });
                    moves.Add((a, b));
                }
                if (!Directory.Exists(from) || !Names(from).Any()) { Forget(root); return false; }
                var before = Listed(Path.Combine(target, ListName));
                var after = Listed(Path.Combine(from, ListName));
                // The launcher goes last: until then, the one that can finish the job is in its place.
                var names = Names(from).OrderBy(n => n == LauncherName ? 2 : n == ListName ? 1 : 0).ToArray();
                foreach (var name in names)
                {
                    var to = Path.Combine(target, name);
                    if (File.Exists(to)) Move(to, Path.Combine(old, name));
                    Move(Path.Combine(from, name), to);
                }
                // What the version before had and this one no longer has.
                if (after.Count > 0)
                    foreach (var name in before.Except(after, StringComparer.OrdinalIgnoreCase))
                    {
                        var gone = Path.GetFullPath(Path.Combine(target, name));
                        if (gone.StartsWith(Path.TrimEndingDirectorySeparator(target) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && !IsPlayers(name) && File.Exists(gone))
                            Move(gone, Path.Combine(old, name));
                    }
                Patiently(() => { File.Delete(ReadyFile(root)); return true; });
                File.WriteAllText(DoneFile(root), current);
                Forget(root);
                log?.Invoke($"updated from {current} to {version}: {names.Length} files");
                return true;
            }
            catch (Exception ex) when (IsBusy(ex))
            {
                log?.Invoke($"the update to {version} was not put in place: {ex.Message}");
                for (var i = moves.Count - 1; i >= 0; i--)
                    try { Patiently(() => { File.Move(moves[i].To, moves[i].From); return true; }); }
                    catch (Exception back) when (IsBusy(back)) { log?.Invoke("not returned: " + back.Message); }
                return false;
            }
            finally { alone?.Dispose(); }
        }

        private static bool IsBusy(Exception ex) => ex is IOException or UnauthorizedAccessException;

        /// <summary>An antivirus or the search service may hold a file for a moment: about a second of trying.</summary>
        private static T Patiently<T>(Func<T> act)
        {
            for (var left = 12; ; left--)
                try { return act(); }
                catch (Exception ex) when (left > 0 && IsBusy(ex) && ex is not (FileNotFoundException or DirectoryNotFoundException)) { Thread.Sleep(80); }
        }

        private static HashSet<string> Listed(string list) => File.Exists(list)
            ? File.ReadLines(list).Skip(1).Select(l => l.Trim().Replace('\\', '/')).Where(l => l.Length > 0 && !Path.IsPathRooted(l)).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>();

        private static readonly string[] Programs = { ".dll", ".exe", ".prx", ".so", ".bin" };

        /// <summary>The programs that came in the package and are no longer in the folder: an antivirus is the usual reason.</summary>
        public static string[] Missing(string root) =>
            Listed(Path.Combine(root, ListName)).Where(name => Programs.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase) && !File.Exists(Path.Combine(root, name))).OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();

        /// <summary>After an update: the version it came from, told once. Deletes what the update replaced.</summary>
        public static string? Sweep(string root)
        {
            string? came = null;
            try
            {
                if (File.Exists(DoneFile(root))) { came = File.ReadAllText(DoneFile(root)).Trim(); File.Delete(DoneFile(root)); }
                Delete(Path.Combine(Folder(root), "old"));
                if (File.Exists(Path.Combine(root, "AstroHybrid.exe.config")))
                    foreach (var name in Original) File.Delete(Path.Combine(root, name));
            }
            catch (Exception ex) when (IsBusy(ex)) { } // still in use: next time
            return came;
        }

        // The libraries of the original project's launcher, for who puts Astroport Deluxe over AstroHybrid. The last one tells they are there.
        private static readonly string[] Original =
        {
            "Microsoft.Bcl.AsyncInterfaces.dll", "System.Buffers.dll", "System.Memory.dll", "System.Numerics.Vectors.dll",
            "System.Runtime.CompilerServices.Unsafe.dll", "System.Text.Encodings.Web.dll", "System.Text.Json.dll", "System.Threading.Tasks.Extensions.dll",
            "System.ValueTuple.dll", "ZstdSharp.dll", "AstroHybrid.exe.config",
        };

        /// <summary>Drops the version that waits.</summary>
        public static void Forget(string root)
        {
            try { File.Delete(ReadyFile(root)); Delete(ReadyFolder(root)); }
            catch (Exception ex) when (IsBusy(ex)) { }
        }

        private static void Delete(string folder)
        {
            if (!Directory.Exists(folder)) return;
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories)) if (file.IsReadOnly) file.IsReadOnly = false;
            Directory.Delete(folder, true);
        }
    }
}
