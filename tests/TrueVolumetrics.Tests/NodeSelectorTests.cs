using System;
using System.Collections.Generic;
using Xunit;
using Xunit.Abstractions;

namespace TrueVolumetrics
{
    public class NodeSelectorTests
    {
        private const double LayerAltitude = 4000;

        private static readonly double[] Radii     = { 600000, 1920000 };
        private static readonly double[] Altitudes = { 100, 4000, 20000, 100000 };

        // A face's middle, a cube edge, a cube corner, and a place with no symmetry.
        private static readonly Vec3[] Places =
        {
            new Vec3(1, 0, 0),
            new Vec3(1, 1, 0).Normalized,
            new Vec3(1, 1, 1).Normalized,
            new Vec3(-0.3, -0.5, 0.8).Normalized
        };

        private readonly ITestOutputHelper _output;

        public NodeSelectorTests(ITestOutputHelper output) => _output = output;

        private static List<NodeKey> Select(double radius, double altitude, Vec3 place, bool horizonTest = true)
        {
            var selector = new NodeSelector(radius, LayerAltitude, CubeSphere.MaxLevel(radius)) { HorizonTest = horizonTest };
            var result = new List<NodeKey>();

            selector.Select(place * (radius + altitude), result);

            return result;
        }

        private static Vec3 Point(NodeKey key, double alongU, double alongV)
        {
            double nodes = 1 << key.Level;

            return CubeSphere.Direction(key.Face, (key.X + alongU) * 2 / nodes - 1, (key.Y + alongV) * 2 / nodes - 1);
        }

        private static double Angle(Vec3 a, Vec3 b) => Math.Acos(Math.Max(-1, Math.Min(1, Vec3.Dot(a, b))));

        private static bool Contains(NodeKey key, Vec3 dir)
        {
            CubeSphere.Locate(dir, out int face, out double u, out double v);

            double nodes = 1 << key.Level;

            return face == key.Face
                   && (u + 1) / 2 * nodes >= key.X && (u + 1) / 2 * nodes <= key.X + 1
                   && (v + 1) / 2 * nodes >= key.Y && (v + 1) / 2 * nodes <= key.Y + 1;
        }

        private static double Horizon(double radius, double altitude) =>
            Math.Acos(radius / (radius + altitude)) + Math.Acos(radius / (radius + LayerAltitude));

        [Fact]
        public void CoversWithoutOverlap()
        {
            foreach (double radius in Radii)
                foreach (double altitude in Altitudes)
                    foreach (var place in Places)
                    {
                        var nodes = Select(radius, altitude, place, false);
                        var set = new HashSet<NodeKey>(nodes);
                        double area = 0;

                        Assert.Equal(nodes.Count, set.Count);

                        foreach (var key in nodes)
                        {
                            area += Math.Pow(4, -key.Level);

                            for (int up = 1; up <= key.Level; up++)
                                Assert.DoesNotContain(new NodeKey(key.Face, key.Level - up, key.X >> up, key.Y >> up), set);
                        }

                        Assert.Equal(6, area, 9);
                    }
        }

        [Fact]
        public void FinestUnderCamera()
        {
            foreach (double radius in Radii)
                foreach (var place in Places)
                {
                    int under = 0;

                    foreach (var key in Select(radius, 100, place))
                    {
                        if (!Contains(key, place))
                            continue;

                        Assert.Equal(CubeSphere.MaxLevel(radius), key.Level);
                        under++;
                    }

                    Assert.True(under > 0, $"no node under {place}");
                }
        }

        [Fact]
        public void CountIsBounded()
        {
            int highest = 0;

            foreach (double radius in Radii)
                foreach (double altitude in Altitudes)
                    foreach (var place in Places)
                    {
                        int count = Select(radius, altitude, place).Count;

                        _output.WriteLine($"radius {radius / 1000} km, altitude {altitude} m, {place}: {count} nodes");

                        Assert.True(count > 0);
                        highest = Math.Max(highest, count);
                    }

            Assert.InRange(highest, 1, NodeSelector.MostNodes);
        }

        [Theory]
        [InlineData(600000)]
        [InlineData(1920000)]
        [InlineData(6371000)]
        public void CountIsBoundedEverywhere(double radius)
        {
            var random = new Random(1);
            var selector = new NodeSelector(radius, LayerAltitude, CubeSphere.MaxLevel(radius));
            var result = new List<NodeKey>();
            int highest = 0;

            for (int i = 0; i < 20000; i++)
            {
                var place = new Vec3(random.NextDouble() - 0.5, random.NextDouble() - 0.5, random.NextDouble() - 0.5);

                // From 100 m to 160 km, as many low as high.
                selector.Select(place.Normalized * (radius + 100 * Math.Pow(1600, random.NextDouble())), result);
                highest = Math.Max(highest, result.Count);
            }

            _output.WriteLine($"radius {radius / 1000} km: {highest} nodes at most");

            Assert.InRange(highest, 1, NodeSelector.MostNodes);
        }

        [Fact]
        public void FarSideCulled()
        {
            foreach (double radius in Radii)
                foreach (double altitude in Altitudes)
                    foreach (var place in Places)
                    {
                        var nodes = Select(radius, altitude, place);

                        Assert.NotEmpty(nodes);
                        Assert.True(nodes.Count < Select(radius, altitude, place, false).Count, "nothing was culled");

                        foreach (var key in nodes)
                        {
                            Vec3 centre = Point(key, 0.5, 0.5);
                            double halfDiagonal = 0;

                            for (int i = 0; i < 4; i++)
                                halfDiagonal = Math.Max(halfDiagonal, Angle(centre, Point(key, i & 1, i >> 1)));

                            double angle = Angle(centre, place);
                            double limit = Horizon(radius, altitude) + halfDiagonal;

                            Assert.True(angle <= limit, $"{key} at {angle} rad, limit {limit}");
                        }
                    }
        }

        [Fact]
        public void NothingInSightIsCulled()
        {
            foreach (double radius in Radii)
                foreach (double altitude in Altitudes)
                    foreach (var place in Places)
                    {
                        var nodes = Select(radius, altitude, place);
                        double limit = Horizon(radius, altitude);
                        Vec3 side = Vec3.Cross(place, new Vec3(0.2, 0.9, 0.4)).Normalized;
                        Vec3 other = Vec3.Cross(place, side);

                        for (int ring = 0; ring <= 10; ring++)
                            for (int spoke = 0; spoke < 16; spoke++)
                            {
                                double angle = limit * ring / 10.001;
                                double turn = spoke * Math.PI / 8;
                                Vec3 dir = place * Math.Cos(angle)
                                           + (side * Math.Cos(turn) + other * Math.Sin(turn)) * Math.Sin(angle);

                                Assert.True(nodes.Exists(key => Contains(key, dir)), $"no node at {dir} from {place}");
                            }
                    }
        }

        [Fact]
        public void SelectAllocatesNothing()
        {
            var selector = new NodeSelector(600000, LayerAltitude, CubeSphere.MaxLevel(600000));
            var result = new List<NodeKey>(1024);
            Vec3 camera = Places[2] * 620000;

            selector.Select(camera, result);

            long before = GC.GetAllocatedBytesForCurrentThread();

            for (int i = 0; i < 100; i++)
                selector.Select(camera, result);

            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
            Assert.NotEmpty(result);
        }
    }
}
