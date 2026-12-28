using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Xunit;

namespace AstroHybrid.App.Tests
{
    /// <summary>
    /// The new launcher must give the game exactly what the previous one gave it for the same saved settings. The reference
    /// was written by the previous program itself (Tools/launcher/old-variables.ps1): 487 settings files on three cards.
    /// </summary>
    public sealed class OldLauncherTests : IDisposable
    {
        private readonly string _all = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "astroport-old-" + Guid.NewGuid().ToString("N"))).FullName;

        public void Dispose() => GameSetup.DeleteTree(_all);

        /// <summary>A new installation with these settings: building the variables leaves notes in it.</summary>
        private string Installation(int number, JsonObject saved)
        {
            var root = Path.Combine(_all, number.ToString());
            var run = Directory.CreateDirectory(Path.Combine(root, "Build", "RunHybrid")).FullName;
            foreach (var light in new[] { "", "-NonRT" })
                foreach (var wide in new[] { "", "-Ultrawide", "-SuperUltrawide" })
                    foreach (var soft in light == "" ? new[] { "" } : new[] { "", "-SoftAssert" })
                        File.WriteAllBytes(Path.Combine(run, $"AstroBot{light}{wide}{soft}.exe"), new byte[] { 0xC3 });
            File.WriteAllText(Settings(root), saved.ToJsonString());
            return root;
        }

        private static string Settings(string root) => Path.Combine(root, "Build", "astrohybrid-settings.json");

        private static JsonObject With(JsonObject plain, JsonNode? changes)
        {
            var all = plain.DeepClone().AsObject();
            foreach (var change in changes!.AsObject()) all[change.Key] = change.Value?.DeepClone();
            return all;
        }

        /// <summary>The launcher of the last build before this one, and the one of the official 1.2.41.</summary>
        private const string Previous = "old-launcher.json", Official = "official-1.2.41.json";
        private static JsonNode[] Reference(string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "Tests", "Fixtures", name)))!.AsArray()
            // 1.2.41 had eleven sizes: nobody can have saved the two that came later.
            .Where(c => name != Official || !(c!["settings"]!["size"] is { } size && c["settings"]!.AsObject().Count == 1 && (int)size > 10)).Select(c => c!).ToArray();

        private static Dictionary<string, string?> Texts(JsonNode? node) => node!.AsObject().ToDictionary(p => p.Key, p => p.Value?.GetValue<string>());

        [Theory]
        [InlineData(Previous)]
        [InlineData(Official)]
        public void TheGameGetsWhatThePreviousLauncherGaveIt(string reference)
        {
            var cases = Reference(reference);
            // The official launcher does not know what came after it; of the rest, nothing may change.
            var known = reference == Official ? cases.SelectMany(c => c!["variables"]!.AsObject().Select(v => v.Key)).ToHashSet() : null;
            var plain = cases[0]!["settings"]!.AsObject();
            var usual = Texts(cases[0]!["variables"]);
            var wrong = new List<string>();
            for (var i = 0; i < cases.Length; i++)
            {
                var one = cases[i]!;
                var saved = With(plain, one["settings"]);
                var root = Installation(i, saved);
                var expected = new Dictionary<string, string?>(usual);
                foreach (var change in Texts(one["variables"])) { if (change.Value == null) expected.Remove(change.Key); else expected[change.Key] = change.Value; }

                var settings = new SettingsManager(root).Load();
                Dictionary<string, string> given;
                try { given = new LauncherService(root) { HdrDisplayProbe = () => null }.BuildEnvironmentVariables(settings, (string)one["card"]!, (string)one["maker"]!); }
                catch (Exception ex) { given = new Dictionary<string, string> { ["error"] = ex.GetBaseException().Message }; }
                if (given.TryGetValue("error", out var error))
                {
                    // Which of the game's instructions was missing is told after the first sentence, and depends on the version.
                    static string First(string text) => text.Split(". ")[0];
                    if (!expected.TryGetValue("error", out var before) || First(before!) != First(error)) wrong.Add($"{one["settings"]}: {error}");
                    continue;
                }
                // The game follows the language of Windows here, which is not the same on every computer.
                if ((int)saved["language"]! < 0) { given.Remove("ANYPS5_LANGUAGE"); expected.Remove("ANYPS5_LANGUAGE"); }
                foreach (var key in given.Keys.Union(expected.Keys).OrderBy(k => k))
                {
                    if (known?.Contains(key) == false) continue;
                    var now = given.TryGetValue(key, out var value) ? value.Replace(root, "{root}") : null;
                    var then = expected.TryGetValue(key, out var old) ? old : null;
                    if (reference == Official && Meant(key, then, now)) continue;
                    if (now != then) wrong.Add($"{one["card"]} {one["settings"]!.ToJsonString()}: {key} was '{then}' and is '{now}'");
                }
            }
            Assert.True(cases.Length > 350);
            Assert.True(wrong.Count == 0, string.Join("\n", wrong.Take(40)) + "\n" + wrong.Count);
        }

        /// <summary>What is given otherwise than in 1.2.41 on purpose.</summary>
        private static bool Meant(string key, string? then, string? now) => (key, then, now) switch
        {
            ("ASTROHYBRID_TILT_TOGGLE", null, "0") => true, // not said and off are the same
            ("APS5_PAD_TRIGGER_STATE", "0", "1") => true, // without it the sponge, the Gatcha and the end of some levels did not answer
            ("ASTROHYBRID_EXE", null, "AstroBot-Ultrawide.exe") => true, // a 21:9 size with the ultrawide switch off ran the 16:9 one
            _ => false,
        };

        [Theory]
        [InlineData(Previous)]
        [InlineData(Official)]
        public void EverySettingOfAnEarlierInstallationIsKept(string reference)
        {
            var cases = Reference(reference);
            var plain = cases[0]!["settings"]!.AsObject();
            for (var i = 0; i < cases.Length; i++)
            {
                var saved = With(plain, cases[i]!["settings"]);
                var expected = With(saved, cases[i]!["kept"]);
                var root = Installation(i, saved);

                var store = new SettingsManager(root);
                store.Save(store.Load());

                var kept = JsonNode.Parse(File.ReadAllText(Settings(root)))!.AsObject();
                foreach (var setting in expected.Where(e => e.Key != "triggerState")) // it always has to be on, so it is no longer asked
                    Assert.True(kept.ContainsKey(setting.Key) && (JsonNode.DeepEquals(setting.Value, kept[setting.Key]) || Same(setting.Value, kept[setting.Key])),
                        $"{cases[i]!["settings"]!.ToJsonString()}: {setting.Key} was {setting.Value?.ToJsonString()} and is {kept[setting.Key]?.ToJsonString()}");
            }
        }

        private static bool Same(JsonNode? a, JsonNode? b) => a is JsonValue x && b is JsonValue y &&
            x.GetValueKind() == JsonValueKind.Number && y.GetValueKind() == JsonValueKind.Number && double.Parse(x.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture) == double.Parse(y.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture);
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
}
