using Xunit;

namespace TrueVolumetrics
{
    public class ViewSwitchTests
    {
        private const double Radius    = 1920000;
        private const double LayerTop  = 4160;
        private const double Fallback  = 100000;

        [Fact]
        public void WhereTheTerrainHasFaded()
        {
            Assert.Equal(122500, ViewSwitch.Altitude(Radius, LayerTop, 122500, 140000));
            Assert.Equal(122500, ViewSwitch.Altitude(Radius, LayerTop, 122500, double.PositiveInfinity));
        }

        [Fact]
        public void WhereTheTerrainStopsWhenItDoesNotFade()
        {
            Assert.Equal(140000, ViewSwitch.Altitude(Radius, LayerTop, 1, 140000));
            Assert.Equal(140000, ViewSwitch.Altitude(Radius, LayerTop, 150000, 140000));
            Assert.Equal(140000, ViewSwitch.Altitude(Radius, LayerTop, double.NaN, 140000));
        }

        [Fact]
        public void FallbackWithoutUsableValues()
        {
            Assert.Equal(Fallback, ViewSwitch.Altitude(Radius, LayerTop, 0, 0));
            Assert.Equal(Fallback, ViewSwitch.Altitude(Radius, LayerTop, -1, -1));
            Assert.Equal(Fallback, ViewSwitch.Altitude(Radius, LayerTop, double.NaN, double.NaN));
            Assert.Equal(Fallback, ViewSwitch.Altitude(Radius, LayerTop, double.PositiveInfinity, double.PositiveInfinity));
            Assert.Equal(60000, ViewSwitch.Altitude(600000, LayerTop, 0, 0));
        }

        [Theory]
        [InlineData(0, 100000, true)]    // on the pad
        [InlineData(2280, 100, true)]    // an orbit at 120 km, 3.2 times the stock size
        [InlineData(7800, 50, true)]     // the same on Earth
        [InlineData(2280, 1000, false)]
        [InlineData(2280, 100000, false)]
        public void LocalNodesKeepUpWith(double speed, double warp, bool expected) =>
            Assert.Equal(expected, ViewSwitch.LocalKeepsUp(true, speed, warp));

        [Fact]
        public void ASpeedAtTheLimitDoesNotFlip()
        {
            Assert.True(ViewSwitch.LocalKeepsUp(false, 499, 1000));
            Assert.False(ViewSwitch.LocalKeepsUp(false, 501, 1000));
            Assert.True(ViewSwitch.LocalKeepsUp(true, 549, 1000));
            Assert.False(ViewSwitch.LocalKeepsUp(true, 551, 1000));
        }

        [Fact]
        public void HoveringDoesNotFlip()
        {
            Assert.True(ViewSwitch.IsLocal(false, 99999, 100000));
            Assert.False(ViewSwitch.IsLocal(false, 100001, 100000));
            Assert.True(ViewSwitch.IsLocal(true, 101900, 100000));
            Assert.False(ViewSwitch.IsLocal(true, 102100, 100000));
        }
    }
}
