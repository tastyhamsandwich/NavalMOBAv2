using System;
using System.Collections.Generic;
using NavalMOBA.Common;
using NavalMOBA.Common.SODefs;
using UnityEditor;
using UnityEngine;
using NavalMOBA.Common.Enums;

namespace NavalMOBA.Editor
{
    public sealed class SailorSpecializationTreeWindow : EditorWindow
    {
        private const string DefaultFolder = "Assets/Content/Sailors/Specializations";
        private static readonly Vector2 NodeSize = new Vector2(190f, 92f);
        [SerializeField] private SailorSpecializationTree selectedTree;
        private string selectedNodeId;
        private string connectionStartId;
        private Vector2 scrollPosition;
        private Vector2 inspectorScrollPosition;
        private Vector2 dragOffset;
        private bool isDraggingNode;
        private bool isPanning;
        private EditorMode editorMode;
        private Nation profileNation;

        private enum EditorMode
        {
            Select,
            Connect,
            Delete
        }

        [MenuItem("Naval MOBA/Sailors/Specialization Tree Authoring")]
        private static void Open() { GetWindow<SailorSpecializationTreeWindow>("Sailor Trees"); }

        private void OnEnable() {
            if (selectedTree != null) {
                return;
            }

            selectedTree = Selection.activeObject as SailorSpecializationTree;

            if (selectedTree != null) {
                return;
            }

            string[] treeGuids = AssetDatabase.FindAssets("t:SailorSpecializationTree");

            if (treeGuids.Length > 0) {
                string treePath = AssetDatabase.GUIDToAssetPath(treeGuids[0]);
                selectedTree = AssetDatabase.LoadAssetAtPath<SailorSpecializationTree>(treePath);
            }
        }

        private void OnGUI() {
            DrawToolbar();

            if (selectedTree == null) {
                EditorGUILayout.HelpBox("Select a nation tree or create the missing nation trees.", MessageType.Info);

                return;
            }

            float inspectorWidth = Mathf.Min(Mathf.Clamp(position.width * 0.34f, 310f, 460f),
                position.width * 0.55f);

            float contentTop = EditorGUIUtility.singleLineHeight + 8f;
            float contentHeight = Mathf.Max(0f, position.height - contentTop);
            float canvasWidth = Mathf.Max(0f, position.width - inspectorWidth);
            Rect canvasRect = new Rect(0f, contentTop, canvasWidth, contentHeight);
            Rect inspectorRect = new Rect(canvasWidth, contentTop, inspectorWidth, contentHeight);

            DrawGraph(canvasRect);
            DrawInspector(inspectorRect);
        }

        private void DrawToolbar() {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            SailorSpecializationTree newTree = (SailorSpecializationTree)EditorGUILayout.ObjectField(
                selectedTree, typeof(SailorSpecializationTree), false, GUILayout.Width(250f));

            if (newTree != selectedTree) {
                selectedTree = newTree;
                selectedNodeId = null;
                connectionStartId = null;
            }

            profileNation = (Nation)EditorGUILayout.EnumPopup(profileNation, EditorStyles.toolbarPopup,
                GUILayout.Width(100f));

            if (GUILayout.Button("Create Missing Nation Trees", EditorStyles.toolbarButton)) {
                CreateMissingTrees();
            }

            GUILayout.Space(6f);
            DrawModeButton("Select", EditorMode.Select);
            DrawModeButton("Connect", EditorMode.Connect);
            DrawModeButton("Delete", EditorMode.Delete);
            GUILayout.FlexibleSpace();

            if (selectedTree != null) {
                if (GUILayout.Button("Create Profile", EditorStyles.toolbarButton)) {
                    CreateProfile();
                }

                if (GUILayout.Button("Add Node", EditorStyles.toolbarButton)) {
                    CreateNode();
                }

                if (GUILayout.Button("Auto Layout", EditorStyles.toolbarButton)) {
                    AutoLayoutNodes();
                }

                if (GUILayout.Button("Validate", EditorStyles.toolbarButton)) {
                    ShowTreeValidation();
                }
            }

            EditorGUILayout.EndHorizontal();
        }

