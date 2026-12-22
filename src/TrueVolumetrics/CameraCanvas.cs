using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace TrueVolumetrics
{
    /// <summary>
    /// Flat shapes over all that one of the game's cameras draws, and under what the later cameras do: the cabin in IVA,
    /// the game's own UI. Hidden until Show.
    /// </summary>
    internal sealed class CameraCanvas
    {
        private readonly GameObject _object;
        private readonly Canvas     _canvas;
        private readonly Material   _material;

        /// <param name="order">Among the canvases of one camera, the higher is on top.</param>
        public CameraCanvas(string name, int order)
        {
            _object = new GameObject(name);
            _object.SetActive(false);
            Object.DontDestroyOnLoad(_object);

            _canvas              = _object.AddComponent<Canvas>();
            _canvas.renderMode   = RenderMode.ScreenSpaceCamera;
            _canvas.sortingOrder = order;

            // Whatever is closer to the camera than the canvas is under it too.
            _material = new Material(Graphic.defaultGraphicMaterial);
            _material.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
        }

        public Image AddImage(string name, Color colour)
        {
            var image = new GameObject(name).AddComponent<Image>();

            image.rectTransform.SetParent(_object.transform, false);
            image.material      = _material;
            image.color         = colour;
            image.raycastTarget = false;

            return image;
        }

        /// <summary>
        /// The canvas must be hidden before the camera is destroyed: without one, it covers the whole screen.
        /// </summary>
        /// <param name="layer">A Unity layer the camera draws.</param>
        public void Show(Camera camera, int layer)
        {
            if (_canvas.worldCamera != camera)
                _canvas.worldCamera = camera;

            // Well away from the near plane: there a pixel is smaller than a float's step a few kilometres from the
            // origin, and the edges of the shapes would jump.
            float distance = Mathf.Sqrt(camera.nearClipPlane * camera.farClipPlane);

            if (_canvas.planeDistance != distance)
                _canvas.planeDistance = distance;

            if (_object.layer != layer)
                SetLayer(layer);

            if (!_object.activeSelf)
                _object.SetActive(true);
        }

        public void Hide()
        {
            if (_object.activeSelf)
                _object.SetActive(false);
        }

        public void Destroy()
        {
            Object.Destroy(_object);
            Object.Destroy(_material);
        }

        private void SetLayer(int layer)
        {
            _object.layer = layer;

            foreach (Transform child in _object.transform)
                child.gameObject.layer = layer;
        }
    }
}
