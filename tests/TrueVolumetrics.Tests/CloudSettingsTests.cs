using System;
using Xunit;

namespace TrueVolumetrics
{
    public class CloudSettingsTests
    {
        [Theory]
        [InlineData(Preset.Low, 0.80f, false)]
        [InlineData(Preset.Medium, 0.81f, false)]
        [InlineData(Preset.Ultra, 0.82f, false)]
        [InlineData(Preset.Cinematic, 0.82f, true)]
        public void PresetsBarelyDiffer(Preset preset, float alpha, bool bars)
        {
            var settings = new CloudSettings { Preset = preset };

            Assert.Equal(alpha, settings.BlockAlpha);
            Assert.Equal(bars, settings.Bars);
        }

        [Fact]
        public void RoundTrips()
        {
            foreach (Preset preset in Enum.GetValues(typeof(Preset)))
                foreach (bool enabled in new[] { true, false })
                    foreach (bool rays in new[] { true, false })
                    {
                        string text = new CloudSettings { Enabled = enabled, Preset = preset, ShowRays = rays }.Serialize();

                        AssertSettings(CloudSettings.Parse(text), enabled, preset, rays);
                    }
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Preset = Banana")]
        [InlineData("Preset = 2")]
        [InlineData("Preset = Low, Ultra")]
        [InlineData("Preset")]
        [InlineData("Enabled = \nShowRays = perhaps")]
        [InlineData("= = =\n\0\nColour = green")]
        public void BadFileGivesDefaults(string text) =>
            AssertSettings(CloudSettings.Parse(text), true, Preset.Medium, false);

        [Fact]
        public void ABadLineLeavesTheOthers() =>
            AssertSettings(CloudSettings.Parse("Enabled = no idea\r\npreset=ultra\r\n  ShowRays  =  TRUE  \r\n"), true, Preset.Ultra, true);

        private static void AssertSettings(CloudSettings settings, bool enabled, Preset preset, bool rays)
        {
            Assert.Equal(enabled, settings.Enabled);
            Assert.Equal(preset, settings.Preset);
            Assert.Equal(rays, settings.ShowRays);
        }
    }
}
