using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrueVolumetrics
{
    /// <summary>
    /// The Mun's one cloud: a single block that hangs over the same spot. It is lit like the others, but knows only full
    /// day and full night.
    /// </summary>
    internal sealed class LostCloud
    {
        private const double Latitude  = 3;
        private const double Longitude = -60;
        private const double Height    = 1500; // over the terrain
        private const float  Width     = 300;
        private const float  Thickness = 100;
        private const double Range     = 200000;
        private const double KeepRange = 220000; // the terrain's height is known only once the block is made
        private const int    DayTint   = 0;
        private const int    NightTint = 4;

        // Front sides out: clockwise seen from outside. The first face is the underside, the second the top.
        private static readonly int[] Corners =
        {
            0, 1, 5, 4,
            2, 6, 7, 3,
            0, 4, 6, 2,
            1, 3, 7, 5,
            0, 2, 3, 1,
            4, 5, 7, 6
        };

        private readonly CelestialBody  _body;
        private readonly CloudMaterials _materials;
        private readonly Color32[]      _colours = new Color32[24];

        private GameObject _object;
        private Mesh       _mesh;
        private double     _altitude;
        private int        _tint;
        private bool       _silver;
        private float      _alpha;

        public LostCloud(CelestialBody body, CloudMaterials materials)
        {
            _body      = body;
            _materials = materials;
        }

        public void Update(Vector3d camera, float alpha)
        {
            double altitude = _object == null ? Height : _altitude;
            double range = _object == null ? Range : KeepRange;
            Vector3d position = _body.GetWorldSurfacePosition(Latitude, Longitude, altitude);

            if ((position - camera).sqrMagnitude > range * range)
            {
                Clear();
                return;
            }

            if (_object == null)
            {
                Create();
                position = _body.GetWorldSurfacePosition(Latitude, Longitude, _altitude);
            }

            Vector3 up = (position - _body.position).normalized;
            Vector3 north = Vector3.ProjectOnPlane(_body.bodyTransform.up, up);

            _object.transform.SetPositionAndRotation(position, Quaternion.LookRotation(north, up));
            Light(position, camera, up, alpha);
            _object.SetActive(true);
        }

        public void Hide()
        {
            if (_object != null)
                _object.SetActive(false);
        }

        public void Clear()
        {
            if (_object == null)
                return;

            Object.Destroy(_object);
            Object.Destroy(_mesh);
            _object = null;
            _mesh   = null;
        }

        private void Create()
        {
            _altitude = _body.TerrainAltitude(Latitude, Longitude, true) + Height;
            _mesh     = BuildBox("TrueVolumetrics lost cloud", Width, Thickness);
            _tint     = -1;
            _object   = new GameObject("TrueVolumetrics lost cloud") { layer = UnityLayers.Local };

            Object.DontDestroyOnLoad(_object);
            _materials.AddRenderer(_object, _mesh);
        }

        private void Light(Vector3d position, Vector3d camera, Vector3 up, float alpha)
        {
            Vector3d toSun = (Planetarium.fetch.Sun.position - position).normalized;
            int tint = Vector3d.Dot(toSun, up) > 0 ? DayTint : NightTint;
            bool silver = Vector3d.Dot((position - camera).normalized, toSun) > CloudLight.SilverEdge;

            if (tint == _tint && silver == _silver && alpha == _alpha)
                return;

            _tint   = tint;
            _silver = silver;
            _alpha  = alpha;

            Color32 top = CloudMaterials.VertexColour(CloudLight.Shade(0, 0, false, false, tint, silver), alpha);
            Color32 side = CloudMaterials.VertexColour(CloudLight.Shade(0, 0, false, true, tint, silver), alpha);
            Color32 underside = CloudMaterials.VertexColour(CloudLight.Shade(0, 0, true, false, tint, silver), alpha);

            for (int i = 0; i < _colours.Length; i++)
                _colours[i] = i < 4 ? underside : i < 8 ? top : side;

            _mesh.SetColors(_colours);
        }

        /// <summary>
        /// A square box about its own middle, without colours: 4 vertices a face, the underside first and the top second.
        /// </summary>
        internal static Mesh BuildBox(string name, float width, float thickness)
        {
            var vertices = new Vector3[24];
            var triangles = new int[36];

            // Bit 0 of a corner is x, bit 1 is up, bit 2 is z.
            for (int i = 0; i < vertices.Length; i++)
            {
                int corner = Corners[i];

                vertices[i] = new Vector3(
                    ((corner & 1) - 0.5f) * width,
                    ((corner >> 1 & 1) - 0.5f) * thickness,
                    ((corner >> 2) - 0.5f) * width);
            }

            for (int face = 0; face < 6; face++)
            {
                int first = face * 4, at = face * 6;

                triangles[at]     = triangles[at + 3] = first;
                triangles[at + 1] = first + 1;
                triangles[at + 2] = triangles[at + 4] = first + 2;
                triangles[at + 5] = first + 3;
            }

            var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };

            mesh.RecalculateBounds();

            return mesh;
        }
    }
}
