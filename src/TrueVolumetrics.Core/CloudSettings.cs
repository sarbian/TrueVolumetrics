using System;
using System.Text;

namespace TrueVolumetrics
{
    public enum Preset
    {
        Low,
        Medium,
        Ultra,
        Cinematic
    }

    /// <summary>What the player chooses, kept as one "key = value" line each.</summary>
    public sealed class CloudSettings
    {
        private static readonly float[] Alphas = { 0.80f, 0.81f, 0.82f, 0.82f };

        public bool Enabled { get; set; } = true;

        public Preset Preset { get; set; } = Preset.Medium;

        public bool ShowRays { get; set; }

        /// <summary>How opaque the preset's blocks are, 0 to 1.</summary>
        public float BlockAlpha => Alphas[(int)Preset];

        /// <summary>The preset puts black bars on the screen.</summary>
        public bool Bars => Preset == Preset.Cinematic;

        /// <summary>The settings in text. What is missing or makes no sense keeps its default.</summary>
        public static CloudSettings Parse(string text)
        {
            var settings = new CloudSettings();

            foreach (string line in (text ?? "").Split('\n'))
            {
                int equals = line.IndexOf('=');

                if (equals < 0)
                    continue;

                string value = line.Substring(equals + 1).Trim();

                switch (line.Substring(0, equals).Trim().ToLowerInvariant())
                {
                    case "enabled":
                        settings.Enabled = ParseBool(value, settings.Enabled);
                        break;
                    case "preset":
                        settings.Preset = ParsePreset(value, settings.Preset);
                        break;
                    case "showrays":
                        settings.ShowRays = ParseBool(value, settings.ShowRays);
                        break;
                }
            }

            return settings;
        }

        public string Serialize() =>
            new StringBuilder()
                .AppendLine($"{nameof(Enabled)} = {Enabled}")
                .AppendLine($"{nameof(Preset)} = {Preset}")
                .AppendLine($"{nameof(ShowRays)} = {ShowRays}")
                .ToString();

        private static bool ParseBool(string value, bool otherwise) => bool.TryParse(value, out bool result) ? result : otherwise;

        // By name: Enum.TryParse takes numbers and lists too.
        private static Preset ParsePreset(string value, Preset otherwise)
        {
            foreach (Preset preset in Enum.GetValues(typeof(Preset)))
                if (string.Equals(preset.ToString(), value, StringComparison.OrdinalIgnoreCase))
                    return preset;

            return otherwise;
        }
    }
}
