using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Astroport;
using Astroport.Text;
using Xunit;

namespace AstroHybrid.App.Tests
{
    /// <summary>Every setting has one place in the launcher, and every control writes what it shows.</summary>
    public sealed class CatalogTests : IDisposable
    {
        private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "astroport-catalog-" + Guid.NewGuid().ToString("N"))).FullName;
        private readonly Session _session;

        public CatalogTests()
        {
            var pc = new HardwareInfo { ScreenWidth = 3440, ScreenHeight = 1440, RefreshRate = 240 };
            pc.Gpus.Add(new GpuAdapter { Name = "NVIDIA GeForce RTX 5070 Ti", Vendor = "NVIDIA", VramMb = 16000, IsDiscrete = true, RtxSeries = 50, SupportsDlss = true, SupportsFrameGeneration = true, SupportsReflex = true, MaxFrameGenMultiplier = 4 });
            pc.Gpus.Add(new GpuAdapter { Name = "AMD Radeon(TM) Graphics", Vendor = "AMD", VramMb = 512 });
            pc.SelectGpu(-1);
            _session = new Session(_root) { Pc = pc };
        }

        public void Dispose() => GameSetup.DeleteTree(_root);

        // Written by the program itself, or changed together with another setting; none is a choice of the player.
        private static readonly string[] Internal =
        {
            "fpsv", "installPath", "gameDumpPath", "gameVersion", "gameTitleId", "installationManifest", "firstRunComplete", "lastLaunched",
            "lastUpdateCheck", "ignoredUpdateVersion", "keyBindings", "fgtarget", "upscaleAuto", "fgAuto", "applyBestOnStart", "moddedGraphics", "ultrawide",
        };

        private static JsonObject Json(AppSettings settings) => JsonNode.Parse(JsonSerializer.Serialize(settings))!.AsObject();

        /// <summary>Each scenery setting is a setting of its own, although they are saved together.</summary>
        private static Dictionary<string, string?> Flat(AppSettings settings)
        {
            var all = Json(settings).Where(p => p.Key != "moddedGraphics").ToDictionary(p => p.Key, p => p.Value?.ToJsonString());
            foreach (var pair in settings.ModdedGraphics) all["moddedGraphics." + pair.Key] = pair.Value.ToString();
            return all;
        }

        private IEnumerable<double> Values(Option option) => option.Kind switch
        {
            Kind.Action => Array.Empty<double>(),
            Kind.Switch => new[] { 0.0, 1 },
            Kind.Amount => new[] { option.Range.From, option.Range.From + option.Range.Step, option.Range.To },
            _ => Enumerable.Range(0, option.Choices!(_session).Count).Select(i => (double)(option.Values?.Invoke(_session)[i] ?? i)),
        };

        [Fact]
        public void EveryOptionHasItsOwnNameAndWords()
        {
            Assert.Empty(Options.All.GroupBy(o => o.Id).Where(g => g.Count() > 1).Select(g => g.Key));
            Assert.All(Options.All, o =>
            {
                Assert.False(o.Name.Empty, o.Id);
                Assert.False(o.Line.Empty && o.LineNow(_session).Empty, o.Id + " does not say what it changes");
            });
        }

        [Fact]
        public void EveryControlReadsBackWhatItWrites()
        {
            var wrong = new List<string>();
            foreach (var option in Options.All)
                foreach (var value in Values(option))
                {
                    var settings = new AppSettings();
                    option.Write(settings, value);
                    if (option.Kind is Kind.Picker or Kind.Segments && option.Choices!(_session)[Values(option).ToList().IndexOf(value)].Closed != null) continue;
                    settings.Sanitize();
                    var read = option.Read(settings);
                    if (Math.Abs(read - value) > 0.0001) wrong.Add($"{option.Id}: wrote {value}, reads {read}");
                }
            Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        }

        [Fact]
        public void EverySettingHasOnePlace()
        {
            var places = new Dictionary<string, HashSet<string>>();
            foreach (var option in Options.All)
                foreach (var start in new[] { new AppSettings(), new AppSettings { VSync = false, HdrMode = 0, Upscale = 2, FrameGenMode = 2, SkipIntro = true } })
                    foreach (var value in Values(option))
                    {
                        var settings = JsonSerializer.Deserialize<AppSettings>(Json(start).ToJsonString())!;
                        var before = Flat(start);
                        option.Write(settings, value);
                        foreach (var after in Flat(settings))
                            if (!before.TryGetValue(after.Key, out var old) || old != after.Value) (places.TryGetValue(after.Key, out var ids) ? ids : places[after.Key] = new HashSet<string>()).Add(option.Id);
                    }
            var none = Json(new AppSettings()).Select(p => p.Key).Except(places.Keys).Except(Internal).ToList();
            Assert.True(none.Count == 0, "without a place: " + string.Join(", ", none));
            var many = places.Where(p => p.Value.Count > 1 && !Shared.Contains(p.Key)).Select(p => p.Key + " in " + string.Join(" and ", p.Value)).ToList();
            Assert.True(many.Count == 0, "in more than one place: " + string.Join("; ", many));
        }

        // The models NVIDIA no longer recommends are chosen in Advanced.
        private static readonly string[] Shared = { "dlssPreset" };

        [Fact]
        public void DlssModelsKeepTheirSavedPositions()
        {
            var expected = new Dictionary<int, string> { [0] = "default", [1] = "E", [2] = "F", [3] = "J", [4] = "K", [5] = "L", [6] = "M" };
            var (current, old) = (Options.All.Single(o => o.Id == "dlss-model"), Options.All.Single(o => o.Id == "dlss-old"));
            foreach (var pair in expected)
            {
                var variables = new LauncherService(_root) { HdrDisplayProbe = () => null }.BuildEnvironmentVariables(new AppSettings { Upscale = 1, DlssPreset = pair.Key }, null, "NVIDIA");
                Assert.Equal(pair.Value, variables["ASTROHYBRID_DLSS_PRESET"]);
                _session.Settings.DlssPreset = pair.Key;
                var label = (pair.Key is 1 or 2 ? old : current).Say(pair.Key);
                if (pair.Key > 0) Assert.Contains(pair.Value, label);
            }
        }

        [Fact]
        public void ProfilesOnlyWriteValuesTheControlsCanShow()
        {
            foreach (var profile in Profiles.All)
            {
                var settings = new AppSettings();
                profile.Apply(settings, _session);
                var saved = Json(settings).ToJsonString();
                settings.Sanitize();
                Assert.Equal(saved, Json(settings).ToJsonString());
                Assert.All(Options.All.Where(o => o.Room == Room.Graphics && o.Kind is Kind.Segments or Kind.Picker), o =>
                    Assert.True(o.Room != Room.Graphics || Values(o).Contains(o.Read(settings)), $"{profile.Name.English}: {o.Id} = {o.Read(settings)}"));
            }
        }

        [Fact]
        public void EveryLanguageHasTheSameTextsWithTheSameValues()
        {
            var files = Directory.GetFiles(Path.Combine(Repository.Root, "Launcher", "Text", "Languages"), "*.json")
                .ToDictionary(f => Path.GetFileNameWithoutExtension(f), f => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(f))!);
            Assert.Equal(Tongue.All.Select(t => t.Code).Where(c => c != "en").OrderBy(c => c), files.Keys.OrderBy(c => c));
            var all = files.Values.SelectMany(f => f.Keys).Where(k => !k.StartsWith("?")).ToHashSet();
            var wrong = new List<string>();
            foreach (var file in files)
            {
                wrong.AddRange(all.Except(file.Value.Keys).Select(t => $"{file.Key} lacks: {t}"));
                wrong.AddRange(file.Value.Where(p => !p.Key.StartsWith("?") && (p.Value.Trim().Length == 0 || Holes(p.Key) != Holes(p.Value))).Select(p => $"{file.Key} differs: {p.Key} -> {p.Value}"));
            }
            Assert.True(wrong.Count == 0, string.Join("\n", wrong.Take(40)) + "\n" + wrong.Count);
        }

        private static string Holes(string text) => string.Join(",", Regex.Matches(text, @"\{\d\}").Select(m => m.Value).Distinct().OrderBy(v => v));
    }
}
