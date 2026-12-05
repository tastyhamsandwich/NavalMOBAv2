using System.Collections.Generic;
using NavalMOBA.Common.Enums;

namespace NavalMOBA.Common
{
    public static class SailorStatAggregation
    {
        public static float SumEffectiveStat(IEnumerable<Sailor> sailors, SailorStats stat,
            float experiencedBonus, float veteranBonus) {
            if (sailors == null) {
                return 0f;
            }

            float total = 0f;

            foreach (Sailor sailor in sailors) {
                if (sailor != null) {
                    total += sailor.GetEffectiveStat(stat, experiencedBonus, veteranBonus);
                }
            }

            return total;
        }
    }
}