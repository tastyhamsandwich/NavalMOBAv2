using System.Collections.Generic;
using NavalMOBA.Client.Ship;
using NavalMOBA.Common;
using NavalMOBA.Common.Enums;
using NavalMOBA.Common.SODefs;
using NavalMOBA.Common.Vision;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NavalMOBA.Client.Controllers
{
    /// <summary>
    /// Client-side driver for ship movement. Captures the unorthodox control scheme
    /// (F/V throttle with EEP overboost on a second press at max throttle, right-click to
    /// set a move-to waypoint) and hands it to the shared, deterministic
    /// ShipMovementSimulation in Common. This class owns no movement math itself -- only
    /// input capture, applying the resulting state to the transform, and waypoint
    /// visualization. Once networking lands, input capture here becomes an RPC to the
    /// server instead of a direct simulation call.
    /// </summary>
    public sealed class ShipEntity : MonoBehaviour, ITickable, IShipDamageReceiver, IVisionSource, IVisionTarget
    {
        [Header("Waypoint Visuals")]
        [Tooltip("World Y of the sea surface. Move orders are projected onto this plane.")]
        [SerializeField]
        private float seaLevel;

        [SerializeField] private GameObject waypointIndicatorPrefab;
        [SerializeField] private Material waypointLineMaterial;
        [SerializeField] private Color waypointLineColor = Color.cyan;
        [SerializeField] private float waypointLineWidth = 2f;

        private InputActions inputActions;
        private ShipMovementState state;

        private ShipDefinition definition;
        private ShipMovementConfig config;

        private LineRenderer waypointLine;
        private GameObject waypointIndicator;

        private bool pendingWaypointRequested;
        private Vector3 pendingWaypointPosition;

        private float measuredTurnRateDegreesPerSecond;
        private float currentDamagePoints;
        private bool playerControlled = true;
        private bool isDestroyed;
        private Teams team;

        private static readonly List<ShipEntity> activeShips = new List<ShipEntity>();

        /// <summary>Every enabled ship in the scene. Lets UI and other observers avoid scene searches.</summary>
        public static IReadOnlyList<ShipEntity> ActiveShips => activeShips;

        /// <summary>Raised after a shell impact deals damage to any ship.</summary>
        public static event System.Action<ShipDamageEvent> ShellImpactApplied;

        /// <summary>
        /// Raised once when any ship reaches zero damage points. A listener takes over the
        /// GameObject's removal, typically after a destruction effect. With no listener the
        /// ship is removed immediately so a dead hull can never linger in the scene.
        /// </summary>
        public static event System.Action<ShipEntity> ShipDestroyed;

        // Statics survive Play Mode entry when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() {
            activeShips.Clear();
            ShellImpactApplied = null;
            ShipDestroyed = null;
        }

        /// <summary>Whether this ship reads the local player's movement input.</summary>
        public bool PlayerControlled => playerControlled;

        /// <summary>True once damage points reach zero. The hull no longer moves, fires or takes hits.</summary>
        public bool IsDestroyed => isDestroyed;

        /// <summary>Current damage points remaining on this ship instance.</summary>
        public float CurrentDamagePoints => currentDamagePoints;
        public float MaxDamagePoints => definition != null ? definition.MaxDamagePoints : 0f;
        public float HealthFraction => MaxDamagePoints > 0f ? currentDamagePoints / MaxDamagePoints : 0f;
        public float BeltArmorMillimeters => definition != null ? definition.BeltArmorMillimeters : 0f;
        public float DeckArmorMillimeters => definition != null ? definition.DeckArmorMillimeters : 0f;

        /// <summary>Current speed over ground in knots. Negative when going astern.</summary>
        public float SpeedKnots => state.CurrentSpeed * ShipMovementConfig.MetersPerSecondToKnots;

        /// <summary>
        /// Heading change actually applied last tick, in degrees per second. This is measured
        /// output, not the capability figure -- it reads zero when the ship is holding course,
        /// which is what you want when diagnosing why a turn is not happening.
        /// </summary>
        public float TurnRateDegreesPerSecond => measuredTurnRateDegreesPerSecond;

        /// <summary>Turn rate the hull could sustain at its current speed. Upper bound on the above.</summary>
        public float MaxTurnRateDegreesPerSecond => state.CurrentTurnRateDegreesPerSecond;

        /// <summary>Engine order, -100 (full astern) to 115 (EEP overboost).</summary>
        public float ThrottlePercent => state.CurrentThrottle;
        public float MaxReverseSpeedKnots => config != null ? config.maxReverseSpeedKnots : 0f;

        public float HeadingDegrees => state.HeadingDegrees;
        public bool EepActive => state.EepActive;
        public bool EepOnCooldown => state.EepOnCooldown;
        public float EepTimerRemaining => state.EepActive ? state.EepDurationRemaining : state.EepCooldownRemaining;
        public bool HasWaypoint => state.HasWaypoint;
        public float MaxForwardSpeedKnots => config != null ? config.maxForwardSpeedKnots : 0f;

        /// <summary>The hull this ship was spawned from. Null until <see cref="ApplyDefinition"/> runs.</summary>
        public ShipDefinition Definition => definition;

        /// <summary>Side this hull fights for. Assigned by the spawner right after instantiation.</summary>
        public Teams Team => team;

        public Vector3 VisionPosition => transform.position;
        public float VisionRadiusMeters => definition != null ? definition.VisionRadiusMeters : 0f;

        /// <summary>A sunk hull stops spotting, even while its destruction effect is still playing.</summary>
        public bool ProvidesVision => !isDestroyed && VisionRadiusMeters > 0f;

        public void SetTeam(Teams value) { team = value; }

        /// <summary>
        /// Adopts the hull's authored mobility. Called by the spawner immediately after
        /// instantiation, before the first simulation tick. Until this runs the ship has no
        /// movement config at all and will not move, which is deliberate: a ship that silently
        /// fell back to hardcoded defaults would look like it worked and quietly steam at the
        /// wrong speed for the rest of the match.
        /// </summary>
        public void ApplyDefinition(ShipDefinition shipDefinition) {
            if (shipDefinition == null) {
                Debug.LogError($"ShipEntity on '{name}': ApplyDefinition called with a null definition.", this);

                return;
            }

            definition = shipDefinition;
            config = shipDefinition.CreateMovementConfig();
            currentDamagePoints = shipDefinition.MaxDamagePoints;
        }

        /// <summary>
        /// Every ship instance builds its own InputActions, so without this every spawned hull
        /// would answer the player's keys. Non-player ships (practice targets, later AI and
        /// remote ships) must be switched off immediately after instantiation.
        /// </summary>
        public void SetPlayerControlled(bool value) {
            playerControlled = value;
            pendingWaypointRequested = false;

            if (inputActions == null) {
                return;
            }

            if (playerControlled && isActiveAndEnabled) {
                inputActions.Ship.Enable();
            }
            else {
                inputActions.Ship.Disable();
            }
        }

        /// <summary>Applies damage to this instance. Returns the amount actually applied.</summary>
        public float ApplyDamage(float damagePoints) {
            if (isDestroyed || damagePoints <= 0f || MaxDamagePoints <= 0f) {
                return 0f;
            }

            float applied = Mathf.Min(damagePoints, currentDamagePoints);
            currentDamagePoints -= applied;

            if (currentDamagePoints <= 0f) {
                DestroyShip();
            }

            return applied;
        }

        public float GetArmorMillimeters(ArmorZone zone) {
            switch (zone) {
                case ArmorZone.Belt: return BeltArmorMillimeters;
                case ArmorZone.Deck: return DeckArmorMillimeters;
                default: return 0f;
            }
        }

        /// <summary>Resolves an impact against the struck zone's authored armor and applies the result.</summary>
        public float ApplyShellImpact(AmmoDefinition ammo, ArmorZone zone, Vector3 impactPoint, Vector3 incomingVelocity, Vector3 surfaceNormal) {
            float damage = ShipDamageModel.Resolve(
                ammo,
                GetArmorMillimeters(zone),
                incomingVelocity,
                surfaceNormal);

            float applied = ApplyDamage(damage);

            if (applied > 0f) {
                ShellImpactApplied?.Invoke(new ShipDamageEvent(this, impactPoint, applied, zone));
            }

            return applied;
        }

        /// <summary>
        /// Takes the hull out of play: no movement, no input, no gunnery, and colliders off so
        /// shells already in flight pass through instead of scoring hits on a wreck.
        /// </summary>
        private void DestroyShip() {
            isDestroyed = true;
            currentDamagePoints = 0f;
            pendingWaypointRequested = false;
            inputActions?.Ship.Disable();
            HideWaypointVisuals();

            Collider[] colliders = GetComponentsInChildren<Collider>();

            for (int i = 0; i < colliders.Length; i++) {
                colliders[i].enabled = false;
            }

            // Same shutdown the spawner applies to practice targets.
            ShipAimlines aimlines = GetComponent<ShipAimlines>();

            if (aimlines != null) {
                aimlines.enabled = false;
            }

            ShipFireControl fireControl = GetComponent<ShipFireControl>();

            if (fireControl != null) {
                fireControl.enabled = false;
            }

            if (ShipDestroyed != null) {
                ShipDestroyed.Invoke(this);
            }
            else {
                Destroy(gameObject);
            }
        }

        private void Awake() {
            inputActions = new InputActions();
            state.Position = transform.position;
            state.HeadingDegrees = transform.eulerAngles.y;
        }

        private void Start() {
            if (config == null) {
                Debug.LogError(
                    $"ShipEntity on '{name}': no ShipDefinition was applied, this ship will not move. The spawner must call ApplyDefinition.",
                    this);
            }

            SetupWaypointLine();
        }

        private void OnEnable() {
            if (playerControlled && !isDestroyed) {
                inputActions.Ship.Enable();
            }

            SimulationTicker.Instance?.Register(this);
            activeShips.Add(this);
            VisionRegistry.RegisterSource(this);
            VisionRegistry.RegisterTarget(this);
        }

        private void OnDisable() {
            inputActions.Ship.Disable();
            SimulationTicker.Instance?.Unregister(this);
            activeShips.Remove(this);
            VisionRegistry.UnregisterSource(this);
            VisionRegistry.UnregisterTarget(this);
        }

        private void OnDestroy() { inputActions?.Dispose(); }

        private void Update() {
            // Right-click detection is per-frame (not per-tick) so a quick click is never
            // missed; the resulting world point is buffered and consumed on the next tick.
            if (!playerControlled || isDestroyed) {
                return;
            }

            var mouse = Mouse.current;

            if (mouse == null || !mouse.rightButton.wasPressedThisFrame) {
                return;
            }

            Camera cam = Camera.main;

            if (cam == null) {
                return;
            }

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());

            // The sea is an analytic plane, not geometry. Physics.Raycast would require the
            // scene to carry a collider for the water surface (it carries none, the sea is a
            // SpriteRenderer) and would tie move orders to render-side setup that a headless
            // server will not have. Intersecting the plane directly is exact and collider-free.
            var seaPlane = new Plane(Vector3.up, new Vector3(0f, seaLevel, 0f));

            if (seaPlane.Raycast(ray, out float distanceAlongRay)) {
                pendingWaypointRequested = true;
                pendingWaypointPosition = ray.GetPoint(distanceAlongRay);
            }
        }

        public void Tick(float deltaTime) {
            if (config == null || isDestroyed) {
                return;
            }

            ShipMovementInput input = BuildInput();
            bool hadWaypointBefore = state.HasWaypoint;
            float headingBefore = state.HeadingDegrees;

            state = ShipMovementSimulation.Tick(state, input, config, deltaTime);

            measuredTurnRateDegreesPerSecond = deltaTime > 0f
                ? Mathf.DeltaAngle(headingBefore, state.HeadingDegrees) / deltaTime
                : 0f;

            transform.position = state.Position;
            transform.rotation = Quaternion.Euler(0f, state.HeadingDegrees, 0f);

            if (input.SetWaypointRequested) {
                ShowWaypointIndicator(state.WaypointPosition);
            }

            if (state.HasWaypoint) {
                UpdateWaypointLine();
            }
            else if (hadWaypointBefore) {
                HideWaypointVisuals();
            }
        }

        private ShipMovementInput BuildInput() {
            var input = new ShipMovementInput
            {
                ThrottleUpHeld = inputActions.Ship.IncreaseSpeed.IsPressed(),
                ThrottleDownHeld = inputActions.Ship.DecreaseSpeed.IsPressed(),
                ThrottleUpReleasedThisFrame = inputActions.Ship.IncreaseSpeed.WasReleasedThisFrame(),
                ThrottleDownReleasedThisFrame = inputActions.Ship.DecreaseSpeed.WasReleasedThisFrame()
            };

            if (pendingWaypointRequested) {
                input.SetWaypointRequested = true;
                input.WaypointWorldPosition = pendingWaypointPosition;
                pendingWaypointRequested = false;
            }

            return input;
        }

        private void SetupWaypointLine() {
            var lineObject = new GameObject("WaypointLine");
            lineObject.transform.SetParent(transform);

            waypointLine = lineObject.AddComponent<LineRenderer>();
            // UpdateWaypointLine feeds world coordinates, but LineRenderer interprets
            // positions in local space by default. Without this the line is drawn in the
            // ship's local space and swings wildly as the ship turns.
            waypointLine.useWorldSpace = true;
            waypointLine.textureMode = LineTextureMode.Tile;
            waypointLine.alignment = LineAlignment.View;

            waypointLine.material = waypointLineMaterial != null
                ? waypointLineMaterial
                : new Material(Shader.Find("Sprites/Default"));

            waypointLine.startColor = waypointLineColor;
            waypointLine.endColor = waypointLineColor;
            waypointLine.startWidth = waypointLineWidth;
            waypointLine.endWidth = waypointLineWidth;
            waypointLine.positionCount = 2;
            waypointLine.enabled = false;
        }

        private void ShowWaypointIndicator(Vector3 position) {
            if (waypointIndicator != null) {
                Destroy(waypointIndicator);
            }

            waypointIndicator = waypointIndicatorPrefab != null
                ? Instantiate(waypointIndicatorPrefab, position, Quaternion.identity)
                : CreateDefaultWaypointIndicator(position);

            if (waypointLine != null) {
                waypointLine.enabled = true;
            }
        }

        private GameObject CreateDefaultWaypointIndicator(Vector3 position) {
            var indicator = new GameObject("WaypointIndicator");
            indicator.transform.position = position;

            // Sized for a ~114m destroyer viewed from a few hundred metres up. A 1m marker
            // is a sub-pixel dot at that framing.
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(indicator.transform);
            ring.transform.localPosition = Vector3.zero;
            ring.transform.localScale = new Vector3(25f, 0.25f, 25f);
            ring.GetComponent<Renderer>().material.color = waypointLineColor;
            Destroy(ring.GetComponent<Collider>());

            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.transform.SetParent(indicator.transform);
            marker.transform.localPosition = new Vector3(0f, 6f, 0f);
            marker.transform.localScale = Vector3.one * 6f;
            marker.GetComponent<Renderer>().material.color = Color.white;
            Destroy(marker.GetComponent<Collider>());

            return indicator;
        }

        private void UpdateWaypointLine() {
            if (waypointLine == null) {
                return;
            }

            waypointLine.SetPosition(0, transform.position);
            waypointLine.SetPosition(1, state.WaypointPosition);
        }

        private void HideWaypointVisuals() {
            if (waypointIndicator != null) {
                Destroy(waypointIndicator);
                waypointIndicator = null;
            }

            if (waypointLine != null) {
                waypointLine.enabled = false;
            }
        }
    }
}