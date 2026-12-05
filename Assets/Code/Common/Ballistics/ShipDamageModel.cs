using NavalMOBA.Common.SODefs;
using UnityEngine;

namespace NavalMOBA.Common
{
    /// <summary>Deterministic shell-versus-armor damage rules shared by impact resolution.</summary>
    public static class ShipDamageModel
    {
        // Baseline mitigation when a shell fails to penetrate: HE splashes and damages exposed
        // structure more effectively, while AP transfers little useful energy outside the hull.
        public const float HighExplosiveNonPenetratingDamageMultiplier = 0.2f;
        public const float ArmorPiercingNonPenetratingDamageMultiplier = 0.05f;
        public const float ArmorPiercingRicochetAngleDegrees = 70f;

        /// <summary>
        /// Resolves one impact against a single plate. The caller picks the plate from the
        /// armor zone collider that was struck; the surface normal only drives obliquity.
        /// </summary>
        public static float Resolve(
            AmmoDefinition ammo,
            float armorMillimeters,
            Vector3 incomingVelocity,
            Vector3 surfaceNormal)
        {
            if (ammo == null || ammo.MaxDamage <= 0f ||
                (ammo.AmmoType != AmmoType.HighExplosive && ammo.AmmoType != AmmoType.ArmorPiercing) ||
                incomingVelocity.sqrMagnitude <= Mathf.Epsilon ||
                surfaceNormal.sqrMagnitude <= Mathf.Epsilon)
            {
                return 0f;
            }

            float armor = armorMillimeters;
            float angleFromPlateNormal = Vector3.Angle(-incomingVelocity.normalized, surfaceNormal.normalized);
            if (armor > 0f && ammo.AmmoType == AmmoType.ArmorPiercing &&
                angleFromPlateNormal >= ArmorPiercingRicochetAngleDegrees)
            {
                return ammo.MaxDamage * ArmorPiercingNonPenetratingDamageMultiplier;
            }

            float effectiveArmor = Ballistics.EffectiveThicknessMillimeters(armor, angleFromPlateNormal);
            float penetration = Ballistics.PenetrationMillimeters(
                ammo.PenetrationMillimeters,
                ammo.ReferenceVelocityMetersPerSecond,
                incomingVelocity.magnitude);

            if (penetration >= effectiveArmor)
            {
                return ammo.MaxDamage;
            }

            switch (ammo.AmmoType)
            {
                case AmmoType.HighExplosive:
                    return ammo.MaxDamage * HighExplosiveNonPenetratingDamageMultiplier;
                case AmmoType.ArmorPiercing:
                    return ammo.MaxDamage * ArmorPiercingNonPenetratingDamageMultiplier;
                default:
                    return 0f;
            }
        }
    }
}
