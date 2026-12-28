using System.Text.Json;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Xunit;

namespace AstroHybrid.App.Tests
{
    /// <summary>The strength of the vibration (#36): the old presets keep theirs, and the Switch boost follows it.</summary>
    public class RumbleSettingTests
    {
        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 40)]
        [InlineData(2, 70)]
        [InlineData(3, 100)]
        [InlineData(4, 150)]
        [InlineData(9, 150)]
        [InlineData(-3, 0)]
        public void AnOldPresetKeepsItsStrength(int index, int expected) => Assert.Equal(expected, RumbleSetting.FromLegacyIndex(index));

        [Theory]
        [InlineData(5, 2, 5)]
        [InlineData(-1, 2, 70)]
        [InlineData(250, 3, 200)]
        public void ThePercentWinsOverThePreset(int percent, int index, int expected) => Assert.Equal(expected, RumbleSetting.EffectivePercent(percent, index));

        [Theory]
        [InlineData(5, 1)]
        [InlineData(0, 0)]
        [InlineData(20, 1)]
        [InlineData(70, 2)]
        [InlineData(200, 4)]
        public void OlderLaunchersGetTheClosestPresetAndNeverOff(int percent, int expected) => Assert.Equal(expected, RumbleSetting.ToLegacyIndex(percent));

        [Theory]
        [InlineData(100, true, 96)]
        [InlineData(70, true, 67)]
        [InlineData(5, true, 4)]
        [InlineData(0, true, 0)]
        [InlineData(100, false, 0)]
        public void TheSwitchBoostFollowsTheStrength(int percent, bool boost, int expected) => Assert.Equal(expected, RumbleSetting.SwitchFloor(percent, boost));

        [Fact]
        public void AFileOfAnyVersionGivesOneStrength()
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            AppSettings Read(string json) => JsonSerializer.Deserialize<AppSettings>(json, options);
            var old = Read("{\"rumble\":2}");
            Assert.Equal(70, old.EffectiveRumblePercent);
            old.NormalizeRumble();
            Assert.Equal((70, 2), (old.RumblePercent, old.Rumble));
            var saved = JsonSerializer.Serialize(old, options);
            Assert.Contains("\"rumblepct\":70", saved);
            Assert.DoesNotContain("EffectiveRumblePercent", saved);
            Assert.Equal(5, Read("{\"rumble\":1,\"rumblepct\":5}").EffectiveRumblePercent);
            Assert.Equal(70, Read("{}").EffectiveRumblePercent);
        }
    }
}
