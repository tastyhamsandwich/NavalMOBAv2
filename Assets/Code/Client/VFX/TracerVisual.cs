using UnityEngine;
using UnityEngine.Rendering;

namespace NavalMOBA.Client.VFX
{
    /// <summary>Configures a shell's local, non-authoritative flight trail.</summary>
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class TracerVisual : MonoBehaviour
    {
        [SerializeField] private Material trailMaterial;
        [SerializeField, Min(0.05f)] private float trailDurationSeconds = 0.22f;
        [SerializeField, Min(0.01f)] private float trailWidthMeters = 0.22f;

        private void Awake() {
            TrailRenderer trail = GetComponent<TrailRenderer>();

            if (trail == null) {
                trail = gameObject.AddComponent<TrailRenderer>();
            }

            MeshRenderer shellRenderer = GetComponent<MeshRenderer>();
            trail.sharedMaterial = trailMaterial != null ? trailMaterial : shellRenderer.sharedMaterial;
            trail.time = trailDurationSeconds;
            trail.startWidth = trailWidthMeters;
            trail.endWidth = trailWidthMeters * 0.08f;
            trail.minVertexDistance = 0.15f;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.startColor = Color.white;
            trail.endColor = new Color(1f, 1f, 1f, 0.15f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.allowOcclusionWhenDynamic = false;
            trail.autodestruct = false;
        }
    }
}