        private void DrawModeButton(string label, EditorMode mode) {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = editorMode == mode ? new Color(0.55f, 0.8f, 1f) : Color.white;

            if (GUILayout.Button(label, EditorStyles.toolbarButton, GUILayout.Width(62f))) {
                editorMode = mode;
                connectionStartId = null;
                isDraggingNode = false;
            }

            GUI.backgroundColor = previous;
        }

        private void DrawGraph(Rect graphRect) {
            HandleCanvasEvents(graphRect);
            GUI.BeginGroup(graphRect, GUI.skin.box);
            Vector2 contentSize = GetGraphContentSize();
            Rect viewport = new Rect(0f, 0f, graphRect.width, graphRect.height);
            Rect content = new Rect(0f, 0f, contentSize.x, contentSize.y);
            scrollPosition = GUI.BeginScrollView(viewport, scrollPosition, content);
            DrawGrid(contentSize);
            DrawConnections();
            DrawNodes();
            GUI.EndScrollView();
            GUI.EndGroup();
        }

        private Vector2 GetGraphContentSize() {
            float width = 1200f;
            float height = 900f;
            IReadOnlyList<SpecializationNode> nodes = selectedTree.Nodes;

            for (int i = 0; i < nodes.Count; i++) {
                Vector2 position = nodes[i].EditorPosition;
                width = Mathf.Max(width, position.x + NodeSize.x + 180f);
                height = Mathf.Max(height, position.y + NodeSize.y + 180f);
            }

            return new Vector2(width, height);
        }

        private static void DrawGrid(Vector2 size) {
            Handles.BeginGUI();
            Color previous = Handles.color;
            Handles.color = new Color(0.5f, 0.6f, 0.7f, 0.14f);
            const float spacing = 40f;

            for (float x = 0f; x < size.x; x += spacing) {
                Handles.DrawLine(new Vector3(x, 0f), new Vector3(x, size.y));
            }

            for (float y = 0f; y < size.y; y += spacing) {
                Handles.DrawLine(new Vector3(0f, y), new Vector3(size.x, y));
            }

            Handles.color = previous;
            Handles.EndGUI();
        }

        private void DrawConnections() {
            Handles.BeginGUI();
            Color previous = Handles.color;
            IReadOnlyList<SpecializationNode> nodes = selectedTree.Nodes;

            for (int i = 0; i < nodes.Count; i++) {
                SpecializationNode child = nodes[i];
                SpecializationNode parent = selectedTree.FindNode(child.PrerequisiteId);

                if (parent == null) {
                    continue;
                }

                Vector2 start = parent.EditorPosition + new Vector2(NodeSize.x, NodeSize.y * 0.5f);
                Vector2 end = child.EditorPosition + new Vector2(0f, NodeSize.y * 0.5f);

                Handles.DrawBezier(start, end, start + Vector2.right * 55f, end + Vector2.left * 55f,
                    new Color(0.72f, 0.82f, 0.94f), null, 3f);

                Vector2 direction = (end - start).normalized;
                Vector3 arrowBase = end - direction * 10f;
                Vector3 arrowLeft = Quaternion.Euler(0f, 0f, 28f) * (Vector3)direction * 9f;
                Vector3 arrowRight = Quaternion.Euler(0f, 0f, -28f) * (Vector3)direction * 9f;
                Handles.DrawLine(arrowBase, arrowBase + arrowLeft);
                Handles.DrawLine(arrowBase, arrowBase + arrowRight);
            }

            Handles.color = previous;
            Handles.EndGUI();
        }

