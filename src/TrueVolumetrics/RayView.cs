using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrueVolumetrics
{
    /// <summary>
    /// The debug view of the rays. There is one: cast from the flight camera, it stays over the ground as a red line,
    /// with a cube where it met a block.
    /// </summary>
    internal sealed class RayView
    {
        private const string Name     = "TrueVolumetrics ray";
        private const double Missed   = 20000; // the length of the line without a hit
        private const float  CubeSize = 60;
        private const double FullCube = 100; // a nearer hit has a smaller cube, with the camera always outside it

        // The line's start, from the camera: beside the ray, so that it is not seen end-on.
        private const float Ahead = 6;
        private const float Right = 3;
        private const float Down  = 2;

        // The line's width by the distance from where it was cast: some pixels from there, and seen from the side.
        private const double Knee      = 1500;
        private const double NearWidth = 0.008;
        private const double FarWidth  = 0.004;

        private static readonly Color32 Red = new Color32(255, 0, 0, 255);

        private readonly CloudMaterials _materials;

        private GameObject _object;
        private Mesh       _cube;

        // In the ground frame, which does not drift with the clouds.
        private Vec3 _start;

        public RayView(CloudMaterials materials) => _materials = materials;

        public bool Shown => _object != null && _object.activeSelf;

        /// <summary>Casts the ray once the clouds are there, and places it for this frame.</summary>
        public void Update(CloudLayer layer, FlightCamera camera)
        {
            if (!layer.IsLocal || (_object == null && !layer.RayReady))
            {
                Hide();
                return;
            }

            CloudFrame ground = layer.GroundFrame();

            if (_object == null)
                Cast(layer, camera.transform, ground);

            _object.transform.SetPositionAndRotation(ground.FromCloud(_start), ground.Rotation);
            _object.SetActive(true);
        }

        public void Hide()
        {
            if (_object != null)
                _object.SetActive(false);
        }

        /// <summary>The next Update casts a new one.</summary>
        public void Clear()
        {
            if (_object == null)
                return;

            Object.Destroy(_object);
            Object.Destroy(_cube);
            _object = null;
            _cube   = null;
        }

        private void Cast(CloudLayer layer, Transform camera, in CloudFrame ground)
        {
            Vector3d from = camera.position;
            Vector3d direction = camera.forward;
            direction.Normalize();

            bool hit = layer.CastRay(from, direction, out double distance);

            if (!hit)
                distance = Missed;

            // The line starts half way to a block that is nearer than its usual start.
            double share = Math.Min(1, distance / (2 * Ahead));
            Vector3d start = from + (direction * Ahead + (Vector3d)(camera.right * Right - camera.up * Down)) * share;

            _start = ground.ToCloud(start);

            _object = new GameObject(Name) { layer = UnityLayers.Local };
            Object.DontDestroyOnLoad(_object);

            // Cast inside a block, the ray ends where it starts: there is nothing to draw, and it stays the ray.
            if (distance <= 0)
                return;

            Vec3 offset = ground.ToCloud(from + direction * distance) - _start;
            var end = new Vector3((float)offset.X, (float)offset.Y, (float)offset.Z);

            AddLine(end, distance);

            if (hit)
                AddCube(end, CubeSize * (float)Math.Min(1, distance / FullCube));
        }

        private void AddLine(Vector3 end, double distance)
        {
            var line = _object.AddComponent<LineRenderer>();

            line.useWorldSpace  = false;
            line.sharedMaterial = _materials.Ray;
            line.startColor     = Red;
            line.endColor       = Red;
            line.positionCount  = 2;
            line.SetPosition(1, end);
            line.widthCurve = Width(distance);
            CloudMaterials.Plain(line);
        }

        /// <summary>Over the line's length, 0 to 1. It grows up to the knee, and on again where it is long.</summary>
        private static AnimationCurve Width(double distance)
        {
            distance = Math.Max(distance, Ahead);

            double knee = Math.Min(distance, Knee);
            float start = (float)(NearWidth * Ahead);
            float atKnee = Math.Max(start, (float)(NearWidth * knee));
            float atEnd = Math.Max(atKnee, (float)(FarWidth * distance));
            float time = (float)(knee / distance);

            // Straight from key to key.
            var curve = new AnimationCurve(new Keyframe(0, start, 0, (atKnee - start) / time));

            if (time < 1)
            {
                curve.AddKey(new Keyframe(time, atKnee, (atKnee - start) / time, (atEnd - atKnee) / (1 - time)));
                curve.AddKey(new Keyframe(1, atEnd, (atEnd - atKnee) / (1 - time), 0));
            }
            else
                curve.AddKey(new Keyframe(1, atKnee, atKnee - start, 0));

            return curve;
        }

        private void AddCube(Vector3 at, float size)
        {
            var cube = new GameObject(Name + " hit") { layer = UnityLayers.Local };

            cube.transform.SetParent(_object.transform, false);
            cube.transform.localPosition = at;

            _cube = LostCloud.BuildBox(Name, size, size);

            var colours = new Color32[_cube.vertexCount];

            for (int i = 0; i < colours.Length; i++)
                colours[i] = Red;

            _cube.colors32 = colours;
            cube.AddComponent<MeshFilter>().sharedMesh = _cube;

            var renderer = cube.AddComponent<MeshRenderer>();

            renderer.sharedMaterial = _materials.Ray;
            CloudMaterials.Plain(renderer);
        }
    }
}
