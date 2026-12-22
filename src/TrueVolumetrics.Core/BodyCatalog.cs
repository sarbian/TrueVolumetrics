using System.Collections.Generic;

namespace TrueVolumetrics
{
    /// <summary>Which bodies get clouds: the home world its layer, and the Mun its one lost cloud.</summary>
    public static class BodyCatalog
    {
        private const string LostCloudBody = "Mun";

        /// <param name="names">Every body of the system.</param>
        /// <param name="home">The body the game calls home.</param>
        /// <returns>The two names, each null when the system has no such body.</returns>
        public static (string layerBody, string lostCloudBody) Pick(IEnumerable<string> names, string home)
        {
            string layer = null, lost = null;

            foreach (string name in names)
                if (name == home)
                    layer = name;
                else if (name == LostCloudBody)
                    lost = name;

            return (layer, lost);
        }
    }
}
