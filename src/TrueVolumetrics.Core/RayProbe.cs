using System;

namespace TrueVolumetrics
{
    /// <summary>
    /// One ray marched through the clouds' shell, from the base to the top of the blocks. Positions are in metres from
    /// the planet's centre in the frame the clouds rest in; the ground is the sphere of the planet's radius.
    /// </summary>
    public static class RayProbe
    {
        private const int Halvings = 20; // of the last step, to the block's face

        /// <param name="dir">A unit vector.</param>
        /// <param name="distance">To the first block along the ray, 0 from inside one.</param>
        /// <returns>False when the ray meets no block in its first way through the shell, or the ground before it.</returns>
        public static bool Cast(CloudField f, int level, double radius, double baseAltitude, double thickness,
            Vec3 origin, Vec3 dir, out double distance)
        {
            distance = 0;

            if (!Shell(radius, radius + baseAltitude, radius + baseAltitude + thickness, origin, dir,
                    out double entry, out double exit))
                return false;

            // Half a cell, so that a block on the way is not stepped over, short of a corner.
            double step = radius * CubeSphere.CellAngle(level) / 2;
            int steps = (int)Math.Ceiling((exit - entry) / step);
            double empty = entry;

            for (int i = 0; i <= steps; i++)
            {
                double t = Math.Min(exit, entry + i * step);

                if (Filled(f, level, origin + dir * t))
                {
                    double filled = t;

                    for (int j = 0; i > 0 && j < Halvings; j++)
                    {
                        double middle = (empty + filled) / 2;

                        if (Filled(f, level, origin + dir * middle))
                            filled = middle;
                        else
                            empty = middle;
                    }

                    distance = filled;

                    return true;
                }

                empty = t;
            }

            return false;
        }

        /// <summary>Where along the ray its first stretch between the two spheres begins and ends.</summary>
        private static bool Shell(double ground, double inner, double outer, Vec3 origin, Vec3 dir,
            out double entry, out double exit)
        {
            double height = origin.Length;
            double along = Vec3.Dot(origin, dir);

            // The squared half chords: negative where the ray's line passes the sphere by.
            double onGround = along * along - height * height + ground * ground;
            double onInner = along * along - height * height + inner * inner;
            double onOuter = along * along - height * height + outer * outer;

            entry = 0;
            exit  = 0;

            if (height < inner)
            {
                if (along < 0 && onGround > 0)
                    return false;

                entry = -along + Math.Sqrt(onInner);
                exit  = -along + Math.Sqrt(onOuter);
            }
            else if (height <= outer)
            {
                exit = along < 0 && onInner > 0 ? -along - Math.Sqrt(onInner) : -along + Math.Sqrt(onOuter);
            }
            else
            {
                if (along >= 0 || onOuter <= 0)
                    return false;

                entry = -along - Math.Sqrt(onOuter);
                exit  = onInner > 0 ? -along - Math.Sqrt(onInner) : -along + Math.Sqrt(onOuter);
            }

            return true;
        }

        private static bool Filled(CloudField f, int level, Vec3 position)
        {
            CubeSphere.Cell(position, level, out int face, out int cx, out int cy);

            return f.Filled(face, level, cx, cy);
        }
    }
}
