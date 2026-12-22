using UnityEngine;
using UnityEngine.UI;

namespace TrueVolumetrics
{
    /// <summary>
    /// The view from inside a block: one flat sheet in the block's colour over what the flight camera draws. In IVA the
    /// cabin, which another camera draws later, stays clear.
    /// </summary>
    internal sealed class InsideCloud
    {
        private const float Alpha = 0.92f;
        private const int   Order = 32000;

        private readonly CameraCanvas _canvas = new CameraCanvas("TrueVolumetrics inside", Order);
        private readonly PopSound     _pop    = new PopSound();
        private readonly InsideView   _view;
        private readonly Image        _sheet;

        // The view of the last frame, where there was one.
        private bool                     _watching;
        private Vessel                   _vessel;
        private CameraManager.CameraMode _mode;

        /// <param name="cellSize">In metres.</param>
        public InsideCloud(double cellSize)
        {
            _view  = new InsideView(cellSize);
            _sheet = _canvas.AddImage("sheet", Color.white);

            _sheet.rectTransform.anchorMin = Vector2.zero;
            _sheet.rectTransform.anchorMax = Vector2.one;
            _sheet.rectTransform.sizeDelta = new Vector2(4, 4); // past the screen's edges
        }

        /// <summary>After the clouds have been placed for this frame.</summary>
        public void Update(CloudLayer layer, FlightCamera camera)
        {
            if (!layer.IsLocal)
            {
                Hide();
                return;
            }

            double now = Time.unscaledTime;

            if (IsNewView())
                _view.Restart(now);

            Vec3 position = layer.ToCloudFrame(camera.transform.position);
            Place place = layer.PlaceOf(position, out Color32 light);

            _view.Advance(place, position, Time.unscaledDeltaTime, now);

            if (_view.Popped)
                _pop.Play();

            if (!_view.Covered)
            {
                _canvas.Hide();
                return;
            }

            // The sheet can outlast the way through a block for a moment, and keeps its colour.
            if (place == Place.Inside)
            {
                Color colour = light;

                colour.a     = Alpha;
                _sheet.color = colour;
            }

            _canvas.Show(camera.mainCamera, UnityLayers.Local);
        }

        public void Hide()
        {
            _watching = false;
            _vessel   = null;
            _canvas.Hide();
        }

        public void Destroy()
        {
            _canvas.Destroy();
            _pop.Destroy();
        }

        /// <summary>Another vessel or another camera mode moves the camera without a flight in between.</summary>
        private bool IsNewView()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            CameraManager.CameraMode mode = CameraManager.Instance == null
                ? CameraManager.CameraMode.Flight
                : CameraManager.Instance.currentCameraMode;

            if (_watching && vessel == _vessel && mode == _mode)
                return false;

            _watching = true;
            _vessel   = vessel;
            _mode     = mode;

            return true;
        }
    }
}
