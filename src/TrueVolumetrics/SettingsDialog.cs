using System;
using KSP.UI.Screens;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrueVolumetrics
{
    /// <summary>The toolbar button and the dialog it opens. Every choice counts at once, and is saved at once.</summary>
    internal sealed class SettingsDialog
    {
        private const string Name         = "TrueVolumetricsSettings";
        private const string Title        = "TrueVolumetrics";
        private const float  Width        = 400;
        private const float  ChoiceWidth  = 90;
        private const float  RowHeight    = 28;
        private const int    IconSize     = 38;
        private const int    PixelsPerDot = 2;

        private const ApplicationLauncher.AppScenes Scenes =
            ApplicationLauncher.AppScenes.FLIGHT | ApplicationLauncher.AppScenes.MAPVIEW
            | ApplicationLauncher.AppScenes.SPACECENTER | ApplicationLauncher.AppScenes.TRACKSTATION;

        // From the top: lit, side, underside.
        private static readonly string[] Icon =
        {
            "...................",
            "...................",
            "...................",
            "...................",
            "......######.......",
            "......######.......",
            "......######.......",
            "...#########.###...",
            "...#############...",
            "...#############...",
            "################...",
            "###################",
            "###################",
            "ooooooooooooooooooo",
            "ooooooooooooooooooo",
            "xxxxxxxxxxxxxxxxxxx",
            "...................",
            "...................",
            "..................."
        };

        private readonly CloudSettings _settings;
        private readonly Func<bool>    _rayShown;
        private readonly Texture2D     _icon = DrawIcon();

        private ApplicationLauncherButton _button;
        private PopupDialog               _popup;

        /// <param name="rayShown">Whether the ray is on screen.</param>
        public SettingsDialog(CloudSettings settings, Func<bool> rayShown)
        {
            _settings = settings;
            _rayShown = rayShown;
        }

        /// <summary>Once the game's toolbar is ready. A second call adds nothing.</summary>
        public void AddButton()
        {
            if (_button == null)
                _button = ApplicationLauncher.Instance.AddModApplication(Open, Close, null, null, null, null, Scenes, _icon);
        }

        /// <summary>Closes the dialog too.</summary>
        public void RemoveButton()
        {
            Close();

            if (_button != null && ApplicationLauncher.Instance != null)
                ApplicationLauncher.Instance.RemoveModApplication(_button);

            _button = null;
        }

        public void Destroy()
        {
            RemoveButton();
            Object.Destroy(_icon);
        }

        private void Open()
        {
            var middle = new Vector2(0.5f, 0.5f);

            PopupDialog popup = PopupDialog.SpawnPopupDialog(middle, middle,
                new MultiOptionDialog(Name, "", Title, HighLogic.UISkin, Width,
                    Switch("Enable True Volumetrics(tm)", () => _settings.Enabled, on => _settings.Enabled = on),
                    Choice("Quality preset", Enum.GetNames(typeof(Preset)), () => (int)_settings.Preset,
                        i => _settings.Preset = (Preset)i),
                    Switch("Enable single Raycasted Volumetrics", () => _settings.ShowRays, on => _settings.ShowRays = on),
                    new DialogGUILabel(() => _rayShown() ? "Rays: 1 / 1" : "Rays: 0 / 1"),
                    new DialogGUIButton("Close", Close, false)),
                false, HighLogic.UISkin, false);

            _popup = popup;

            // The game closes it too: on Escape, and with the scene.
            popup.onDestroy.AddListener(() => OnClosed(popup));
        }

        private void Close()
        {
            if (_popup != null)
                _popup.Dismiss();
        }

        private void OnClosed(PopupDialog popup)
        {
            // Not when another one is open by now.
            if (!ReferenceEquals(popup, _popup))
                return;

            _popup = null;

            if (_button != null)
                _button.SetFalse(false);
        }

        private DialogGUIBase Switch(string text, Func<bool> get, Action<bool> set) =>
            new DialogGUIToggle(get, text, on =>
            {
                if (on == get())
                    return;

                set(on);
                SettingsFile.Write(_settings);
            }, -1, RowHeight);

        /// <summary>One of a few values, a button each on a line of its own.</summary>
        private DialogGUIBase Choice(string text, string[] values, Func<int> get, Action<int> set)
        {
            var row = new DialogGUIHorizontalLayout();

            for (int i = 0; i < values.Length; i++)
            {
                int value = i;

                // A press on the value in use turns its button off, and the dialog turns it on again.
                row.AddChild(new DialogGUIToggleButton(() => get() == value, values[i], on =>
                {
                    if (!on || get() == value)
                        return;

                    set(value);
                    SettingsFile.Write(_settings);
                }, ChoiceWidth, RowHeight));
            }

            return new DialogGUIVerticalLayout(new DialogGUILabel(text), row);
        }

        private static Texture2D DrawIcon()
        {
            var icon = new Texture2D(IconSize, IconSize, TextureFormat.ARGB32, false)
            {
                name       = "TrueVolumetrics icon",
                filterMode = FilterMode.Point
            };

            for (int y = 0; y < IconSize; y++)
                for (int x = 0; x < IconSize; x++)
                    icon.SetPixel(x, IconSize - 1 - y, Dot(Icon[y / PixelsPerDot][x / PixelsPerDot]));

            icon.Apply(false, true);

            return icon;
        }

        private static Color Dot(char dot)
        {
            switch (dot)
            {
                case '#': return Color.white;
                case 'o': return new Color(0.75f, 0.78f, 0.83f);
                case 'x': return new Color(0.50f, 0.54f, 0.62f);
                default:  return Color.clear;
            }
        }
    }
}
