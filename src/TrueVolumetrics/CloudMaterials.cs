using UnityEngine;
using UnityEngine.Rendering;

namespace TrueVolumetrics
{
    /// <summary>
    /// The two stock shaders a cloud is drawn with, one after the other on the same mesh: its depth alone, then its
    /// vertex colours over what is behind. Only the nearest face of all the clouds passes the second one. The ray takes
    /// the second shader too, after the clouds, so that their depth hides what of it is behind them.
    /// </summary>
    internal sealed class CloudMaterials
    {
        private const string DepthShader  = "DepthMask";
        private const string ColourShader = "KSP/Particles/Alpha Blended";
        private const int    DepthQueue   = 2998;
        private const int    ColourQueue  = 2999;
        private const int    RayQueue     = 3000;

        private readonly Material[] _passes;

        private CloudMaterials(Material depth, Material colour)
        {
            _passes = new[] { depth, colour };
            Ray     = new Material(colour) { renderQueue = RayQueue };
        }

        /// <summary>Draws vertex colours as they are.</summary>
        public Material Ray { get; }

        /// <summary>The materials, or null and the name of the shader the game lacks.</summary>
        public static CloudMaterials Create(out string missing)
        {
            Shader depth = Shader.Find(DepthShader);
            Shader colour = Shader.Find(ColourShader);

            missing = depth == null ? DepthShader : colour == null ? ColourShader : null;

            if (missing != null)
                return null;

            var colourMaterial = new Material(colour) { renderQueue = ColourQueue };

            // The shader doubles vertex colour x tint: half everywhere leaves the vertex colour as it is.
            colourMaterial.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));

            return new CloudMaterials(new Material(depth) { renderQueue = DepthQueue }, colourMaterial);
        }

        public MeshRenderer AddRenderer(GameObject target, Mesh mesh)
        {
            target.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = target.AddComponent<MeshRenderer>();

            renderer.sharedMaterials = _passes;
            Plain(renderer);

            return renderer;
        }

        /// <summary>Without what the game's lights and shadows would add.</summary>
        public static void Plain(Renderer renderer)
        {
            renderer.shadowCastingMode          = ShadowCastingMode.Off;
            renderer.receiveShadows             = false;
            renderer.lightProbeUsage            = LightProbeUsage.Off;
            renderer.reflectionProbeUsage       = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        public static Color32 VertexColour(Rgb colour, float alpha) =>
            new Color32(Channel(colour.R), Channel(colour.G), Channel(colour.B), Channel(alpha));

        // Plain arithmetic, since the worker thread calls it.
        private static byte Channel(float value) => (byte)(value * 255 + 0.5f);

        public void Destroy()
        {
            foreach (Material pass in _passes)
                Object.Destroy(pass);

            Object.Destroy(Ray);
        }
    }
}