        private void DrawNodes() {
            IReadOnlyList<SpecializationNode> nodes = selectedTree.Nodes;

            for (int i = 0; i < nodes.Count; i++) {
                SpecializationNode node = nodes[i];
                Rect rect = new Rect(node.EditorPosition, NodeSize);
                bool isSelected = node.Id == selectedNodeId;
                Color previous = GUI.color;
                GUI.color = isSelected ? new Color(1f, 0.83f, 0.34f) : BranchColor(node.Branch);
                GUI.Box(rect, GUIContent.none, EditorStyles.helpBox);
                GUI.color = previous;

                GUI.Label(new Rect(rect.x + 9f, rect.y + 7f, rect.width - 18f, 24f),
                    string.IsNullOrEmpty(node.DisplayName) ? "Unnamed Specialization" : node.DisplayName,
                    EditorStyles.boldLabel);

                GUI.Label(new Rect(rect.x + 9f, rect.y + 33f, rect.width - 18f, 18f), node.Branch.ToString(),
                    EditorStyles.miniLabel);

                GUI.Label(new Rect(rect.x + 9f, rect.y + 54f, rect.width - 18f, 18f),
                    $"Level {node.RequiredLevel}", EditorStyles.miniLabel);
            }
        }

        private static Color BranchColor(SailorSpecializationBranch branch) {
            switch (branch) {
                case SailorSpecializationBranch.Bridge: return new Color(0.61f, 0.77f, 0.88f);
                case SailorSpecializationBranch.Armament: return new Color(0.85f, 0.62f, 0.48f);
                default: return new Color(0.62f, 0.78f, 0.61f);
            }
        }

        private void HandleConnectClick(SpecializationNode child) {
            if (connectionStartId == null) {
                connectionStartId = child.Id;

                return;
            }

            if (connectionStartId == child.Id) {
                connectionStartId = null;

                return;
            }

            SpecializationNode parent = selectedTree.FindNode(connectionStartId);

            if (parent == null || parent.Branch != child.Branch) {
                EditorUtility.DisplayDialog("Cannot connect nodes", "Connected nodes must use the same branch.", "OK");
                connectionStartId = null;

                return;
            }

            string ancestorId = parent.Id;

            while (!string.IsNullOrEmpty(ancestorId)) {
                if (ancestorId == child.Id) {
                    EditorUtility.DisplayDialog("Cannot connect nodes", "This link would create a cycle.", "OK");
                    connectionStartId = null;

                    return;
                }

                SpecializationNode ancestor = selectedTree.FindNode(ancestorId);
                ancestorId = ancestor == null ? null : ancestor.PrerequisiteId;
            }

            Undo.RecordObject(selectedTree, "Connect specialization nodes");
            child.SetPrerequisite(parent.Id);
            EditorUtility.SetDirty(selectedTree);
            connectionStartId = null;
        }

        private void HandleCanvasEvents(Rect graphRect) {
            Event current = Event.current;
            bool mouseIsOverGraph = graphRect.Contains(current.mousePosition);
            Vector2 graphContentMousePosition = current.mousePosition - graphRect.position + scrollPosition;

            if (current.type == EventType.MouseDown && current.button == 0 && mouseIsOverGraph) {
                IReadOnlyList<SpecializationNode> nodes = selectedTree.Nodes;

                for (int i = nodes.Count - 1; i >= 0; i--) {
                    SpecializationNode node = nodes[i];
                    Rect nodeRect = new Rect(node.EditorPosition, NodeSize);

                    if (!nodeRect.Contains(graphContentMousePosition)) {
                        continue;
                    }

                    if (editorMode == EditorMode.Connect) {
                        HandleConnectClick(node);
                    }
                    else if (editorMode == EditorMode.Delete) {
                        DeleteNode(node);
                    }
                    else {
                        selectedNodeId = node.Id;
                        Undo.RecordObject(selectedTree, "Move sailor specialization node");
                        isDraggingNode = true;
                        dragOffset = graphContentMousePosition - node.EditorPosition;
                    }

                    current.Use();
                    Repaint();

                    return;
                }

                current.Use();
            }
            else if (current.type == EventType.MouseDrag && current.button == 0 && isDraggingNode) {
                SpecializationNode node = selectedTree.FindNode(selectedNodeId);

                if (node != null) {
                    node.SetEditorPosition(graphContentMousePosition - dragOffset);
                    EditorUtility.SetDirty(selectedTree);
                }

                current.Use();
                Repaint();
            }
            else if (current.type == EventType.MouseUp && current.button == 0 && isDraggingNode) {
                isDraggingNode = false;
                current.Use();
            }
            else if (current.type == EventType.MouseDown && current.button == 2 && mouseIsOverGraph) {
                isPanning = true;
                current.Use();
            }
            else if (current.type == EventType.MouseDrag && isPanning) {
                scrollPosition -= current.delta;
                current.Use();
                Repaint();
            }
            else if (current.type == EventType.MouseUp && current.button == 2) {
                isPanning = false;
                current.Use();
            }
        }

