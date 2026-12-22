using System;

namespace TrueVolumetrics
{
    /// <summary>The sound of a block giving way: a short burst of dull noise.</summary>
    public static class PopWave
    {
        private const double Length = 0.12;  // seconds
        private const double Decay  = 0.02;  // seconds to fall to 1/e
        private const double Attack = 0.001; // seconds, so that it does not start with a click
        private const double CutOff = 2000;  // Hz
        private const float  Peak   = 0.8f;
        private const int    Seed   = 1;

        /// <summary>The wave, -1 to 1, the same at each call.</summary>
        /// <param name="rate">Samples per second.</param>
        public static float[] Samples(int rate)
        {
            var random = new Random(Seed);
            var wave = new float[(int)Math.Round(Length * rate)];
            double follow = 1 - Math.Exp(-2 * Math.PI * CutOff / rate);
            double low = 0;
            float most = 0;

            for (int i = 0; i < wave.Length; i++)
            {
                double t = i / (double)rate;

                low     += follow * (random.NextDouble() * 2 - 1 - low);
                wave[i] =  (float)(low * Math.Min(1, t / Attack) * Math.Exp(-t / Decay));
                most    =  Math.Max(most, Math.Abs(wave[i]));
            }

            for (int i = 0; i < wave.Length; i++)
                wave[i] *= Peak / most;

            return wave;
        }
    }
}
