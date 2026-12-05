using NavalMOBA.Common.Enums;
using UnityEngine;

namespace NavalMOBA.Common.SODefs
{
    /// <summary>
    /// An embarked aircraft type, catapult scout or carrier squadron alike. Only the
    /// shared equipment fields are defined so far; role, speed, sortie endurance,
    /// spotting radius, and ordnance are still unspecified.
    /// </summary>
    [CreateAssetMenu(menuName = "Naval MOBA/Aircraft Definition", fileName = "NewAircraftDefinition")]
    public sealed class AircraftDefinition : EquipmentDefinition
    {
        
        [Header("Aircraft Definition")]
        [SerializeField] AircraftType aircraftType;

        [Header("Aircraft Statistics")]
        [Tooltip("Aircraft durability, in damage points. Average value = 100")]
        [SerializeField] private float damagePoints;
        [Tooltip("Spotting radius while airborne, in metres.")]
        [SerializeField, Min(0f)] private float visionRadius;
        [SerializeField] private float speed;
        [SerializeField] private int aircraftPerFlight = 1;
        [Tooltip("Time aircraft can stay airborne before turning back for refueling, in seconds.")]
        [SerializeField] private int maximumFlightTime = 180;

        public float VisionRadiusMeters => visionRadius;
    }
}
