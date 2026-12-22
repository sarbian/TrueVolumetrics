using System;
using Xunit;

namespace TrueVolumetrics
{
    public class NodeGeometryTests
    {
        private const double Radius    = 600000;
        private const double Base      = 4000;
        private const double Thickness = 160;

        private static NodeGeometry Build(NodeKey key, Func<int, int, bool> filled)
        {
            var cells = new NodeCells();
            cells.Fill(key, filled);

            var geometry = new NodeGeometry();
            geometry.Build(cells, Radius, Base, Thickness);

            return geometry;
        }

        private static Vec3 Vertex(NodeGeometry g, int i) =>
            new Vec3(g.Positions[3 * i], g.Positions[3 * i + 1], g.Positions[3 * i + 2]);

        private static int Quads(NodeGeometry g)
        {
            int quads = g.CellOfVertex.Count / 4;

            Assert.Equal(12 * quads, g.Positions.Count);
            Assert.Equal(6 * quads, g.Triangles.Count);
            Assert.Equal(4 * quads, g.CellOfVertex.Count);
            Assert.Equal(4 * quads, g.UndersideOfVertex.Count);
            Assert.Equal(4 * quads, g.SideOfVertex.Count);

            return quads;
        }

        /// <summary>The direction of a point of the node's grid, in cells from its corner.</summary>
        private static Vec3 GridDirection(NodeKey key, double x, double y)
        {
            double cells = NodeKey.Cells << key.Level;

            return CubeSphere.Direction(key.Face,
                (key.X * NodeKey.Cells + x) * 2 / cells - 1,
                (key.Y * NodeKey.Cells + y) * 2 / cells - 1);
        }

        [Fact]
        public void OnlyOuterFaces()
        {
            var key = new NodeKey(0, 3, 2, 5);

            var one = Build(key, (x, y) => x == 4 && y == 7);
            var two = Build(key, (x, y) => (x == 4 || x == 5) && y == 7);
            var stacked = Build(key, (x, y) => x == 4 && (y == 7 || y == 8));
            var none = Build(key, (x, y) => false);

            Assert.Equal(6, Quads(one));
            Assert.Equal(10, Quads(two));
            Assert.Equal(10, Quads(stacked));
            Assert.Equal(0, Quads(none));

            Assert.All(one.CellOfVertex, cell => Assert.Equal(7 * 32 + 4, cell));
        }

        [Fact]
        public void BlockStandsOnItsGridCorners()
        {
            var key = new NodeKey(4, 3, 6, 1);
            var g = Build(key, (x, y) => x == 9 && y == 30);

            Vec3 centre = GridDirection(key, 16, 16) * (Radius + Base);

            Assert.True((g.Center - centre).Length < 1e-6, $"centre {g.Center}");

            var uses = new int[8];
            int underside = 0;

            for (int i = 0; i < g.CellOfVertex.Count; i++)
            {
                Vec3 p = g.Center + Vertex(g, i);
                int found = -1;

                for (int c = 0; c < 8; c++)
                {
                    Vec3 corner = GridDirection(key, 9 + (c & 1), 30 + ((c >> 1) & 1))
                                  * (Radius + Base + (c < 4 ? 0 : Thickness));

                    if ((p - corner).Length < 0.05)
                        found = c;
                }

                Assert.True(found >= 0, $"vertex {i} is on no corner of the block");
                uses[found]++;

                if (g.UndersideOfVertex[i])
                {
                    Assert.True(found < 4, $"underside vertex {i} is on the top");
                    underside++;
                }
            }

            Assert.All(uses, n => Assert.Equal(3, n));
            Assert.Equal(4, underside);
        }

