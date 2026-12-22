using System;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TrueVolumetrics
{
    /// <summary>
    /// The mod, for as long as the game runs: it starts the clouds once the planets exist, updates them after the game
    /// has moved its cameras, and frees them in the scenes without a sky.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public sealed class CloudMod : MonoBehaviour
    {
        private const TimingManager.TimingStage Stage = TimingManager.TimingStage.BetterLateThanNever;

        private CloudMaterials _materials;
        private LostCloud      _lostCloud;
        private InsideCloud    _insideCloud;
        private RayView        _ray;
        private CinematicBars  _bars;
        private SettingsDialog _dialog;
        private bool           _off;
        private bool           _leaving;

        public static CloudMod Instance { get; private set; }

        /// <summary>A change counts from the next frame on. Only the dialog saves them.</summary>
        public CloudSettings Settings { get; private set; }

        /// <summary>The home world's clouds, or null before the planets exist and when the mod can't draw them.</summary>
        public CloudLayer Layer { get; private set; }

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(this);

            Settings = SettingsFile.Read();

            GameEvents.onGameSceneLoadRequested.Add(OnSceneLeft);
            GameEvents.onLevelWasLoaded.Add(OnSceneLoaded);
            GameEvents.onGUIApplicationLauncherReady.Add(OnToolbarReady);
        }

        private void OnDestroy()
        {
            GameEvents.onGameSceneLoadRequested.Remove(OnSceneLeft);
            GameEvents.onLevelWasLoaded.Remove(OnSceneLoaded);
            GameEvents.onGUIApplicationLauncherReady.Remove(OnToolbarReady);
            TimingManager.LateUpdateRemove(Stage, OnLateUpdate);
            Stop();

            if (Instance == this)
                Instance = null;
        }

        private static bool HasSky(GameScenes scene) =>
            scene == GameScenes.FLIGHT || scene == GameScenes.SPACECENTER || scene == GameScenes.TRACKSTATION;

        // The scene goes on for the rest of the frame: without the flag, its last update would show the clouds again.
        private void OnSceneLeft(GameScenes next)
        {
            _leaving = true;
            Hide();
            _ray?.Clear();
            _dialog?.RemoveButton();
        }

        private void OnToolbarReady()
        {
            if (HasSky(HighLogic.LoadedScene))
                _dialog?.AddButton();
        }

        private void OnSceneLoaded(GameScenes scene)
        {
            _leaving = false;

            // The timing manager may be a new one in each scene.
            TimingManager.LateUpdateRemove(Stage, OnLateUpdate);
            TimingManager.LateUpdateAdd(Stage, OnLateUpdate);

            if (Layer == null && !_off)
            {
                try
                {
                    Begin();
                }
                catch (Exception e)
                {
                    TurnOff(e.ToString());
                }
            }

            if (HasSky(scene))
                return;

            Layer?.Clear();
            _lostCloud?.Clear();
        }

        private void Begin()
        {
            // No planets yet: the next scene tries again.
            if (FlightGlobals.fetch == null || FlightGlobals.Bodies == null || FlightGlobals.Bodies.Count == 0)
                return;

            CelestialBody home = FlightGlobals.GetHomeBody();
            (string layerBody, string lostCloudBody) =
                BodyCatalog.Pick(FlightGlobals.Bodies.Select(b => b.bodyName), home == null ? null : home.bodyName);

            if (layerBody == null)
            {
                TurnOff("this system has no home world");
                return;
            }

            _materials = CloudMaterials.Create(out string missing);

            if (_materials == null)
            {
                TurnOff($"the game has no shader called {missing}");
                return;
            }

            Layer        = new CloudLayer(home, _materials);
            _insideCloud = new InsideCloud(Layer.CellSize);
            _ray         = new RayView(_materials);
            _bars        = new CinematicBars();
            _dialog      = new SettingsDialog(Settings, () => _ray != null && _ray.Shown);

            if (lostCloudBody != null)
                _lostCloud = new LostCloud(FlightGlobals.Bodies.Find(b => b.bodyName == lostCloudBody), _materials);
        }

        private void OnLateUpdate()
        {
            if (_off || Layer == null)
                return;

            long start = Stopwatch.GetTimestamp();

            try
            {
                UpdateClouds();
            }
            catch (Exception e)
            {
                TurnOff(e.ToString());
                return;
            }

            Layer.LastFrameMs = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
        }

        private void UpdateClouds()
        {
            if (!Settings.ShowRays)
                _ray.Clear();

            if (!Settings.Enabled || _leaving || !HasSky(HighLogic.LoadedScene) || Planetarium.fetch == null)
            {
                Hide();
                return;
            }

            Layer.Update(Settings.BlockAlpha);

            FlightCamera camera = FlightCamera.fetch;

            if (camera == null || MapView.MapIsEnabled || HighLogic.LoadedScene == GameScenes.TRACKSTATION)
            {
                HideLocal();
                return;
            }

            if (HighLogic.LoadedSceneIsFlight)
                _lostCloud?.Update(camera.transform.position, Settings.BlockAlpha);
            else
                _lostCloud?.Hide();

            _insideCloud.Update(Layer, camera);

            if (Settings.ShowRays)
                _ray.Update(Layer, camera);

            if (Settings.Bars)
                _bars.Update(camera);
            else
                _bars.Hide();
        }

        private void Hide()
        {
            Layer?.Hide();
            HideLocal();
        }

        /// <summary>Hides what is there only when the flight camera draws the view.</summary>
        private void HideLocal()
        {
            _lostCloud?.Hide();
            _insideCloud?.Hide();
            _ray?.Hide();
            _bars?.Hide();
        }

        /// <summary>One error in the log, and no clouds until the game restarts. Never throws.</summary>
        private void TurnOff(string reason)
        {
            _off = true;
            Debug.LogError("[TrueVolumetrics] no clouds: " + reason);
            Stop();
        }

        /// <summary>Frees all there is. Never throws, whatever is broken or already destroyed.</summary>
        private void Stop()
        {
            CloudLayer layer = Layer;

            // First, so that nobody gets a layer that is half freed.
            Layer = null;

            Free(() => layer?.Dispose());
            Free(() => _lostCloud?.Clear());
            Free(() => _insideCloud?.Destroy());
            Free(() => _ray?.Clear());
            Free(() => _bars?.Destroy());
            Free(() => _dialog?.Destroy());
            Free(() => _materials?.Destroy());

            _lostCloud   = null;
            _insideCloud = null;
            _ray         = null;
            _bars        = null;
            _dialog      = null;
            _materials   = null;
        }

        /// <summary>One step of the cleanup. The next ones go on when it fails.</summary>
        private static void Free(Action step)
        {
            try
            {
                step();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[TrueVolumetrics] cleanup: " + e);
            }
        }
    }
}
