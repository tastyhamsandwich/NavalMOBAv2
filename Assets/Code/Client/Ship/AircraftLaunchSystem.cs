using System;
using System.Collections.Generic;
using UnityEngine;
using NavalMOBA.Client.Controllers;
using NavalMOBA.Common.Enums;
using NavalMOBA.Common.SODefs;

namespace NavalMOBA.Client.Ship
{
    /// <summary>
    /// Tuning for catapult launches. Lives on ShipMountSystem so it can be tweaked per hull
    /// prefab without another asset. Move it onto ShipDefinition if different hulls need
    /// different numbers.
    /// </summary>
    [Serializable]
    public sealed class AircraftLaunchSettings
    {
        [Tooltip("Seconds from the prep request until the aircraft is shot off the catapult.")]
        [SerializeField, Min(0f)] private float prepSeconds = 10f;

        [Tooltip("How far the catapult base swings out from the ship's centreline.")]
        [SerializeField, Range(0f, 90f)] private float catapultTurnOutDegrees = 30f;

        [Tooltip("Seconds the base takes to swing out, and again to swing back after launch.")]
        [SerializeField, Min(0.01f)] private float catapultTurnSeconds = 2f;

        [Tooltip("Seconds the aircraft accelerates along the catapult before release.")]
        [SerializeField, Min(0.01f)] private float launchRunSeconds = 1.2f;

        [Tooltip("Speed at release, in metres per second, relative to the ship.")]
        [SerializeField, Min(0f)] private float launchSpeedMetersPerSecond = 40f;

        [Tooltip("Initial climb angle after release.")]
        [SerializeField, Range(0f, 45f)] private float climbAngleDegrees = 10f;

        public float PrepSeconds => prepSeconds;
        public float CatapultTurnOutDegrees => catapultTurnOutDegrees;
        public float CatapultTurnSeconds => catapultTurnSeconds;
        public float LaunchRunSeconds => launchRunSeconds;
        public float LaunchSpeedMetersPerSecond => launchSpeedMetersPerSecond;
        public float ClimbAngleDegrees => climbAngleDegrees;
    }

    /// <summary>
    /// Runs the catapult launch sequence for one ship: instantiate at the first free
    /// catapult, swing the base out, wait out the prep time, shoot the aircraft off the
    /// rail, swing the base back.
    ///
    /// Plain C# and ticked by ShipMountSystem, so it runs in the same fixed order as the
    /// guns. Every timer is a per-tick countdown, no coroutines, so the state machine can
    /// move to the server unchanged. Only instantiation and transform writes are client
    /// presentation.
    ///
    /// Flight control after release is not implemented. Released aircraft fly straight at
    /// their release velocity. The Launched event is the handoff point for the future
    /// aircraft controller.
    /// </summary>
    public sealed class AircraftLaunchSystem
    {
        private enum Phase
        {
            Idle,
            Prepping,
            Launching,
            Returning
        }

        private sealed class Catapult
        {
            public Transform SpawnPoint;
            public Transform Base;
            public Quaternion RestRotation;
            public float Side;
            public Phase Phase;
            public float Elapsed;
            public GameObject Aircraft;
            public AircraftController Controller;
        }

        private sealed class Airborne
        {
            public Transform Aircraft;
            public Vector3 Velocity;
        }

        private readonly List<Catapult> catapults = new List<Catapult>();
        private readonly List<Airborne> airborne = new List<Airborne>();

        private readonly Transform shipRoot;
        private readonly ShipEntity owner;
        private readonly AircraftLaunchSettings settings;
        private readonly int maxPrepared;

        private Vector3 lastShipPosition;
        private Vector3 shipVelocity;

        /// <summary>Raised when an aircraft leaves the catapult. Velocity includes the ship's own motion.</summary>
        public event Action<GameObject, Vector3> Launched;

        public AircraftLaunchSystem(Transform shipRoot, IReadOnlyList<Transform> spawnPoints,
            AircraftLaunchSettings settings, int maxPrepared) {
            this.shipRoot = shipRoot;
            owner = shipRoot.GetComponent<ShipEntity>();
            this.settings = settings ?? new AircraftLaunchSettings();
            this.maxPrepared = Mathf.Max(0, maxPrepared);
            lastShipPosition = shipRoot.position;

            for (int i = 0; i < spawnPoints.Count; i++) {
                catapults.Add(CreateCatapult(spawnPoints[i]));
            }
        }

