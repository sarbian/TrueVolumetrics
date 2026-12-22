using System;
using System.Collections.Generic;
using Xunit;

namespace TrueVolumetrics
{
    public class LightPaceTests
    {
        private const double Day    = 32400; // seconds, at 3.2 times the stock size
        private const double Radius = 1920000;
        private const int    Scaled = 96;
        private const int    Local  = NodeSelector.MostNodes;

        // 3 nodes a frame, as the layer does.
        private static LightPace NewPace() => new LightPace(3);

        private static bool After(LightPace pace, double seconds, double warp, double framesPerSecond, int nodes)
        {
            for (int i = 0; i < seconds * framesPerSecond; i++)
                pace.Advance(LightPace.SunSpeed(Day, warp), 1 / framesPerSecond, nodes);

            return pace.TooFast;
        }

        [Theory]
        [InlineData(1, 60, Scaled, false)]
        [InlineData(1000, 60, Scaled, false)]
        [InlineData(1000, 15, Local, false)]
        [InlineData(10000, 60, Local, true)]
        [InlineData(10000, 144, Local, false)]
        [InlineData(10000, 60, Scaled, true)]
        [InlineData(10000, 144, Scaled, false)]
        [InlineData(100000, 144, Scaled, true)]
        [InlineData(100000, 144, Local, true)]
        public void WhenARoundTakesASixthOfADay(double warp, double framesPerSecond, int nodes, bool expected) =>
            Assert.Equal(expected, After(NewPace(), 0.1, warp, framesPerSecond, nodes));

        [Theory]
        [InlineData(30)]
        [InlineData(50)]
        [InlineData(60)]
        [InlineData(75)]
        [InlineData(144)]
        public void SteadyWarpNeverFlips(int framesPerSecond)
        {
            var selector = new NodeSelector(Radius, 4160, CubeSphere.MaxLevel(Radius));
            var nodes = new List<NodeKey>();
            int fewest = int.MaxValue, most = 0;

            // Coming from a slower and from a faster warp.
            foreach (double before in new[] { 1.0, 100000.0 })
            {
                LightPace pace = NewPace();
                After(pace, 1, before, framesPerSecond, Local);
                bool first = After(pace, 0.1, 10000, framesPerSecond, Local);

                // The pad, while the clouds drift once round the planet.
                for (int i = 0; i < 4000; i++)
                {
                    double angle = i * 2 * Math.PI / 4000;

                    selector.Select(new Vec3(Math.Cos(angle), -0.0017, Math.Sin(angle)).Normalized * (Radius + 100), nodes);
                    fewest = Math.Min(fewest, nodes.Count);
                    most   = Math.Max(most, nodes.Count);

                    // Frames are never all as long.
                    pace.Advance(LightPace.SunSpeed(Day, 10000), (i % 2 == 0 ? 0.8 : 1.2) / framesPerSecond, Local);

                    Assert.Equal(first, pace.TooFast);
                }
            }

            Assert.True(most > 1.5 * fewest, $"{fewest} to {most} nodes: too steady to test anything");
            Assert.InRange(most, 1, Local);
        }

        [Fact]
        public void ALittleFasterDoesNotFlip()
        {
            LightPace pace = NewPace();

            Assert.True(After(pace, 5, 10000, 60, Scaled));
            Assert.True(After(pace, 5, 10000, 75, Scaled));
            Assert.False(After(pace, 5, 10000, 144, Scaled));
            Assert.False(After(pace, 5, 10000, 75, Scaled));
        }

        [Fact]
        public void OneLongFrameDoesNotCount()
        {
            LightPace pace = NewPace();

            After(pace, 5, 10000, 100, Scaled);
            pace.Advance(LightPace.SunSpeed(Day, 10000), 0.5, Scaled);

            Assert.False(pace.TooFast);
        }

        [Fact]
        public void TheWarpCountsAtOnce()
        {
            LightPace pace = NewPace();

            After(pace, 5, 1, 60, Scaled);
            pace.Advance(LightPace.SunSpeed(Day, 100000), 1 / 60.0, Scaled);
            Assert.True(pace.TooFast);

            pace.Advance(LightPace.SunSpeed(Day, 1), 1 / 60.0, Scaled);
            Assert.False(pace.TooFast);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)] // the game's value for none
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void ADayWithoutLengthHasNoSpeed(double day) => Assert.Equal(0, LightPace.SunSpeed(day, 1000));

        [Fact]
        public void ABackwardDayHasOne() => Assert.Equal(360000 / Day, LightPace.SunSpeed(-Day, 1000), 6);
    }
}
