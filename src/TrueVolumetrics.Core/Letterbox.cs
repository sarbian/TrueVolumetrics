namespace TrueVolumetrics
{
    /// <summary>The black bars that leave a picture of 2.39:1.</summary>
    public static class Letterbox
    {
        private const float Ratio = 2.39f;

        /// <param name="side">The width of the left bar, and of the right one, as a share of the screen's.</param>
        /// <param name="top">The height of the top bar, and of the bottom one, as a share of the screen's.</param>
        public static void Bars(int width, int height, out float side, out float top)
        {
            float ratio = width / (float)height;

            side = ratio > Ratio ? (1 - Ratio / ratio) / 2 : 0;
            top  = ratio < Ratio ? (1 - ratio / Ratio) / 2 : 0;
        }
    }
}