        private void DrawInspector(Rect rect) {
            GUI.Box(rect, GUIContent.none, EditorStyles.helpBox);
            SpecializationNode node = selectedTree.FindNode(selectedNodeId);

            Rect viewport = new Rect(rect.x + 8f, rect.y + 8f, Mathf.Max(0f, rect.width - 16f),
                Mathf.Max(0f, rect.height - 16f));

            if (node == null) {
                EditorGUI.HelpBox(viewport, "Select a node to edit its progression rules.", MessageType.Info);

                return;
            }

            SerializedObject serializedTree = new SerializedObject(selectedTree);
            serializedTree.Update();
            int nodeIndex = FindNodeIndex(node.Id);
            SerializedProperty nodes = serializedTree.FindProperty("nodes");

            if (nodeIndex < 0 || nodeIndex >= nodes.arraySize) {
                EditorGUI.HelpBox(viewport, "The selected node could not be found in this tree.", MessageType.Error);

                return;
            }

            SerializedProperty nodeProperty = nodes.GetArrayElementAtIndex(nodeIndex);
            float contentWidth = Mathf.Max(0f, viewport.width - 16f);
            float contentHeight = GetInspectorContentHeight(nodeProperty);
            Rect contentRect = new Rect(0f, 0f, contentWidth, contentHeight);
            inspectorScrollPosition = GUI.BeginScrollView(viewport, inspectorScrollPosition, contentRect);
            float y = 4f;

            EditorGUI.LabelField(new Rect(4f, y, contentWidth - 8f, 20f), "Specialization",
                EditorStyles.boldLabel);

            y += 24f;

            DrawEditableId(nodeProperty, nodes, nodeIndex, node.Id, contentWidth, ref y);
            DrawInspectorProperty(nodeProperty, "displayName", "Name", contentWidth, ref y);
            DrawInspectorProperty(nodeProperty, "description", "Description", contentWidth, ref y);
            DrawInspectorProperty(nodeProperty, "branch", "Branch", contentWidth, ref y);
            DrawInspectorProperty(nodeProperty, "requiredLevel", "Required Level", contentWidth, ref y);
            DrawPrerequisite(nodeProperty, nodeIndex, contentWidth, ref y);

            y += 7f;

            EditorGUI.LabelField(new Rect(4f, y, contentWidth - 8f, 20f), "Growth Rate Changes",
                EditorStyles.boldLabel);

            y += 22f;

            float helpHeight = EditorGUIUtility.singleLineHeight * 2f;

            EditorGUI.HelpBox(new Rect(4f, y, contentWidth - 8f, helpHeight),
                "All stats are shown together. Values modify growth added on each level up.", MessageType.None);

            y += helpHeight + 4f;
            DrawGrowthGrid(node, contentWidth, ref y);

            y += 7f;
            DrawInspectorProperty(nodeProperty, "skillsToGrant", "Skills To Grant", contentWidth, ref y);
            DrawInspectorProperty(nodeProperty, "skillsToRemove", "Skills To Remove", contentWidth, ref y);
            y += 6f;

            if (GUI.Button(new Rect(4f, y, contentWidth - 8f, 24f), "Delete Node")) {
                DeleteNode(node);
            }

            bool changed = serializedTree.ApplyModifiedProperties();

            if (changed) {
                EditorUtility.SetDirty(selectedTree);
            }

            GUI.EndScrollView();
        }

