using NavalMOBA.Common.Enums;
using UnityEngine;

namespace NavalMOBA.Common
{
    /// <summary>
    /// Tags a ship hitbox with the armor zone it represents. Shell impacts read this off the
    /// collider they struck, so zone classification is authored rather than guessed from the
    /// surface normal. Every collider under a ship's damage receiver needs one.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class ArmorZoneCollider : MonoBehaviour
    {
        [SerializeField] private ArmorZone zone = ArmorZone.Belt;

        public ArmorZone Zone => zone;
    }
}
