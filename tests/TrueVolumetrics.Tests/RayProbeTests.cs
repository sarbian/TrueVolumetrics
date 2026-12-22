using System;
using Xunit;

namespace TrueVolumetrics
{
    public class RayProbeTests
    {
        private const double Radius       = 600000;
        private const double BaseAltitude = 4000;
        private const double Thickness    = 160;

        private static readonly int        Level = CubeSphere.MaxLevel(Radius);
        private static readonly CloudField Field = new CloudField(1, 0.40, Level);

        private static bool Filled(Vec3 position)
        {
            CubeSphere.Cell(position, Level, out int face, out int cx, out int cy);

            return Field.Filled(face, Level, cx, cy);
        }

        /// <summary>The first direction from the north pole down one meridian whose cell is filled, or empty.</summary>
        private static Vec3 Under(bool filled)
        {
            for (int i = 1; i < 10000; i++)
            {
                Vec3 up = new Vec3(i * 1e-4, 1, 0.3 * i * 1e-4).Normalized;

                if (Filled(up) == filled)
                    return up;
            }

            throw new InvalidOperationException("no such cell");
        }

        private static bool Cast(Vec3 origin, Vec3 dir, out double distance) =>
            RayProbe.Cast(Field, Level, Radius, BaseAltitude, Thickness, origin, dir, out distance);

        [Fact]
        public void StraightUpHitsBase()
        {
            Vec3 up = Under(true);

            Assert.True(Cast(up * Radius, up, out double distance));
            Assert.InRange(distance, BaseAltitude - 1, BaseAltitude + 1);
        }

        [Fact]
        public void StraightDownHitsTop()
        {
            Vec3 up = Under(true);

            Assert.True(Cast(up * (Radius + 9000), up * -1, out double distance));
            Assert.InRange(distance, 9000 - BaseAltitude - Thickness - 1, 9000 - BaseAltitude - Thickness + 1);
        }

        [Fact]
        public void Misses()
        {
            Vec3 up = Under(false);

            Assert.False(Cast(up * Radius, up, out _));
        }

        [Fact]
        public void FromInsideIsZero()
        {
            Vec3 up = Under(true);

            Assert.True(Cast(up * (Radius + BaseAltitude + 80), up, out double distance));
            Assert.Equal(0, distance);
        }

        [Fact]
        public void AwayFromLayer()
        {
            Vec3 up = Under(true);

            Assert.False(Cast(up * (Radius + 9000), up, out _));
        }

        [Fact]
        public void TheGroundStopsTheRay()
        {
            Vec3 up = Under(false);

            // Through the planet and out the other side there are clouds again.
            for (double tilt = 0; tilt < 0.5; tilt += 0.01)
                Assert.False(Cast(up * (Radius + 100), (up * -1 + new Vec3(tilt, 0, 0)).Normalized, out _));
        }

        [Fact]
        public void TheSideOfABlockIsHitAtItsFace()
        {
            Vec3 up = Under(false);
            Vec3 origin = up * (Radius + BaseAltitude + 80);
            int hits = 0;

            // Level flight from the gap: the ray leaves the layer through its top after some 14 km.
            for (int i = 0; i < 36; i++)
            {
                double angle = i * Math.PI / 18;
                Vec3 east = Vec3.Cross(up, new Vec3(0, 0, 1)).Normalized;
                Vec3 dir = east * Math.Cos(angle) + Vec3.Cross(up, east) * Math.Sin(angle);

                if (!Cast(origin, dir, out double distance))
                    continue;

                Assert.True(Filled(origin + dir * (distance + 0.5)), $"empty past the hit at {distance} m");
                Assert.False(Filled(origin + dir * (distance - 0.5)), $"filled before the hit at {distance} m");
                hits++;
            }

            Assert.True(hits > 20, $"only {hits} hits");
        }

        [Fact]
        public void AGrazingRayGoesTheWholeWayOnALargePlanet()
        {
            const double earth = 6371000, half = 45000; // of the way through the layer

            int level = CubeSphere.MaxLevel(earth);
            var field = new CloudField(1, 0.05, level);
            double step = earth * CubeSphere.CellAngle(level) / 2;
            int far = 0;

            for (int i = 0; i < 100; i++)
            {
                Vec3 up = new Vec3(Math.Cos(i), 0.5 * Math.Sin(3 * i), Math.Sin(i)).Normalized;
                Vec3 dir = Vec3.Cross(up, new Vec3(0, 1, 0)).Normalized;
                Vec3 origin = up * (earth + BaseAltitude + 1) - dir * half;
                double first = -1;

                for (double t = 0; t < 2 * half && first < 0; t += step)
                {
                    CubeSphere.Cell(origin + dir * t, level, out int face, out int cx, out int cy);

                    if (field.Filled(face, level, cx, cy))
                        first = t;
                }

                if (first < 0.8 * half * 2)
                    continue;

                Assert.True(RayProbe.Cast(field, level, earth, BaseAltitude, Thickness, origin, dir, out double distance),
                    $"no hit, with a block at {first} m");
                Assert.InRange(distance, first - step, first + step);
                far++;
            }

            Assert.True(far > 0, "no ray with its first block far away");
        }
    }
}
