using System.Collections.Generic;
using NavalMOBA.Common.Enums;
using NavalMOBA.Common.SODefs;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NavalMOBA.Client.Loadout
{
    /// <summary>
    /// Debug hotkeys for the Ocean scene. F6 spawns an enemy target ahead, Ctrl-F6 spawns one
    /// at a multiple of the normal distance so it starts outside vision, F8 spawns a
    /// stationary allied ship astern to test shared team vision, F7 clears all.
    /// </summary>
    public sealed class TargetPracticeSpawner : MonoBehaviour
    {
        [SerializeField] private ShipSpawner playerShipSpawner;
        [SerializeField] private ShipDefinition[] targetDefinitions;
        [SerializeField, Min(50f)] private float spawnDistanceMeters = 600f;
        [SerializeField, Min(50f)] private float targetSpacingMeters = 180f;
        [Tooltip("Ctrl-F6 spawns enemies at this multiple of the normal spawn distance, so they start outside vision.")]
        [SerializeField, Min(1f)] private float farSpawnDistanceMultiplier = 2f;

        private readonly List<GameObject> spawnedTargets = new List<GameObject>();
        private int nextDefinitionIndex;
        private int enemyCount;
        private int allyCount;

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.f6Key.wasPressedThisFrame)
            {
                bool _isFar = keyboard.ctrlKey.isPressed;
                SpawnNextTarget(false, _isFar ? farSpawnDistanceMultiplier : 1f);
            }

            if (keyboard.f8Key.wasPressedThisFrame)
            {
                SpawnNextTarget(true, 1f);
            }

            if (keyboard.f7Key.wasPressedThisFrame)
            {
                ClearTargets();
            }
        }

        private void SpawnNextTarget(bool allied, float distanceMultiplier)
        {
            if (playerShipSpawner == null || !playerShipSpawner.HasShipSpawned())
            {
                Debug.LogWarning("Target practice: the player ship has not spawned yet.", this);
                return;
            }

            if (targetDefinitions == null || targetDefinitions.Length == 0)
            {
                Debug.LogWarning("Target practice: assign at least one target ship definition.", this);
                return;
            }

            Transform player = playerShipSpawner.SpawnedShip.transform;
            Vector3 forward = Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            // Enemies fan out ahead facing the player. Allies fan out astern on the player's heading.
            int lane = GetLane(allied ? allyCount : enemyCount);
            float distance = spawnDistanceMeters * distanceMultiplier;
            float along = allied ? -distance : distance;
            Vector3 position = player.position + forward * along + right * (lane * targetSpacingMeters);
            position.y = 0f;

            Quaternion rotation;
            if (allied)
            {
                rotation = Quaternion.LookRotation(forward, Vector3.up);
            }
            else
            {
                Vector3 directionToPlayer = player.position - position;
                directionToPlayer.y = 0f;
                rotation = Quaternion.LookRotation(directionToPlayer.normalized, Vector3.up);
            }

            Teams team = allied ? playerShipSpawner.PlayerTeam : playerShipSpawner.EnemyTeam;
            ShipDefinition definition = targetDefinitions[nextDefinitionIndex % targetDefinitions.Length];
            nextDefinitionIndex++;
            GameObject target = playerShipSpawner.SpawnPracticeShip(definition, position, rotation, team);
            if (target == null)
            {
                return;
            }

            if (allied)
            {
                allyCount++;
            }
            else
            {
                enemyCount++;
            }

            spawnedTargets.Add(target);
            Debug.Log($"Target practice: spawned {(allied ? "allied" : "enemy")} {definition.DisplayName} at {distance:0} m. F6 enemy, Ctrl-F6 distant enemy, F8 ally, F7 clears.", target);
        }

        private void ClearTargets()
        {
            for (int i = 0; i < spawnedTargets.Count; i++)
            {
                if (spawnedTargets[i] != null)
                {
                    Destroy(spawnedTargets[i]);
                }
            }

            spawnedTargets.Clear();
            enemyCount = 0;
            allyCount = 0;
            Debug.Log("Target practice: cleared spawned targets.", this);
        }

        private static int GetLane(int targetIndex)
        {
            if (targetIndex == 0)
            {
                return 0;
            }

            int offset = (targetIndex + 1) / 2;
            return targetIndex % 2 == 1 ? offset : -offset;
        }
    }
}
