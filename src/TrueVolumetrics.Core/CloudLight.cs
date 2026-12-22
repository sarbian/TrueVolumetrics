using System;

namespace TrueVolumetrics
{
    /// <summary>A colour, 0 to 1 per channel.</summary>
    public readonly struct Rgb
    {
        public readonly float R;
        public readonly float G;
        public readonly float B;

        public Rgb(float r, float g, float b)
        {
            R = r;
            G = g;
            B = b;
        }

        public override string ToString() => $"({R}, {G}, {B})";
    }

    /// <summary>
    /// The crude "volumetric" lighting: one sample per block, a walk towards the sun over the flat layer, then one of
    /// five greys under one of six tints: five by the sun's height, and the average of a whole day.
    /// </summary>
    public static class CloudLight
    {
        private const int    MaxSunBlocks = 4;
        private const double MinElevation = Math.PI / 180;

        /// <summary>
        /// The cosine of the largest angle, seen from the camera, between the sun and a block with a silver lining.
        /// </summary>
        public static readonly double SilverEdge = Math.Cos(25 * Math.PI / 180);

        private static readonly float[] Greys = { 0.90f, 0.78f, 0.66f, 0.54f, 0.42f };

        private static readonly Rgb[] Tints =
        {
            new Rgb(1f, 1f, 1f),          // day
            new Rgb(1f, 0.90f, 0.74f),    // late
            new Rgb(1f, 0.62f, 0.36f),    // sunset
            new Rgb(0.42f, 0.36f, 0.50f), // dusk
            new Rgb(0.07f, 0.08f, 0.13f), // night
            new Rgb(0.53f, 0.54f, 0.57f)  // day and night in one
        };

        /// <summary>The tint for a sun that goes round too fast to follow.</summary>
        public const int AverageTint = 5;

        /// <summary>
        /// How many filled cells, up to 4, the sun's light crosses before reaching the block (x, y) of the node, 0 to
        /// 31 each. toSun is a unit vector in the planet's frame; cellSize and thickness are in the same unit.
        /// </summary>
        public static int SunBlocks(NodeCells cells, int x, int y, Vec3 toSun, double cellSize, double thickness)
        {
            NodeKey key = cells.Key;
            int size = NodeKey.Cells << key.Level;

            double u = (key.X * NodeKey.Cells + x + 0.5) * 2 / size - 1;
            double v = (key.Y * NodeKey.Cells + y + 0.5) * 2 / size - 1;

            Vec3 up = CubeSphere.Direction(key.Face, u, v);
            double height = Math.Max(-1, Math.Min(1, Vec3.Dot(toSun, up)));
            double elevation = Math.Max(MinElevation, Math.Asin(height));
            int reach = (int)Math.Min(NodeCells.Margin, thickness / (cellSize * Math.Tan(elevation)));

            if (reach == 0)
                return 0;

            Vec3 level = toSun - up * height;

            if (level.Length < 1e-9)
                return 0;

            // The sun's direction as a sum of the grid's two axes at this cell, which are not square to each other away
            // from the middle of a face.
            Vec3 alongU = CubeSphere.Direction(key.Face, u + 1.0 / size, v) - up;
            Vec3 alongV = CubeSphere.Direction(key.Face, u, v + 1.0 / size) - up;

            double uu = Vec3.Dot(alongU, alongU), uv = Vec3.Dot(alongU, alongV), vv = Vec3.Dot(alongV, alongV);
            double su = Vec3.Dot(level, alongU), sv = Vec3.Dot(level, alongV);

            // Both are scaled by the same determinant, which the length below removes.
            double a = su * vv - sv * uv;
            double b = sv * uu - su * uv;
            double length = Math.Sqrt(a * a + b * b);

            a /= length;
            b /= length;

            int count = 0, lastX = 0, lastY = 0;

            for (int i = 1; i <= reach && count < MaxSunBlocks; i++)
            {
                int dx = (int)Math.Round(i * a, MidpointRounding.AwayFromZero);
                int dy = (int)Math.Round(i * b, MidpointRounding.AwayFromZero);

                // On a slant, two steps can round to the same cell, which counts once.
                if ((dx != lastX || dy != lastY) && cells[x + dx, y + dy])
                    count++;

                lastX = dx;
                lastY = dy;
            }

            return count;
        }

        /// <summary>
        /// How deep in its cloud the block is: 0 with an empty cell beside it, 1 with an empty cell within 2, else 2.
        /// </summary>
        public static int Core(NodeCells cells, int x, int y)
        {
            if (!cells[x - 1, y] || !cells[x + 1, y] || !cells[x, y - 1] || !cells[x, y + 1])
                return 0;

            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    if (!cells[x + dx, y + dy])
                        return 1;

            return 2;
        }

        /// <summary>The tint for a sun elevation: 0 day, 1 late, 2 sunset, 3 dusk, 4 night.</summary>
        public static int Tint(double sunElevationDeg)
        {
            if (sunElevationDeg > 12) return 0;
            if (sunElevationDeg > 6) return 1;
            if (sunElevationDeg > 0) return 2;

            return sunElevationDeg > -6 ? 3 : 4;
        }

        /// <param name="underside">Two steps darker than the block's top, and more towards the middle of the cloud.</param>
        /// <param name="side">An upright face: one step darker than the block's top.</param>
        /// <param name="silver">A silver lining: full brightness, whatever the rest says, still under the tint.</param>
        public static Rgb Shade(int sunBlocks, int core, bool underside, bool side, int tint, bool silver)
        {
            int darker = underside ? 2 + core : side ? 1 : 0;
            float grey = silver ? 1f : Greys[Math.Min(Greys.Length - 1, sunBlocks + darker)];
            Rgb t = Tints[tint];

            return new Rgb(grey * t.R, grey * t.G, grey * t.B);
        }
    }
}
