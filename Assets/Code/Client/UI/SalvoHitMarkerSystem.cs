using System.Collections.Generic;
using UnityEngine;

namespace NavalMOBA.Client.UI
{
    public sealed class SalvoHitMarkerSystem : MonoBehaviour
    {
        [SerializeField] private GameObject splashMarkerPrefab;
        [SerializeField] private GameObject hitTargetMarkerPrefab;

        private struct LiveMarkerNode
        {
            public GameObject Instance;
            public Vector3 LocalOffset; // Stored position relative to the TurretPivot's identity matrix
        }

        // Keeps track of the active marker array assigned to each individual turret transform
        private readonly Dictionary<Transform, List<LiveMarkerNode>> turretMarkerMap = 
            new Dictionary<Transform, List<LiveMarkerNode>>();

        public static SalvoHitMarkerSystem Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        /// <summary>
        /// Call this immediately when a turret initiates a brand-new salvo sequence.
        /// Clears out that specific turret's old markers before the new shells fly.
        /// </summary>
        public void ClearPriorSalvoMarkers(Transform turretPivot)
        {
            if (turretPivot == null) return;

            if (turretMarkerMap.TryGetValue(turretPivot, out List<LiveMarkerNode> existingMarkers))
            {
                for (int i = 0; i < existingMarkers.Count; i++)
                {
                    if (existingMarkers[i].Instance != null)
                    {
                        Destroy(existingMarkers[i].Instance);
                    }
                }
                existingMarkers.Clear();
            }
            else
            {
                turretMarkerMap[turretPivot] = new List<LiveMarkerNode>();
            }
        }

        /// <summary>
        /// Registers a shell impact and maps its offset relative to the moving TurretPivot.
        /// </summary>
        public void RegisterImpact(Transform turretPivot, Vector3 worldImpactPoint, bool hitTarget)
        {
            if (turretPivot == null) return;

            GameObject prefabToUse = hitTarget ? hitTargetMarkerPrefab : splashMarkerPrefab;
            if (prefabToUse == null) return;

            GameObject markerObj = Instantiate(prefabToUse);
            markerObj.transform.position = worldImpactPoint;

            // Transform world coordinate placement point into a local offset vector inside the turret's rotation space
            Vector3 localSpaceOffset = turretPivot.InverseTransformPoint(worldImpactPoint);

            // Fetch or create the registration array for this specific weapon mount
            if (!turretMarkerMap.TryGetValue(turretPivot, out List<LiveMarkerNode> markerList))
            {
                markerList = new List<LiveMarkerNode>();
                turretMarkerMap[turretPivot] = markerList;
            }

            markerList.Add(new LiveMarkerNode
            {
                Instance = markerObj,
                LocalOffset = localSpaceOffset
            });
        }

        private void Update()
        {
            // Iterate over all active mounts to translate positions relative to changing yaw angles
            foreach (KeyValuePair<Transform, List<LiveMarkerNode>> entry in turretMarkerMap)
            {
                Transform turretPivot = entry.Key;
                
                // If the tracking turret structure was completely deleted (e.g., ship sunk), clean up the broken markers
                if (turretPivot == null)
                {
                    CleanupBrokenTurretMarkers(entry.Value);
                    continue;
                }

                List<LiveMarkerNode> markers = entry.Value;
                for (int i = 0; i < markers.Count; i++)
                {
                    LiveMarkerNode marker = markers[i];
                    if (marker.Instance == null) continue;

                    // Project the static local vector back out into world space relative to the turned turret
                    Vector3 updatedWorldPos = turretPivot.TransformPoint(marker.LocalOffset);
                    
                    // Clamp height flattening layer directly back down to the target waterline plane (Y = 0)
                    updatedWorldPos.y = marker.Instance.transform.position.y;
                    
                    marker.Instance.transform.position = updatedWorldPos;
                }
            }
        }

        private void CleanupBrokenTurretMarkers(List<LiveMarkerNode> markers)
        {
            for (int i = 0; i < markers.Count; i++)
            {
                if (markers[i].Instance != null)
                {
                    Destroy(markers[i].Instance);
                }
            }
            markers.Clear();
        }
    }
}