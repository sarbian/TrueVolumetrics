using System;
using System.Collections.Generic;
using Xunit;

namespace TrueVolumetrics
{
    public class CloudLightTests
    {
        private const double CellSize  = 400;
        private const double Thickness = 160;

        // The node just past the middle of the +Z face, where u runs east and v north, and one at a corner of it, where
        // the two axes are far from square.
        private static readonly NodeKey Middle = new NodeKey(4, 6, 32, 32);
        private static readonly NodeKey Corner = new NodeKey(4, 0, 0, 0);

        // A top, a side and an underside.
        private static readonly (bool underside, bool side)[] Faces = { (false, false), (false, true), (true, false) };

        private static NodeCells Cells(NodeKey key, Func<int, int, bool> filled)
        {
            var cells = new NodeCells();
            cells.Fill(key, filled);

            return cells;
        }

        private static Vec3 Direction(NodeKey key, double x, double y)
        {
            int size = NodeKey.Cells << key.Level;

            return CubeSphere.Direction(key.Face,
                (key.X * NodeKey.Cells + x + 0.5) * 2 / size - 1,
                (key.Y * NodeKey.Cells + y + 0.5) * 2 / size - 1);
        }

        /// <summary>A sun at an elevation seen from the cell (x, y), in the direction of the cell (dx, dy) away.</summary>
        private static Vec3 Sun(NodeKey key, int x, int y, double dx, double dy, double elevationDeg)
        {
            Vec3 up = Direction(key, x, y);
            Vec3 along = Direction(key, x + dx * 1e-3, y + dy * 1e-3) - up;
            Vec3 level = (along - up * Vec3.Dot(along, up)).Normalized;
            double angle = elevationDeg * Math.PI / 180;

            return level * Math.Cos(angle) + up * Math.Sin(angle);
        }

        private static int SunBlocks(NodeCells cells, int x, int y, Vec3 toSun) =>
            CloudLight.SunBlocks(cells, x, y, toSun, CellSize, Thickness);

        [Fact]
        public void NoonHasNoShadow()
        {
            NodeCells cells = Cells(Middle, (x, y) => true);
            int tested = 0;

            for (int y = 0; y < NodeKey.Cells; y++)
                for (int x = 0; x < NodeKey.Cells; x++)
                {
                    Assert.Equal(0, SunBlocks(cells, x, y, Direction(Middle, x, y)));
                    tested++;
                }

            Assert.True(tested >= 1000);
        }

        [Theory]
        [InlineData(1, 0)]
        [InlineData(-1, 0)]
        [InlineData(0, 1)]
        [InlineData(0, -1)]
        public void LowSunCountsBlocks(int dx, int dy)
        {
            Vec3 toSun = Sun(Middle, 16, 16, dx, dy, 3);

            // The reach is 7 cells: the cell 8 away and the block itself do not count.
            var three = new HashSet<int> { 0, 1, 3, 7, 8 };
            NodeCells few  = Cells(Middle, (x, y) => Along(x, y, dx, dy, three.Contains));
            NodeCells many = Cells(Middle, (x, y) => Along(x, y, dx, dy, i => i >= 1 && i <= 6));
            NodeCells back = Cells(Middle, (x, y) => Along(x, y, -dx, -dy, i => i >= 1));

            Assert.Equal(3, SunBlocks(few, 16, 16, toSun));
            Assert.Equal(4, SunBlocks(many, 16, 16, toSun));
            Assert.Equal(0, SunBlocks(back, 16, 16, toSun));
        }

        /// <summary>Whether (x, y) is i cells from (16, 16) towards (dx, dy), for an i that passes the test.</summary>
        private static bool Along(int x, int y, int dx, int dy, Func<int, bool> test)
        {
            int i = (x - 16) * dx + (y - 16) * dy;

            return x == 16 + i * dx && y == 16 + i * dy && test(i);
        }

        [Fact]
        public void WalkFollowsTheGridAtACorner()
        {
            // Along u at this cell is far from square to v: the walk must still stay in the row.
            Vec3 toSun = Sun(Corner, 2, 2, 1, 0, 3);
            NodeCells row = Cells(Corner, (x, y) => y == 2 && x >= 7 && x <= 9);

            Assert.Equal(3, SunBlocks(row, 2, 2, toSun));
        }

        [Fact]
        public void DiagonalSunCountsACellOnce()
        {
            Vec3 toSun = Sun(Middle, 16, 16, 1, 1, 3);
            NodeCells one = Cells(Middle, (x, y) => x == 17 && y == 17);

            Assert.Equal(1, SunBlocks(one, 16, 16, toSun));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-10)]
        public void BelowHorizonIsFinite(double elevation)
        {
            // Counted as 1 degree, towards the same side: the reach is the whole margin.
            NodeCells cells = Cells(Middle, (x, y) => x == 24 && y == 16);

            Assert.Equal(1, SunBlocks(cells, 16, 16, Sun(Middle, 16, 16, 1, 0, elevation)));
        }

