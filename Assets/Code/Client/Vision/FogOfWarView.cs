using System.Collections.Generic;
using NavalMOBA.Client.Controllers;
using NavalMOBA.Common.Enums;
using NavalMOBA.Common.Vision;
using UnityEngine;

namespace NavalMOBA.Client.Vision
{
    /// <summary>
    /// The local player's view of the vision system. Two jobs, both pure presentation:
    ///
    ///  1. Publishes the local team's vision circles as shader globals for the fog pass
    ///     (<see cref="FogOfWarRendererFeature"/>) to darken everything outside them.
    ///  2. Stops rendering enemy units the local team cannot see.
    ///
    /// Hiding renderers is a stand-in for real anti-cheat. Today every client holds every
    /// entity, so a modified client could simply skip this step. Once networking lands, the
    /// server runs the same <see cref="VisionRegistry"/> query for interest management and
    /// unseen entities never reach the client at all. This class then only covers the brief
    /// window between an entity leaving vision and its replication being culled.
    /// </summary>
    public sealed class FogOfWarView : MonoBehaviour
    {
        /// <summary>Must match MAX_VISION_CIRCLES in FogOfWar.shader.</summary>
        public const int MaxVisionCircles = 64;

        private static readonly int circlesId = Shader.PropertyToID("_FogOfWarCircles");
        private static readonly int circleCountId = Shader.PropertyToID("_FogOfWarCircleCount");
        private static readonly int seaLevelId = Shader.PropertyToID("_FogOfWarSeaLevel");

        [Tooltip("World Y of the sea surface. Pixels with no depth, which is the transparent water, are resolved against this plane.")]
        [SerializeField] private float seaLevel;

        [Tooltip("Debug. Turns the fog off and shows every unit.")]
        [SerializeField] private bool revealAll;

        private static FogOfWarView active;

        // Sized once to the shader's array length. Unity fixes a global array's size on the
        // first upload, so it must always be sent at full length.
        private readonly Vector4[] circles = new Vector4[MaxVisionCircles];
        private readonly List<IVisionSource> sourceBuffer = new List<IVisionSource>();
        private readonly List<Renderer> rendererBuffer = new List<Renderer>();
        private HashSet<IVisionTarget> hiddenTargets = new HashSet<IVisionTarget>();
        private HashSet<IVisionTarget> hiddenThisFrame = new HashSet<IVisionTarget>();

        private Teams localTeam;
        private bool hasLocalTeam;
        private bool warnedCircleOverflow;

        /// <summary>True when a local team is known and fog should be drawn.</summary>
        public static bool IsActive => active != null && active.hasLocalTeam && !active.revealAll;

        /// <summary>
        /// Whether HUD elements for this target should show. Everything counts as revealed
        /// when no fog is active, so UI keeps working in scenes without a FogOfWarView.
        /// </summary>
        public static bool IsRevealedToLocalPlayer(IVisionTarget target) {
            return !IsActive || VisionRegistry.IsVisibleTo(target, active.localTeam);
        }

        // Statics survive Play Mode entry when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { active = null; }

        /// <summary>
        /// Binds the view to the local player's side. The team is kept after the ship sinks,
        /// so a dead player keeps watching through the rest of the team's eyes.
        /// </summary>
        public void SetLocalPlayer(ShipEntity ship) {
            if (ship == null) {
                return;
            }

            localTeam = ship.Team;
            hasLocalTeam = true;
        }

        private void OnEnable() {
            if (active != null && active != this) {
                Debug.LogError($"FogOfWarView: more than one in the scene. '{name}' is ignored, '{active.name}' stays active.", this);
                enabled = false;

                return;
            }

            active = this;
        }

        private void OnDisable() {
            if (active == this) {
                active = null;
            }

            RevealAllHidden();
        }

        private void LateUpdate() {
            if (!IsActive) {
                RevealAllHidden();

                return;
            }

            PublishVisionCircles();
            ApplyTargetVisibility();
        }

        private void PublishVisionCircles() {
            VisionRegistry.GetActiveSources(localTeam, sourceBuffer);

            int count = Mathf.Min(sourceBuffer.Count, MaxVisionCircles);

            if (sourceBuffer.Count > MaxVisionCircles && !warnedCircleOverflow) {
                Debug.LogWarning(
                    $"FogOfWarView: {sourceBuffer.Count} vision sources exceed the fog shader's limit of {MaxVisionCircles}. The extra circles are not drawn but still reveal units.",
                    this);
                warnedCircleOverflow = true;
            }

            for (int i = 0; i < count; i++) {
                IVisionSource source = sourceBuffer[i];
                Vector3 origin = source.VisionPosition;
                circles[i] = new Vector4(origin.x, origin.z, source.VisionRadiusMeters, 0f);
            }

            Shader.SetGlobalVectorArray(circlesId, circles);
            Shader.SetGlobalInt(circleCountId, count);
            Shader.SetGlobalFloat(seaLevelId, seaLevel);
        }

        private void ApplyTargetVisibility() {
            hiddenThisFrame.Clear();
            IReadOnlyList<IVisionTarget> targets = VisionRegistry.Targets;

            for (int i = 0; i < targets.Count; i++) {
                IVisionTarget target = targets[i];

                if (target.Team == localTeam || VisionRegistry.IsVisibleTo(target, localTeam)) {
                    continue;
                }

                // Re-applied every frame while hidden, not only on the transition, so child
                // objects spawned under a hidden unit (turrets, aircraft on a catapult) are
                // hidden too.
                SetRendering(target, false);
                hiddenThisFrame.Add(target);
            }

            // Anything hidden last frame but not this frame was either spotted or unregistered.
            foreach (IVisionTarget target in hiddenTargets) {
                if (!hiddenThisFrame.Contains(target)) {
                    SetRendering(target, true);
                }
            }

            (hiddenTargets, hiddenThisFrame) = (hiddenThisFrame, hiddenTargets);
        }

        private void RevealAllHidden() {
            foreach (IVisionTarget target in hiddenTargets) {
                SetRendering(target, true);
            }

            hiddenTargets.Clear();
        }

        /// <summary>
        /// Uses forceRenderingOff rather than Renderer.enabled. Other systems own the enabled
        /// flag (distance culling, effects, health bar bounds), and fighting over it would
        /// leave units permanently hidden or shown.
        /// </summary>
        private void SetRendering(IVisionTarget target, bool visible) {
            // Destroyed Unity objects compare equal to null through the Component cast.
            if (!(target is Component component) || component == null) {
                return;
            }

            component.GetComponentsInChildren(true, rendererBuffer);

            for (int i = 0; i < rendererBuffer.Count; i++) {
                rendererBuffer[i].forceRenderingOff = !visible;
            }

            rendererBuffer.Clear();
        }
    }
}