        public int CatapultCount => catapults.Count;

        /// <summary>Aircraft currently on a catapult, either being prepped or being shot off.</summary>
        public int PreparedCount {
            get {
                int count = 0;

                for (int i = 0; i < catapults.Count; i++) {
                    if (catapults[i].Phase == Phase.Prepping || catapults[i].Phase == Phase.Launching) {
                        count++;
                    }
                }

                return count;
            }
        }

        private Catapult CreateCatapult(Transform spawnPoint) {
            // The base is the spawn point's parent, since that is what the aircraft sits on.
            // If the spawn point hangs straight off the hull root there is no separate base.
            // Swinging the root would turn the whole ship, so swing the spawn point instead.
            Transform parent = spawnPoint.parent;
            Transform swingTransform = parent == null || parent == shipRoot ? spawnPoint : parent;

            // Starboard catapults swing to starboard, port ones to port.
            float lateral = shipRoot.InverseTransformPoint(swingTransform.position).x;

            return new Catapult {
                SpawnPoint = spawnPoint,
                Base = swingTransform,
                RestRotation = swingTransform.localRotation,
                Side = lateral >= 0f ? 1f : -1f,
                Phase = Phase.Idle
            };
        }

        /// <summary>
        /// Puts an aircraft on the first free catapult and starts prep. Returns false when
        /// there is no free catapult, the prepared limit is reached, or the aircraft has no
        /// prefab. Hangar stock is not tracked yet, so this never runs out of aircraft.
        /// </summary>
        public bool RequestLaunchPrep(AircraftDefinition aircraft) {
            if (aircraft == null || aircraft.Prefab == null) {
                Debug.LogError("AircraftLaunchSystem: launch prep requested without an aircraft prefab.");

                return false;
            }

            if (PreparedCount >= maxPrepared) {
                return false;
            }

            Catapult free = null;

            for (int i = 0; i < catapults.Count; i++) {
                if (catapults[i].Phase == Phase.Idle) {
                    free = catapults[i];

                    break;
                }
            }

            if (free == null) {
                return false;
            }

            GameObject instance = UnityEngine.Object.Instantiate(aircraft.Prefab, free.SpawnPoint, false);
            instance.name = $"{aircraft.DisplayName} (launch prep)";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            // Aircraft prefabs are art-only today, so the controller is added on demand.
            // Once a prefab carries its own controller, that one is used instead.
            AircraftController controller = instance.GetComponent<AircraftController>();

            if (controller == null) {
                controller = instance.AddComponent<AircraftController>();
            }

            if (owner == null) {
                Debug.LogError($"AircraftLaunchSystem: '{shipRoot.name}' has no ShipEntity, launched aircraft default to {default(Teams)}.");
            }

            controller.Initialize(aircraft, owner != null ? owner.Team : default);

            free.Aircraft = instance;
            free.Controller = controller;
            free.Phase = Phase.Prepping;
            free.Elapsed = 0f;

            return true;
        }

        public void Tick(float deltaTime) {
            if (deltaTime > 0f) {
                shipVelocity = (shipRoot.position - lastShipPosition) / deltaTime;
            }

            lastShipPosition = shipRoot.position;

            for (int i = 0; i < catapults.Count; i++) {
                TickCatapult(catapults[i], deltaTime);
            }

            TickAirborne(deltaTime);
        }

