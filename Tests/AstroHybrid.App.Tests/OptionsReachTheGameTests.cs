using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Astroport;
using Xunit;

namespace AstroHybrid.App.Tests
{
    /// <summary>An option that changes nothing in what the game receives does nothing.</summary>
    public sealed class OptionsReachTheGameTests : IDisposable
    {
        private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "astroport-reach-" + Guid.NewGuid().ToString("N"))).FullName;
        private readonly Session _session;
        private readonly HardwareInfo _pc = new() { ScreenWidth = 3440, ScreenHeight = 1440, RefreshRate = 240 };

        public OptionsReachTheGameTests()
        {
            _pc.Gpus.Add(new GpuAdapter { Name = "NVIDIA GeForce RTX 5070 Ti", Vendor = "NVIDIA", VramMb = 16000, IsDiscrete = true, RtxSeries = 50, SupportsDlss = true, SupportsFrameGeneration = true, SupportsReflex = true, SupportsXess = true, MaxFrameGenMultiplier = 4 });
            _pc.Gpus.Add(new GpuAdapter { Name = "AMD Radeon(TM) Graphics", Vendor = "AMD", VramMb = 512 });
            _pc.SelectGpu(-1);
            var run = Directory.CreateDirectory(Path.Combine(_root, "Build", "RunHybrid")).FullName;
            foreach (var light in new[] { "", "-NonRT" })
                foreach (var wide in new[] { "", "-Ultrawide", "-SuperUltrawide" })
                    foreach (var soft in light == "" ? new[] { "" } : new[] { "", "-SoftAssert" })
                        File.WriteAllBytes(Path.Combine(run, $"AstroBot{light}{wide}{soft}.exe"), wide == "" ? new byte[] { 0xC3 } : NativeUltrawidePatcherTests.CreateNativeVariantFixture(wide == "-SuperUltrawide"));
            File.WriteAllText(Path.Combine(run, "astrohybrid-game.json"), $"{{\"TitleId\":\"PPSA21567\",\"Version\":\"01.019.000\",\"RealTimeSpeed\":true,\"UltrawidePatchVersion\":{NativeUltrawidePatcher.CurrentPatchVersion}}}");
            // What comes in the package beside the game: without it these options stay off.
            foreach (var part in new[] { "sl.interposer", "sl.common", "sl.dlss_g", "sl.reflex", "sl.pcl", "nvngx_dlssg", "amd_fidelityfx_loader_vk", "amd_fidelityfx_framegeneration_vk", "libxess" })
                File.WriteAllBytes(Path.Combine(run, part + ".dll"), new byte[] { 0 });
            _session = new Session(_root) { Pc = _pc };
        }

        public void Dispose() => GameSetup.DeleteTree(_root);

        // What the launcher does by itself, before or beside the game.
        private static readonly string[] Launcher = { "launcher-language", "update-auto", "shader-mode", "fg-rtx30" };
        // These change the game's own files instead: ForkPatchesTests and ControllerPromptsTests look at them.
        private static readonly string[] Files = { "physics", "prompts" };
        /// <summary>Automatic is one of the others until the PC changes: DLSS and no early sending on a GeForce RTX, the first card, the language of Windows.</summary>
        private static bool SameHere(string id, double a, double b) => (id, a, b) is ("upscaler", -1, 1) or ("staging", -1, 0) or ("gpu", -1, 0) or ("language", -1, _);

        /// <summary>Settings from which each option has something to change: some only count next to others.</summary>
        private static readonly AppSettings[] Starts =
        {
            new() { Upscale = 1, Fps = 0 },
            new() { Upscale = 2, Fullscreen = false, HdrMode = HdrOptions.On, Lighting = 1 },
            new() { Upscale = 1, FrameGenMode = 2, FrameGenTarget = 0 },
            new() { Upscale = 1, FrameGenMode = 1, FrameGenTarget = 2 },
            new() { Upscale = 1, Size = 5, Fixed4K = true },
            new() { Upscale = 0, Size = 3, Controller = 1 },
            new() { Upscale = 3, Size = 3, Controller = KeyBindings.KeyboardControllerIndex },
        };

        /// <summary>The variables and the words of the files they point at, with HDR off and on in Windows.</summary>
        private string Given(AppSettings settings) => string.Join("\n", new[] { false, true }.Select(on => Given(settings, new HdrDisplayInfo { HdrOn = on, MaxLuminance = 1000, MaxFullFrameLuminance = 250, Width = 3440, Height = 1440, IsPrimary = true })));

        private string Given(AppSettings settings, HdrDisplayInfo display)
        {
            try
            {
                // The scenery is a change in the game's own program; ForkPatchesTests looks at its bytes.
                var scenery = string.Join(",", settings.ModdedGraphics.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + p.Value));
                var given = new LauncherService(_root) { HdrDisplayProbe = () => display }.BuildEnvironmentVariables(settings, _pc.SelectedGpu?.Name, _pc.SelectedGpu?.Vendor);
                return scenery + string.Join("\n", given.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value + Words(Path.Combine(_root, "Build", "RunHybrid", p.Value))));
            }
            catch (Exception ex) { return ex.GetBaseException().Message; }
        }

        private static string Words(string file) => File.Exists(file) && new FileInfo(file).Length < 1 << 20 ? " " + File.ReadAllText(file) : "";

        [Fact]
        public void EveryValueOfEveryOptionChangesWhatTheGameReceives()
        {
            var wrong = new List<string>();
            foreach (var option in Options.All.Where(o => o.Kind != Kind.Action && !Launcher.Contains(o.Id) && !Files.Contains(o.Id)))
            {
                var values = option.Kind switch
                {
                    Kind.Switch => new[] { 0.0, 1 },
                    Kind.Amount => new[] { option.Range.From, option.Range.From + option.Range.Step, option.Range.To },
                    _ => Enumerable.Range(0, option.Choices!(_session).Count).Select(i => (double)(option.Values?.Invoke(_session)[i] ?? i)).ToArray(),
                };
                var same = (from a in Enumerable.Range(0, values.Length) from b in Enumerable.Range(a + 1, values.Length - a - 1) where !SameHere(option.Id, values[a], values[b]) select (a, b)).ToList();
                foreach (var start in Starts)
                {
                    if (same.Count == 0) break;
                    var given = values.Select(value =>
                    {
                        var settings = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(start))!;
                        option.Write(settings, value);
                        _pc.SelectGpu(settings.Gpu);
                        _session.Resolve(settings);
                        return Given(settings);
                    }).ToArray();
                    same.RemoveAll(p => given[p.a] != given[p.b]);
                }
                wrong.AddRange(same.Select(p => $"{option.Id}: {values[p.a]} and {values[p.b]} give the game the same"));
            }
            _pc.SelectGpu(-1);
            Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        }
    }
}
