using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Xunit;

namespace AstroHybrid.App.Tests
{
    /// <summary>A new version from GitHub's answer to the files in place, on a folder like the player's.</summary>
    public sealed class ReleaseInstallTests : IDisposable
    {
        private const string Exe = "AstroHybrid.exe";
        private readonly string _root = Path.Combine(Path.GetTempPath(), "astroport-update-" + Guid.NewGuid().ToString("N"));

        public ReleaseInstallTests()
        {
            Put(Exe, "launcher 1.0.0");
            Put("library.dll", "library 1.0.0");
            Put("gone.dll", "only in 1.0.0");
            Put("Build/RunHybrid/kyty_gpu.dll", "renderer 1.0.0");
            Put(UpdateService.ListName, string.Join("\n", "Astroport Deluxe 1.0.0", Exe, "library.dll", "gone.dll", "Build/RunHybrid/kyty_gpu.dll"));
            Put("Build/RunHybrid/_sd_mem/save.bin", "progress");
            Put("Build/RunHybrid/_PipelineCache/cache.bin", "shaders");
            Put("Build/RunHybrid/app0/data.bin", "game");
            Put("Build/astrohybrid-settings.json", "settings");
            Put("mine.txt", "the player's own file");
        }

        public void Dispose() => Directory.Delete(_root, true);

        private void Put(string name, string text)
        {
            var path = Path.Combine(_root, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }

        private string Get(string name) => File.ReadAllText(Path.Combine(_root, name));

        private static Dictionary<string, string> Files(string version) => new()
        {
            [Exe] = "launcher " + version, ["library.dll"] = "library " + version, ["new.dll"] = "only in " + version,
            ["Build/RunHybrid/kyty_gpu.dll"] = "renderer " + version,
            [UpdateService.ListName] = string.Join("\n", "Astroport Deluxe " + version, Exe, "library.dll", "new.dll", "Build/RunHybrid/kyty_gpu.dll"),
        };

        private static byte[] Zip(Dictionary<string, string> files, string prefix = "")
        {
            using var memory = new MemoryStream();
            using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, true))
                foreach (var (name, text) in files)
                    using (var writer = new StreamWriter(archive.CreateEntry(prefix + name).Open())) writer.Write(text);
            return memory.ToArray();
        }

        private static UpdateInfo Info(byte[] package, string version = "1.0.1") => new()
        {
            Version = version, FileName = $"Astroport-Deluxe-{version}-Windows-x64.zip", FileSize = package.Length,
            DownloadUrl = $"https://github.com/{UpdateService.Repository}/releases/download/v{version}/Astroport-Deluxe-{version}-Windows-x64.zip",
            Sha256 = Convert.ToHexString(SHA256.HashData(package)),
        };

        private void PlayersFilesAreTheSame()
        {
            Assert.Equal("progress", Get("Build/RunHybrid/_sd_mem/save.bin"));
            Assert.Equal("shaders", Get("Build/RunHybrid/_PipelineCache/cache.bin"));
            Assert.Equal("game", Get("Build/RunHybrid/app0/data.bin"));
            Assert.Equal("settings", Get("Build/astrohybrid-settings.json"));
            Assert.Equal("the player's own file", Get("mine.txt"));
        }

        private void StillTheOldVersion()
        {
            Assert.Equal("launcher 1.0.0", Get(Exe));
            Assert.Equal("library 1.0.0", Get("library.dll"));
            Assert.Equal("only in 1.0.0", Get("gone.dll"));
            Assert.Equal("renderer 1.0.0", Get("Build/RunHybrid/kyty_gpu.dll"));
            Assert.False(File.Exists(Path.Combine(_root, "new.dll")));
            PlayersFilesAreTheSame();
        }

        [Theory]
        [InlineData("")]
        [InlineData("Astroport-Deluxe-1.0.1/")]
        public async Task ANewVersionWaitsAndThenReplacesOnlyItsOwnFiles(string prefix)
        {
            var package = Zip(Files("1.0.1"), prefix);
            using var http = new HttpClient(new Server(package));
            var parts = new List<double>();
            await new UpdateService(_root, http).PrepareAsync(Info(package), parts.Add);
            Assert.Equal(1, parts[^1]);
            Assert.Equal("1.0.1", UpdateService.Ready(_root));
            StillTheOldVersion();

            Assert.True(UpdateService.Apply(_root, "1.0.0"));
            Assert.Equal("launcher 1.0.1", Get(Exe));
            Assert.Equal("library 1.0.1", Get("library.dll"));
            Assert.Equal("only in 1.0.1", Get("new.dll"));
            Assert.Equal("renderer 1.0.1", Get("Build/RunHybrid/kyty_gpu.dll"));
            Assert.False(File.Exists(Path.Combine(_root, "gone.dll")));
            PlayersFilesAreTheSame();

            Assert.Null(UpdateService.Ready(_root));
            Assert.False(UpdateService.Apply(_root, "1.0.1"));
            Assert.Equal("1.0.0", UpdateService.Sweep(_root));
            Assert.Null(UpdateService.Sweep(_root));
            Assert.Empty(Directory.GetFiles(Path.Combine(_root, "Build", "launcher", "update"), "*", SearchOption.AllDirectories).Where(f => Path.GetFileName(f) != "lock"));
        }

