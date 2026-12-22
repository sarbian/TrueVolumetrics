using UnityEngine;
using UnityEngine.UI;

namespace TrueVolumetrics
{
    /// <summary>
    /// The cinematic preset's black bars. They belong to the last camera that draws the world, not to the game's UI, so
    /// that they stay when the player hides that for a screenshot.
    /// </summary>
    internal sealed class CinematicBars
    {
        private const int Order   = 32001; // over the sheet of InsideCloud
        private const int Overlap = 2;     // pixels

        private readonly CameraCanvas _canvas = new CameraCanvas("TrueVolumetrics bars", Order);
        private readonly Image        _first;
        private readonly Image        _second;

        private int _width;
        private int _height;

        public CinematicBars()
        {
            _first  = _canvas.AddImage("bar", Color.black);
            _second = _canvas.AddImage("bar", Color.black);
        }

        public void Update(FlightCamera camera)
        {
            if (Screen.width != _width || Screen.height != _height)
                Fit();

            InternalCamera cabin = InternalCamera.Instance;

            if (cabin != null && cabin.isActive)
                _canvas.Show(cabin.GetComponent<Camera>(), UnityLayers.Internal);
            else
                _canvas.Show(camera.mainCamera, UnityLayers.Local);
        }

        public void Hide() => _canvas.Hide();

        public void Destroy() => _canvas.Destroy();

        private void Fit()
        {
            _width  = Screen.width;
            _height = Screen.height;

            Letterbox.Bars(_width, _height, out float side, out float top);

            // Whole pixels, so that an edge is a straight line.
            side = Mathf.Round(side * _width) / _width;
            top  = Mathf.Round(top * _height) / _height;

            if (side > 0)
            {
                Place(_first, 0, 0, side, 1);
                Place(_second, 1 - side, 0, 1, 1);
            }
            else
            {
                Place(_first, 0, 0, 1, top);
                Place(_second, 0, 1 - top, 1, 1);
            }
        }

        // The corners as shares of the screen, from the bottom left. A side at the screen's edge goes past it.
        private static void Place(Image bar, float left, float bottom, float right, float top)
        {
            bar.rectTransform.anchorMin = new Vector2(left, bottom);
            bar.rectTransform.anchorMax = new Vector2(right, top);
            bar.rectTransform.offsetMin = new Vector2(left <= 0 ? -Overlap : 0, bottom <= 0 ? -Overlap : 0);
            bar.rectTransform.offsetMax = new Vector2(right >= 1 ? Overlap : 0, top >= 1 ? Overlap : 0);
        }
    }
}
