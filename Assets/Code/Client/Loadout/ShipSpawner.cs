using NavalMOBA.Client.Controllers;
using NavalMOBA.Client.Ship;
using NavalMOBA.Client.Vision;
using NavalMOBA.Common;
using NavalMOBA.Common.Enums;
using NavalMOBA.Common.SODefs;
using UnityEngine;

namespace NavalMOBA.Client.Loadout
{
    public sealed class ShipSpawner : MonoBehaviour
    {
        [SerializeField] private ShipDefinition shipDefinition;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private CameraController cameraController;
        [SerializeField] private FogOfWarView fogOfWarView;

        [Tooltip("Side the local player fights for. Practice targets spawn on the other side unless spawned as allies.")]
        [SerializeField] private Teams playerTeam = Teams.TeamA;

        [Header("Weapon Systems Configuration")] [SerializeField]
        public FCSMode initialFCSMode = FCSMode.Manual;

        private GameObject spawnedShip;

        public GameObject SpawnedShip => spawnedShip;
        public Teams PlayerTeam => playerTeam;
        public Teams EnemyTeam => playerTeam == Teams.TeamA ? Teams.TeamB : Teams.TeamA;
        public ShipMountSystem MountSystem =>
            spawnedShip != null ? spawnedShip.GetComponent<ShipMountSystem>() : null;

        public bool HasShipSpawned() { return spawnedShip != null; }

        private void Start() { SpawnShip(); }

        private void SpawnShip() {
            if (shipDefinition == null) {
                Debug.LogError("ShipSpawner: no ship definition assigned.", this);

                return;
            }

            if (shipDefinition.Prefab == null) {
                Debug.LogError($"ShipSpawner: ship definition '{shipDefinition.DisplayName}' has no prefab.", this);

                return;
            }

            Vector3 position = spawnPoint != null ? spawnPoint.position : transform.position;
            Quaternion rotation = spawnPoint != null ? spawnPoint.rotation : Quaternion.identity;

            spawnedShip = SpawnConfiguredShip(shipDefinition, position, rotation, playerTeam);

            if (spawnedShip != null && cameraController != null) {
                cameraController.SetPlayerShip(spawnedShip.transform);
            }

            if (spawnedShip != null && fogOfWarView != null) {
                fogOfWarView.SetLocalPlayer(spawnedShip.GetComponent<ShipEntity>());
            }
        }

        /// <summary>
        /// Spawns a fitted, damageable ship that ignores the player's input. Movement, gunnery
        /// and aimlines are switched off so the hull sits still as a target.
        /// </summary>
        public GameObject SpawnPracticeShip(ShipDefinition targetDefinition, Vector3 position, Quaternion rotation, Teams team) {
            GameObject ship = SpawnConfiguredShip(targetDefinition, position, rotation, team);

            if (ship == null) {
                return null;
            }

            ShipEntity entity = ship.GetComponent<ShipEntity>();

            if (entity != null) {
                entity.SetPlayerControlled(false);
            }

            ShipAimlines aimlines = ship.GetComponent<ShipAimlines>();

            if (aimlines != null) {
                aimlines.enabled = false;
            }

            ShipFireControl fireControl = ship.GetComponent<ShipFireControl>();

            if (fireControl != null) {
                fireControl.enabled = false;
            }

            return ship;
        }

        private GameObject SpawnConfiguredShip(ShipDefinition definition, Vector3 position, Quaternion rotation, Teams team) {
            if (definition == null) {
                Debug.LogError("ShipSpawner: cannot spawn a ship with a null definition.", this);

                return null;
            }

            if (definition.Prefab == null) {
                Debug.LogError($"ShipSpawner: ship definition '{definition.DisplayName}' has no prefab.", this);

                return null;
            }

            GameObject ship = Instantiate(definition.Prefab, position, rotation);
            ship.name = definition.Prefab.name;

            ShipEntity entity = ship.GetComponent<ShipEntity>();

            if (entity == null) {
                Debug.LogError(
                    $"ShipSpawner: prefab '{ship.name}' has no ShipEntity, it will not move or receive health damage.",
                    this);
            }
            else {
                entity.ApplyDefinition(definition);
                entity.SetTeam(team);
            }

            ShipMountSystem mountSystem = ship.GetComponent<ShipMountSystem>();

            if (mountSystem == null) {
                Debug.LogError(
                    $"ShipSpawner: prefab '{ship.name}' has no ShipMountSystem, no equipment will be fitted.", this);
            }
            else {
                mountSystem.Build(definition, ShipLoadout.CreateStock(definition));

                TurretController[] turrets = ship.GetComponentsInChildren<TurretController>();

                for (int i = 0; i < turrets.Length; i++) {
                    turrets[i].SetFCSMode(initialFCSMode);
                }
            }

            return ship;
        }
    }
}