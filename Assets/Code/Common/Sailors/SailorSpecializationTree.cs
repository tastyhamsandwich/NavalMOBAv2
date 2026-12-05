using System;
using System.Collections.Generic;
using UnityEngine;
using NavalMOBA.Common.Enums;
using NavalMOBA.Common.SODefs;

namespace NavalMOBA.Common
{
    [Serializable]
    public sealed class SailorStatModifier
    {
        [SerializeField] private SailorStats stat;
        [SerializeField] private float amount;

        public SailorStatModifier(SailorStats stat, float amount) {
            this.stat = stat;
            this.amount = amount;
        }

        public SailorStats Stat => stat;
        public float Amount => amount;

        public void SetAmount(float value) => amount = value;
    }

    [Serializable]
    public sealed class SpecializationNode
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, TextArea] private string description;
        [SerializeField] private SailorSpecializationBranch branch;
        [SerializeField, Min(1)] private int requiredLevel = 1;
        [SerializeField] private string prerequisiteId;
        [SerializeField] private List<SailorStatModifier> growthModifiers = new List<SailorStatModifier>();
        [SerializeField] private List<SailorSkills> skillsToGrant = new List<SailorSkills>();
        [SerializeField] private List<SailorSkills> skillsToRemove = new List<SailorSkills>();
        [SerializeField] private Vector2 editorPosition;

        public string Id => id;
        public string DisplayName => displayName;
        public string Description => description;
        public SailorSpecializationBranch Branch => branch;
        public int RequiredLevel => requiredLevel;
        public string PrerequisiteId => prerequisiteId;
        public IReadOnlyList<SailorStatModifier> GrowthModifiers => growthModifiers;
        public IReadOnlyList<SailorSkills> SkillsToGrant => skillsToGrant;
        public IReadOnlyList<SailorSkills> SkillsToRemove => skillsToRemove;
        public Vector2 EditorPosition => editorPosition;

        public float GetGrowthModifier(SailorStats stat) {
            for (int i = 0; i < growthModifiers.Count; i++) {
                if (growthModifiers[i] != null && growthModifiers[i].Stat == stat) {
                    return growthModifiers[i].Amount;
                }
            }

            return 0f;
        }

        public void SetGrowthModifier(SailorStats stat, float amount) {
            for (int i = 0; i < growthModifiers.Count; i++) {
                if (growthModifiers[i] != null && growthModifiers[i].Stat == stat) {
                    growthModifiers[i].SetAmount(amount);

                    return;
                }
            }

            if (amount == 0f) {
                return;
            }

            growthModifiers.Add(new SailorStatModifier(stat, amount));
        }

        public void SetEditorPosition(Vector2 position) => editorPosition = position;

        public void SetPrerequisite(string value) => prerequisiteId = value;

        public void SetId(string value) => id = value;

        public void SetDisplayName(string value) => displayName = value;

        public void SetBranch(SailorSpecializationBranch value) => branch = value;

        public void SetRequiredLevel(int value) => requiredLevel = Mathf.Max(1, value);
    }

    [CreateAssetMenu(menuName = "Naval MOBA/Sailors/Specialization Tree", fileName = "SailorSpecializationTree")]
    public sealed class SailorSpecializationTree : ScriptableObject
    {
        [SerializeField] private Nation nation;
        [SerializeField] private List<SpecializationNode> nodes = new List<SpecializationNode>();

        public Nation Nation => nation;
        public IReadOnlyList<SpecializationNode> Nodes => nodes;

        public void RemoveNode(string id) {
            nodes.RemoveAll(node => node == null || node.Id == id);

            for (int i = 0; i < nodes.Count; i++) {
                if (nodes[i].PrerequisiteId == id) {
                    nodes[i].SetPrerequisite(string.Empty);
                }
            }
        }

        public SpecializationNode FindNode(string id) {
            for (int i = 0; i < nodes.Count; i++) {
                if (nodes[i] != null && nodes[i].Id == id) {
                    return nodes[i];
                }
            }

            return null;
        }

        public bool CanChoose(Sailor sailor, string nodeId) {
            if (sailor == null || sailor.Nation != nation) {
                return false;
            }

            SpecializationNode node = FindNode(nodeId);

            bool choosingInitialRole = sailor.Role == SailorRole.Unspecialized;

            return node != null && (choosingInitialRole || node.Branch == (SailorSpecializationBranch)sailor.Role)
                                && (!choosingInitialRole || sailor.Level >= 10)
                                && sailor.Level >= node.RequiredLevel
                                && (string.IsNullOrEmpty(node.PrerequisiteId) ||
                                    sailor.ContainsSpecialization(node.PrerequisiteId))
                                && !sailor.ContainsSpecialization(node.Id);
        }

        public bool TryApply(Sailor sailor, string nodeId) {
            return CanChoose(sailor, nodeId) && sailor.ApplySpecialization(FindNode(nodeId));
        }

        private void OnValidate() {
            var ids = new HashSet<string>();

            for (int i = 0; i < nodes.Count; i++) {
                SpecializationNode node = nodes[i];

                if (node == null || string.IsNullOrWhiteSpace(node.Id)) {
                    continue;
                }

                if (!ids.Add(node.Id)) {
                    Debug.LogWarning($"{name}: duplicate sailor specialization id '{node.Id}'.", this);
                }
            }
        }
    }
}