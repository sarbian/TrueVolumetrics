using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrueVolumetrics
{
    /// <summary>
    /// The home world's clouds: small blocks in the local world when the camera is low, one coarse set on the scaled
    /// planet otherwise. Each frame it places the nodes and hands the worker what is missing or out of date.
    /// </summary>
    public sealed class CloudLayer : IDisposable
    {
        private const int    Seed          = 1;
        private const double Coverage      = 0.40;
        private const double BaseAltitude  = 4000;
        private const double Thickness     = 160;
        private const int    ScaledLevel   = CubeSphere.ScaledLevel;
        private const int    ScaledCount   = 6 << 2 * ScaledLevel; // nodes
        private const double SelectStep    = 0.05; // of the finest node's edge

        // One frame's uploads: no more nodes than this are in the worker's hands.
        private const int MaxBuilds        = 2;
        private const int MaxRecolours     = 3;
        private const int NewViewRecolours = 12; // the nodes of a view that comes back have the light they had when it was left

        private readonly CelestialBody _body;
        private readonly double        _radius;
        private readonly int           _maxLevel;
        private readonly double        _selectDistance;
        private readonly NodeSelector  _selector;
        private readonly CloudDrift    _drift;
        private readonly LightPace     _lightPace = new LightPace(MaxRecolours);
        private readonly CloudWorker   _worker;
        private readonly NodeSet       _local;
        private readonly NodeSet       _scaled;
        private readonly List<NodeKey> _selection = new List<NodeKey>(256);

        // Null for a world without terrain.
        private readonly PQSMod_CelestialBodyTransform _terrain;

        private NodeSet _active;
        private Vec3    _selectedFrom;
        private int     _builds;
        private int     _recolours;
        private bool    _newView; // until every node of the view had its turn for new colours

        internal CloudLayer(CelestialBody body, CloudMaterials materials)
        {
            _body           = body;
            _radius         = body.Radius;
            _maxLevel       = CubeSphere.MaxLevel(_radius);
            _terrain        = body.pqsController == null
                ? null
                : body.pqsController.GetComponentInChildren<PQSMod_CelestialBodyTransform>(true);
            _selectDistance = SelectStep * NodeKey.Cells * CellSize;
            _selector       = new NodeSelector(_radius, BaseAltitude + Thickness, _maxLevel);
            _drift          = new CloudDrift(_radius);

            // A block 160 m thick is invisible from orbit.
            double scaledThickness = CubeSphere.CellAngle(ScaledLevel) * _radius / 5;

            _local = new NodeSet("local", UnityLayers.Local, 1,
                new LayerShape(_radius, BaseAltitude, Thickness), materials);
            _scaled = new NodeSet("scaled", UnityLayers.Scaled, ScaledSpace.InverseScaleFactor,
                new LayerShape(_radius, BaseAltitude, scaledThickness), materials);

            int maxLevel = _maxLevel;

            _worker = new CloudWorker(() => new CloudField(Seed, Coverage, maxLevel));
        }

        /// <summary>The blocks are in the local world, not on the scaled planet.</summary>
        public bool IsLocal => _active == _local;

        /// <summary>The average width of the local world's smallest blocks, in metres.</summary>
        internal double CellSize => CubeSphere.CellAngle(_maxLevel) * _radius;

        /// <summary>How many nodes are drawn, 0 while the clouds are hidden.</summary>
        public int NodeCount => _active?.ShownCount ?? 0;

        /// <summary>How many meshes and recolourings are still to come, 0 once the clouds are settled.</summary>
        public int PendingWork => _builds + _recolours + (_active?.PendingCount ?? 0);

        /// <summary>The main thread's time in the mod during the last frame, in milliseconds.</summary>
        public double LastFrameMs { get; internal set; }

        /// <summary>A position in the local world, in metres from the planet's centre in the frame the clouds rest in.</summary>
        public Vec3 ToCloudFrame(Vector3d world) => LocalFrame().ToCloud(world);

        /// <summary>The local world's blocks are all on screen, in the right colours or not.</summary>
        internal bool RayReady => IsLocal && NodeCount > 0 && _local.MissingCount == 0 && _worker.Field != null;

        /// <summary>The planet's centre and turn without the drift: what rests here stays over its ground.</summary>
        internal CloudFrame GroundFrame() => new CloudFrame(_body.position, BodyRotation(), 1);

        /// <summary>One ray from a position of the local world against the finest blocks. Only when RayReady.</summary>
        /// <param name="direction">A unit vector.</param>
        /// <param name="distance">In metres, to the block it hits.</param>
        internal bool CastRay(Vector3d from, Vector3d direction, out double distance)
        {
            CloudFrame frame = LocalFrame();

            return RayProbe.Cast(_worker.Field, _maxLevel, _radius, BaseAltitude, Thickness,
                frame.ToCloud(from), frame.DirectionToCloud(direction), out distance);
        }

        /// <summary>
        /// Whether a position in the local world is inside a block on screen, and which: cell is y * 32 + x in the node.
        /// </summary>
        public bool CellAt(Vector3d world, out NodeKey key, out int cell)
        {
            bool inside = Locate(ToCloudFrame(world), out CloudNode node, out cell) == Place.Inside;

            key = inside ? node.Key : default;

            return inside;
        }

        /// <summary>Where a position of the cloud frame is among the blocks, and when inside one, the light on it.</summary>
        internal Place PlaceOf(Vec3 position, out Color32 colour)
        {
            Place place = Locate(position, out CloudNode node, out int cell);

            colour = place == Place.Inside ? node.CellColour(cell) : default;

            return place;
        }

        /// <summary>The node and the cell are set only when the position is inside a block.</summary>
        private Place Locate(Vec3 position, out CloudNode node, out int cell)
        {
            node = null;
            cell = -1;

            if (!IsLocal)
                return Place.Unknown;

            double altitude = position.Length - _radius;

            if (altitude < BaseAltitude || altitude > BaseAltitude + Thickness)
                return Place.Outside;

            CubeSphere.Cell(position, _maxLevel, out int face, out int cx, out int cy);

            CloudNode over = _local.ShownOver(new NodeKey(face, _maxLevel, cx / NodeKey.Cells, cy / NodeKey.Cells));

            if (over == null)
                return Place.Unknown;

            int coarser = _maxLevel - over.Key.Level;
            int x = (cx >> coarser) % NodeKey.Cells;
            int y = (cy >> coarser) % NodeKey.Cells;

            if (!over.Cells[x, y])
                return Place.Outside;

            node = over;
            cell = y * NodeKey.Cells + x;

            return Place.Inside;
        }

        /// <summary>Draws the clouds as the game's camera sees them now.</summary>
        internal void Update(float alpha)
        {
            TakeFinished();
            _drift.Advance(Planetarium.GetUniversalTime(), Time.unscaledDeltaTime);

            bool map = MapView.MapIsEnabled || HighLogic.LoadedScene == GameScenes.TRACKSTATION;
            MonoBehaviour camera = map ? (MonoBehaviour)PlanetariumCamera.fetch : FlightCamera.fetch;

            if (camera == null)
            {
                Hide();
                return;
            }

            CloudFrame local = LocalFrame();
            CloudFrame scaled = ScaledFrame();
            Vec3 cameraPosition = (map ? scaled : local).ToCloud(camera.transform.position);
            NodeSet view = !map && ViewSwitch.IsLocal(IsLocal, cameraPosition.Length - _radius, SwitchAltitude())
                           && ViewSwitch.LocalKeepsUp(IsLocal, VesselSpeed(), TimeWarp.CurrentRate)
                ? _local
                : _scaled;

            _lightPace.Advance(LightPace.SunSpeed(_body.solarDayLength, TimeWarp.CurrentRate), Time.unscaledDeltaTime,
                view == _local ? NodeSelector.MostNodes : ScaledCount);

            var light = new LightState(
                local.DirectionToCloud(Planetarium.fetch.Sun.position - _body.position).Normalized, cameraPosition, alpha,
                _lightPace.TooFast);

            Select(view, cameraPosition);

            view.Settle();
            view.Place(view == _local ? local : scaled);

            Request(view, light);
        }

        internal void Hide()
        {
            _active?.SetActive(false);
            _active = null;
        }

        /// <summary>Hides the clouds and frees their meshes. The next Update makes them again.</summary>
        internal void Clear()
        {
            Hide();
            _local.Clear();
            _scaled.Clear();
        }

        public void Dispose()
        {
            _worker.Dispose();
            _active = null;
            _local.Destroy();
            _scaled.Destroy();
        }

        /// <summary>Over the ground, 0 in the scenes without a vessel to follow.</summary>
        private static double VesselSpeed() =>
            HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null ? FlightGlobals.ActiveVessel.srfSpeed : 0;

        /// <summary>
        /// From the terrain's own settings. It fades by the higher of the vessel and the camera, so a camera above this
        /// altitude never has it in the way.
        /// </summary>
        private double SwitchAltitude()
        {
            double fadeEnd = 0, off = 0;

            if (_terrain != null)
            {
                bool high = GameSettings.TERRAIN_SHADER_QUALITY >= 2;

                // The land and the sea fade each at their own height: the last one counts.
                fadeEnd = FadeEnd(_terrain.planetFade, high);

                if (_terrain.secondaryFades != null)
                    foreach (PQSMod_CelestialBodyTransform.AltitudeFade fade in _terrain.secondaryFades)
                        fadeEnd = Math.Max(fadeEnd, FadeEnd(fade, high));

                off = high && _terrain.highQualityShaderDeactivateAltitude > 0
                    ? _terrain.highQualityShaderDeactivateAltitude
                    : _terrain.deactivateAltitude;
            }

            return ViewSwitch.Altitude(_radius, BaseAltitude + Thickness, fadeEnd, off);
        }

        private static double FadeEnd(PQSMod_CelestialBodyTransform.AltitudeFade fade, bool high)
        {
            if (fade == null)
                return 0;

            return high && fade.highQualityShaderFadeEnd > 0 ? fade.highQualityShaderFadeEnd : fade.fadeEnd;
        }

        private CloudFrame LocalFrame() => new CloudFrame(_body.position, Rotation(), 1);

        private CloudFrame ScaledFrame() =>
            new CloudFrame(_body.scaledBody.transform.position, Rotation(), ScaledSpace.InverseScaleFactor);

        /// <summary>
        /// The body's rotation, then the drift: a turn towards the east, about north. Unity's frame is left-handed, so a
        /// positive angle about north goes west.
        /// </summary>
        private QuaternionD Rotation() =>
            BodyRotation() * QuaternionD.AngleAxis(-_drift.Angle * 180 / Math.PI, Vector3d.up);

        private QuaternionD BodyRotation()
        {
            // The game sets no rotation for a body that does not turn.
            QuaternionD body = _body.rotation;

            if (body.x == 0 && body.y == 0 && body.z == 0 && body.w == 0)
                body = _body.bodyTransform.rotation;

            return body;
        }

        private void TakeFinished()
        {
            if (_worker.Failure != null)
                throw new InvalidOperationException("the worker thread stopped", _worker.Failure);

            while (_worker.TryTake(out CloudNode node))
            {
                if (node.Built)
                    _recolours--;
                else
                    _builds--;

                node.Owner.Finish(node);
            }
        }

        private void Select(NodeSet view, Vec3 camera)
        {
            bool changed = view != _active;

            if (changed)
            {
                _active?.SetActive(false);
                view.SetActive(true);
                view.StartRound();
                _active  = view;
                _newView = true;
            }

            if (view == _scaled)
            {
                if (view.IsEmpty)
                    view.Want(ScaledNodes());

                return;
            }

            if (!changed && !view.IsEmpty && (camera - _selectedFrom).Length < _selectDistance)
                return;

            _selectedFrom = camera;
            _selector.Select(camera, _selection);
            view.Want(_selection);
        }

        private List<NodeKey> ScaledNodes()
        {
            _selection.Clear();

            for (int face = 0; face < 6; face++)
                for (int y = 0; y < 1 << ScaledLevel; y++)
                    for (int x = 0; x < 1 << ScaledLevel; x++)
                        _selection.Add(new NodeKey(face, ScaledLevel, x, y));

            return _selection;
        }

        private void Request(NodeSet view, in LightState light)
        {
            while (_builds < MaxBuilds)
            {
                CloudNode node = view.NextToBuild(light.Camera);

                if (node == null)
                    break;

                Hand(node, light, view.Round);
                _builds++;
            }

            while (_recolours < (_newView ? NewViewRecolours : MaxRecolours))
            {
                CloudNode node = view.NextToLight(light);

                if (node == null)
                {
                    _newView = false;
                    break;
                }

                Hand(node, light, view.Round);
                _recolours++;
            }
        }

        private void Hand(CloudNode node, in LightState light, int round)
        {
            node.Request(light, round);
            _worker.Add(node);
        }
    }
}
