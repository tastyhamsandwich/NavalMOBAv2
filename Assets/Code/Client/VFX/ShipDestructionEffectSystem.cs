using System.Collections.Generic;
using NavalMOBA.Client.Controllers;
using UnityEngine;
using UnityEngine.Rendering;

namespace NavalMOBA.Client.VFX
{
    /// <summary>
    /// Placeholder destruction effect. A red sphere bursts out from the hull, then the sphere and
    /// the hull fade out together and the ship GameObject is removed.
    /// </summary>
    public sealed class ShipDestructionEffectSystem : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Tooltip("Transparent material for the blast sphere. Its color and alpha are the starting look.")]
        [SerializeField] private Material blastMaterial;

        [SerializeField, Min(0.01f)] private float expandDuration = 0.3f;
        [SerializeField, Min(0.01f)] private float fadeDuration = 1.1f;

        [Tooltip("Final sphere diameter as a multiple of the hull's longest bounds axis.")]
        [SerializeField, Min(0.1f)] private float blastDiameterMultiplier = 1.15f;

        [Tooltip("Starting sphere diameter as a fraction of the final diameter.")]
        [SerializeField, Range(0f, 1f)] private float blastStartFraction = 0.1f;

        [Tooltip("How much the sphere keeps growing while it fades, as a fraction of the final diameter.")]
        [SerializeField, Min(0f)] private float fadeGrowthFraction = 0.15f;

        private readonly List<Destruction> activeDestructions = new List<Destruction>();

        private void OnEnable() { ShipEntity.ShipDestroyed += HandleShipDestroyed; }

        private void OnDisable() {
            ShipEntity.ShipDestroyed -= HandleShipDestroyed;

            // Never leave a dead hull behind if the effect is interrupted.
            for (int i = 0; i < activeDestructions.Count; i++) {
                activeDestructions[i].Finish();
            }

            activeDestructions.Clear();
        }

        private void HandleShipDestroyed(ShipEntity ship) {
            if (blastMaterial == null) {
                Debug.LogError("ShipDestructionEffectSystem: no blast material assigned. Removing the ship without an effect.", this);
                Destroy(ship.gameObject);

                return;
            }

            activeDestructions.Add(new Destruction(ship, blastMaterial, blastDiameterMultiplier));
        }

        private void Update() {
            float deltaTime = Time.deltaTime;

            for (int i = activeDestructions.Count - 1; i >= 0; i--) {
                Destruction destruction = activeDestructions[i];

                if (destruction.Advance(deltaTime, expandDuration, fadeDuration, blastStartFraction, fadeGrowthFraction)) {
                    destruction.Finish();
                    activeDestructions.RemoveAt(i);
                }
            }
        }

        private sealed class Destruction
        {
            private readonly GameObject ship;
            private readonly Transform blast;
            private readonly Material blastInstance;
            private readonly Color blastColor;
            private readonly Color blastEmission;
            private readonly float blastDiameter;
            private readonly List<FadingMaterial> shipMaterials = new List<FadingMaterial>();
            private readonly List<Renderer> unfadeableRenderers = new List<Renderer>();
            private readonly Renderer[] shipRenderers;
            private float elapsed;
            private bool shipMaterialsConverted;

            public Destruction(ShipEntity entity, Material blastMaterial, float diameterMultiplier) {
                ship = entity.gameObject;
                shipRenderers = CollectHullRenderers(ship);

                Bounds bounds = CalculateBounds(ship.transform.position, shipRenderers);
                blastDiameter = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) * diameterMultiplier;

                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = $"DestructionBlast_{ship.name}";
                Object.Destroy(sphere.GetComponent<Collider>());
                blast = sphere.transform;
                blast.position = bounds.center;

                Renderer blastRenderer = sphere.GetComponent<Renderer>();
                blastRenderer.shadowCastingMode = ShadowCastingMode.Off;
                blastRenderer.receiveShadows = false;
                blastInstance = new Material(blastMaterial);

                // Don't rely on the asset's keyword state. Force alpha blending on the instance.
                TryMakeTransparent(blastInstance);
                blastInstance.SetFloat("_ZWrite", 0f);

                if (blastInstance.HasProperty(EmissionColorId) && blastInstance.GetColor(EmissionColorId).maxColorComponent > 0f) {
                    blastInstance.EnableKeyword("_EMISSION");
                }

                // The sphere encloses the hull, so draw it after the hull's transparent pass.
                blastInstance.renderQueue = (int)RenderQueue.Transparent + 1;
                blastRenderer.sharedMaterial = blastInstance;
                blastColor = GetColor(blastInstance);
                blastEmission = blastInstance.HasProperty(EmissionColorId) ? blastInstance.GetColor(EmissionColorId) : Color.black;
            }

            /// <summary>Returns true when the effect has finished.</summary>
            public bool Advance(float deltaTime, float expandDuration, float fadeDuration, float startFraction, float fadeGrowth) {
                if (ship == null && blast == null) {
                    return true;
                }

                elapsed += deltaTime;

                if (elapsed < expandDuration) {
                    float expand = EaseOutCubic(elapsed / expandDuration);
                    SetBlastDiameter(Mathf.Lerp(startFraction, 1f, expand) * blastDiameter);

                    return false;
                }

                if (!shipMaterialsConverted) {
                    ConvertShipMaterialsToTransparent();
                    shipMaterialsConverted = true;
                }

                float fadeProgress = Mathf.Clamp01((elapsed - expandDuration) / fadeDuration);
                float opacity = 1f - Mathf.SmoothStep(0f, 1f, fadeProgress);

                SetBlastDiameter((1f + fadeGrowth * fadeProgress) * blastDiameter);
                SetBlastOpacity(opacity);
                SetShipOpacity(opacity);

                return fadeProgress >= 1f;
            }

            public void Finish() {
                if (blast != null) {
                    Object.Destroy(blast.gameObject);
                }

                if (blastInstance != null) {
                    Object.Destroy(blastInstance);
                }

                // Renderer.materials instantiates copies that outlive the GameObject unless destroyed.
                for (int i = 0; i < shipMaterials.Count; i++) {
                    if (shipMaterials[i].Material != null) {
                        Object.Destroy(shipMaterials[i].Material);
                    }
                }

                shipMaterials.Clear();

                if (ship != null) {
                    Object.Destroy(ship);
                }
            }

            private void SetBlastDiameter(float diameter) {
                if (blast != null) {
                    blast.localScale = Vector3.one * diameter;
                }
            }

            private void SetBlastOpacity(float opacity) {
                if (blastInstance == null) {
                    return;
                }

                Color color = blastColor;
                color.a *= opacity;
                SetColor(blastInstance, color);

                if (blastInstance.HasProperty(EmissionColorId)) {
                    blastInstance.SetColor(EmissionColorId, blastEmission * opacity);
                }
            }

            private void SetShipOpacity(float opacity) {
                for (int i = 0; i < shipMaterials.Count; i++) {
                    FadingMaterial fading = shipMaterials[i];

                    if (fading.Material == null) {
                        continue;
                    }

                    Color color = fading.BaseColor;
                    color.a *= opacity;
                    SetColor(fading.Material, color);
                }

                // Materials that cannot go transparent pop out once the blast is mostly faded.
                if (opacity < 0.35f) {
                    for (int i = 0; i < unfadeableRenderers.Count; i++) {
                        if (unfadeableRenderers[i] != null) {
                            unfadeableRenderers[i].enabled = false;
                        }
                    }
                }
            }

            private void ConvertShipMaterialsToTransparent() {
                for (int i = 0; i < shipRenderers.Length; i++) {
                    Renderer shipRenderer = shipRenderers[i];

                    if (shipRenderer == null) {
                        continue;
                    }

                    // A solid shadow under a fading hull reads as a bug.
                    shipRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    Material[] materials = shipRenderer.materials;
                    bool allFadeable = true;

                    for (int m = 0; m < materials.Length; m++) {
                        Material material = materials[m];

                        if (TryMakeTransparent(material)) {
                            shipMaterials.Add(new FadingMaterial(material, GetColor(material)));
                        }
                        else {
                            allFadeable = false;
                            Object.Destroy(material);
                        }
                    }

                    if (!allFadeable) {
                        unfadeableRenderers.Add(shipRenderer);
                    }
                }
            }

            /// <summary>Switches a URP Lit or Simple Lit material instance to alpha-blended transparency.</summary>
            private static bool TryMakeTransparent(Material material) {
                if (material == null || !material.HasProperty("_Surface") ||
                    !(material.HasProperty(BaseColorId) || material.HasProperty(ColorId))) {
                    return false;
                }

                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_AlphaClip", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);

                // Depth writes stay on so the hull fades as one surface instead of turning to x-ray.
                material.SetFloat("_ZWrite", 1f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.DisableKeyword("_ALPHATEST_ON");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.SetShaderPassEnabled("ShadowCaster", false);
                material.renderQueue = (int)RenderQueue.Transparent;

                return true;
            }

            private static Renderer[] CollectHullRenderers(GameObject root) {
                var renderers = new List<Renderer>();
                renderers.AddRange(root.GetComponentsInChildren<MeshRenderer>());
                renderers.AddRange(root.GetComponentsInChildren<SkinnedMeshRenderer>());

                return renderers.ToArray();
            }

            private static Bounds CalculateBounds(Vector3 fallbackCenter, Renderer[] renderers) {
                bool hasBounds = false;
                var bounds = new Bounds(fallbackCenter, Vector3.one * 10f);

                for (int i = 0; i < renderers.Length; i++) {
                    if (!renderers[i].enabled) {
                        continue;
                    }

                    if (hasBounds) {
                        bounds.Encapsulate(renderers[i].bounds);
                    }
                    else {
                        bounds = renderers[i].bounds;
                        hasBounds = true;
                    }
                }

                return bounds;
            }

            private static Color GetColor(Material material) {
                if (material.HasProperty(BaseColorId)) {
                    return material.GetColor(BaseColorId);
                }

                return material.HasProperty(ColorId) ? material.GetColor(ColorId) : Color.white;
            }

            private static void SetColor(Material material, Color color) {
                if (material.HasProperty(BaseColorId)) {
                    material.SetColor(BaseColorId, color);
                }
                else if (material.HasProperty(ColorId)) {
                    material.SetColor(ColorId, color);
                }
            }

            private static float EaseOutCubic(float value) {
                float inverse = 1f - Mathf.Clamp01(value);

                return 1f - inverse * inverse * inverse;
            }
        }

        private readonly struct FadingMaterial
        {
            public readonly Material Material;
            public readonly Color BaseColor;

            public FadingMaterial(Material material, Color baseColor) {
                Material = material;
                BaseColor = baseColor;
            }
        }
    }
}
