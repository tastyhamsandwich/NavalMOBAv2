using NavalMOBA.Common.Enums;
using NavalMOBA.Common.SODefs;
using NavalMOBA.Common.Vision;
using UnityEngine;

namespace NavalMOBA.Client.Ship
{
    /// <summary>
    /// Per-aircraft identity: what type it is, which side it flies for, and whether it is in
    /// the air. Flight control is still owned by AircraftLaunchSystem and will move here later.
    ///
    /// An aircraft only joins the vision system once it is airborne. On the catapult it is a
    /// child of its ship, so the ship's own vision and visibility already cover it, and
    /// registering it twice would let the two disagree at the edge of a vision circle.
    /// </summary>
    public sealed class AircraftController : MonoBehaviour, IVisionSource, IVisionTarget
    {
        private AircraftDefinition definition;
        private Teams team;
        private bool isAirborne;
        private bool isRegistered;

        public AircraftDefinition Definition => definition;
        public Teams Team => team;
        public bool IsAirborne => isAirborne;

        public Vector3 VisionPosition => transform.position;
        public float VisionRadiusMeters => definition != null ? definition.VisionRadiusMeters : 0f;
        public bool ProvidesVision => isAirborne && VisionRadiusMeters > 0f;

        /// <summary>Called by the launch system as soon as the aircraft is placed on the catapult.</summary>
        public void Initialize(AircraftDefinition aircraftDefinition, Teams owningTeam) {
            definition = aircraftDefinition;
            team = owningTeam;

            if (definition != null && definition.VisionRadiusMeters <= 0f) {
                Debug.LogWarning(
                    $"AircraftController on '{name}': '{definition.DisplayName}' has no vision radius, it will not spot anything once airborne.",
                    this);
            }
        }

        /// <summary>Called on release from the catapult. From here on the aircraft spots and can be spotted on its own.</summary>
        public void MarkAirborne() {
            isAirborne = true;
            Register();
        }

        private void OnEnable() {
            if (isAirborne) {
                Register();
            }
        }

        private void OnDisable() {
            VisionRegistry.UnregisterSource(this);
            VisionRegistry.UnregisterTarget(this);
            isRegistered = false;
        }

        private void Register() {
            if (isRegistered || !isActiveAndEnabled) {
                return;
            }

            VisionRegistry.RegisterSource(this);
            VisionRegistry.RegisterTarget(this);
            isRegistered = true;
        }
    }
}