        private static void DrawProperty(SerializedProperty parent, string name, string label) {
            SerializedProperty property = parent.FindPropertyRelative(name);

            if (property != null) {
                EditorGUILayout.PropertyField(property, new GUIContent(label), true);
            }
        }

        private void DrawPrerequisite(SerializedProperty nodeProperty, int selectedIndex, float width, ref float y) {
            SerializedProperty prerequisite = nodeProperty.FindPropertyRelative("prerequisiteId");
            IReadOnlyList<SpecializationNode> nodes = selectedTree.Nodes;
            var labels = new List<string> { "None (branch entry)" };
            var ids = new List<string> { string.Empty };

            for (int i = 0; i < nodes.Count; i++) {
                if (i == selectedIndex || nodes[i].Branch != nodes[selectedIndex].Branch) {
                    continue;
                }

                labels.Add(string.IsNullOrEmpty(nodes[i].DisplayName) ? nodes[i].Id : nodes[i].DisplayName);
                ids.Add(nodes[i].Id);
            }

            int current = ids.IndexOf(prerequisite.stringValue);
            Rect fieldRect = new Rect(4f, y, width - 8f, EditorGUIUtility.singleLineHeight);
            int next = EditorGUI.Popup(fieldRect, "Prerequisite", Mathf.Max(0, current), labels.ToArray());

            if (next >= 0 && next < ids.Count && ids[next] != prerequisite.stringValue) {
                prerequisite.stringValue = ids[next];
            }

            y += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
        }

        private void DrawGrowthGrid(SpecializationNode node, float width, ref float y) {
            Array stats = Enum.GetValues(typeof(SailorStats));
            float gap = 8f;
            float columnWidth = (width - 8f - gap) * 0.5f;
            float rowHeight = EditorGUIUtility.singleLineHeight + 2f;

            for (int i = 0; i < stats.Length; i += 2) {
                float left = 4f;
                DrawGrowthField(node, (SailorStats)stats.GetValue(i), new Rect(left, y, columnWidth, rowHeight));

                if (i + 1 < stats.Length) {
                    DrawGrowthField(node, (SailorStats)stats.GetValue(i + 1),
                        new Rect(left + columnWidth + gap, y, columnWidth, rowHeight));
                }

                y += rowHeight;
            }
        }

        private void DrawGrowthField(SpecializationNode node, SailorStats stat, Rect rect) {
            float labelWidth = Mathf.Min(100f, rect.width * 0.58f);
            Rect labelRect = new Rect(rect.x, rect.y, labelWidth, EditorGUIUtility.singleLineHeight);

            Rect valueRect = new Rect(labelRect.xMax + 3f, rect.y,
                Mathf.Max(0f, rect.width - labelWidth - 3f), EditorGUIUtility.singleLineHeight);

            EditorGUI.LabelField(labelRect, stat.ToString());
            float current = node.GetGrowthModifier(stat);
            float next = EditorGUI.FloatField(valueRect, current);

            if (!Mathf.Approximately(current, next)) {
                Undo.RecordObject(selectedTree, "Edit specialization growth modifiers");
                node.SetGrowthModifier(stat, next);
                EditorUtility.SetDirty(selectedTree);
            }
        }

