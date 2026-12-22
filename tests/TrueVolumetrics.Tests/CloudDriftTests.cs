using System;
using Xunit;

namespace TrueVolumetrics
{
    public class CloudDriftTests
    {
        private const double Radius = 1920000;
        private const double Start  = 31000;

        private static double Metres(CloudDrift drift) => drift.Angle * Radius;

        private static CloudDrift StartedAt(double time)
        {
            var drift = new CloudDrift(Radius);
            drift.Advance(time, 0.02);

            return drift;
        }

        [Fact]
        public void StartsWhereTheTimeSays()
        {
            Assert.Equal(20 * Start, Metres(StartedAt(Start)), 3);

            // Half a turn on, after three whole ones.
            Assert.Equal(Math.PI, StartedAt(3.5 * 2 * Math.PI * Radius / 20).Angle, 6);
        }

        [Fact]
        public void TwentyMetresASecond()
        {
            CloudDrift drift = StartedAt(Start);

            for (int i = 1; i <= 600; i++)
                drift.Advance(Start + i / 60.0, 1 / 60.0);

            Assert.Equal(20 * Start + 200, Metres(drift), 3);
        }

        [Fact]
        public void KeepsUpWithAThousandTimesWarp()
        {
            CloudDrift drift = StartedAt(Start);

            // The game's time steps 50 times a second, the frames come 200 times a second.
            for (int i = 1; i <= 2000; i++)
                drift.Advance(Start + i / 4 * 20, 1 / 200.0);

            Assert.InRange(Metres(drift), 20 * (Start + 10000) - 400, 20 * (Start + 10000));
        }

        [Theory]
        [InlineData(30)]
        [InlineData(200)]
        public void NeverFasterThanThat(int framesPerSecond)
        {
            CloudDrift drift = StartedAt(Start);
            double before = Metres(drift), first = before;

            for (int i = 1; i <= framesPerSecond; i++)
            {
                drift.Advance(Start + i * 100000.0 / framesPerSecond, 1.0 / framesPerSecond);

                Assert.InRange(Metres(drift) - before, 0, CloudDrift.MaxSpeed / framesPerSecond + 0.001);
                before = Metres(drift);
            }

            Assert.Equal(CloudDrift.MaxSpeed, before - first, 3);
        }

        [Fact]
        public void StopsRacingWhenTheWarpEnds()
        {
            CloudDrift drift = StartedAt(Start);

            drift.Advance(Start + 1000000, 0.02);
            double before = Metres(drift);

            for (int i = 1; i <= 50; i++)
                drift.Advance(Start + 1000000 + i * 0.02, 0.02);

            Assert.InRange(Metres(drift) - before, 20, 0.1 * CloudDrift.MaxSpeed + 20);
        }

        [Fact]
        public void StaysWhenTheTimeGoesBack()
        {
            CloudDrift drift = StartedAt(Start);

            drift.Advance(Start - 5000, 0.02);
            Assert.Equal(20 * Start, Metres(drift), 3);

            drift.Advance(Start - 4999, 1);
            Assert.Equal(20 * Start + 20, Metres(drift), 3);
        }
    }
}
