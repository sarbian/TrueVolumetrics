using System;

namespace TrueVolumetrics
{
    /// <summary>
    /// The six faces of a cube projected on the sphere: +X, -X, +Y, -Y, +Z, -Z. A point of a face is (u, v) in [-1, 1],
    /// warped by a tangent so that equal steps are nearly equal angles. On every face U x V is the face's outward axis.
    /// </summary>
    public static class CubeSphere
    {
        /// <summary>The level of all the nodes on the scaled planet, whatever its size.</summary>
        public const int ScaledLevel = 2;

        private const double MaxCellSize = 600;

        private static readonly Vec3[] Normals =
        {
            new Vec3(1, 0, 0), new Vec3(-1, 0, 0),
            new Vec3(0, 1, 0), new Vec3(0, -1, 0),
            new Vec3(0, 0, 1), new Vec3(0, 0, -1)
        };

        private static readonly Vec3[] UAxes =
        {
            new Vec3(0, 0, -1), new Vec3(0, 0, 1),
            new Vec3(1, 0, 0), new Vec3(1, 0, 0),
            new Vec3(1, 0, 0), new Vec3(-1, 0, 0)
        };

        private static readonly Vec3[] VAxes =
        {
            new Vec3(0, 1, 0), new Vec3(0, 1, 0),
            new Vec3(0, 0, -1), new Vec3(0, 0, 1),
            new Vec3(0, 1, 0), new Vec3(0, 1, 0)
        };

        public static Vec3 Direction(int face, double u, double v)
        {
            double a = Math.Tan(u * Math.PI / 4);
            double b = Math.Tan(v * Math.PI / 4);

            return (Normals[face] + UAxes[face] * a + VAxes[face] * b).Normalized;
        }

        /// <summary>The face a direction points through, and where. A direction on an edge gets either face.</summary>
        public static void Locate(Vec3 dir, out int face, out double u, out double v)
        {
            double x = Math.Abs(dir.X), y = Math.Abs(dir.Y), z = Math.Abs(dir.Z);

            if (x >= y && x >= z)
                face = dir.X >= 0 ? 0 : 1;
            else if (y >= z)
                face = dir.Y >= 0 ? 2 : 3;
            else
                face = dir.Z >= 0 ? 4 : 5;

            double depth = Vec3.Dot(dir, Normals[face]);

            u = Math.Atan(Vec3.Dot(dir, UAxes[face]) / depth) * 4 / Math.PI;
            v = Math.Atan(Vec3.Dot(dir, VAxes[face]) / depth) * 4 / Math.PI;
        }

        /// <summary>The cell a direction points through, along u and v over the whole face.</summary>
        public static void Cell(Vec3 dir, int level, out int face, out int cx, out int cy)
        {
            Locate(dir, out face, out double u, out double v);

            int cells = NodeKey.Cells << level;

            cx = Math.Min(cells - 1, (int)((u + 1) / 2 * cells));
            cy = Math.Min(cells - 1, (int)((v + 1) / 2 * cells));
        }

        /// <summary>The average angle between cell centres at a level, in radians.</summary>
        public static double CellAngle(int level) => Math.PI / 2 / (NodeKey.Cells << level);

        /// <summary>
        /// The first level whose average cell is no more than 600 m wide, and never below the scaled planet's: both views
        /// draw from one cloud field, which has no finer level than this.
        /// </summary>
        public static int MaxLevel(double radius)
        {
            int level = ScaledLevel;

            while (radius * CellAngle(level) > MaxCellSize)
                level++;

            return level;
        }
    }
}