        private void TickCatapult(Catapult catapult, float deltaTime) {
            switch (catapult.Phase) {
                case Phase.Idle:
                    return;

                case Phase.Prepping:
                    if (catapult.Aircraft == null) {
                        // Destroyed while waiting. Free the catapult and bring the base home.
                        BeginReturn(catapult, Mathf.Clamp01(catapult.Elapsed / settings.CatapultTurnSeconds));

                        return;
                    }

                    catapult.Elapsed += deltaTime;
                    SetBaseTurn(catapult, Mathf.Clamp01(catapult.Elapsed / settings.CatapultTurnSeconds));

                    if (catapult.Elapsed >= settings.PrepSeconds) {
                        catapult.Phase = Phase.Launching;
                        catapult.Elapsed = 0f;
                    }

                    return;

                case Phase.Launching:
                    if (catapult.Aircraft == null) {
                        BeginReturn(catapult, 1f);

                        return;
                    }

                    TickLaunchRun(catapult, deltaTime);

                    return;

                case Phase.Returning:
                    catapult.Elapsed += deltaTime;
                    SetBaseTurn(catapult, 1f - Mathf.Clamp01(catapult.Elapsed / settings.CatapultTurnSeconds));

                    if (catapult.Elapsed >= settings.CatapultTurnSeconds) {
                        SetBaseTurn(catapult, 0f);
                        catapult.Phase = Phase.Idle;
                    }

                    return;
            }
        }

        private void TickLaunchRun(Catapult catapult, float deltaTime) {
            catapult.Elapsed += deltaTime;

            // Constant acceleration along the rail, reaching launch speed at the end of the run.
            float speed = settings.LaunchSpeedMetersPerSecond * Mathf.Clamp01(catapult.Elapsed / settings.LaunchRunSeconds);
            catapult.Aircraft.transform.position += catapult.SpawnPoint.forward * (speed * deltaTime);

            if (catapult.Elapsed < settings.LaunchRunSeconds) {
                return;
            }

            Release(catapult);
        }

        private void Release(Catapult catapult) {
            Transform aircraft = catapult.Aircraft.transform;

            Quaternion climb = Quaternion.AngleAxis(-settings.ClimbAngleDegrees, catapult.SpawnPoint.right);
            Vector3 direction = climb * catapult.SpawnPoint.forward;
            Vector3 velocity = direction * settings.LaunchSpeedMetersPerSecond + shipVelocity;

            aircraft.SetParent(null, true);
            aircraft.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
            aircraft.gameObject.name = aircraft.gameObject.name.Replace(" (launch prep)", string.Empty);

            if (catapult.Controller != null) {
                catapult.Controller.MarkAirborne();
            }

            airborne.Add(new Airborne { Aircraft = aircraft, Velocity = velocity });
            Launched?.Invoke(aircraft.gameObject, velocity);

            BeginReturn(catapult, 1f);
        }

        /// <summary>Starts the swing back from the given turn fraction, 1 being fully swung out.</summary>
        private void BeginReturn(Catapult catapult, float turnedFraction) {
            catapult.Aircraft = null;
            catapult.Controller = null;
            catapult.Phase = Phase.Returning;
            catapult.Elapsed = (1f - turnedFraction) * settings.CatapultTurnSeconds;
        }

        private void SetBaseTurn(Catapult catapult, float fraction) {
            float yaw = catapult.Side * settings.CatapultTurnOutDegrees * Mathf.SmoothStep(0f, 1f, fraction);
            catapult.Base.localRotation = catapult.RestRotation * Quaternion.AngleAxis(yaw, Vector3.up);
        }

        private void TickAirborne(float deltaTime) {
            for (int i = airborne.Count - 1; i >= 0; i--) {
                Airborne flight = airborne[i];

                if (flight.Aircraft == null) {
                    airborne.RemoveAt(i);

                    continue;
                }

                flight.Aircraft.position += flight.Velocity * deltaTime;
            }
        }

        /// <summary>Destroys every aircraft this system still owns and restores the catapult bases.</summary>
        public void Clear() {
            for (int i = 0; i < catapults.Count; i++) {
                Catapult catapult = catapults[i];

                if (catapult.Aircraft != null) {
                    UnityEngine.Object.Destroy(catapult.Aircraft);
                }

                if (catapult.Base != null) {
                    catapult.Base.localRotation = catapult.RestRotation;
                }
            }

            for (int i = 0; i < airborne.Count; i++) {
                if (airborne[i].Aircraft != null) {
                    UnityEngine.Object.Destroy(airborne[i].Aircraft.gameObject);
                }
            }

            catapults.Clear();
            airborne.Clear();
        }
    }
}
