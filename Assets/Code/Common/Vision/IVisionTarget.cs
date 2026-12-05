using NavalMOBA.Common.Enums;
using UnityEngine;

namespace NavalMOBA.Common.Vision
{
    /// <summary>
    /// Anything that can be spotted: ships, airborne aircraft, and later torpedoes and smoke.
    /// Visibility is binary and resolved against the horizontal position only.
    /// </summary>
    public interface IVisionTarget
    {
        Teams Team { get; }
        Vector3 VisionPosition { get; }
    }
}
