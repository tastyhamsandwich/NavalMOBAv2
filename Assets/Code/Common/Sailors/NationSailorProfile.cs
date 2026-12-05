using System;
using System.Collections.Generic;
using UnityEngine;
using NavalMOBA.Common.Enums;
using NavalMOBA.Common.SODefs;

namespace NavalMOBA.Common
{
    [Serializable]
    public sealed class SailorStatRange
    {
        [SerializeField] private SailorStats stat;
        [SerializeField, Min(0)] private int minimumStartingValue;
        [SerializeField, Min(0)] private int maximumStartingValue = 100;
        [SerializeField] private int minimumStartingGrowth;
        [SerializeField] private int maximumStartingGrowth = 12;

        public SailorStats Stat => stat;
        public int MinimumStartingValue => minimumStartingValue;
        public int MaximumStartingValue => maximumStartingValue;
        public int MinimumStartingGrowth => minimumStartingGrowth;
        public int MaximumStartingGrowth => maximumStartingGrowth;
    }

    [CreateAssetMenu(menuName = "Naval MOBA/Sailors/Nation Sailor Profile", fileName = "NationSailorProfile")]
    public sealed class NationSailorProfile : ScriptableObject
    {
        [SerializeField] private Nation nation;
        [SerializeField, Min(0)] private int recruitmentCost;
        [SerializeField] private List<SailorStatRange> startingStatRanges = new List<SailorStatRange>();
        [SerializeField] private List<SailorSkills> startingSkills = new List<SailorSkills>();
        [SerializeField, Min(0)] private float experiencedStatBonus;
        [SerializeField, Min(0)] private float veteranStatBonus;

        public Nation Nation => nation;
        public int RecruitmentCost => recruitmentCost;
        public float ExperiencedStatBonus => experiencedStatBonus;
        public float VeteranStatBonus => veteranStatBonus;

        public IReadOnlyList<SailorSkills> StartingSkills => startingSkills;

        public bool TryGetRange(SailorStats stat, out SailorStatRange range) {
            for (int i = 0; i < startingStatRanges.Count; i++) {
                if (startingStatRanges[i] != null && startingStatRanges[i].Stat == stat) {
                    range = startingStatRanges[i];

                    return true;
                }
            }

            range = null;

            return false;
        }

        private void OnValidate() {
            var seen = new HashSet<SailorStats>();

            for (int i = 0; i < startingStatRanges.Count; i++) {
                SailorStatRange range = startingStatRanges[i];

                if (range == null) {
                    continue;
                }

                if (range.MaximumStartingValue < range.MinimumStartingValue) {
                    Debug.LogWarning($"{name}: maximum starting value is below its minimum for {range.Stat}.", this);
                }

                int maximumGrowth = range.Stat == SailorStats.Operations ? 15 : 12;

                if (range.MaximumStartingGrowth > maximumGrowth) {
                    Debug.LogWarning(
                        $"{name}: {range.Stat} starting growth exceeds the design maximum of +{maximumGrowth}.", this);
                }

                if (!seen.Add(range.Stat)) {
                    Debug.LogWarning($"{name}: duplicate starting range for {range.Stat}.", this);
                }
            }
        }
    }
}