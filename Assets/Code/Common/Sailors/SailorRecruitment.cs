using System;
using System.Collections.Generic;
using NavalMOBA.Common.Enums;

namespace NavalMOBA.Common
{
    public static class SailorRecruitment
    {
        public static bool TryRoll(NationSailorProfile profile, Random random, out Sailor sailor,
            out string error) {
            sailor = null;
            error = null;

            if (profile == null) {
                error = "A nation sailor profile is required.";

                return false;
            }

            if (random == null) {
                error = "A random number generator is required.";

                return false;
            }

            int statCount = Enum.GetValues(typeof(SailorStats)).Length;
            var stats = new float[statCount];
            var growth = new float[statCount];

            for (int i = 0; i < statCount; i++) {
                SailorStats stat = (SailorStats)i;

                if (!profile.TryGetRange(stat, out SailorStatRange range)) {
                    error = $"Profile '{profile.name}' has no starting range for {stat}.";

                    return false;
                }

                if (range.MinimumStartingValue < 0 || range.MaximumStartingValue > 100
                                                   || range.MaximumStartingValue < range.MinimumStartingValue) {
                    error = $"Profile '{profile.name}' has an invalid starting stat range for {stat}.";

                    return false;
                }

                int growthCap = stat == SailorStats.Operations ? 15 : 12;

                if (range.MaximumStartingGrowth > growthCap
                    || range.MaximumStartingGrowth <
                    range.MinimumStartingGrowth) {
                    error = $"Profile '{profile.name}' has an invalid starting growth range for {stat}.";

                    return false;
                }

                stats[i] = NextInclusive(random, range.MinimumStartingValue, range.MaximumStartingValue);
                growth[i] = NextInclusive(random, range.MinimumStartingGrowth, range.MaximumStartingGrowth);
            }

            sailor = Sailor.Create(profile.Nation, stats, growth, profile.StartingSkills);

            return true;
        }

        private static int NextInclusive(Random random, int minimum, int maximum) {
            return random.Next(minimum, maximum + 1);
        }
    }
}