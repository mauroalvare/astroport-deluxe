using System.Text.Json;
using System.Text.Json.Nodes;
using AstroHybrid.App.Models;
using AstroHybrid.Tests;
using Astroport.Linux;
using Xunit;

namespace AstroHybrid.Linux.Tests;

/// <summary>
/// The game must get exactly what the original Linux launcher gave it. The reference was written by that launcher itself, with 122
/// settings files on a card with FSR 3.1.
/// </summary>
public sealed class OldLauncherTests : IDisposable
{
    private readonly Installation _here = new(RenderResolutionFixture.CreateTierLocked(tier: 0).Original);
    public void Dispose() => _here.Dispose();

    private static JsonArray Reference() => JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "Tests", "Fixtures", "old-linux-launcher.json")))!.AsArray();

    private string[] Given(LinuxSettings settings) =>
        _here.Game().Arguments(settings).Select(a => a.Replace(_here.Root, "{root}").Replace('\\', '/')).ToArray();

    private LinuxSettings Saved(JsonNode one)
    {
        var settings = one["settings"]!.Deserialize(LinuxJson.Default.LinuxSettings)!;
        settings.GamePath = _here.Root;
        return settings;
    }

    [Fact]
    public void TheSameSettingsGiveTheGameTheSame()
    {
        var wrong = new List<string>();
        foreach (var one in Reference())
        {
            string[] expected = one!["arguments"]!.AsArray().Select(a => (string)a!).ToArray();
            Compare("as they were", Given(Saved(one)));
            // Through what this launcher saves, as whoever comes from the original plays. Their own variables go to a file of their own.
            var kept = LinuxSettings.From(Saved(one).ToApp());
            kept.ExtraEnv = Saved(one).ExtraEnv;
            Compare("imported", Given(kept));
            void Compare(string how, string[] given)
            {
                if (!given.SequenceEqual(expected))
                    wrong.Add($"{one["settings"]!.ToJsonString()} {how}: gives [{string.Join(' ', given.Except(expected))}], gave [{string.Join(' ', expected.Except(given))}]");
            }
        }
        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }

    [Theory]
    [InlineData(1366, 768, false, 1280, 720)]
    [InlineData(3840, 1600, true, 3440, 1440)]
    [InlineData(0, 0, false, 1920, 1080)]
    public void ASizeThatIsNotInTheListBecomesTheNearestOfItsShape(int width, int height, bool wide, int nearestWidth, int nearestHeight)
    {
        var kept = LinuxSettings.From(new LinuxSettings { Width = width, Height = height, Ultrawide = wide }.ToApp());
        Assert.Equal((nearestWidth, nearestHeight), (kept.Width, kept.Height));
        Assert.Equal(wide, kept.Ultrawide);
    }

    [Fact]
    public void AutomaticFsrIsTheNewestThatThisCardRuns()
    {
        var settings = new LinuxSettings { GamePath = _here.Root, Fsr = "fsr" };
        Assert.Contains("fsr3", Given(settings));
    }

    /// <summary>"TriggerState" was a checkbox until 1.2.41: a saved "off" must not take L2/R2 away from the game (#534).</summary>
    [Fact]
    public void ASavedOffDoesNotTakeTheTriggersAway()
    {
        var given = Given(new LinuxSettings { GamePath = _here.Root });
        Assert.Equal("1", given[Array.IndexOf(given, "APS5_PAD_TRIGGER_STATE") + 1]);
    }
}

internal static class Repository
{
    public static string Root { get; } = Find();

    private static string Find()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "Launcher", "Astroport.csproj"))) folder = folder.Parent;
        return folder?.FullName ?? throw new DirectoryNotFoundException("The repository was not found above " + AppContext.BaseDirectory);
    }
}

/// <summary>A prepared installation with every executable and FSR 3.1, in a folder of its own.</summary>
internal sealed class Installation : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("astroport-linux-").FullName;
    public string Hybrid => Path.Combine(Root, "Build", "RunHybrid");

    public static readonly VulkanDevices.DeviceCapabilities Card = new(Available: true, Index: 0, Name: "AMD Radeon 680M", IsDiscrete: false, ApiVersion: "1.3.296", DriverVersion: 0x06000000,
        HasComputeQueue: true, HasComputeShaderDerivatives: true, HasCooperativeMatrix: false, HasShaderFloat8: false);

    public Installation(byte[] game)
    {
        Directory.CreateDirectory(Path.Combine(Hybrid, "libs"));
        Directory.CreateDirectory(Path.Combine(Root, "Tools", "linux"));
        foreach (var name in new[] { "", "-NonRT", "-NonRT-SoftAssert", "-Ultrawide", "-SuperUltrawide", "-NonRT-Ultrawide", "-NonRT-Ultrawide-SoftAssert", "-NonRT-SuperUltrawide", "-NonRT-SuperUltrawide-SoftAssert" })
            File.WriteAllBytes(Path.Combine(Hybrid, "AstroBot" + name), game);
        Runtime(true);
        File.WriteAllText(Path.Combine(Hybrid, "libs", "libAstroHybridHost.prx"), "");
        Library("Build/fsr3/libamd_fidelityfx_fsr3_vk.so");
    }

    public void Runtime(bool fsr) => File.WriteAllText(Path.Combine(Hybrid, "libs", "kyty_gpu.so"), fsr ? "stub ASTROHYBRID_LINUX_FSR_UPSCALER_V1" : "stub");

    public string Library(string name, byte[]? content = null)
    {
        var file = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, content ?? Elf());
        return Path.GetDirectoryName(file)!;
    }

    private static byte[] Elf()
    {
        var bytes = new byte[64];
        (bytes[0], bytes[1], bytes[2], bytes[3], bytes[4], bytes[5], bytes[6], bytes[16], bytes[18]) = (0x7F, (byte)'E', (byte)'L', (byte)'F', 2, 1, 1, 3, 62);
        return bytes;
    }

    public LinuxGame Game(VulkanDevices.DeviceCapabilities? card = null) => new(Root) { FsrDeviceOverride = card ?? Card, FsrLoaderProbeOverride = _ => (true, null) };

    public void Dispose() => Directory.Delete(Root, true);
}
