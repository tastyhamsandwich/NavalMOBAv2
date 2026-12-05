using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using NavalMOBA.Common;
using NavalMOBA.Common.SODefs;

namespace NavalMOBA.Client.Ship
{
    public enum GunEnd
    {
        Forward,
        Aft
    }

    public readonly struct ElevationReadout
    {
        public ElevationReadout(float elevationDegrees, float minDegrees, float maxDegrees) {
            ElevationDegrees = elevationDegrees;
            MinDegrees = minDegrees;
            MaxDegrees = maxDegrees;
        }

        public float ElevationDegrees { get; }
        private float MinDegrees { get; }
        private float MaxDegrees { get; }

        /// <summary>0 at full depression, 1 at maximum elevation.</summary>
        public float Normalized => Mathf.InverseLerp(MinDegrees, MaxDegrees, ElevationDegrees);
    }

    /// <summary>
    /// Something that decides where this ship's mounts should point. Implemented by the
    /// manual fire control, and later by an automatic FCS or an AI gunner.
    ///
    /// The mount system pulls this once per tick instead of the director registering with
    /// the ticker itself. Two separate tick registrations would make "setpoints written
    /// before mounts slew" depend on component order, which is exactly the ordering
    /// fragility this class exists to avoid.
    /// </summary>
    public interface IMountDirector
    {
        void UpdateSetpoints(float deltaTime);
    }

    /// <summary>
    /// Owns the equipment fitted to one hull. Resolves each station's hardpoint on the ship
    /// instance, instantiates the assigned turret there, and drives every mount on the
    /// simulation tick.
    ///
    /// Ticking happens here rather than in each TurretController so mounts always slew in
    /// station order. Registering fifty turrets with the ticker individually would make the
    /// order depend on spawn timing, which a server-authoritative rewind cannot tolerate.
    /// </summary>
    public sealed class ShipMountSystem : MonoBehaviour, ITickable
    {
        public sealed class MountInstance
        {
            public MountInstance(GunMountSlot station, GameObject equipment, TurretController controller) {
                Station = station;
                Equipment = equipment;
                Controller = controller;
            }

            public GunMountSlot Station { get; }
            public GameObject Equipment { get; }
            public TurretController Controller { get; }
            
            public string StationName => Station.SlotName;
            public bool IsEquipped => Equipment != null && Controller != null;
        }

        [SerializeField] private AircraftLaunchSettings launchSettings = new AircraftLaunchSettings();
        private AircraftLaunchSystem aircraftLaunch;
        
        private readonly List<MountInstance> gunMounts = new List<MountInstance>();
        private readonly List<GameObject> aaGunMounts = new List<GameObject>();

        private ShipDefinition definition;
        private ShipLoadout loadout;
        private IMountDirector director;

        public ShipDefinition Definition => definition;
        public ShipLoadout Loadout => loadout;
        public IReadOnlyList<MountInstance> GunMounts => gunMounts;

        private void OnEnable() { SimulationTicker.Instance?.Register(this); }

        private void OnDisable() { SimulationTicker.Instance?.Unregister(this); }

        /// <summary>
        /// Fits the loadout to this hull. Validates first and refuses the whole loadout on
        /// failure rather than fitting what it can: a half-armed ship is worse than an
        /// obvious error, and this same path will run on the server against client input.
        /// </summary>
        public bool Build(ShipDefinition shipDefinition, ShipLoadout shipLoadout) {
            if (shipDefinition == null) {
                Debug.LogError($"ShipMountSystem on '{name}': no ship definition supplied.", this);

                return false;
            }

            shipLoadout ??= ShipLoadout.CreateStock(shipDefinition);

            var _errors = new List<string>();

            if (!shipLoadout.Validate(_errors)) {
                Debug.LogError(
                    $"ShipMountSystem on '{name}': loadout rejected for '{shipDefinition.DisplayName}':\n{string.Join("\n", _errors)}",
                    this);

                return false;
            }

            Clear();

            definition = shipDefinition;
            loadout = shipLoadout;

            bool _allFitted = true;
            IReadOnlyList<GunMountSlot> _stations = definition.GunMounts;
            Transform[] _shipTransforms = GetComponentsInChildren<Transform>(true);

            foreach (var _station in _stations) {
                TurretDefinition _turret = loadout.GetGun(_station.SlotName);

                if (_turret == null) {
                    continue;
                }

                if (!FitGun(_station, _turret)) {
                    _allFitted = false;
                }
            }

            bool _primaryAAFitted = FitAAGuns(definition.PrimaryAAGunType, "PrimaryAA-", "primary", _shipTransforms);
            bool _secondaryAAFitted = FitAAGuns(definition.SecondaryAAGunType, "SecondaryAA-", "secondary", _shipTransforms);

            if (!_primaryAAFitted || !_secondaryAAFitted) {
                _allFitted = false;
            }
            
            FitAircraftSpawns(_shipTransforms);

            Debug.Log(
                $"ShipMountSystem on '{name}': fitted {gunMounts.Count} of {_stations.Count} gun stations and {aaGunMounts.Count} AA mounts on '{definition.DisplayName}'.",
                this);

            return _allFitted;
        }

