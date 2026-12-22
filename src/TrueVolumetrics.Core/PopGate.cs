namespace TrueVolumetrics
{
    /// <summary>Where the camera is among the blocks on screen.</summary>
    public enum Place
    {
        /// <summary>At the clouds' height, where no node is drawn yet.</summary>
        Unknown,
        Outside,
        Inside
    }

    /// <summary>
    /// When the camera's way into a block is heard: only when it was seen outside just before, in the same view. All
    /// times are in seconds of the player's clock.
    /// </summary>
    public sealed class PopGate
    {
        private const double Shortest = 0.5; // between two pops
        private const double Settling = 1;   // a new view's camera may still be on its way to its place
        private const int    Frames   = 5;   // at least: the first ones after a load can be longer than that

        private Place  _place;
        private double _from;
        private int    _framesLeft;
        private double _last = double.NegativeInfinity;

        /// <summary>Another view starts: being inside a block in it is not an entry.</summary>
        public void Restart(double now)
        {
            _place      = Place.Unknown;
            _from       = now + Settling;
            _framesLeft = Frames;
        }

        /// <summary>One frame on. True when the pop should be heard.</summary>
        public bool Enter(Place place, double now)
        {
            if (now < _from || _framesLeft > 0)
                place = Place.Unknown;

            if (_framesLeft > 0)
                _framesLeft--;

            bool entered = _place == Place.Outside && place == Place.Inside;

            _place = place;

            if (!entered || now - _last < Shortest)
                return false;

            _last = now;

            return true;
        }
    }
}
