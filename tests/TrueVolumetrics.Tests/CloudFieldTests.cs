using System;
using Xunit;
using Xunit.Abstractions;

namespace TrueVolumetrics
{
    public class CloudFieldTests
    {
        private const int    Seed     = 1;
        private const double Coverage = 0.40;

        private readonly ITestOutputHelper _output;

        public CloudFieldTests(ITestOutputHelper output)
        {
            _output = output;
        }

        /// <summary>Point i of count points spread evenly over the unit sphere.</summary>
        private static Vec3 Spread(int i, int count)
        {
            double y   = 1 - (2 * i + 1.0) / count;
            double r   = Math.Sqrt(1 - y * y);
            double phi = i * Math.PI * (3 - Math.Sqrt(5));

            return new Vec3(r * Math.Cos(phi), y, r * Math.Sin(phi));
        }

        private static int Cell(double u, int cells)
        {
            return Math.Max(0, Math.Min(cells - 1, (int)Math.Floor((u + 1) * cells / 2)));
        }

        [Theory]
        [InlineData(6)]
        [InlineData(8)]
        public void CoverageIsForty(int maxLevel)
        {
            var field = new CloudField(Seed, Coverage, maxLevel);
            var shares = new double[maxLevel + 1];

            for (int level = 0; level <= maxLevel; level++)
            {
                // All cells where there are few enough of them, an even sample of the planet above.
                shares[level] = level <= 3 ? ShareOfAllCells(field, level) : ShareOfSample(field, level);

                _output.WriteLine($"maxLevel {maxLevel}: coverage at level {level} {shares[level]:F4}");
            }

            foreach (double share in shares)
                Assert.InRange(share, 0.37, 0.43);
        }

        private static double ShareOfAllCells(CloudField field, int level)
        {
            int cells = NodeKey.Cells << level;
            int filled = 0;

            for (int face = 0; face < 6; face++)
                for (int cy = 0; cy < cells; cy++)
                    for (int cx = 0; cx < cells; cx++)
                        if (field.Filled(face, level, cx, cy))
                            filled++;

            return filled / (6.0 * cells * cells);
        }

        private static double ShareOfSample(CloudField field, int level)
        {
            const int samples = 200000;
            int cells = NodeKey.Cells << level;
            int filled = 0;

            for (int i = 0; i < samples; i++)
            {
                CubeSphere.Locate(Spread(i, samples), out int face, out double u, out double v);

                if (field.Filled(face, level, Cell(u, cells), Cell(v, cells)))
                    filled++;
            }

            return filled / (double)samples;
        }

        [Theory]
        [InlineData(6)]
        [InlineData(8)]
        public void CloudsArePuffs(int maxLevel)
        {
            var field = new CloudField(Seed, Coverage, maxLevel);
            double mean = MeanRun(field, maxLevel, out int runs);

            _output.WriteLine($"maxLevel {maxLevel}: {runs} runs, mean length {mean:F2} cells");

            Assert.InRange(mean, 3, 20);
        }

        /// <summary>The mean number of filled cells in a row between two empty ones, over 40 rows of each face.</summary>
        private static double MeanRun(CloudField field, int level, out int runs)
        {
            int cells = NodeKey.Cells << level;
            int filled = 0;

            const int rowsPerFace = 40;

            runs = 0;

            for (int face = 0; face < 6; face++)
                for (int row = 0; row < rowsPerFace; row++)
                {
                    int cy = (int)((row + 0.5) * cells / rowsPerFace);
                    bool previous = false;

                    for (int cx = 0; cx < cells; cx++)
                    {
                        bool here = field.Filled(face, level, cx, cy);

                        if (here)
                        {
                            filled++;

                            if (!previous)
                                runs++;
                        }

                        previous = here;
                    }
                }

            return filled / (double)runs;
        }

        [Fact]
        public void Deterministic()
        {
            var first  = new CloudField(Seed, Coverage, 6);
            var second = new CloudField(Seed, Coverage, 6);
            var other  = new CloudField(Seed + 1, Coverage, 6);
            var random = new Random(3);
            int cells  = NodeKey.Cells << 6;
            int differ = 0;

            for (int i = 0; i < 10000; i++)
            {
                int face = random.Next(6), cx = random.Next(cells), cy = random.Next(cells);
                bool filled = first.Filled(face, 6, cx, cy);

                Assert.Equal(filled, second.Filled(face, 6, cx, cy));

                if (filled != other.Filled(face, 6, cx, cy))
                    differ++;
            }

            Assert.True(differ > 1000, $"only {differ} cells differ between two seeds");
        }