        [Fact]
        public void AnotherBuildAllocatesNothing()
        {
            var field = new CloudField(1, 0.40, 8);
            var cells = new NodeCells();
            var geometry = new NodeGeometry();

            void BuildAt(int x)
            {
                cells.Fill(field, new NodeKey(2, 8, x, 40));
                geometry.Build(cells, Radius, Base, Thickness);
            }

            for (int x = 0; x < 20; x++)
                BuildAt(x);

            long before = GC.GetAllocatedBytesForCurrentThread();

            for (int x = 0; x < 20; x++)
                BuildAt(x);

            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        [Fact]
        public void AnotherBuildLeavesNothingOfTheLast()
        {
            var many = new NodeCells();
            var one = new NodeCells();
            many.Fill(new NodeKey(1, 2, 0, 3), (x, y) => (x * 7 + y * 3) % 5 < 2);
            one.Fill(new NodeKey(4, 3, 6, 1), (x, y) => x == 9 && y == 30);

            var again = new NodeGeometry();
            again.Build(many, Radius, Base, Thickness);
            again.Build(one, Radius, Base, Thickness);

            var fresh = new NodeGeometry();
            fresh.Build(one, Radius, Base, Thickness);

            Assert.Equal(6, Quads(again));
            Assert.Equal(0, (fresh.Center - again.Center).Length);
            Assert.Equal(fresh.Positions, again.Positions);
            Assert.Equal(fresh.Triangles, again.Triangles);
            Assert.Equal(fresh.CellOfVertex, again.CellOfVertex);
            Assert.Equal(fresh.UndersideOfVertex, again.UndersideOfVertex);
            Assert.Equal(fresh.SideOfVertex, again.SideOfVertex);
        }

        [Fact]
        public void SidesAreTheUprightFaces()
        {
            var g = Build(new NodeKey(4, 3, 6, 1), (x, y) => x == 9 && y == 30);
            int tops = 0, sides = 0, undersides = 0;

            for (int quad = 0; quad < Quads(g); quad++)
            {
                int high = 0;

                for (int i = 4 * quad; i < 4 * quad + 4; i++)
                {
                    if ((g.Center + Vertex(g, i)).Length > Radius + Base + Thickness / 2)
                        high++;

                    Assert.Equal(g.SideOfVertex[4 * quad], g.SideOfVertex[i]);
                    Assert.False(g.SideOfVertex[i] && g.UndersideOfVertex[i]);
                }

                Assert.Equal(high == 2, g.SideOfVertex[4 * quad]);

                if (high == 4) tops++;
                if (high == 2) sides++;
                if (high == 0) undersides++;
            }

            Assert.Equal((1, 4, 1), (tops, sides, undersides));
        }

        [Fact]
        public void AcrossNodeEdge()
        {
            var left = new NodeKey(0, 3, 2, 5);
            var right = new NodeKey(0, 3, 3, 5);

            // The same two cells, the last of one node and the first of the next, as each node sees them.
            var a = Build(left, (x, y) => (x == 31 || x == 32) && y == 5);
            var b = Build(right, (x, y) => (x == -1 || x == 0) && y == 5);

            Assert.Equal(5, Quads(a));
            Assert.Equal(5, Quads(b));

            // No wall on the border: no quad has all four vertices on the border's plane, u = constant.
            foreach (var g in new[] { a, b })
                for (int quad = 0; quad < 5; quad++)
                {
                    int onBorder = 0;

                    for (int i = 4 * quad; i < 4 * quad + 4; i++)
                    {
                        CubeSphere.Locate((g.Center + Vertex(g, i)).Normalized, out _, out double u, out _);

                        if (Math.Abs(u - (3 * 2 / 8.0 - 1)) < 1e-6)
                            onBorder++;
                    }

                    Assert.InRange(onBorder, 0, 2);
                }
        }

        [Fact]
        public void WindingFacesOut()
        {
            for (int face = 0; face < 6; face++)
            {
                var key = new NodeKey(face, 2, 1, 3);

                // Single blocks and runs of them, so that walls of all four sides are built.
                var g = Build(key, (x, y) => (x * 7 + y * 3) % 5 < 2);

                Assert.True(Quads(g) > 1000, $"only {Quads(g)} quads");

                for (int t = 0; t < g.Triangles.Count; t += 3)
                {
                    int i = g.Triangles[t];
                    Vec3 a = Vertex(g, i), b = Vertex(g, g.Triangles[t + 1]), c = Vertex(g, g.Triangles[t + 2]);

                    int cell = g.CellOfVertex[i];
                    Vec3 centre = GridDirection(key, cell % 32 + 0.5, cell / 32 + 0.5) * (Radius + Base + Thickness / 2)
                                  - g.Center;

                    // Unity's normal of a front face, its vertices clockwise in a left-handed frame.
                    Vec3 normal = Vec3.Cross(b - a, c - a).Normalized;
                    Vec3 outward = (a + b + c) * (1.0 / 3) - centre;

                    // In metres: a top is half the thickness from the block's centre, a side half a cell.
                    Assert.True(Vec3.Dot(normal, outward) > Thickness / 4, $"face {face}, triangle {t / 3} faces in");
                }
            }
        }
    }
}
