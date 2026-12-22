using System;

namespace TrueVolumetrics
{
    /// <summary>
    /// How far the wind has turned the clouds about north: 20 m/s by the game's clock, but never faster than MaxSpeed by
    /// the player's. Under high time warp the clouds would otherwise cross whole nodes in a frame, too fast to build.
    /// </summary>
    public sealed class CloudDrift
    {
        /// <summary>In metres per real second: the wind at 1000x.</summary>
        public const double MaxSpeed = 1000 * Speed;

        private const double Speed    = 20;
        private const double MostOwed = 0.1 * MaxSpeed; // more is dropped, or the clouds would race on after the warp

        private readonly double _radius;

        private double _time = double.NaN;
        private double _owed;

        public CloudDrift(double radius) => _radius = radius;

        /// <summary>In radians towards the east, 0 to a whole turn.</summary>
        public double Angle { get; private set; }

        /// <summary>
        /// One frame on. The first call sets the angle from the time. After that a time that jumps back moves nothing, and
        /// one that jumps ahead moves the clouds by MostOwed at most.
        /// </summary>
        /// <param name="time">The game's clock, in seconds.</param>
        /// <param name="frameSeconds">How long the frame was for the player.</param>
        public void Advance(double time, double frameSeconds)
        {
            if (double.IsNaN(_time))
            {
                _time = time;
                Turn(Speed * time);
                return;
            }

            _owed = Math.Max(0, Math.Min(MostOwed, _owed + Speed * (time - _time)));
            _time = time;

            double step = Math.Min(_owed, MaxSpeed * frameSeconds);

            _owed -= step;
            Turn(step);
        }

        private void Turn(double metres) => Angle = (Angle + metres / _radius) % (2 * Math.PI);
    }
}
