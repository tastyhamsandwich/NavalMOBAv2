using NavalMOBA.Common.Enums;
using UnityEngine;

namespace NavalMOBA.Client.Controllers
{
    /// <summary>A shell impact that has been resolved and applied to a ship.</summary>
    public readonly struct ShipDamageEvent
    {
        public readonly ShipEntity Ship;
        public readonly Vector3 WorldPoint;
        public readonly float Damage;
        public readonly ArmorZone Zone;

        public ShipDamageEvent(ShipEntity ship, Vector3 worldPoint, float damage, ArmorZone zone) {
            Ship = ship;
            WorldPoint = worldPoint;
            Damage = damage;
            Zone = zone;
        }
    }
}
