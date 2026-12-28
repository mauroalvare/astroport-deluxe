using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using AstroHybrid.Tests;
using Astroport.Linux;
using Xunit;

namespace AstroHybrid.Linux.Tests;

/// <summary>With real processes and permissions: these only run on Linux.</summary>
public sealed class RunTests : IDisposable
{
    private const UnixFileMode Program = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private readonly (byte[] Original, byte[] Patched) _first = RenderResolutionFixture.CreateTierLocked(tier: 0), _second = RenderResolutionFixture.CreateTierLocked(tier: 1);
    private readonly Installation _here;
    private readonly LinuxGame _game;

    public RunTests()
    {
        _here = new(_first.Original);
        _game = _here.Game();
        File.Delete(Path.Combine(_here.Hybrid, "AstroBot-NonRT"));
        File.Delete(Path.Combine(_here.Hybrid, "AstroBot-NonRT-SoftAssert"));
    }

    public void Dispose() => _here.Dispose();

    private LinuxSettings Settings() => new() { GamePath = _here.Root, DirectAudio = false, Lighting = 1 };
    private void Says(string python) => File.WriteAllText(_game.Script, python);
    private async Task<(int Code, List<string> Lines)> Play(LinuxSettings settings)
    {
        var lines = new List<string>();
        void Take(string line) { lock (lines) lines.Add(line); }
        _game.Said += Take;
        try { return (await _game.PlayAsync(settings).WaitAsync(TimeSpan.FromSeconds(20)), lines); }
        finally { _game.Said -= Take; }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task AFixedResolutionRunsItsOwnExecutable(int tier)
    {
        if (!OperatingSystem.IsLinux()) return;
        var source = Path.Combine(_here.Hybrid, "AstroBot");
        File.SetUnixFileMode(source, Program);
        var name = tier == 1 ? "AstroBot-Fixed1080p" : "AstroBot-Fixed1368p";
        Says($"""
            import sys
            assert sys.argv[sys.argv.index("--exe") + 1] == "{name}"
            print("last word", flush=True)
            print("last error", file=sys.stderr, flush=True)
            sys.exit(17)
            """);
        var settings = Settings();
        (settings.Fixed1080p, settings.Fixed1368p) = (tier == 1, tier == 2);
        var (code, lines) = await Play(settings);
        Assert.Equal(17, code);
        Assert.Contains("last word", lines);
        Assert.Contains("last error", lines);
        var made = Path.Combine(_here.Hybrid, name);
        Assert.Equal(tier == 1 ? _first.Patched : _second.Patched, File.ReadAllBytes(made));
        Assert.Equal(Program, File.GetUnixFileMode(made));
        Assert.Equal(_first.Original, File.ReadAllBytes(source));
    }

    [Fact]
    public void AnExecutableThatDoesNotFitKeepsWhatThereWas()
    {
        var source = Path.Combine(_here.Hybrid, "AstroBot");
        var (other, _) = RenderResolutionFixture.CreateTierLocked(selection: "80B8D58A30000074108B80B093300039C80F846FFDFFFFEB0E8B83F423000039C8");
        File.WriteAllBytes(source, other);
        File.WriteAllText(Path.Combine(_here.Hybrid, "AstroBot-Fixed1080p"), "earlier");
        var settings = Settings();
        settings.Fixed1080p = true;
        Assert.ThrowsAny<Exception>(() => _game.Arguments(settings));
        Assert.Equal("earlier", File.ReadAllText(Path.Combine(_here.Hybrid, "AstroBot-Fixed1080p")));
        Assert.Equal(other, File.ReadAllBytes(source));
    }

    [Fact]
    public async Task AnFsrThatThisCardDoesNotRunFallsBackAndSaysIt()
    {
        if (!OperatingSystem.IsLinux()) return;
        Says("import sys\ni = sys.argv.index(\"ASTROHYBRID_FSR\")\nprint(\"FSR=\" + sys.argv[i + 1], flush=True)\n");
        var settings = Settings();
        settings.Fsr = "fsr4";
        var (_, lines) = await Play(settings);
        Assert.Contains("FSR=0", lines);
        Assert.Contains(lines, l => l.StartsWith("FSR (fsr4) unavailable"));
    }

    [Fact]
    public async Task ThePreparationKeepsEveryLineOfBothStreams()
    {
        if (!OperatingSystem.IsLinux()) return;
        Says("""
            import sys, threading
            def emit(stream, prefix):
                for n in range(2000):
                    print(f"{prefix}{n}", file=stream, flush=True)
            a = threading.Thread(target=emit, args=(sys.stdout, "out-"))
            b = threading.Thread(target=emit, args=(sys.stderr, "err-"))
            a.start(); b.start(); a.join(); b.join()
            """);
        var lines = new List<string>();
        await _game.ToolAsync(["setup"], lines.Add).WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(4000, lines.Distinct().Count());
        Says("import sys\nprint('no room left', file=sys.stderr)\nsys.exit(3)\n");
        Assert.Equal("no room left", (await Assert.ThrowsAsync<InvalidOperationException>(() => _game.ToolAsync(["setup"]))).Message);
    }

    [Fact]
    public async Task ThePreparationGoesFromTheCopyToReady()
    {
        if (!OperatingSystem.IsLinux()) return;
        var copy = Directory.CreateDirectory(Path.Combine(_here.Root, "copy", "sce_sys")).Parent!.FullName;
        File.WriteAllText(Path.Combine(copy, "sce_sys", "param.json"), "{\"contentVersion\":\"01.019.000\",\"titleId\":\"PPSA21567\"}");
        Says("""
            import sys
            for line in ("== unwrapping eboot.bin", "== unwrapping sce_module/libc.prx", "== relinking to Linux ELFs", "== done.") if "--hybrid" not in sys.argv else ("== variants written: AstroBot",):
                print(line, flush=True)
            """);
        var seen = new List<int>();
        var features = await new InstallationManager(_here.Root, new SettingsManager(_here.Root)).SetupAsync(copy, new InlineProgress<(int Percent, string Message)>(p => seen.Add(p.Percent)));
        Assert.Equal(("01.019.000", "PPSA21567"), (features.Version, features.TitleId));
        Assert.Equal([2, 6, 18, 36, 80, 96, 100], seen.Distinct());
        Assert.Contains("== relinking", File.ReadAllText(Path.Combine(_here.Root, "Logs", "setup.log")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new InstallationManager(_here.Root, new SettingsManager(_here.Root)).SetupAsync(Path.Combine(copy, "game.zar")));
    }

    /// <summary>What was prepared goes; the copy behind the links, the progress and what came in the download stay.</summary>
    [Fact]
    public async Task RemovingTheGameNeverTouchesTheCopy()
    {
        if (!OperatingSystem.IsLinux()) return;
        var copy = Directory.CreateDirectory(Path.Combine(_here.Root, "copy", "data")).Parent!.FullName;
        File.WriteAllText(Path.Combine(copy, "data", "level.bin"), "level");
        var run = Directory.CreateDirectory(Path.Combine(_here.Root, "Build", "Run", "app0")).FullName;
        File.CreateSymbolicLink(Path.Combine(run, "eboot.bin"), Path.Combine(copy, "data", "level.bin"));
        Directory.CreateSymbolicLink(Path.Combine(run, "data"), Path.Combine(copy, "data"));
        Directory.CreateSymbolicLink(Path.Combine(_here.Hybrid, "app0"), run);
        var progress = Directory.CreateDirectory(Path.Combine(_here.Hybrid, "_sd_mem")).FullName;
        File.WriteAllText(Path.Combine(progress, "save.bin"), "progress");
        await new InstallationManager(_here.Root, new SettingsManager(_here.Root)).UninstallAsync();
        Assert.Equal("level", File.ReadAllText(Path.Combine(copy, "data", "level.bin")));
        Assert.Equal("progress", File.ReadAllText(Path.Combine(progress, "save.bin")));
        Assert.False(Path.Exists(Path.Combine(_here.Hybrid, "app0")));
        Assert.False(Path.Exists(run));
        Assert.False(_game.Prepared);
    }

    [Fact]
    public async Task ANewVersionReplacesTheProgramWhileItRunsAndKeepsItsPermissions()
    {
        if (!OperatingSystem.IsLinux()) return;
        var root = _here.Root;
        var program = Path.Combine(root, "AstroHybrid");
        File.Copy("/bin/sleep", program);
        File.SetUnixFileMode(program, Program);
        File.WriteAllText(Path.Combine(root, UpdateService.ListName), "Astroport Deluxe 1.0.0\nAstroHybrid\n");
        var package = Package(("AstroHybrid", "/bin/true"), ("Tools/linux/helper.sh", null));
        using var running = Process.Start(new ProcessStartInfo(program, "60") { UseShellExecute = false })!;
        try
        {
            var name = "Astroport-Deluxe-1.0.1-Linux-x64.tar.gz";
            using var http = new HttpClient(new Bytes(package));
            var updates = new UpdateService(root, http);
            await updates.PrepareAsync(new UpdateInfo
            {
                Version = "1.0.1", DownloadUrl = $"https://github.com/{UpdateService.Repository}/releases/download/v1.0.1/{name}", FileName = name,
                FileSize = package.Length, Sha256 = Convert.ToHexString(SHA256.HashData(package)),
            });
            Assert.True(UpdateService.Apply(root, "1.0.0"));
            Assert.False(running.HasExited);
        }
        finally { running.Kill(); running.WaitForExit(); }
        Assert.Equal(File.ReadAllBytes("/bin/true"), File.ReadAllBytes(program));
        using var next = Process.Start(program);
        Assert.True(next.WaitForExit(5000) && next.ExitCode == 0);
        Assert.True((File.GetUnixFileMode(Path.Combine(root, "Tools", "linux", "helper.sh")) & UnixFileMode.UserExecute) != 0);
    }

    private static byte[] Package(params (string Name, string? From)[] files)
    {
        var folder = Directory.CreateTempSubdirectory("astroport-package-").FullName;
        try
        {
            foreach (var (name, from) in files)
            {
                var file = Path.Combine(folder, name);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                if (from is not null) File.Copy(from, file); else File.WriteAllText(file, "#!/bin/sh\nexit 0\n");
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(file, Program);
            }
            File.WriteAllText(Path.Combine(folder, UpdateService.ListName), string.Join('\n', files.Select(f => f.Name).Prepend("Astroport Deluxe 1.0.1")) + "\n");
            using var memory = new MemoryStream();
            using (var gzip = new GZipStream(memory, CompressionLevel.Fastest, true)) TarFile.CreateFromDirectory(folder, gzip, false);
            return memory.ToArray();
        }
        finally { Directory.Delete(folder, true); }
    }

    private sealed class Bytes(byte[] content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request, Content = new ByteArrayContent(content) });
    }

    private static ProcessStartInfo Python(string code) =>
        new("python3") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { "-c", code } };

    [Fact]
    public void ADebuggerThatTalksALotOrNeverEndsDoesNotStopTheReport()
    {
        if (!OperatingSystem.IsLinux()) return;
        var said = LinuxGame.CollectDebuggerOutput(Python("import sys; sys.stderr.write('x' * 262144); sys.stderr.flush(); print('stdout-complete')"), TimeSpan.FromSeconds(5));
        Assert.Contains("stdout-complete", said);
        Assert.Contains(new string('x', 262144), said);
        var clock = Stopwatch.StartNew();
        Assert.Contains("debugger timed out", LinuxGame.CollectDebuggerOutput(Python("import time; time.sleep(60)"), TimeSpan.FromMilliseconds(250)));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5));
    }
}
