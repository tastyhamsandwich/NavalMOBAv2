using System;
using System.Collections.Generic;
using UnityEngine;
using NavalMOBA.Common.Enums;
using NavalMOBA.Common.SODefs;

namespace NavalMOBA.Common
{
    [Serializable]
    public sealed class Sailor
    {
        [SerializeField] private string id;
        [SerializeField] private Nation nation;
        [SerializeField] private SailorRole role = SailorRole.Unspecialized;
        [SerializeField] private int level = 1;
        [SerializeField] private int experience;
        [SerializeField] private float[] stats;
        [SerializeField] private float[] growth;
        [SerializeField] private List<SailorSkills> skills = new List<SailorSkills>();
        [SerializeField] private List<string> unlockedSpecializations = new List<string>();
        [SerializeField] private int rookies = 100;
        [SerializeField] private int experienced;
        [SerializeField] private int veterans;

        public string Id => id;
        public Nation Nation => nation;
        public SailorRole Role => role;
        public int Level => level;
        public int Experience => experience;
        public int CrewStrength => rookies + experienced + veterans;
        public int Rookies => rookies;
        public int Experienced => experienced;
        public int Veterans => veterans;
        public IReadOnlyList<SailorSkills> Skills => skills;
        public IReadOnlyList<string> UnlockedSpecializations => unlockedSpecializations;

        public float GetStat(SailorStats stat) => GetValue(stats, stat);
        public float GetGrowth(SailorStats stat) => GetValue(growth, stat);

        public float GetEffectiveStat(SailorStats stat, float experiencedBonus, float veteranBonus) {
            if (CrewStrength == 0) {
                return 0f;
            }

            float _strengthScale = CrewStrength / 100f;

            float _veterancyScale = 1f
                                   + experienced / (float)CrewStrength * experiencedBonus
                                   + veterans / (float)CrewStrength * veteranBonus;

            return GetStat(stat) * _strengthScale * _veterancyScale;
        }

        public bool HasSkill(SailorSkills skill) => skills.Contains(skill);

        public bool CanFillRole(SailorRole requiredRole) {
            return requiredRole != SailorRole.Unspecialized
                   && (role == SailorRole.Unspecialized || role == requiredRole);
        }

        public bool ContainsSpecialization(string specializationId) {
            return !string.IsNullOrEmpty(specializationId) && unlockedSpecializations.Contains(specializationId);
        }

        public bool AwardExperience(int amount, int experiencePerLevel) {
            if (amount < 0 || experiencePerLevel <= 0) {
                return false;
            }

            experience += amount;

            while (experience >= experiencePerLevel) {
                experience -= experiencePerLevel;
                level++;

                for (int _i = 0; _i < stats.Length; _i++) {
                    stats[_i] = Mathf.Max(0f, stats[_i] + growth[_i]);
                }
            }

            return true;
        }

        public bool ReplaceMissingCrew(int count) {
            if (count <= 0 || CrewStrength + count > 100) {
                return false;
            }

            rookies += count;

            return true;
        }

        public bool PromoteRookies(float chance, System.Random random) {
            if (rookies <= 0 || random == null || random.NextDouble() >= Mathf.Clamp01(chance)) {
                return false;
            }

            rookies--;
            experienced++;

            return true;
        }

        public bool AttemptVeteranTraining(float successChance, System.Random random) {
            if (experienced < 10 || random == null) {
                return false;
            }

            experienced -= 10;

            if (random.NextDouble() < Mathf.Clamp01(successChance)) {
                veterans += 10;

                return true;
            }

            return false;
        }

        public bool ApplySpecialization(SpecializationNode node) {
            if (node == null || string.IsNullOrWhiteSpace(node.Id) || ContainsSpecialization(node.Id)) {
                return false;
            }

            bool _choosingInitialRole = role == SailorRole.Unspecialized;

            if ((!_choosingInitialRole && node.Branch != (SailorSpecializationBranch)role)
                || (_choosingInitialRole && level < 10) || level < node.RequiredLevel
                || !string.IsNullOrEmpty(node.PrerequisiteId) && !ContainsSpecialization(node.PrerequisiteId)) {
                return false;
            }

            foreach (SailorStatModifier _modifier in node.GrowthModifiers) {
                int _index = (int)_modifier.Stat;

                if (_index >= 0 && _index < growth.Length) {
                    growth[_index] += _modifier.Amount;
                }
            }

            foreach (SailorSkills _skill in node.SkillsToRemove) {
                skills.Remove(_skill);
            }

            foreach (SailorSkills _skill in node.SkillsToGrant) {
                if (!skills.Contains(_skill)) {
                    skills.Add(_skill);
                }
            }

            unlockedSpecializations.Add(node.Id);

            if (_choosingInitialRole) {
                role = (SailorRole)node.Branch;
            }

            return true;
        }

        public bool SetCrewComposition(int rookieCount, int experiencedCount, int veteranCount) {
            if (rookieCount < 0 || experiencedCount < 0 || veteranCount < 0
                || rookieCount + experiencedCount + veteranCount > 100) {
                return false;
            }

            rookies = rookieCount;
            experienced = experiencedCount;
            veterans = veteranCount;

            return true;
        }

        internal static Sailor Create(Nation nation, float[] startingStats, float[] startingGrowth,
            IReadOnlyList<SailorSkills> startingSkills) {
            var _sailor = new Sailor
            {
                id = Guid.NewGuid().ToString("N"),
                nation = nation,
                role = SailorRole.Unspecialized,
                stats = (float[])startingStats.Clone(),
                growth = (float[])startingGrowth.Clone()
            };

            if (startingSkills != null) {
                _sailor.skills.AddRange(startingSkills);
            }

            return _sailor;
        }

        private static float GetValue(float[] values, SailorStats stat) {
            int _index = (int)stat;

            return values != null && _index >= 0 && _index < values.Length ? values[_index] : 0f;
        }
    }
}