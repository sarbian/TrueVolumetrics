using System;

namespace TrueVolumetrics
{
    /// <summary>
    /// When the clouds change between the local world and the scaled planet. The game draws the scaled planet first, so
    /// clouds on it can't be seen while the terrain in the local world is opaque.
    /// </summary>
    public static class ViewSwitch
    {
        private const double FallbackShare   = 0.1; // of the radius
        private const double FallbackMost    = 100000;
        private const double Hysteresis      = 0.02;
        private const double MostLocalSpeed  = 500000; // metres per real second
        private const double SpeedHysteresis = 0.1;

        /// <summary>The altitude above which the terrain no longer hides the scaled planet.</summary>
        /// <param name="lowest">The clouds' top: a lower value from the terrain is no use.</param>
        /// <param name="fadeEnd">Where the terrain has faded out.</param>
        /// <param name="off">Where the game stops drawing the terrain.</param>
        public static double Altitude(double radius, double lowest, double fadeEnd, double off)
        {
            bool fades = Usable(fadeEnd, lowest), stops = Usable(off, lowest);

            if (fades && stops)
                return Math.Min(fadeEnd, off);

            return fades ? fadeEnd : stops ? off : Math.Min(FallbackShare * radius, FallbackMost);
        }

        /// <summary>
        /// Whether the clouds belong in the local world. They leave it a little above the altitude where they enter it, so
        /// that a camera hovering there does not flip them; never lower, where the terrain would hide them.
        /// </summary>
        public static bool IsLocal(bool wasLocal, double altitude, double switchAltitude) =>
            altitude < (wasLocal ? switchAltitude * (1 + Hysteresis) : switchAltitude);

        /// <summary>
        /// Whether the local world's nodes can be built as fast as a vessel crosses them. A low orbit under high time warp
        /// goes round the planet in a few frames: only the scaled planet's clouds, which never change, are there in time.
        /// This holds at any altitude. Below the one where the terrain has faded out it still dims those clouds, the more
        /// the lower.
        /// </summary>
        /// <param name="wasLocal">A speed at the limit must not flip the view.</param>
        /// <param name="speed">The vessel's, over the ground, in metres per second of the game's clock.</param>
        public static bool LocalKeepsUp(bool wasLocal, double speed, double warp) =>
            speed * warp < (wasLocal ? MostLocalSpeed * (1 + SpeedHysteresis) : MostLocalSpeed);

        private static bool Usable(double altitude, double lowest) => altitude > lowest && !double.IsInfinity(altitude);
    }
}
