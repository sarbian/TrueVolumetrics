using System;
using System.IO;
using UnityEngine;

namespace TrueVolumetrics
{
    /// <summary>PluginData/settings.cfg in the mod's folder, which is the one with the DLL or with its Plugins folder.</summary>
    internal static class SettingsFile
    {
        private const string PluginsFolder = "Plugins";

        /// <summary>The settings, with defaults for what can't be read.</summary>
        public static CloudSettings Read()
        {
            try
            {
                string path = FilePath();

                return CloudSettings.Parse(File.Exists(path) ? File.ReadAllText(path) : null);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[TrueVolumetrics] settings not read: " + e.Message);

                return new CloudSettings();
            }
        }

        public static void Write(CloudSettings settings)
        {
            try
            {
                string path = FilePath();

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, settings.Serialize());
            }
            catch (Exception e)
            {
                Debug.LogWarning("[TrueVolumetrics] settings not saved: " + e.Message);
            }
        }

        private static string FilePath()
        {
            string folder = Path.GetDirectoryName(typeof(SettingsFile).Assembly.Location);

            if (string.Equals(Path.GetFileName(folder), PluginsFolder, StringComparison.OrdinalIgnoreCase))
                folder = Path.GetDirectoryName(folder);

            return Path.Combine(folder, "PluginData", "settings.cfg");
        }
    }
}
