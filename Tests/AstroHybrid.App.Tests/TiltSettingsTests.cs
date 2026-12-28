using System;
using System.IO;
using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Xunit;

namespace AstroHybrid.App.Tests
{
    public sealed class TiltSettingsTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "astroport-tilt-" + Guid.NewGuid().ToString("N"));

        [Fact]
        public void TiltSettingsForwardStrengthToggleAndInvertEvenWhenPhysicalMotionIsOff()
        {
            Directory.CreateDirectory(_root);
            var env = new LauncherService(_root).BuildEnvironmentVariables(new AppSettings
            {
                MotionControls = false,
                TiltToggle = true,
                TiltStrength = 150,
                TiltInvertX = true,
                TiltInvertY = true,
            }, null, "NVIDIA");

            Assert.Equal("0", env["ASTROHYBRID_PAD_MOTION"]);
            Assert.Equal("1", env["ASTROHYBRID_TILT_TOGGLE"]);
            Assert.Equal("150", env["ASTROHYBRID_TILT_STRENGTH"]);
            Assert.Equal("1", env["ASTROHYBRID_TILT_INVERT_X"]);
            Assert.Equal("1", env["ASTROHYBRID_TILT_INVERT_Y"]);
        }

        public void Dispose() => GameSetup.DeleteTree(_root);
    }
}