        [Fact]
        public void LevelsAgree()
        {
            var field  = new CloudField(Seed, Coverage, 6);
            var random = new Random(4);
            int cells  = NodeKey.Cells << 4;
            int agree  = 0;

            const int samples = 50000;

            for (int i = 0; i < samples; i++)
            {
                int face = random.Next(6), cx = random.Next(cells), cy = random.Next(cells);
                int children = 0;

                for (int j = 0; j < 4; j++)
                    if (field.Filled(face, 5, 2 * cx + (j & 1), 2 * cy + (j >> 1)))
                        children++;

                if (children == 2 || field.Filled(face, 4, cx, cy) == children > 2)
                    agree++;
            }

            double share = agree / (double)samples;

            _output.WriteLine($"level 4 against the majority at level 5: {share:F4}");

            Assert.True(share >= 0.75, $"agreement {share}");
        }

        [Theory]
        [InlineData(6)]
        [InlineData(8)]
        public void EveryLevelAgreesWithTheNext(int maxLevel)
        {
            var field  = new CloudField(Seed, Coverage, maxLevel);
            var random = new Random(5);
            var shares = new double[maxLevel];

            const int samples = 50000;

            for (int level = 2; level < maxLevel; level++)
            {
                int cells = NodeKey.Cells << level;
                int agree = 0;

                for (int i = 0; i < samples; i++)
                {
                    int face = random.Next(6), cx = random.Next(cells), cy = random.Next(cells);
                    int children = 0;

                    for (int j = 0; j < 4; j++)
                        if (field.Filled(face, level + 1, 2 * cx + (j & 1), 2 * cy + (j >> 1)))
                            children++;

                    if (children == 2 || field.Filled(face, level, cx, cy) == children > 2)
                        agree++;
                }

                shares[level] = agree / (double)samples;

                _output.WriteLine($"maxLevel {maxLevel}: level {level} against level {level + 1} {shares[level]:F4}");
            }

            for (int level = 2; level < maxLevel; level++)
                Assert.True(shares[level] >= 0.85, $"level {level}: agreement {shares[level]}");
        }

        [Theory]
        [InlineData(6)]
        [InlineData(8)]
        public void CloudSizeChangesGradually(int maxLevel)
        {
            var field = new CloudField(Seed, Coverage, maxLevel);
            var lengths = new double[maxLevel + 1];

            for (int level = 3; level <= maxLevel; level++)
            {
                // On a planet of 600 km. The radius does not change the ratios.
                lengths[level] = MeanRun(field, level, out _) * 600 * CubeSphere.CellAngle(level);

                _output.WriteLine($"maxLevel {maxLevel}: mean run at level {level} {lengths[level]:F2} km");
            }

            for (int level = 3; level < maxLevel; level++)
            {
                double growth = lengths[level] / lengths[level + 1];

                Assert.True(growth <= 2.2, $"level {level}: runs {growth:F2} times those of level {level + 1}");
            }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(3)]
        [InlineData(6)]
        public void FacesAgreeAcrossEdges(int level)
        {
            var field = new CloudField(Seed, Coverage, 6);
            int cells = NodeKey.Cells << level;
            int compared = 0, filled = 0;

            for (int face = 0; face < 6; face++)
                for (int edge = 0; edge < 4; edge++)
                    for (int i = 0; i < cells; i++)
                    {
                        bool alongV = edge < 2;
                        double side  = (edge & 1) == 0 ? -1 : 1;
                        double along = (i + 0.5) * 2 / cells - 1;
                        double past  = side * (1 + 1e-9);

                        // The point just past the edge is on the neighbouring face, in the cell that touches this one.
                        CubeSphere.Locate(CubeSphere.Direction(face, alongV ? past : along, alongV ? along : past),
                            out int other, out double u, out double v);

                        Assert.NotEqual(face, other);

                        // On the neighbour, the edge is the one the point is next to: its u or its v end.
                        bool edgeAlongU = Math.Abs(u) > Math.Abs(v);
                        double end = edgeAlongU ? u : v;
                        int same = Cell(edgeAlongU ? v : u, cells);

                        for (int k = 1; k <= 8; k++)
                        {
                            int outside = side < 0 ? -k : cells - 1 + k;
                            int inside  = end < 0 ? k - 1 : cells - k;

                            bool beyond = field.Filled(face, level, alongV ? outside : i, alongV ? i : outside);
                            bool there  = field.Filled(other, level, edgeAlongU ? inside : same, edgeAlongU ? same : inside);

                            Assert.Equal(there, beyond);

                            compared++;

                            if (there)
                                filled++;
                        }
                    }

            Assert.InRange(filled, 1, compared - 1);
        }
    }
}
