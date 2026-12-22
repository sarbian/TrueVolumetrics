using Xunit;

namespace TrueVolumetrics
{
    public class BodyCatalogTests
    {
        [Fact]
        public void HomeAndMun()
        {
            (string layerBody, string lostCloudBody) = BodyCatalog.Pick(new[] { "Sun", "Kerbin", "Mun", "Minmus" }, "Kerbin");

            Assert.Equal("Kerbin", layerBody);
            Assert.Equal("Mun", lostCloudBody);
        }

        [Fact]
        public void NoMun()
        {
            (string layerBody, string lostCloudBody) = BodyCatalog.Pick(new[] { "Sun", "Kerbin", "Minmus" }, "Kerbin");

            Assert.Equal("Kerbin", layerBody);
            Assert.Null(lostCloudBody);
        }

        [Fact]
        public void HomeIsNotKerbin()
        {
            (string layerBody, string lostCloudBody) = BodyCatalog.Pick(new[] { "Sun", "Earth", "Moon", "Kerbin" }, "Earth");

            Assert.Equal("Earth", layerBody);
            Assert.Null(lostCloudBody);
        }

        [Fact]
        public void NoHome()
        {
            Assert.Null(BodyCatalog.Pick(new[] { "Sun", "Mun" }, "Kerbin").layerBody);
            Assert.Null(BodyCatalog.Pick(new[] { "Sun", "Mun" }, null).layerBody);
        }
    }
}