        [Fact]
        public void SunStraightBelowIsNoShadow()
        {
            NodeCells cells = Cells(Middle, (x, y) => true);

            Assert.Equal(0, SunBlocks(cells, 16, 16, Direction(Middle, 16, 16) * -1));
        }

        [Fact]
        public void CoreIsTheDistanceToTheEdge()
        {
            Assert.Equal(2, CloudLight.Core(Cells(Middle, (x, y) => true), 10, 10));

            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                Assert.Equal(0, CloudLight.Core(Cells(Middle, (x, y) => x != 10 + dx || y != 10 + dy), 10, 10));

            foreach (var (dx, dy) in new[] { (1, 1), (2, 0), (-2, -2), (1, -2) })
                Assert.Equal(1, CloudLight.Core(Cells(Middle, (x, y) => x != 10 + dx || y != 10 + dy), 10, 10));

            Assert.Equal(2, CloudLight.Core(Cells(Middle, (x, y) => x != 13 || y != 10), 10, 10));
        }

        [Theory]
        [InlineData(45, 0)]
        [InlineData(10, 1)]
        [InlineData(3, 2)]
        [InlineData(-3, 3)]
        [InlineData(-20, 4)]
        public void TintSteps(double elevation, int tint)
        {
            Assert.Equal(tint, CloudLight.Tint(elevation));
        }

        [Fact]
        public void OnlyFiveBrightnessSteps()
        {
            var greys = new HashSet<float>();

            for (int sunBlocks = 0; sunBlocks <= 4; sunBlocks++)
                for (int core = 0; core <= 2; core++)
                    foreach (var (underside, side) in Faces)
                    {
                        Rgb colour = CloudLight.Shade(sunBlocks, core, underside, side, 0, false);

                        Assert.Equal(colour.R, colour.G);
                        Assert.Equal(colour.R, colour.B);

                        greys.Add(colour.R);
                    }

            Assert.True(greys.SetEquals(new[] { 0.90f, 0.78f, 0.66f, 0.54f, 0.42f }), string.Join(", ", greys));
        }

        [Fact]
        public void ShadeDarkensAndTints()
        {
            Assert.Equal(0.66f, CloudLight.Shade(2, 2, false, false, 0, false).R);
            Assert.Equal(0.42f, CloudLight.Shade(1, 1, true, false, 0, false).R);

            Rgb sunset = CloudLight.Shade(0, 0, false, false, 2, false);

            Assert.Equal(0.90f, sunset.R);
            Assert.Equal(0.90f * 0.62f, sunset.G, 5);
            Assert.Equal(0.90f * 0.36f, sunset.B, 5);
        }

        [Fact]
        public void TheAverageLightIsHalfwayFromNightToDay()
        {
            float night = CloudLight.Shade(0, 0, false, false, CloudLight.Tint(-90), false).G;
            float day = CloudLight.Shade(0, 0, false, false, CloudLight.Tint(90), false).G;
            float average = CloudLight.Shade(0, 0, false, false, CloudLight.AverageTint, false).G;

            Assert.InRange(average, night + 0.4f * (day - night), night + 0.6f * (day - night));
        }

        [Fact]
        public void SilverIsBrightest()
        {
            for (int sunBlocks = 0; sunBlocks <= 4; sunBlocks++)
                for (int core = 0; core <= 2; core++)
                    foreach (var (underside, side) in Faces)
                    {
                        Rgb colour = CloudLight.Shade(sunBlocks, core, underside, side, 0, true);

                        Assert.Equal(1f, colour.R);
                        Assert.Equal(1f, colour.G);
                        Assert.Equal(1f, colour.B);
                    }

            // The tint still applies.
            Assert.Equal(0.42f, CloudLight.Shade(4, 2, true, false, 3, true).R);
        }

        [Fact]
        public void SidesAreOneStepDarker()
        {
            float[] tops  = { 0.90f, 0.78f, 0.66f, 0.54f, 0.42f };
            float[] sides = { 0.78f, 0.66f, 0.54f, 0.42f, 0.42f };

            for (int sunBlocks = 0; sunBlocks <= 4; sunBlocks++)
                for (int core = 0; core <= 2; core++)
                {
                    Assert.Equal(tops[sunBlocks], CloudLight.Shade(sunBlocks, core, false, false, 0, false).R);
                    Assert.Equal(sides[sunBlocks], CloudLight.Shade(sunBlocks, core, false, true, 0, false).R);
                }
        }

        [Fact]
        public void UndersidesAreDarkerThanSides()
        {
            float[] undersides = { 0.66f, 0.54f, 0.42f };

            for (int core = 0; core <= 2; core++)
            {
                Assert.Equal(undersides[core], CloudLight.Shade(0, core, true, false, 0, false).R);
                Assert.Equal(0.42f, CloudLight.Shade(4, core, true, false, 0, false).R);
            }
        }
    }
}
