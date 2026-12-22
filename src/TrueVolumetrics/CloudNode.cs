using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrueVolumetrics
{
    /// <summary>The size of the planet and of the blocks on it, in metres.</summary>
    internal readonly struct LayerShape
    {
        public readonly double Radius;
        public readonly double Base;
        public readonly double Thickness;

        public LayerShape(double radius, double baseAltitude, double thickness)
        {
            Radius    = radius;
            Base      = baseAltitude;
            Thickness = thickness;
        }
    }

    /// <summary>What a node is lit by. Directions and positions are in the cloud frame.</summary>
    internal readonly struct LightState
    {
        public readonly Vec3  ToSun;
        public readonly Vec3  Camera;
        public readonly float Alpha;

        /// <summary>The light of a whole day at once, the same from every side: ToSun does not count.</summary>
        public readonly bool Average;

        public LightState(Vec3 toSun, Vec3 camera, float alpha, bool average)
        {
            ToSun   = toSun;
            Camera  = camera;
            Alpha   = alpha;
            Average = average;
        }
    }

    /// <summary>
    /// One node's mesh, and the buffers it is made from. Compute runs on the worker thread and touches no Unity object;
    /// everything else runs on the main thread, and while Busy leaves the buffers alone.
    /// </summary>
    internal sealed class CloudNode
    {
        private static readonly double SunStep  = Math.Cos(0.5 * Math.PI / 180);
        private static readonly double ViewStep = Math.Cos(4 * Math.PI / 180);

        private readonly GameObject    _object;
        private readonly Transform     _transform;
        private readonly Mesh          _mesh;
        private readonly List<Vector3> _vertices          = new List<Vector3>();
        private readonly List<Color32> _colours           = new List<Color32>();
        private readonly List<int>     _triangles         = new List<int>();
        private readonly List<int>     _cellOfVertex      = new List<int>();
        private readonly List<bool>    _undersideOfVertex = new List<bool>();
        private readonly List<bool>    _sideOfVertex      = new List<bool>();

        private LayerShape _shape;
        private LightState _light;
        private Vec3       _litView;

        /// <param name="scale">The size of a metre in the space the node is drawn in.</param>
        public CloudNode(NodeSet owner, CloudMaterials materials, Transform parent, int layer, float scale)
        {
            Owner = owner;

            _object    = new GameObject("TrueVolumetrics node") { layer = layer };
            _transform = _object.transform;
            _transform.SetParent(parent, false);
            _transform.localScale = new Vector3(scale, scale, scale);
            _object.SetActive(false);

            _mesh = new Mesh { name = "TrueVolumetrics node" };
            _mesh.MarkDynamic();

            materials.AddRenderer(_object, _mesh);
        }

        public NodeSet Owner { get; }

        public NodeKey Key { get; private set; }

        public NodeCells Cells { get; } = new NodeCells();

        /// <summary>The middle of the node at the clouds' base, in the cloud frame.</summary>
        public Vec3 Center { get; private set; }

        /// <summary>Part of the last selection.</summary>
        public bool Wanted { get; set; }

        /// <summary>The mesh is this key's.</summary>
        public bool Built { get; private set; }

        public bool Shown { get; private set; }

        /// <summary>In the worker's hands.</summary>
        public bool Busy { get; private set; }

        /// <summary>Assigned to its key. When not, the node is free for another one, once it is not busy.</summary>
        public bool InView { get; private set; }

        /// <summary>The recolouring round this node was last lit in.</summary>
        public int Round { get; private set; }

        public void Assign(NodeKey key, LayerShape shape)
        {
            double size = 2.0 / (1 << key.Level);

            Key    = key;
            _shape = shape;
            Center = CubeSphere.Direction(key.Face, (key.X + 0.5) * size - 1, (key.Y + 0.5) * size - 1)
                     * (shape.Radius + shape.Base);
            Built  = false;
            InView = true;
        }

        public void Drop()
        {
            Show(false);
            InView = false;
        }

        public void Destroy()
        {
            InView = false;
            Object.Destroy(_mesh);
            Object.Destroy(_object);
        }

        public void Show(bool shown)
        {
            if (Shown == shown)
                return;

            Shown = shown;
            _object.SetActive(shown);
        }

        public void Place(in CloudFrame frame) =>
            _transform.SetPositionAndRotation(frame.FromCloud(Center), frame.Rotation);

        /// <summary>Whether the light on the node has changed enough since its colours were worked out.</summary>
        public bool NeedsLight(in LightState light) =>
            light.Average != _light.Average
            || light.Alpha != _light.Alpha
            || !light.Average
            && (Vec3.Dot(light.ToSun, _light.ToSun) < SunStep
                || Vec3.Dot((Center - light.Camera).Normalized, _litView) < ViewStep);

        /// <summary>Fixes what the next Compute works from.</summary>
        public void Request(in LightState light, int round)
        {
            _light   = light;
            _litView = (Center - light.Camera).Normalized;
            Round    = round;
            Busy     = true;
        }

        /// <summary>The worker's part: the cells and faces when there is no mesh yet, and the colours.</summary>
        /// <param name="geometry">The worker's own, for the time of the call.</param>
        public void Compute(CloudField field, NodeGeometry geometry)
        {
            if (!Built)
            {
                Cells.Fill(field, Key);
                geometry.Build(Cells, _shape.Radius, _shape.Base, _shape.Thickness);

                List<float> positions = geometry.Positions;

                _vertices.Clear();

                for (int i = 0; i < positions.Count; i += 3)
                    _vertices.Add(new Vector3(positions[i], positions[i + 1], positions[i + 2]));

                Copy(geometry.Triangles, _triangles);
                Copy(geometry.CellOfVertex, _cellOfVertex);
                Copy(geometry.UndersideOfVertex, _undersideOfVertex);
                Copy(geometry.SideOfVertex, _sideOfVertex);
            }

            _colours.Clear();

            int lit = -1;
            Color32 top = default, side = default, underside = default;

            // A cell's vertices follow each other.
            for (int i = 0; i < _cellOfVertex.Count; i++)
            {
                if (_cellOfVertex[i] != lit)
                {
                    lit = _cellOfVertex[i];
                    LightCell(lit % NodeKey.Cells, lit / NodeKey.Cells, out top, out side, out underside);
                }

                _colours.Add(_undersideOfVertex[i] ? underside : _sideOfVertex[i] ? side : top);
            }
        }

        // List.AddRange makes a temporary array of the whole range.
        private static void Copy<T>(List<T> from, List<T> to)
        {
            to.Clear();

            for (int i = 0; i < from.Count; i++)
                to.Add(from[i]);
        }

        /// <summary>
        /// The light on a block of a built node, as its top has it, opaque. Without the silver lining, which depends on
        /// where the block is seen from. The worker may be busy with the node: both only read what this reads.
        /// </summary>
        public Color32 CellColour(int cell)
        {
            Light(cell % NodeKey.Cells, cell / NodeKey.Cells, out int sunBlocks, out int core, out int tint, out _);

            return CloudMaterials.VertexColour(CloudLight.Shade(sunBlocks, core, false, false, tint, false), 1);
        }

        private void LightCell(int x, int y, out Color32 top, out Color32 side, out Color32 underside)
        {
            Light(x, y, out int sunBlocks, out int core, out int tint, out bool silver);

            top       = CloudMaterials.VertexColour(CloudLight.Shade(sunBlocks, core, false, false, tint, silver), _light.Alpha);
            side      = CloudMaterials.VertexColour(CloudLight.Shade(sunBlocks, core, false, true, tint, silver), _light.Alpha);
            underside = CloudMaterials.VertexColour(CloudLight.Shade(sunBlocks, core, true, false, tint, silver), _light.Alpha);
        }

        private void Light(int x, int y, out int sunBlocks, out int core, out int tint, out bool silver)
        {
            core = CloudLight.Core(Cells, x, y);

            if (_light.Average)
            {
                sunBlocks = 0;
                tint      = CloudLight.AverageTint;
                silver    = false;
                return;
            }

            int cells = NodeKey.Cells << Key.Level;

            Vec3 up = CubeSphere.Direction(Key.Face,
                (Key.X * NodeKey.Cells + x + 0.5) * 2 / cells - 1,
                (Key.Y * NodeKey.Cells + y + 0.5) * 2 / cells - 1);

            double sunHeight = Math.Max(-1, Math.Min(1, Vec3.Dot(up, _light.ToSun)));
            tint = CloudLight.Tint(Math.Asin(sunHeight) * 180 / Math.PI);

            double cellSize = _shape.Radius * CubeSphere.CellAngle(Key.Level);
            sunBlocks = CloudLight.SunBlocks(Cells, x, y, _light.ToSun, cellSize, _shape.Thickness);

            Vec3 fromCamera = up * (_shape.Radius + _shape.Base + _shape.Thickness / 2) - _light.Camera;
            silver = core == 0 && Vec3.Dot(fromCamera, _light.ToSun) > CloudLight.SilverEdge * fromCamera.Length;
        }

        /// <summary>Takes the node back from the worker.</summary>
        public void Take() => Busy = false;

        /// <summary>Gives the mesh what Compute worked out.</summary>
        public void Upload()
        {
            if (Built)
            {
                _mesh.SetColors(_colours);
                return;
            }

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colours);
            _mesh.SetTriangles(_triangles, 0);

            Built = true;
        }
    }
}