        private bool FitAAGuns(GameObject prefab, string hardpointPrefix, string mountType, Transform[] shipTransforms) {
            if (prefab == null) {
                return true;
            }

            int _fittedCount = 0;

            foreach (var _hardpoint in shipTransforms) {
                if (!HasNumberedHardpointName(_hardpoint.name, hardpointPrefix)) {
                    continue;
                }

                GameObject _instance = Instantiate(prefab, _hardpoint, false);
                _instance.name = $"{mountType} AA - {_hardpoint.name}";
                _instance.transform.localPosition = Vector3.zero;
                _instance.transform.localRotation = Quaternion.identity;
                aaGunMounts.Add(_instance);
                _fittedCount++;
            }

            if (_fittedCount == 0) {
                Debug.LogError(
                    $"ShipMountSystem on '{name}': the {mountType} AA prefab '{prefab.name}' is assigned on '{definition.DisplayName}', but the hull has no numbered '{hardpointPrefix}<number>' hardpoints.",
                    this);

                return false;
            }

            return true;
        }
        
        private void FitAircraftSpawns(Transform[] shipTransforms) {
            var _spawns = new List<Transform>();

            if (definition.ShipClass == ShipClass.Carrier) {
                foreach (var _t in shipTransforms) {
                    if (HasNumberedHardpointName(_t.name, "RunwaySpawn-")) {
                        _spawns.Add(_t);
                    }
                }
            }
            else {
                foreach (var _t in shipTransforms) {
                    if (HasNumberedHardpointName( _t.name, "CatapultSpawn-")) {
                        _spawns.Add(_t);
                    }
                }
            }

            if (_spawns.Count == 0) {
                if (definition.AircraftMounts.Count > 0) {
                    Debug.LogError($"ShipMountSystem on '{name}': '{definition.DisplayName}' has aircraft stations but no 'CatapultSpawn-<number>'/'RunwaySpawn-<number>' hardpoints.", this);
                }
                return;
            }

            if (definition.ShipClass == ShipClass.Carrier) {
                _spawns.Sort((a, b) => int.Parse(a.name.Substring("RunwaySpawn-".Length))
                    .CompareTo(int.Parse(b.name.Substring("RunwaySpawn-".Length))));    
            }
            else {
                _spawns.Sort((a, b) => int.Parse(a.name.Substring("CatapultSpawn-".Length))
                    .CompareTo(int.Parse(b.name.Substring("CatapultSpawn-".Length))));
            }

            // Replace the property with the max-prepared stat you added to ShipDefinition.
            aircraftLaunch = new AircraftLaunchSystem(transform, _spawns, launchSettings, definition.MaxSimultaneousAircraft);
        }
        
        private static bool HasNumberedHardpointName(string objectName, string prefix) {
            if (!objectName.StartsWith(prefix, StringComparison.Ordinal)) {
                return false;
            }

            string _suffix = objectName.Substring(prefix.Length);

            return int.TryParse(_suffix, NumberStyles.None, CultureInfo.InvariantCulture, out int _number) && _number >= 1;
        }

        private bool FitGun(GunMountSlot station, TurretDefinition turret) {
            if (turret.Prefab == null) {
                Debug.LogError($"ShipMountSystem on '{name}': turret '{turret.DisplayName}' has no prefab.", this);

                return false;
            }

            Transform _hardpoint = ResolveHardpoint(station);

            if (_hardpoint == null) {
                return false;
            }

            GameObject _instance = Instantiate(turret.Prefab, _hardpoint, false);
            _instance.name = $"{station.SlotName} - {turret.name}";
            _instance.transform.localPosition = Vector3.zero;
            _instance.transform.localRotation = Quaternion.identity;

            TurretController _controller = _instance.GetComponent<TurretController>();

            if (_controller == null) {
                Debug.LogError(
                    $"ShipMountSystem on '{name}': turret prefab '{turret.Prefab.name}' has no TurretController.",
                    this);

                Destroy(_instance);

                return false;
            }

            if (!_controller.Initialize(turret, station)) {
                Destroy(_instance);

                return false;
            }

            gunMounts.Add(new MountInstance(station, _instance, _controller));

            return true;
        }

