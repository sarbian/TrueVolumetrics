using System;

namespace TrueVolumetrics
{
    /// <summary>
    /// Whether the nodes' colours can follow the sun. A few nodes get new ones each frame, so under high time warp the
    /// first of a round are out of date long before the last have theirs, and the sky is a patchwork of day and night.
    /// </summary>
    public sealed class LightPace
    {
        private const double Most         = 55; // degrees the sun may move in one round
        private const double MostToReturn = 40;
        private const double LongestFrame = 0.05; // one hitch is not a slow game
        private const double Smoothing    = 1;    // seconds
        private const double ShortestDay  = 1;    // the game's value for a body without a day

        private readonly int _perFrame;

        private double _frameSeconds;

        /// <param name="perFrame">How many nodes can get new colours in a frame.</param>
        public LightPace(int perFrame) => _perFrame = perFrame;

        /// <summary>The sun is too fast: every node should have the average light.</summary>
        public bool TooFast { get; private set; }

        /// <summary>In degrees per real second.</summary>
        /// <param name="day">The solar day's length, in seconds of the game's clock.</param>
        public static double SunSpeed(double day, double warp)
        {
            day = Math.Abs(day);

            return day > ShortestDay ? 360 * warp / day : 0;
        }

        /// <summary>One frame on.</summary>
        /// <param name="frameSeconds">How long the frame was for the player.</param>
        /// <param name="mostNodes">
        /// The most nodes the view can have. The number it has at the moment changes as the clouds drift: with that one
        /// the answer would flip in a steady warp.
        /// </param>
        public void Advance(double sunSpeed, double frameSeconds, int mostNodes)
        {
            frameSeconds = Math.Min(LongestFrame, frameSeconds);

            if (_frameSeconds == 0)
                _frameSeconds = frameSeconds;
            else
                _frameSeconds += (frameSeconds - _frameSeconds) * frameSeconds / Smoothing;

            double round = _frameSeconds * mostNodes / _perFrame;

            TooFast = sunSpeed * round > (TooFast ? MostToReturn : Most);
        }
    }
}
