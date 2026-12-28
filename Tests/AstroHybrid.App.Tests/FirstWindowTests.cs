using Astroport.Ui;
using Xunit;

namespace AstroHybrid.App.Tests
{
    public sealed class FirstWindowTests
    {
        [Theory]
        [InlineData(3440, 1392, 1720, 1030)] // ultrawide at 100%
        [InlineData(1920, 1032, 1319, 790)] // 1080p at 100%
        [InlineData(1280, 672, 1241, 651)] // 1080p at 150%
        [InlineData(1280, 752, 1241, 729)] // a Steam Deck
        [InlineData(1097, 569, 1064, 551)] // 1080p at 175%
        public void TheFirstWindowSuitsTheScreen(double wide, double high, double width, double height)
        {
            var size = Shell.Fitting(wide, high);
            Assert.Equal((width, height), (size.Width, size.Height));
            Assert.InRange(size.LeastWidth, 1, size.Width);
            Assert.InRange(size.LeastHeight, 1, size.Height);
        }
    }
}