        private static void DrawInspectorProperty(SerializedProperty nodeProperty, string name, string label,
            float width, ref float y) {
            SerializedProperty property = nodeProperty.FindPropertyRelative(name);

            if (property == null) {
                return;
            }

            float height = EditorGUI.GetPropertyHeight(property, new GUIContent(label), true);
            EditorGUI.PropertyField(new Rect(4f, y, width - 8f, height), property, new GUIContent(label), true);
            y += height + EditorGUIUtility.standardVerticalSpacing;
        }

        private void DrawEditableId(SerializedProperty nodeProperty, SerializedProperty nodes, int nodeIndex,
            string currentId, float width, ref float y) {
            Rect fieldRect = new Rect(4f, y, width - 8f, EditorGUIUtility.singleLineHeight);
            EditorGUI.BeginChangeCheck();
            string requestedId = EditorGUI.DelayedTextField(fieldRect, "ID", currentId);

            if (EditorGUI.EndChangeCheck() && requestedId != currentId) {
                requestedId = requestedId?.Trim();

                if (string.IsNullOrEmpty(requestedId)) {
                    EditorUtility.DisplayDialog("Invalid Specialization ID", "ID cannot be empty.", "OK");
                }
                else if (HasDuplicateNodeId(nodes, nodeIndex, requestedId)) {
                    EditorUtility.DisplayDialog("Invalid Specialization ID",
                        $"Another node already uses the ID '{requestedId}'.", "OK");
                }
                else {
                    Undo.RecordObject(selectedTree, "Rename sailor specialization");
                    nodeProperty.FindPropertyRelative("id").stringValue = requestedId;

                    for (int i = 0; i < nodes.arraySize; i++) {
                        SerializedProperty prerequisite = nodes.GetArrayElementAtIndex(i)
                            .FindPropertyRelative("prerequisiteId");

                        if (prerequisite.stringValue == currentId) {
                            prerequisite.stringValue = requestedId;
                        }
                    }

                    selectedNodeId = requestedId;
                }
            }

            y += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
        }

        private static bool HasDuplicateNodeId(SerializedProperty nodes, int currentIndex, string requestedId) {
            for (int i = 0; i < nodes.arraySize; i++) {
                if (i == currentIndex) {
                    continue;
                }

                SerializedProperty id = nodes.GetArrayElementAtIndex(i).FindPropertyRelative("id");

                if (id.stringValue == requestedId) {
                    return true;
                }
            }

            return false;
        }

        private float GetInspectorContentHeight(SerializedProperty nodeProperty) {
            float height = 4f + 24f;
            string[] properties = { "id", "displayName", "description", "branch", "requiredLevel" };

            for (int i = 0; i < properties.Length; i++) {
                height += GetInspectorPropertyHeight(nodeProperty, properties[i]);
            }

            height += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            height += 7f + 22f + EditorGUIUtility.singleLineHeight * 2f + 4f;

            height += Mathf.CeilToInt(Enum.GetValues(typeof(SailorStats)).Length / 2f) *
                      (EditorGUIUtility.singleLineHeight + 2f);

            height += 7f;
            height += GetInspectorPropertyHeight(nodeProperty, "skillsToGrant");
            height += GetInspectorPropertyHeight(nodeProperty, "skillsToRemove");
            height += 6f + 24f + 8f;

            return height;
        }

        private static float GetInspectorPropertyHeight(SerializedProperty nodeProperty, string propertyName) {
            SerializedProperty property = nodeProperty.FindPropertyRelative(propertyName);

            return property == null
                ? 0f
                : EditorGUI.GetPropertyHeight(property, true) + EditorGUIUtility.standardVerticalSpacing;
        }

        private int FindNodeIndex(string id) {
            IReadOnlyList<SpecializationNode> nodes = selectedTree.Nodes;

            for (int i = 0; i < nodes.Count; i++) {
                if (nodes[i].Id == id) {
                    return i;
                }
            }

            return 0;
        }

