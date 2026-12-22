using UnityEngine;

namespace TrueVolumetrics
{
    /// <summary>
    /// Where the cloud frame is in a Unity space at one moment: the planet's centre, the turn (the body's rotation, then
    /// the drift about north) and the size of a metre. All in double: only an offset from the camera or the floating
    /// origin is small enough for a float.
    /// </summary>
    internal readonly struct CloudFrame
    {
        private readonly Vector3d    _origin;
        private readonly QuaternionD _inverse;
        private readonly double      _scale;

        public QuaternionD Rotation { get; }

        public CloudFrame(Vector3d origin, QuaternionD rotation, double scale)
        {
            _origin  = origin;
            _inverse = QuaternionD.Inverse(rotation);
            _scale   = scale;
            Rotation = rotation;
        }

        /// <summary>A position of the Unity space, in metres from the planet's centre in the cloud frame.</summary>
        public Vec3 ToCloud(Vector3d position) => DirectionToCloud(position - _origin) * (1 / _scale);

        public Vec3 DirectionToCloud(Vector3d direction)
        {
            Vector3d v = _inverse * direction;

            return new Vec3(v.x, v.y, v.z);
        }

        /// <summary>A position in the cloud frame, in metres, as a position of the Unity space.</summary>
        public Vector3d FromCloud(Vec3 position) =>
            _origin + Rotation * new Vector3d(position.X, position.Y, position.Z) * _scale;
    }
}
