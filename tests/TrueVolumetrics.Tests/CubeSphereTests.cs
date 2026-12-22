using Xunit;

namespace TrueVolumetrics
{
    public class CubeSphereTests
    {
        [Fact]
        public void RoundTrip()
        {
            double[] values = { -0.9, 0, 0.7 };

            for (int face = 0; face < 6; face++)
                foreach (double u in values)
                    foreach (double v in values)
                    {
                        CubeSphere.Locate(CubeSphere.Direction(face, u, v), out int f, out double ru, out double rv);

                        Assert.Equal(face, f);
                        Assert.InRange(ru, u - 1e-9, u + 1e-9);
                        Assert.InRange(rv, v - 1e-9, v + 1e-9);
                    }
        }

        [Fact]
        public void EdgesAndPolesAreFinite()
        {
            var field = new CloudField(1, 0.4, 6);

            for (int face = 0; face < 6; face++)
            {
                for (int u = -1; u <= 1; u++)
                    for (int v = -1; v <= 1; v++)
                    {
                        Vec3 dir = CubeSphere.Direction(face, u, v);

                        Assert.InRange(dir.Length, 1 - 1e-12, 1 + 1e-12);

                        CubeSphere.Locate(dir, out int f, out double lu, out double lv);

                        Assert.InRange(f, 0, 5);
                        Assert.InRange(lu, -1 - 1e-12, 1 + 1e-12);
                        Assert.InRange(lv, -1 - 1e-12, 1 + 1e-12);
                    }

                foreach (int level in new[] { 0, 6 })
                {
                    int[] ends = { -1, NodeKey.Cells << level };

                    foreach (int cx in ends)
                        foreach (int cy in ends)
                        {
                            field.Filled(face, level, cx, cy);
                            field.Filled(face, level, cx, 0);
                            field.Filled(face, level, 0, cy);
                        }
                }
            }

            foreach (Vec3 pole in new[] { new Vec3(0, 1, 0), new Vec3(0, -1, 0) })
            {
                CubeSphere.Locate(pole, out _, out double u, out double v);

                Assert.Equal(0, u);
                Assert.Equal(0, v);
            }
        }

        [Theory]
        [InlineData(600000, 6)]
        [InlineData(1920000, 8)]
        public void MaxLevelForStockAndRescaled(double radius, int level)
        {
            Assert.Equal(level, CubeSphere.MaxLevel(radius));
        }

        // Blocks of 600 m would need no more than level 0, 1 and 2 on these.
        [Theory]
        [InlineData(1000)]
        [InlineData(12000)]
        [InlineData(24000)]
        [InlineData(48000)]
        public void ATinyWorldHasTheScaledPlanetsLevel(double radius)
        {
            int level = CubeSphere.MaxLevel(radius);

            Assert.Equal(CubeSphere.ScaledLevel, level);

            var field = new CloudField(1, 0.4, level);
            var cells = new NodeCells();
            var geometry = new NodeGeometry();
            int filled = 0;

            for (int face = 0; face < 6; face++)
                for (int y = 0; y < 1 << CubeSphere.ScaledLevel; y++)
                    for (int x = 0; x < 1 << CubeSphere.ScaledLevel; x++)
                    {
                        cells.Fill(field, new NodeKey(face, CubeSphere.ScaledLevel, x, y));
                        geometry.Build(cells, radius, 4000, 160);

                        Assert.All(geometry.Positions, p => Assert.False(float.IsNaN(p) || float.IsInfinity(p)));

                        for (int cell = 0; cell < NodeKey.Cells * NodeKey.Cells; cell++)
                            if (cells[cell % NodeKey.Cells, cell / NodeKey.Cells])
                                filled++;
                    }

            Assert.InRange(filled / (96.0 * NodeKey.Cells * NodeKey.Cells), 0.37, 0.43);
        }

        [Fact]
        public void ChildrenCoverTheirParent()
        {
            var node = new NodeKey(2, 3, 5, 6);

            Assert.Equal(new NodeKey(2, 4, 10, 12), node.Child(0));
            Assert.Equal(new NodeKey(2, 4, 11, 12), node.Child(1));
            Assert.Equal(new NodeKey(2, 4, 10, 13), node.Child(2));
            Assert.Equal(new NodeKey(2, 4, 11, 13), node.Child(3));
            Assert.NotEqual(node, new NodeKey(1, 3, 5, 6));
        }
    }
}
