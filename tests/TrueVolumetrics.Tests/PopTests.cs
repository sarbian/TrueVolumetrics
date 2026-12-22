using System;
using System.Linq;
using Xunit;

namespace TrueVolumetrics
{
    public class PopTests
    {
        private const int Rate = 44100;

        // Watching since long before 0, from outside a cloud.
        private static PopGate Outside()
        {
            var gate = new PopGate();

            gate.Restart(-10);

            for (int i = -9; i < 0; i++)
                Assert.False(gate.Enter(Place.Outside, i));

            return gate;
        }

        [Fact]
        public void PopsOnceOnTheWayIn()
        {
            PopGate gate = Outside();

            Assert.True(gate.Enter(Place.Inside, 0));
            Assert.False(gate.Enter(Place.Inside, 1));
            Assert.False(gate.Enter(Place.Outside, 2));
            Assert.True(gate.Enter(Place.Inside, 3));
        }

        [Fact]
        public void AtMostOncePerHalfSecond()
        {
            PopGate gate = Outside();
            int pops = 0;

            // In and out ten times a second for two seconds.
            for (int i = 0; i < 40; i++)
                if (gate.Enter(i % 2 == 0 ? Place.Inside : Place.Outside, i * 0.05))
                    pops++;

            Assert.Equal(4, pops);
        }

        [Fact]
        public void AnEntryTooSoonIsNotHeardLater()
        {
            PopGate gate = Outside();

            Assert.True(gate.Enter(Place.Inside, 0));
            Assert.False(gate.Enter(Place.Outside, 0.1));
            Assert.False(gate.Enter(Place.Inside, 0.2));
            Assert.False(gate.Enter(Place.Inside, 2));
        }

        [Fact]
        public void SilentWhenTheViewStartsInside()
        {
            PopGate gate = Outside();

            gate.Restart(0);
            Assert.False(gate.Enter(Place.Inside, 0));
            Assert.False(gate.Enter(Place.Inside, 5));
        }

        [Fact]
        public void SilentWhileTheViewFindsItsPlace()
        {
            var gate = new PopGate();

            gate.Restart(0);

            for (int i = 0; i < 18; i++)
                Assert.False(gate.Enter(i % 2 == 0 ? Place.Outside : Place.Inside, i * 0.05));

            Assert.False(gate.Enter(Place.Inside, 2));
            Assert.False(gate.Enter(Place.Outside, 3));
            Assert.True(gate.Enter(Place.Inside, 4));
        }

        // The first frames after a load can be longer than the time to settle.
        [Fact]
        public void LongFramesAreNoTimeToSettle()
        {
            var gate = new PopGate();

            gate.Restart(0);
            Assert.False(gate.Enter(Place.Outside, 1.5));
            Assert.False(gate.Enter(Place.Inside, 3));
            Assert.False(gate.Enter(Place.Inside, 4.5));
        }

        [Fact]
        public void SilentWhenTheBlocksAppearAroundTheCamera()
        {
            PopGate gate = Outside();

            Assert.False(gate.Enter(Place.Unknown, 0));
            Assert.False(gate.Enter(Place.Inside, 1));
        }

        [Fact]
        public void TheSoundIsShortAndTheSameEachTime()
        {
            float[] wave = PopWave.Samples(Rate);

            Assert.Equal(0.12, wave.Length / (double)Rate, 3);
            Assert.Equal(wave, PopWave.Samples(Rate));
            Assert.InRange(wave.Max(Math.Abs), 0.5f, 1f);
        }

        [Fact]
        public void TheSoundDecaysFast()
        {
            float[] wave = PopWave.Samples(Rate);
            int third = wave.Length / 3;

            Assert.True(Energy(wave.Skip(2 * third)) < 0.01 * Energy(wave.Take(third)));
        }

        // Plain noise has twice its own energy in the steps from sample to sample.
        [Fact]
        public void TheSoundIsDull()
        {
            float[] wave = PopWave.Samples(Rate);

            Assert.True(Energy(wave.Skip(1).Zip(wave, (a, b) => a - b)) < 0.5 * Energy(wave));
        }

        private static double Energy(System.Collections.Generic.IEnumerable<float> samples) =>
            samples.Sum(s => (double)s * s);
    }
}
