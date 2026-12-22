using System;
using System.Collections.Generic;

namespace TrueVolumetrics
{
    /// <summary>
    /// Which nodes to draw from a camera: the six faces' quadtrees, split down to small blocks near the camera, without
    /// the nodes the planet hides.
    /// </summary>
    public sealed class NodeSelector
    {
        /// <summary>
        /// No camera up to 160 km gets more nodes than this. The larger the planet the more there are: 169 at Earth's size.
        /// </summary>
        public const int MostNodes = 180;

        private const double SplitDistance = 1.4;

        private readonly double _radius;
        private readonly double _layerRadius;
        private readonly double _layerHorizon;
        private readonly int    _maxLevel;

        public NodeSelector(double radius, double layerAltitude, int maxLevel)
        {
            _radius       = radius;
            _layerRadius  = radius + layerAltitude;
            _layerHorizon = Math.Acos(radius / _layerRadius);
            _maxLevel     = maxLevel;
        }

        /// <summary>Off, the nodes beyond the horizon are selected too.</summary>
        internal bool HorizonTest { get; set; } = true;

        /// <summary>
        /// Clears and fills result with the nodes to draw. The camera is in the cloud frame, in metres from the planet's
        /// centre.
        /// </summary>
        public void Select(Vec3 camera, List<NodeKey> result)
        {
            result.Clear();

            double distance = camera.Length;

            // The angle from the point under the camera to the farthest point of the layer it can see.
            double horizon = Math.Acos(Math.Min(1, _radius / distance)) + _layerHorizon;

            for (int face = 0; face < 6; face++)
                Visit(new NodeKey(face, 0, 0, 0), camera, camera * (1 / distance), horizon, result);
        }

        private void Visit(NodeKey key, Vec3 camera, Vec3 up, double horizon, List<NodeKey> result)
        {
            int nodes = 1 << key.Level;
            double size = 2.0 / nodes;
            double u = key.X * size - 1;
            double v = key.Y * size - 1;

            Vec3 centre = CubeSphere.Direction(key.Face, u + size / 2, v + size / 2);

            if (HorizonTest && Angle(centre, up) > horizon + HalfDiagonal(key.Face, centre, u, v, size))
                return;

            double edge = _radius * Math.PI / 2 / nodes;

            if (key.Level < _maxLevel && (centre * _layerRadius - camera).Length < SplitDistance * edge)
            {
                for (int i = 0; i < 4; i++)
                    Visit(key.Child(i), camera, up, horizon, result);

                return;
            }

            result.Add(key);
        }

        /// <summary>The angle from a node's centre to its farthest corner, which no point of the node is beyond.</summary>
        private static double HalfDiagonal(int face, Vec3 centre, double u, double v, double size) =>
            Math.Max(
                Math.Max(
                    Angle(centre, CubeSphere.Direction(face, u, v)),
                    Angle(centre, CubeSphere.Direction(face, u + size, v))),
                Math.Max(
                    Angle(centre, CubeSphere.Direction(face, u, v + size)),
                    Angle(centre, CubeSphere.Direction(face, u + size, v + size))));

        private static double Angle(Vec3 a, Vec3 b) => Math.Acos(Math.Max(-1, Math.Min(1, Vec3.Dot(a, b))));
    }
}
