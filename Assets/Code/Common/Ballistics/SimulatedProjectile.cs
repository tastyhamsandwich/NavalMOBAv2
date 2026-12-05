using UnityEngine;
using NavalMOBA.Common.SODefs;

namespace NavalMOBA.Common
{
    public sealed class SimulatedProjectile : ITickable
    {
        // Shared across all shells. Ticks are single-threaded, so one buffer is safe.
        private static readonly RaycastHit[] HitBuffer = new RaycastHit[16];

        private Vector3 position;
        private Vector3 velocity;
        private float dragFactor;
        private AmmoDefinition ammoDef;
        private Transform turretPivot; // Cached to route impact offsets back to the correct tracking line
        private Transform tracerTransform;
        private IShipDamageReceiver owner;

        private System.Action<Vector3, bool, Transform, SimulatedProjectile> onImpact;
        private float elapsedFlightTime;

        public Vector3 Position => position;
        public Vector3 Velocity => velocity;
        public AmmoDefinition AmmoDef => ammoDef;

        public void Initialize(
            Vector3 startPosition,
            Vector3 startVelocity,
            float shellDragFactor,
            AmmoDefinition ammo,
            Transform turretRoot,
            GameObject tracerInstance,
            System.Action<Vector3, bool, Transform, SimulatedProjectile> impactCallback) {
            position = startPosition;
            velocity = startVelocity;
            dragFactor = shellDragFactor;
            ammoDef = ammo;
            turretPivot = turretRoot;
            owner = turretRoot != null ? turretRoot.GetComponentInParent<IShipDamageReceiver>() : null;
            onImpact = impactCallback;
            elapsedFlightTime = 0f;

            if (tracerInstance != null) {
                tracerTransform = tracerInstance.transform;
                tracerTransform.position = position;

                if (velocity != Vector3.zero) {
                    tracerTransform.rotation = Quaternion.LookRotation(velocity) * Quaternion.Euler(90f, 0f, 0f);
                }
            }

            SimulationTicker.Instance.Register(this);
        }

        private float stepAccumulator;

        public void Tick(float deltaTime) {
            // Same fixed step the firing table was flown with. A different step is a different trajectory.
            stepAccumulator += deltaTime;

            while (stepAccumulator >= Ballistics.IntegrationStepSeconds) {
                stepAccumulator -= Ballistics.IntegrationStepSeconds;

                if (StepOnce(Ballistics.IntegrationStepSeconds)) {
                    return;
                }
            }
        }

        /// <summary>Advances one fixed step. Returns true when the shell has ended.</summary>
        private bool StepOnce(float step) {
            Vector3 prevPosition = position;

            Ballistics.Step(ref position, ref velocity, dragFactor, step);
            elapsedFlightTime += step;

            if (tracerTransform != null) {
                tracerTransform.position = position;

                if (velocity != Vector3.zero) {
                    tracerTransform.rotation = Quaternion.LookRotation(velocity) * Quaternion.Euler(90f, 0f, 0f);
                }
            }

            Vector3 displacement = position - prevPosition;
            float distance = displacement.magnitude;

            bool crossedWaterPlane = prevPosition.y > 0f && position.y <= 0f;

            float waterCrossingFraction = crossedWaterPlane
                ? prevPosition.y / (prevPosition.y - position.y)
                : float.PositiveInfinity;

            if (distance > Mathf.Epsilon) {
                Ray ray = new Ray(prevPosition, displacement.normalized);

                if (TryFindImpact(ray, distance, out RaycastHit hit) &&
                    (!crossedWaterPlane || hit.distance / distance <= waterCrossingFraction)) {
                    ResolveCollision(hit);

                    return true;
                }
            }

            if (crossedWaterPlane) {
                ResolveWaterSplash(prevPosition);

                return true;
            }

            return false;
        }

        /// <summary>
        /// Nearest hit along the step that is not part of the firing ship. Muzzles sit on top of
        /// the shooter's own hitboxes, so a plain Raycast would let a ship shell itself.
        /// </summary>
        private bool TryFindImpact(Ray ray, float distance, out RaycastHit nearest) {
            nearest = default;
            int count = Physics.RaycastNonAlloc(ray, HitBuffer, distance);
            bool found = false;

            for (int i = 0; i < count; i++) {
                RaycastHit candidate = HitBuffer[i];

                if (found && candidate.distance >= nearest.distance) {
                    continue;
                }

                if (owner != null && ReferenceEquals(candidate.collider.GetComponentInParent<IShipDamageReceiver>(), owner)) {
                    continue;
                }

                nearest = candidate;
                found = true;
            }

            return found;
        }

        private void ResolveCollision(RaycastHit hit) {
            IShipDamageReceiver damageReceiver = hit.collider.GetComponentInParent<IShipDamageReceiver>();
            bool isShipHit = hit.collider.CompareTag("Ship") || damageReceiver != null;
            Vector3 impactPoint = hit.point;

            if (damageReceiver != null) {
                ArmorZoneCollider zoneCollider = hit.collider.GetComponent<ArmorZoneCollider>();

                if (zoneCollider == null) {
                    // Authoring error. No silent fallback: a guessed zone would look like it
                    // worked while resolving every hit against the wrong plate.
                    Debug.LogError(
                        $"SimulatedProjectile: collider '{hit.collider.name}' belongs to a ship but has no ArmorZoneCollider. No damage applied.",
                        hit.collider);
                }
                else {
                    damageReceiver.ApplyShellImpact(ammoDef, zoneCollider.Zone, impactPoint, velocity, hit.normal);
                }
            }

            OnProjectileDestroyed(impactPoint, isShipHit);
        }

        private void ResolveWaterSplash(Vector3 lastPositionAboveWater) {
            // Lerp target intersection line to ensure precision up to sub-tick scales
            float drop = lastPositionAboveWater.y - position.y;
            float fraction = drop > Mathf.Epsilon ? lastPositionAboveWater.y / drop : 0f;
            Vector3 splashPoint = Vector3.Lerp(lastPositionAboveWater, position, fraction);

            OnProjectileDestroyed(splashPoint, false);
        }

        private void OnProjectileDestroyed(Vector3 finalImpactPoint, bool hitTarget) {
            SimulationTicker.Instance.Unregister(this);

            if (tracerTransform != null) {
                Object.Destroy(tracerTransform.gameObject);
            }

            onImpact?.Invoke(finalImpactPoint, hitTarget, turretPivot, this);
        }
    }
}