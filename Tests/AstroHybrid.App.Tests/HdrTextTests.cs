using System;
using System.Linq;
using AstroHybrid.App.Services;
using Astroport.Text;
using Xunit;

namespace AstroHybrid.App.Tests
{
    [Collection("Environment")]
    public sealed class HdrTextTests
    {
        /// <summary>Every instruction, in every language, inside the screen and with letters its font has.</summary>
        [Fact]
        public void TheInstructionsFitTheScreen()
        {
            var before = Say.Tongue;
            try
            {
                foreach (var tongue in Tongue.All) Check(tongue);
            }
            finally { Say.Use(before); }

            static void Check(Tongue tongue)
            {
                foreach (var (width, height) in new[] { (1920, 1080), (3440, 1440) })
                    foreach (var (text, wide, missing) in HdrCalibration.Measured(tongue.Code, width, height))
                    {
                        Assert.True(wide <= width * 0.91, $"{tongue.Code} {width}: {wide:0} of {width}: {text}");
                        Assert.True(!OperatingSystem.IsWindows() || missing.Length == 0, $"{tongue.Code}: no letter for {missing}");
                    }
            }
        }
    }
}
