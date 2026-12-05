using NavalMOBA.Common.Enums;
using NavalMOBA.Common.SODefs;
using UnityEngine;

namespace NavalMOBA.Common
{
    /// <summary>Implemented by a ship instance that can receive a resolved shell impact.</summary>
    public interface IShipDamageReceiver
    {
        float GetArmorMillimeters(ArmorZone zone);
        float ApplyShellImpact(AmmoDefinition ammo, ArmorZone zone, Vector3 impactPoint, Vector3 incomingVelocity, Vector3 surfaceNormal);
    }
}