        private Transform ResolveHardpoint(GunMountSlot station) {
            if (string.IsNullOrEmpty(station.HardpointPath)) {
                Debug.LogError($"ShipMountSystem on '{name}': station '{station.SlotName}' has no hardpoint path.",
                    this);

                return null;
            }

            Transform _hardpoint = transform.Find(station.HardpointPath);

            if (_hardpoint == null) {
                Debug.LogError(
                    $"ShipMountSystem on '{name}': station '{station.SlotName}' points at '{station.HardpointPath}', which does not exist under '{name}'.",
                    this);
            }

            return _hardpoint;
        }

        public void Clear() {
            foreach (var _t in gunMounts) {
                if (_t.Equipment != null) {
                    Destroy(_t.Equipment);
                }
            }

            gunMounts.Clear();

            foreach (var _t in aaGunMounts) {
                if (_t != null) {
                    Destroy(_t);
                }
            }

            aaGunMounts.Clear();
            aircraftLaunch?.Clear();
            aircraftLaunch = null;
            
            loadout = null;
        }

        public void Tick(float deltaTime) {
            // Setpoints first, then actuators, so a key held during this tick moves the mount
            // during this tick rather than one tick later.
            director?.UpdateSetpoints(deltaTime);

            foreach (var _t in gunMounts) {
                _t.Controller.Slew(deltaTime);
            }
            
            aircraftLaunch?.Tick(deltaTime);
        }

        /// <summary>
        /// Sets who aims this ship's mounts. Pass null to release control, which leaves every
        /// mount holding its last setpoint rather than snapping back to rest.
        /// </summary>
        public void SetDirector(IMountDirector value) { director = value; }

        public MountInstance FindMount(string stationName) {
            foreach (var _t in gunMounts) {
                if (_t.StationName == stationName) {
                    return _t;
                }
            }

            return null;
        }

        /// <summary>
        /// Average elevation of the equipped primary mounts at one end of the ship, with the
        /// widest elevation limits among them. Returns false when that end has no guns.
        /// </summary>
        public bool TryGetElevationReadout(GunEnd end, out ElevationReadout readout) {
            return TryGetElevationReadout(end, BatteryRole.Primary, out readout);
        }

        public bool TryGetElevationReadout(GunEnd end, BatteryRole battery, out ElevationReadout readout) {
            readout = default;

            float _sum = 0f;
            float _min = float.MaxValue;
            float _max = float.MinValue;
            int _count = 0;

            foreach (var _mount in gunMounts) {
                if (!_mount.IsEquipped || _mount.Station.Battery != battery) {
                    continue;
                }

                if (ShipFireControl.IsForward(_mount.Station) != (end == GunEnd.Forward)) {
                    continue;
                }

                TurretDefinition _turret = _mount.Controller.Definition;
                _sum += _mount.Controller.ElevationDegrees;
                _min = Mathf.Min(_min, _turret.MinElevationDegrees);
                _max = Mathf.Max(_max, _turret.MaxElevationDegrees);
                _count++;
            }

            if (_count == 0) {
                return false;
            }

            readout = new ElevationReadout((float)Math.Round(_sum / _count), _min, _max);

            return true;
        }

        /// <summary>
        /// Collects the turrets of one battery into the caller's list. Takes a list to fill
        /// rather than returning a new one, because fire control queries this every tick and
        /// allocating a List per battery per tick is exactly the garbage that shows up as
        /// frame hitches later.
        /// </summary>
        public void GetTurrets(BatteryRole battery, List<TurretController> results) {
            if (results == null) {
                return;
            }

            results.Clear();

            foreach (var _t in gunMounts) {
                if (_t.Station.Battery == battery) {
                    results.Add(_t.Controller);
                }
            }
        }

        public void GetAllTurrets(List<TurretController> results) {
            if (results == null) {
                return;
            }

            results.Clear();

            foreach (var _t in gunMounts) {
                results.Add(_t.Controller);
            }
        }
    }
}
