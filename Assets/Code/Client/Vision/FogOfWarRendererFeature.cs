using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace NavalMOBA.Client.Vision
{
    /// <summary>
    /// Full-screen pass that dims, desaturates and tints everything outside the local team's
    /// vision circles. The scene underneath stays readable, so the sea is still sea, it is
    /// just clearly "not currently observed".
    ///
    /// Runs before post-processing so bloom and tonemapping treat fogged and clear areas
    /// the same way, and before UI so the HUD is never fogged. Game cameras only, the
    /// Scene view stays clear for editing.
    ///
    /// Add this to every URP renderer asset the game uses and assign FogOfWar.shader.
    /// </summary>
    public sealed class FogOfWarRendererFeature : ScriptableRendererFeature
    {
        [Serializable]
        public sealed class FogSettings
        {
            [Tooltip("Hidden/NavalMOBA/FogOfWar. Referenced here so it is included in builds.")]
            public Shader shader;

            [Tooltip("Multiplied into fogged areas. A cool grey-blue reads as haze over water.")]
            public Color tint = new Color(0.62f, 0.7f, 0.82f, 1f);

            [Range(0f, 1f)] public float brightness = 0.55f;

            [Tooltip("0 keeps full colour in fogged areas, 1 makes them greyscale.")]
            [Range(0f, 1f)] public float desaturation = 0.6f;

            [Tooltip("Width of the soft edge in metres, measured inward from each vision radius. The gameplay boundary is the radius itself, so anything in the soft band is still spotted.")]
            [Min(0.01f)] public float edgeSoftnessMeters = 60f;

            public RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingPostProcessing;
        }

        [SerializeField] private FogSettings settings = new FogSettings();

        private Material material;
        private FogOfWarPass pass;

        public override void Create() {
            CoreUtils.Destroy(material);
            material = settings.shader != null ? CoreUtils.CreateEngineMaterial(settings.shader) : null;
            pass = new FogOfWarPass();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData) {
            if (material == null || !FogOfWarView.IsActive) {
                return;
            }

            pass.Setup(material, settings);
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) {
            CoreUtils.Destroy(material);
            material = null;
        }

        private sealed class FogOfWarPass : ScriptableRenderPass
        {
            private const string PassName = "Fog Of War";

            private static readonly int tintId = Shader.PropertyToID("_FogTint");
            private static readonly int brightnessId = Shader.PropertyToID("_FogBrightness");
            private static readonly int desaturationId = Shader.PropertyToID("_FogDesaturation");
            private static readonly int edgeSoftnessId = Shader.PropertyToID("_FogEdgeSoftness");

            private Material material;

            private sealed class PassData
            {
                public TextureHandle Source;
                public Material Material;
            }

            public FogOfWarPass() {
                // The shader reconstructs world position from depth, and reads the camera
                // colour as a texture, which the backbuffer cannot provide.
                ConfigureInput(ScriptableRenderPassInput.Depth);
                requiresIntermediateTexture = true;
            }

            public void Setup(Material fogMaterial, FogSettings settings) {
                material = fogMaterial;
                renderPassEvent = settings.injectionPoint;

                material.SetColor(tintId, settings.tint);
                material.SetFloat(brightnessId, settings.brightness);
                material.SetFloat(desaturationId, settings.desaturation);
                material.SetFloat(edgeSoftnessId, Mathf.Max(0.01f, settings.edgeSoftnessMeters));
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData) {
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

                if (cameraData.cameraType != CameraType.Game) {
                    return;
                }

                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

                if (resourceData.isActiveTargetBackBuffer) {
                    return;
                }

                TextureHandle source = resourceData.activeColorTexture;
                TextureDesc destinationDesc = renderGraph.GetTextureDesc(source);
                destinationDesc.name = "CameraColor-FogOfWar";
                destinationDesc.clearBuffer = false;
                TextureHandle destination = renderGraph.CreateTexture(destinationDesc);

                using (var builder = renderGraph.AddRasterRenderPass<PassData>(PassName, out PassData passData)) {
                    passData.Source = source;
                    passData.Material = material;

                    builder.UseTexture(source, AccessFlags.Read);

                    if (resourceData.cameraDepthTexture.IsValid()) {
                        builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
                    }

                    builder.SetRenderAttachment(destination, 0, AccessFlags.Write);
                    builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                        Blitter.BlitTexture(context.cmd, data.Source, new Vector4(1f, 1f, 0f, 0f), data.Material, 0));
                }

                // Swap rather than blit back: later passes read the fogged texture directly.
                resourceData.cameraColor = destination;
            }
        }
    }
}