        [Fact]
        public async Task AFileThatCannotBeMovedLeavesEverythingAsItWasAndItIsTriedAgain()
        {
            var package = Zip(Files("1.0.1"));
            using var http = new HttpClient(new Server(package));
            await new UpdateService(_root, http).PrepareAsync(Info(package));
            using (new FileStream(Path.Combine(_root, "library.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert.False(UpdateService.Apply(_root, "1.0.0"));
            StillTheOldVersion();
            Assert.Null(UpdateService.Sweep(_root));
            Assert.Equal("1.0.1", UpdateService.Ready(_root));
            Assert.True(UpdateService.Apply(_root, "1.0.0"));
            Assert.Equal("library 1.0.1", Get("library.dll"));
        }

        [Fact]
        public async Task AnUpdateCutInTheMiddleGoesOnTheNextTime()
        {
            var package = Zip(Files("1.0.1"));
            using var http = new HttpClient(new Server(package));
            await new UpdateService(_root, http).PrepareAsync(Info(package));
            // The PC was turned off with one library already moved.
            var ready = Path.Combine(_root, "Build", "launcher", "update", "ready");
            File.Delete(Path.Combine(_root, "library.dll"));
            File.Move(Path.Combine(ready, "library.dll"), Path.Combine(_root, "library.dll"));
            Assert.True(UpdateService.Apply(_root, "1.0.0"));
            Assert.Equal("launcher 1.0.1", Get(Exe));
            Assert.Equal("library 1.0.1", Get("library.dll"));
            PlayersFilesAreTheSame();
        }

        [Fact]
        public async Task ProgramsAnAntivirusTookComeBackWithTheSameVersion()
        {
            var package = Zip(Files("1.0.1"));
            using var http = new HttpClient(new Server(package));
            var service = new UpdateService(_root, http);
            await service.PrepareAsync(Info(package));
            Assert.True(UpdateService.Apply(_root, "1.0.0"));
            Assert.Empty(UpdateService.Missing(_root));
            File.Delete(Path.Combine(_root, "library.dll"));
            File.Delete(Path.Combine(_root, "Build", "RunHybrid", "kyty_gpu.dll"));
            Assert.Equal(new[] { "Build/RunHybrid/kyty_gpu.dll", "library.dll" }, UpdateService.Missing(_root));

            await service.PrepareAsync(Info(package));
            Assert.True(UpdateService.Apply(_root, "1.0.1"));
            Assert.Empty(UpdateService.Missing(_root));
            Assert.Equal("library 1.0.1", Get("library.dll"));
            PlayersFilesAreTheSame();
        }

        [Theory]
        [InlineData("It is **the same** as in [1.0.0](https://example.com/v1.0.0).\r\n\r\n## What it is\r\nA port", "It is the same as in 1.0.0.")]
        [InlineData("## 1.0.2\n\n![picture](a.webp)\n- Faster\n- `F2` works\n\n## Installing\n1. Download", "1.0.2\nFaster\nF2 works")]
        [InlineData("", "")]
        public void TheSummaryOfTheNotesHasNoMarks(string notes, string shown) =>
            Assert.Equal(shown, new UpdateInfo { ReleaseNotes = notes }.Summary());

        [Fact]
        public void ANoteWithoutFilesIsForgotten()
        {
            Put("Build/launcher/update/ready.txt", "1.0.1\n.");
            Assert.False(UpdateService.Apply(_root, "1.0.0"));
            Assert.Null(UpdateService.Ready(_root));
            StillTheOldVersion();
        }

        [Fact]
        public async Task ACutDownloadGoesOnWhereItWasLeft()
        {
            var package = Zip(Files("1.0.1"));
            var server = new Server(package) { CutAt = package.Length / 3 };
            using var http = new HttpClient(server);
            var service = new UpdateService(_root, http);
            await Assert.ThrowsAnyAsync<Exception>(() => service.PrepareAsync(Info(package)));
            Assert.Null(UpdateService.Ready(_root));
            server.CutAt = 0;
            await service.PrepareAsync(Info(package));
            Assert.Equal(package.Length / 3, server.AskedFrom);
            Assert.Equal("1.0.1", UpdateService.Ready(_root));
        }

        [Fact]
        public async Task ADownloadThatIsNotWhatWasPublishedIsDeleted()
        {
            var package = Zip(Files("1.0.1"));
            var info = Info(package);
            info.Sha256 = new string('0', 64);
            using var http = new HttpClient(new Server(package));
            await Assert.ThrowsAsync<InvalidDataException>(() => new UpdateService(_root, http).PrepareAsync(info));
            Assert.Null(UpdateService.Ready(_root));
            Assert.Empty(Directory.GetFiles(Path.Combine(_root, "Build", "launcher", "update", "download")));
            StillTheOldVersion();
        }

        [Theory]
        [InlineData("Build/RunHybrid/_sd_mem/save.bin")]
        [InlineData("Build/astrohybrid-settings.json")]
        [InlineData("Build/RunHybrid/app0/data.bin")]
        public async Task APackageThatWouldReplaceThePlayersFilesIsRefused(string name)
        {
            var files = Files("1.0.1");
            files[name] = "not the player's";
            var package = Zip(files);
            using var http = new HttpClient(new Server(package));
            await Assert.ThrowsAsync<InvalidDataException>(() => new UpdateService(_root, http).PrepareAsync(Info(package)));
            Assert.Null(UpdateService.Ready(_root));
            StillTheOldVersion();
        }

        [Fact]
        public async Task APackageOfAnotherVersionThanItsReleaseIsRefused()
        {
            var package = Zip(Files("1.0.0"));
            using var http = new HttpClient(new Server(package));
            await Assert.ThrowsAsync<InvalidDataException>(() => new UpdateService(_root, http).PrepareAsync(Info(package)));
            Assert.Null(UpdateService.Ready(_root));
        }

        [Fact]
        public async Task OnlyPackagesOfThisProjectAreDownloaded()
        {
            var package = Zip(Files("1.0.1"));
            var info = Info(package);
            info.DownloadUrl = info.DownloadUrl.Replace(UpdateService.Repository, "someone/else");
            var server = new Server(package);
            using var http = new HttpClient(server);
            await Assert.ThrowsAsync<InvalidDataException>(() => new UpdateService(_root, http).PrepareAsync(info));
            Assert.Equal(0, server.Requests);
        }

        [Theory]
        [InlineData("1.0.0", "1.0.2")]     // stable: the newest stable, whatever the order
        [InlineData("1.0.2", null)]        // the newest one already
        [InlineData("1.1.0", "1.1.1")]     // a pre-release in use: also the next pre-release
        [InlineData("1.2.41", null)]       // drafts never count
        public async Task TheNewestVersionThatFitsIsOffered(string current, string? expected)
        {
            object Release(string version, bool early = false, bool draft = false, string platform = "Windows") => new
            {
                tag_name = "v" + version, name = (string?)null, body = (string?)null, prerelease = early, draft,
                assets = new[] { new { name = $"Astroport-Deluxe-{version}-{platform}-x64.zip", size = 1234, digest = "sha256:" + new string('a', 64), browser_download_url = "https://example.invalid/" + version } },
            };
            var json = JsonSerializer.Serialize(new[] { Release("1.0.1"), Release("9.0.0", draft: true), Release("1.1.1", true), Release("1.0.2"), Release("1.1.0", true), Release("8.0.0", platform: "Linux"), Release("latest") });
            using var http = new HttpClient(new Server(System.Text.Encoding.UTF8.GetBytes(json)));
            var (found, published) = await new UpdateService(_root, http).LookAsync(current);
            Assert.True(published);
            Assert.Equal(expected, found?.Version);
        }

        [Fact]
        public async Task ARepositoryThatIsNotPublicYetIsNotAnError()
        {
            using var http = new HttpClient(new Server(Array.Empty<byte>()) { Status = HttpStatusCode.NotFound });
            Assert.Equal((null, false), await new UpdateService(_root, http).LookAsync("1.0.0"));
        }

        [Fact]
        public void TheOriginalLaunchersLibrariesGoAwayWithIt()
        {
            Put("AstroHybrid.exe.config", "redirects");
            Put("System.Text.Json.dll", "library");
            Assert.Null(UpdateService.Sweep(_root));
            Assert.False(File.Exists(Path.Combine(_root, "AstroHybrid.exe.config")));
            Assert.False(File.Exists(Path.Combine(_root, "System.Text.Json.dll")));
            StillTheOldVersion();
        }

        private sealed class Server(byte[] content) : HttpMessageHandler
        {
            public int CutAt, Requests;
            public long AskedFrom;
            public HttpStatusCode Status = HttpStatusCode.OK;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                Requests++;
                AskedFrom = request.Headers.Range?.Ranges.First().From ?? 0;
                var body = content[(int)AskedFrom..(CutAt > 0 ? CutAt : content.Length)];
                return Task.FromResult(new HttpResponseMessage(AskedFrom > 0 ? HttpStatusCode.PartialContent : Status) { Content = new ByteArrayContent(body) });
            }
        }
    }
}
