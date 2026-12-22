using System;

namespace TrueVolumetrics
{
    /// <summary>
    /// What the player gets of the block the camera is in: the view covered, and the pop on the way in. Neither when the
    /// blocks pass fast, in time warp or in a fast flight: the whole screen would flash.
    /// </summary>
    public sealed class InsideView
    {
        private const double Most         = 2;    // cells per real second
        private const double MostToReturn = 1.5;
        private const double MostCounted  = 4;    // the view is back soon after the fastest warp
        private const double Smoothing    = 0.5;  // seconds: the game's clock, and what moves by it, goes in steps
        private const double Shortest     = 0.34; // seconds between two changes: never more than three in a second

        private readonly double  _cellSize;
        private readonly PopGate _gate = new PopGate();

        private Vec3   _position;
        private bool   _hasPosition;
        private double _speed; // cells per real second
        private bool   _tooFast;
        private double _changed = double.NegativeInfinity;

        /// <param name="cellSize">In metres.</param>
        public InsideView(double cellSize) => _cellSize = cellSize;

        /// <summary>The view is covered in the block's colour.</summary>
        public bool Covered { get; private set; }

        /// <summary>The pop should be heard in this frame.</summary>
        public bool Popped { get; private set; }

        /// <summary>
        /// Another view starts: the way to its place is no speed. The speed so far still counts, since a warp goes on.
        /// </summary>
        public void Restart(double now)
        {
            _gate.Restart(now);
            _hasPosition = false;
            _changed     = double.NegativeInfinity;
            Covered      = false;
            Popped       = false;
        }

        /// <summary>One frame on.</summary>
        /// <param name="position">The camera's, in metres in the frame the clouds rest in.</param>
        /// <param name="frameSeconds">How long the frame was for the player.</param>
        /// <param name="now">In seconds of the player's clock.</param>
        public void Advance(Place place, Vec3 position, double frameSeconds, double now)
        {
            Measure(position, frameSeconds);

            if (_tooFast)
                _gate.Restart(now);

            Popped = _gate.Enter(place, now);

            bool cover = place == Place.Inside && !_tooFast;

            if (cover == Covered || now - _changed < Shortest)
                return;

            Covered  = cover;
            _changed = now;
        }

        private void Measure(Vec3 position, double frameSeconds)
        {
            if (_hasPosition && frameSeconds > 0)
            {
                double speed = (position - _position).Length / _cellSize / frameSeconds;

                _speed += (speed - _speed) * (1 - Math.Exp(-frameSeconds / Smoothing));
                _speed =  Math.Min(MostCounted, _speed);
            }

            _position    = position;
            _hasPosition = true;
            _tooFast     = _speed > (_tooFast ? MostToReturn : Most);
        }
    }
}