        private void CreateNode() {
            Undo.RecordObject(selectedTree, "Create sailor specialization node");
            SerializedObject serialized = new SerializedObject(selectedTree);
            serialized.Update();
            SerializedProperty nodes = serialized.FindProperty("nodes");
            nodes.InsertArrayElementAtIndex(nodes.arraySize);
            int index = nodes.arraySize - 1;
            SerializedProperty node = nodes.GetArrayElementAtIndex(index);
            string id = $"specialization_{index + 1}";
            int suffix = index + 1;

            while (selectedTree.FindNode(id) != null) {
                id = $"specialization_{++suffix}";
            }

            node.FindPropertyRelative("id").stringValue = id;
            node.FindPropertyRelative("displayName").stringValue = "New Specialization";
            node.FindPropertyRelative("description").stringValue = string.Empty;

            node.FindPropertyRelative("branch").enumValueIndex = selectedTree.FindNode(selectedNodeId) == null
                ? (int)SailorSpecializationBranch.Bridge
                : (int)selectedTree.FindNode(selectedNodeId).Branch;

            node.FindPropertyRelative("requiredLevel").intValue = 10;
            node.FindPropertyRelative("prerequisiteId").stringValue = string.Empty;
            node.FindPropertyRelative("growthModifiers").arraySize = 0;
            node.FindPropertyRelative("skillsToGrant").arraySize = 0;
            node.FindPropertyRelative("skillsToRemove").arraySize = 0;
            SpecializationNode selected = selectedTree.FindNode(selectedNodeId);

            Vector2 position = selected == null
                ? new Vector2(120f, 120f)
                : selected.EditorPosition + new Vector2(240f, 0f);

            node.FindPropertyRelative("editorPosition").vector2Value = position;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(selectedTree);
            selectedNodeId = id;
        }

        private void DeleteNode(SpecializationNode node) {
            if (!EditorUtility.DisplayDialog("Delete Specialization", $"Delete '{node.DisplayName}' and its links?",
                    "Delete", "Cancel")) {
                return;
            }

            Undo.RecordObject(selectedTree, "Delete sailor specialization node");
            selectedTree.RemoveNode(node.Id);
            selectedNodeId = null;
            connectionStartId = null;
            EditorUtility.SetDirty(selectedTree);
        }

        private void AutoLayoutNodes() {
            Undo.RecordObject(selectedTree, "Auto layout sailor specialization tree");
            IReadOnlyList<SpecializationNode> nodes = selectedTree.Nodes;
            var counts = new Dictionary<string, int>();

            for (int i = 0; i < nodes.Count; i++) {
                SpecializationNode node = nodes[i];
                int depth = GetDepth(node, new HashSet<string>());
                string key = $"{node.Branch}:{depth}";
                counts.TryGetValue(key, out int row);

                node.SetEditorPosition(new Vector2(80f + depth * 245f,
                    70f + (int)node.Branch * 360f + row * 130f));

                counts[key] = row + 1;
            }

            EditorUtility.SetDirty(selectedTree);
        }

        private int GetDepth(SpecializationNode node, HashSet<string> seen) {
            if (node == null || string.IsNullOrEmpty(node.PrerequisiteId) || !seen.Add(node.Id)) {
                return 0;
            }

            return 1 + GetDepth(selectedTree.FindNode(node.PrerequisiteId), seen);
        }

