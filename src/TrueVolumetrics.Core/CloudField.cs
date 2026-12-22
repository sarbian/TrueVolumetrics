using System;

namespace TrueVolumetrics
{
    /// <summary>
    /// Which cells of the grid hold a cloud: value noise on the unit sphere, its octaves doubling in wavelength from the
    /// puffs' detail (6 cells of the finest level) to the weather, cut at a threshold per level so that every level has
    /// the same coverage. Each octave is the same share of the variance up to it, so that a coarser level, which has at
    /// most one octave less, keeps the shapes of the finer one.
    /// </summary>
    public sealed class CloudField
    {
        private const double WeatherFrequency = 14;
        private const double FinestCells      = 6;
        private const int    Samples          = 20000;

        private readonly struct Octave
        {
            public readonly double Frequency;
            public readonly double Amplitude;

            public Octave(double frequency, double amplitude)
            {
                Frequency = frequency;
                Amplitude = amplitude;
            }
        }

        private readonly int      _seed;
        private readonly Octave[] _octaves;
        private readonly double[] _thresholds;

        /// <param name="coverage">The share of the cells that hold a cloud, 0 to 1.</param>
        /// <param name="maxLevel">The finest node level, which sets the size of the puffs.</param>
        public CloudField(int seed, double coverage, int maxLevel)
        {
            _seed = seed;

            double finest = 1 / (FinestCells * CubeSphere.CellAngle(maxLevel));
            int finer = 0;

            // The octaves above the weather, the lowest at 1.5 to 3 times its frequency. A tiny planet has the weather alone.
            while (finest / (1 << finer) > 1.5 * WeatherFrequency)
                finer++;

            _octaves    = new Octave[finer + 1];
            _octaves[0] = new Octave(WeatherFrequency, 1);

            double variance = 1;

            for (int i = 1; i <= finer; i++)
            {
                // Half the variance of the coarser octaves together, so a third of the sum with its own.
                _octaves[i] = new Octave(finest / (1 << (finer - i)), Math.Sqrt(variance / 2));
                variance *= 1.5;
            }

            _thresholds = new double[maxLevel + 1];

            var values = new double[Samples];

            for (int level = 0; level <= maxLevel; level++)
            {
                for (int i = 0; i < Samples; i++)
                    values[i] = Value(SampleDirection(i), level);

                Array.Sort(values);
                _thresholds[level] = values[(int)Math.Round((1 - coverage) * (Samples - 1))];
            }
        }

        /// <summary>
        /// Whether a cell holds a cloud. cx runs along u and cy along v, over 0 to 32 * 2^level - 1. An index past the
        /// edge, by at most half the face's width, is the cell of the neighbouring face.
        /// </summary>
        public bool Filled(int face, int level, int cx, int cy)
        {
            int cells = NodeKey.Cells << level;
            bool outX = cx < 0 || cx >= cells;
            bool outY = cy < 0 || cy >= cells;

            double u = (cx + 0.5) * 2 / cells - 1;
            double v = (cy + 0.5) * 2 / cells - 1;

            if (outX || outY)
            {
                // Past one edge, the coordinate along the edge is squeezed so that the direction falls on the
                // neighbour's cell of the same row, not of the row the two planes' angles would give.
                if (!outY)
                    v = Squeeze(v, u);
                else if (!outX)
                    u = Squeeze(u, v);

                CubeSphere.Locate(CubeSphere.Direction(face, u, v), out face, out u, out v);

                u = Centre(u, cells);
                v = Centre(v, cells);
            }

            return Value(CubeSphere.Direction(face, u, v), level) > _thresholds[level];
        }

        private static double Squeeze(double along, double past) =>
            Math.Atan(Math.Tan(along * Math.PI / 4) * Math.Abs(Math.Tan(past * Math.PI / 4))) * 4 / Math.PI;

        private static double Centre(double u, int cells)
        {
            int cell = Math.Max(0, Math.Min(cells - 1, (int)Math.Floor((u + 1) * cells / 2)));

            return (cell + 0.5) * 2 / cells - 1;
        }

        /// <summary>Point i of the fixed set the thresholds are taken from, spread evenly over the sphere.</summary>
        private static Vec3 SampleDirection(int i)
        {
            double y   = 1 - (2 * i + 1.0) / Samples;
            double r   = Math.Sqrt(1 - y * y);
            double phi = i * Math.PI * (3 - Math.Sqrt(5));

            return new Vec3(r * Math.Cos(phi), y, r * Math.Sin(phi));
        }

        private double Value(Vec3 dir, int level)
        {
            // An octave under 2 cells wide would be speckle at this level: it counts as its mean. The weather
            // is always read, so that no level is left with a constant and so without clouds.
            double highest = 1 / (2 * CubeSphere.CellAngle(level));
            double sum = 0;

            for (int i = 0; i < _octaves.Length; i++)
            {
                Octave octave = _octaves[i];

                sum += octave.Amplitude * (i > 0 && octave.Frequency > highest ? 0.5 : Noise(dir * octave.Frequency, i));
            }

            return sum;
        }

        /// <summary>Value noise in [0, 1): a hashed value at each lattice point, blended with a smoothstep.</summary>
        private double Noise(Vec3 p, int octave)
        {
            double fx = Math.Floor(p.X), fy = Math.Floor(p.Y), fz = Math.Floor(p.Z);
            int x = (int)fx, y = (int)fy, z = (int)fz;

            double tx = Smooth(p.X - fx), ty = Smooth(p.Y - fy), tz = Smooth(p.Z - fz);

            double near = Lerp(
                Lerp(Hash(x, y, z, octave), Hash(x + 1, y, z, octave), tx),
                Lerp(Hash(x, y + 1, z, octave), Hash(x + 1, y + 1, z, octave), tx),
                ty);

            double far = Lerp(
                Lerp(Hash(x, y, z + 1, octave), Hash(x + 1, y, z + 1, octave), tx),
                Lerp(Hash(x, y + 1, z + 1, octave), Hash(x + 1, y + 1, z + 1, octave), tx),
                ty);

            return Lerp(near, far, tz);
        }

        private double Hash(int x, int y, int z, int octave)
        {
            unchecked
            {
                uint h = (uint)_seed * 0x9E3779B1u + (uint)octave;

                h = Mix(h ^ (uint)x);
                h = Mix(h ^ (uint)y);
                h = Mix(h ^ (uint)z);

                return h / 4294967296.0;
            }
        }

        private static uint Mix(uint h)
        {
            unchecked
            {
                h = (h ^ (h >> 16)) * 0x7FEB352Du;
                h = (h ^ (h >> 15)) * 0x846CA68Bu;

                return h ^ (h >> 16);
            }
        }

        private static double Smooth(double t) => t * t * (3 - 2 * t);

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    }
}
