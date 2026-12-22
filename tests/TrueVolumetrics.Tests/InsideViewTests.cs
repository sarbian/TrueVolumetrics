using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace TrueVolumetrics
{
    public class InsideViewTests
    {
        private const double Radius    = 1920000;
        private const double Base      = 4000;
        private const double Thickness = 160;
        private const double Middle    = Base + Thickness / 2;
        private const double Start     = 31000;
        private const double Physics   = 0.02; // the game's clock moves in steps of this, times the warp

        private static readonly int        Level = CubeSphere.MaxLevel(Radius);
        private static readonly double     Cell  = Radius * CubeSphere.CellAngle(Level);
        private static readonly CloudField Field = new CloudField(1, 0.40, Level);

        private readonly ITestOutputHelper _output;

        public InsideViewTests(ITestOutputHelper output) => _output = output;

        private static Place PlaceOf(Vec3 position)
        {
            double altitude = position.Length - Radius;

            if (altitude < Base || altitude > Base + Thickness)
                return Place.Outside;

            CubeSphere.Locate(position, out int face, out double u, out double v);

            int cells = NodeKey.Cells << Level;
            int cx = Math.Min(cells - 1, (int)((u + 1) / 2 * cells));
            int cy = Math.Min(cells - 1, (int)((v + 1) / 2 * cells));

            return Field.Filled(face, Level, cx, cy) ? Place.Inside : Place.Outside;
        }

        /// <summary>What the player gets, frame by frame, and what every change of place would have given.</summary>
        private sealed class Player
        {
            private readonly InsideView _view = new InsideView(Cell);
            private readonly PopGate    _plain = new PopGate();

            private bool _covered;
            private bool _inside;

            public readonly List<double> Changes      = new List<double>();
            public readonly List<double> Pops         = new List<double>();
            public readonly List<double> PlainChanges = new List<double>();
            public readonly List<double> PlainPops    = new List<double>();

            public double Now    { get; private set; }
            public int    Frames { get; private set; }
            public int    Covers { get; private set; }

            public Player() => _view.Restart(0);

            public void Frame(Vec3 position, double seconds)
            {
                Now += seconds;
                Frames++;

                Place place = PlaceOf(position);

                _view.Advance(place, position, seconds, Now);

                if (_view.Covered != _covered)
                    Changes.Add(Now);

                if (_view.Popped)
                    Pops.Add(Now);

                if ((place == Place.Inside) != _inside)
                    PlainChanges.Add(Now);

                if (_plain.Enter(place, Now))
                    PlainPops.Add(Now);

                _covered = _view.Covered;
                _inside  = place == Place.Inside;

                if (_covered)
                    Covers++;
            }
        }

        private static int MostInASecond(List<double> times) =>
            times.Count == 0 ? 0 : times.Max(from => times.Count(t => t >= from && t < from + 1));

        private static Vec3 Point(double latitude, double longitude, double altitude) =>
            new Vec3(Math.Cos(latitude) * Math.Cos(longitude), Math.Sin(latitude), Math.Cos(latitude) * Math.Sin(longitude))
            * (Radius + altitude);

        [Theory]
        [InlineData(1, 30)]
        [InlineData(1, 60)]
        [InlineData(1, 144)]
        [InlineData(100, 30)]
        [InlineData(100, 60)]
        [InlineData(100, 144)]
        [InlineData(1000, 30)]
        [InlineData(1000, 60)]
        [InlineData(1000, 144)]
        [InlineData(10000, 30)]
        [InlineData(10000, 60)]
        [InlineData(10000, 144)]
        [InlineData(100000, 30)]
        [InlineData(100000, 60)]
        [InlineData(100000, 144)]
        public void WarpDoesNotFlash(double warp, int framesPerSecond)
        {
            const double before = 3, during = 10, after = 6;

            int most = 0, plainMost = 0, pops = 0, plainPops = 0;

            for (int place = 0; place < 24; place++)
            {
                var drift = new CloudDrift(Radius);
                var player = new Player();
                double clock = Start, steps = 0;

                // The camera hangs over one spot of the ground, and the clouds pass.
                for (int i = 1; player.Now < before + during + after; i++)
                {
                    double now = i / (double)framesPerSecond;

                    for (; steps * Physics <= now; steps++)
                        clock += Physics * (now > before && now <= before + during ? warp : 1);

                    drift.Advance(clock, 1.0 / framesPerSecond);
                    player.Frame(Point(-0.0017, place * 0.26 - drift.Angle, Middle), 1.0 / framesPerSecond);
                }

                most      = Math.Max(most, MostInASecond(player.Changes));
                plainMost = Math.Max(plainMost, MostInASecond(player.PlainChanges));
                plainPops += player.PlainPops.Count(t => t > before && t <= before + during);

                if (warp <= 1)
                    continue;

                // The speed is known only once some way is made, and a sheet that has just come stays for a moment.
                double from = before + 0.65, to = before + during;

                pops += player.Pops.Count(t => t > from && t <= to);
                Assert.DoesNotContain(player.Changes, t => t > from && t <= to);
            }

            _output.WriteLine($"{warp}x at {framesPerSecond} fps: most sheet changes in a second {most}, {plainMost} without the limit; " +
                              $"pops a second {pops / during / 24:F2}, {plainPops / during / 24:F2} without");

            Assert.InRange(most, 0, 3);
            Assert.Equal(0, pops);

            if (warp >= 1000)
                Assert.True(plainMost > 3, "the clouds pass too slowly to test anything");
        }

        [Theory]
        [InlineData(100, 30)]
        [InlineData(100, 60)]
        [InlineData(100, 144)]
        [InlineData(300, 30)]
        [InlineData(300, 60)]
        [InlineData(300, 144)]
        public void AFallThroughTheLayerIsSeenAndHeard(double speed, int framesPerSecond)
        {
            double longitude = Enumerable.Range(0, 1000).Select(i => i * 0.001).First(l => PlaceOf(Point(0, l, Middle)) == Place.Inside);
            var player = new Player();
            double frame = 1.0 / framesPerSecond;

            for (double height = Base + 5 * speed; height > Base - speed; height -= speed * frame)
                player.Frame(Point(0, longitude, height), frame);

            Assert.Single(player.Pops);
            Assert.Equal(2, player.Changes.Count);
            Assert.InRange(player.Covers * frame, Thickness / speed - 2 * frame, Thickness / speed + 2 * frame);
        }

        // In cells a second, or in m/s: on the way through the layer at one height.
        [Theory]
        [InlineData(0, 250)]
        [InlineData(0, 500)]
        [InlineData(1.95, 0)]
        [InlineData(0, 1000)]
        public void LevelFlight(double cells, double metres)
        {
            const double frame = 1 / 60.0, seconds = 60;

            double speed = cells * Cell + metres;
            int most = 0, covers = 0, frames = 0, changes = 0, pops = 0;

            for (int way = 0; way < 24; way++)
            {
                var player = new Player();
                double course = way * Math.PI / 12, latitude = way * 0.03, longitude = way * 0.26;

                while (player.Now < seconds)
                {
                    latitude  += Math.Cos(course) * speed * frame / Radius;
                    longitude += Math.Sin(course) * speed * frame / Radius / Math.Cos(latitude);
                    player.Frame(Point(latitude, longitude, Middle), frame);
                }

                most    =  Math.Max(most, MostInASecond(player.Changes));
                covers  += player.Covers;
                frames  += player.Frames;
                changes += player.Changes.Count;
                pops    += player.Pops.Count;

                // Until its speed is known, a flight that starts in a block has its sheet.
                if (speed > 2 * Cell)
                    Assert.DoesNotContain(player.Changes.Concat(player.Pops), t => t > 1);
            }

            _output.WriteLine($"{speed:F0} m/s, {speed / Cell:F2} cells a second: covered {100.0 * covers / frames:F0} % of the time, " +
                              $"{changes / seconds / 24:F2} changes and {pops / seconds / 24:F2} pops a second, at most {most} changes in one");

            Assert.InRange(most, 0, 3);

            if (speed < 2 * Cell)
                Assert.True(pops > 0 && covers > 0);
        }

        [Fact]
        public void ASpeedAtTheLimitDoesNotFlip()
        {
            var view = new InsideView(Cell);
            var random = new Random(1);
            double way = 0;
            bool before = false;
            int flips = 0;

            view.Restart(0);

            // Inside one long cloud: only the speed can take the sheet away.
            for (int i = 1; i <= 6000; i++)
            {
                way += (1.7 + 0.6 * random.NextDouble()) * Cell / 60;
                view.Advance(Place.Inside, new Vec3(Radius, way, 0), 1 / 60.0, i / 60.0);

                if (i > 1 && view.Covered != before)
                    flips++;

                before = view.Covered;
            }

            Assert.InRange(flips, 0, 1);
        }

        // A vessel that shakes at a cloud's edge.
        [Theory]
        [InlineData(30)]
        [InlineData(144)]
        public void NeverMoreThanThreeChangesInASecond(int framesPerSecond)
        {
            var view = new InsideView(Cell);
            var random = new Random(1);
            var changes = new List<double>();
            bool before = false;

            view.Restart(0);

            for (int i = 1; i <= 60 * framesPerSecond; i++)
            {
                double now = i / (double)framesPerSecond;

                view.Advance(random.Next(2) == 0 ? Place.Inside : Place.Outside, new Vec3(Radius, 0, 0), 1.0 / framesPerSecond, now);

                if (view.Covered != before)
                    changes.Add(now);

                before = view.Covered;
            }

            Assert.InRange(MostInASecond(changes), 2, 3);
        }

        [Fact]
        public void TheSheetComesBackSoonAfterTheWarp()
        {
            var view = new InsideView(Cell);
            double way = 0, now = 0;

            view.Restart(0);

            for (int i = 0; i < 300; i++)
                view.Advance(Place.Inside, new Vec3(Radius, way += 20000 / 60.0, 0), 1 / 60.0, now += 1 / 60.0);

            Assert.False(view.Covered);

            double ended = now;

            while (!view.Covered)
                view.Advance(Place.Inside, new Vec3(Radius, way += 20 / 60.0, 0), 1 / 60.0, now += 1 / 60.0);

            Assert.InRange(now - ended, 0, 1);
            Assert.False(view.Popped);
        }

        [Fact]
        public void AJumpToAnotherViewIsNoSpeed()
        {
            var view = new InsideView(Cell);

            view.Restart(0);
            view.Advance(Place.Outside, new Vec3(Radius, 0, 0), 1 / 60.0, 1);
            view.Restart(1);
            view.Advance(Place.Inside, new Vec3(Radius, 500000, 0), 1 / 60.0, 1.1);

            Assert.True(view.Covered);
            Assert.False(view.Popped);
        }
    }
}
