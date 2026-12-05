using NavalMOBA.Common.Enums;
using UnityEngine;

namespace NavalMOBA.Common.Vision
{
    /// <summary>
    /// Something that reveals a circle around itself for its whole team. Ships and airborne
    /// aircraft today. Spotter skill, weather and radio-relayed ally reports will modify the
    /// radius or the sharing rules later, not this contract.
    /// </summary>
    public interface IVisionSource
    {
        Teams Team { get; }
        Vector3 VisionPosition { get; }
        float VisionRadiusMeters { get; }

        /// <summary>False while the source cannot see, for example a sunk hull or an aircraft still on the catapult.</summary>
        bool ProvidesVision { get; }
    }
}
