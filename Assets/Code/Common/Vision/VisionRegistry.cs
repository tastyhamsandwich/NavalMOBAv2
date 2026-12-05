using System.Collections.Generic;
using NavalMOBA.Common.Enums;
using UnityEngine;

namespace NavalMOBA.Common.Vision
{
    /// <summary>
    /// Every live vision source and target in the match, plus the visibility rule itself.
    ///
    /// The rule lives here and not in the fog renderer because it is gameplay, not
    /// presentation. Once networking lands the server runs this same query per player to
    /// decide which entities get replicated to whom. The client fog only draws the result.
    ///
    /// Queries are evaluated on demand. With two teams of a dozen ships and a few aircraft
    /// each, a full target-by-source sweep is a few hundred distance checks, which is cheaper
    /// than keeping a cache coherent.
    /// </summary>
    public static class VisionRegistry
    {
        private static readonly List<IVisionSource> sources = new List<IVisionSource>();
        private static readonly List<IVisionTarget> targets = new List<IVisionTarget>();

        public static IReadOnlyList<IVisionSource> Sources => sources;
        public static IReadOnlyList<IVisionTarget> Targets => targets;

        // Statics survive Play Mode entry when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() {
            sources.Clear();
            targets.Clear();
        }

        public static void RegisterSource(IVisionSource source) {
            if (source != null && !sources.Contains(source)) {
                sources.Add(source);
            }
        }

        public static void UnregisterSource(IVisionSource source) { sources.Remove(source); }

        public static void RegisterTarget(IVisionTarget target) {
            if (target != null && !targets.Contains(target)) {
                targets.Add(target);
            }
        }

        public static void UnregisterTarget(IVisionTarget target) { targets.Remove(target); }

        /// <summary>A team always sees its own units. Anything else must sit inside one of that team's vision circles.</summary>
        public static bool IsVisibleTo(IVisionTarget target, Teams viewerTeam) {
            if (target == null) {
                return false;
            }

            return target.Team == viewerTeam || IsPointVisibleTo(target.VisionPosition, viewerTeam);
        }

        public static bool IsPointVisibleTo(Vector3 worldPosition, Teams viewerTeam) {
            for (int i = 0; i < sources.Count; i++) {
                IVisionSource source = sources[i];

                if (source.Team == viewerTeam && source.ProvidesVision && IsInside(source, worldPosition)) {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Horizontal distance only. An aircraft at 500m altitude spots the same patch of sea
        /// as one at 50m. Altitude-scaled spotting can be layered on later through the radius.
        /// </summary>
        public static bool IsInside(IVisionSource source, Vector3 worldPosition) {
            Vector3 origin = source.VisionPosition;
            float dx = worldPosition.x - origin.x;
            float dz = worldPosition.z - origin.z;
            float radius = source.VisionRadiusMeters;

            return dx * dx + dz * dz <= radius * radius;
        }

        /// <summary>Fills the caller's list with the sources that currently give the team vision. No allocation.</summary>
        public static void GetActiveSources(Teams team, List<IVisionSource> results) {
            results.Clear();

            for (int i = 0; i < sources.Count; i++) {
                IVisionSource source = sources[i];

                if (source.Team == team && source.ProvidesVision && source.VisionRadiusMeters > 0f) {
                    results.Add(source);
                }
            }
        }
    }
}
