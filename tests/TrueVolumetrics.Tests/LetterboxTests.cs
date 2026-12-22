using Xunit;

namespace TrueVolumetrics
{
    public class LetterboxTests
    {
        [Theory]
        [InlineData(1920, 1080)]
        [InlineData(1280, 1024)]
        [InlineData(2560, 1080)]
        [InlineData(3840, 1080)]
        [InlineData(1080, 1920)]
        public void WhatIsLeftHasTheCinemaRatio(int width, int height)
        {
            Letterbox.Bars(width, height, out float side, out float top);

            Assert.InRange(side, 0, 0.5);
            Assert.InRange(top, 0, 0.5);
            Assert.Equal(2.39, width * (1 - 2.0 * side) / (height * (1 - 2.0 * top)), 3);
        }

        [Theory]
        [InlineData(1920, 1080, false)]
        [InlineData(3840, 1080, true)]
        public void TheBarsAreOnTwoSidesOnly(int width, int height, bool sides)
        {
            Letterbox.Bars(width, height, out float side, out float top);

            Assert.Equal(sides, side > 0);
            Assert.Equal(!sides, top > 0);
        }
    }
}