        private void CreateMissingTrees() {
            EnsureFolder(DefaultFolder);
            int created = 0;
            var existingNations = new HashSet<Nation>();
            string[] existingTreeGuids = AssetDatabase.FindAssets("t:SailorSpecializationTree");

            for (int i = 0; i < existingTreeGuids.Length; i++) {
                string existingPath = AssetDatabase.GUIDToAssetPath(existingTreeGuids[i]);

                SailorSpecializationTree existingTree =
                    AssetDatabase.LoadAssetAtPath<SailorSpecializationTree>(existingPath);

                if (existingTree != null) {
                    existingNations.Add(existingTree.Nation);
                }
            }

            foreach (Nation nation in Enum.GetValues(typeof(Nation))) {
                string path = $"{DefaultFolder}/{nation}SailorSpecializationTree.asset";

                if (existingNations.Contains(nation)) {
                    continue;
                }

                SailorSpecializationTree tree = CreateInstance<SailorSpecializationTree>();
                AssetDatabase.CreateAsset(tree, path);
                SerializedObject serialized = new SerializedObject(tree);
                serialized.FindProperty("nation").enumValueIndex = (int)nation;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(tree);
                existingNations.Add(nation);
                created++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ShowNotification(new GUIContent($"Created {created} tree asset(s)."));
        }

        private void ShowTreeValidation() {
            var errors = new List<string>();
            var nodesById = new Dictionary<string, SpecializationNode>();
            IReadOnlyList<SpecializationNode> nodes = selectedTree.Nodes;

            for (int i = 0; i < nodes.Count; i++) {
                SpecializationNode node = nodes[i];

                if (node == null || string.IsNullOrWhiteSpace(node.Id)) {
                    errors.Add($"Node {i + 1} has no ID.");

                    continue;
                }

                if (nodesById.ContainsKey(node.Id)) {
                    errors.Add($"ID '{node.Id}' is used more than once.");
                }
                else {
                    nodesById.Add(node.Id, node);
                }
            }

            foreach (KeyValuePair<string, SpecializationNode> entry in nodesById) {
                SpecializationNode node = entry.Value;

                if (!string.IsNullOrEmpty(node.PrerequisiteId)) {
                    if (!nodesById.TryGetValue(node.PrerequisiteId, out SpecializationNode prerequisite)) {
                        errors.Add($"'{node.Id}' references missing prerequisite '{node.PrerequisiteId}'.");
                    }
                    else if (prerequisite.Branch != node.Branch) {
                        errors.Add($"'{node.Id}' and prerequisite '{node.PrerequisiteId}' use different branches.");
                    }
                }

                var path = new HashSet<string>();
                SpecializationNode cursor = node;

                while (cursor != null && !string.IsNullOrEmpty(cursor.PrerequisiteId)) {
                    if (!path.Add(cursor.Id)) {
                        errors.Add($"Prerequisite cycle detected from '{node.Id}'.");

                        break;
                    }

                    nodesById.TryGetValue(cursor.PrerequisiteId, out cursor);
                }
            }

            if (errors.Count == 0) {
                EditorUtility.DisplayDialog("Tree Validation", "No ID, prerequisite, or cycle issues found.", "OK");
            }
            else {
                EditorUtility.DisplayDialog("Tree Validation", string.Join("\n", errors), "OK");
            }
        }

        private void CreateProfile() {
            EnsureFolder("Assets/Content/Sailors/Profiles");

            string path = EditorUtility.SaveFilePanelInProject("Create Nation Sailor Profile",
                "NationSailorProfile", "asset", "Choose a profile location.", "Assets/Content/Sailors/Profiles");

            if (string.IsNullOrEmpty(path)) {
                return;
            }

            NationSailorProfile profile = CreateInstance<NationSailorProfile>();
            AssetDatabase.CreateAsset(profile, path);
            SerializedObject serialized = new SerializedObject(profile);
            serialized.FindProperty("nation").enumValueIndex = (int)profileNation;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Selection.activeObject = profile;
            EditorGUIUtility.PingObject(profile);
        }

        private static void EnsureFolder(string folder) {
            string[] segments = folder.Split('/');
            string current = segments[0];

            for (int i = 1; i < segments.Length; i++) {
                string next = $"{current}/{segments[i]}";

                if (!AssetDatabase.IsValidFolder(next)) {
                    AssetDatabase.CreateFolder(current, segments[i]);
                }

                current = next;
            }
        }
    }
}