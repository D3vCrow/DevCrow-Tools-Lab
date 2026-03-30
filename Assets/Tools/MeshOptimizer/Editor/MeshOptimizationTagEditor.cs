using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DevCrow.Tools.MeshOptimizer.Editor
{
    [CustomEditor(typeof(MeshOptimizationTag))]
    public class MeshOptimizationTagEditor : UnityEditor.Editor
    {
        // ── Layout ───────────────────────────────────────────────────────
        private const float RowHeight         = 24f;
        private const float ToggleWidth       = 20f;
        private const float LabelWidth        = 162f;
        private const float ProfileValueWidth = 100f;
        private const float InfoButtonWidth   = 22f;
        private const float AccentBarWidth    = 3f;
        private const float GroupHeaderHeight = 22f;

        // ── Colors ───────────────────────────────────────────────────────

        // Active override row tint
        private static readonly Color OverrideRowTint   = new(0.28f, 0.56f, 1.00f, 0.14f);
        // Zebra stripe for inactive rows (every other one)
        private static readonly Color ZebraRowTint      = new(1.00f, 1.00f, 1.00f, 0.025f);

        // Per-group accent color: bg alpha ~10%, solid for the left bar
        private static readonly (Color accent, Color bg)[] GroupPalette =
        {
            (new Color(0.20f, 0.85f, 0.80f, 1f), new Color(0.20f, 0.85f, 0.80f, 0.10f)), // Object
            (new Color(0.95f, 0.55f, 0.25f, 1f), new Color(0.95f, 0.55f, 0.25f, 0.10f)), // Shadows
            (new Color(0.95f, 0.80f, 0.18f, 1f), new Color(0.95f, 0.80f, 0.18f, 0.09f)), // GI
            (new Color(0.30f, 0.78f, 0.42f, 1f), new Color(0.30f, 0.78f, 0.42f, 0.09f)), // Occlusion
            (new Color(0.22f, 0.72f, 0.95f, 1f), new Color(0.22f, 0.72f, 0.95f, 0.09f)), // Probes
            (new Color(0.72f, 0.38f, 0.92f, 1f), new Color(0.72f, 0.38f, 0.92f, 0.09f)), // Motion
            (new Color(0.62f, 0.62f, 0.62f, 1f), new Color(0.62f, 0.62f, 0.62f, 0.08f)), // Import
        };

        // Fields that need a custom value drawer instead of the default PropertyField
        private static readonly Dictionary<string, System.Action<Rect, SerializedProperty>> CustomDrawers = new()
        {
            ["_layerOverride"] = (rect, prop) =>
                prop.intValue = EditorGUI.LayerField(rect, prop.intValue),
        };

        private static Color ProfileValueColor =>
            EditorGUIUtility.isProSkin ? new Color(0.82f, 0.82f, 0.82f, 1f)
                                       : new Color(0.25f, 0.25f, 0.25f, 1f);

        private static Color WasValueColor =>
            EditorGUIUtility.isProSkin ? new Color(0.65f, 0.65f, 0.65f, 1f)
                                       : new Color(0.38f, 0.38f, 0.38f, 1f);

        // ── State ────────────────────────────────────────────────────────
        private SerializedProperty _profileProp;
        private SerializedProperty _applyToChildrenProp;
        private bool _showOverrides = true;
        private bool _showPreview;
        private Vector2 _previewScroll;
        private int _currentGroupIndex; // increments each DrawGroup call for palette lookup

        private readonly Dictionary<string, bool> _infoExpanded = new();

        private void OnEnable()
        {
            _profileProp         = serializedObject.FindProperty("_profile");
            _applyToChildrenProp = serializedObject.FindProperty("_applyToChildren");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var tag = (MeshOptimizationTag)target;

            // ── Profile + Apply-to-Children ──────────────────────────────
            EditorGUILayout.PropertyField(_profileProp,
                new GUIContent("Optimization Profile"));

            if (_profileProp.objectReferenceValue == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign a Mesh Optimization Profile to configure settings for this object.",
                    MessageType.Warning);
                serializedObject.ApplyModifiedProperties();
                return;
            }

            var profile = (MeshOptimizationProfile)_profileProp.objectReferenceValue;

            EditorGUILayout.Space(2);
            EditorGUILayout.PropertyField(_applyToChildrenProp,
                new GUIContent("Apply to Children",
                    "Applies settings to all child renderers. " +
                    "Children with their own tag+profile are skipped."));

            // Children context info
            if (tag.ApplyToChildren)
            {
                var childRenderers = tag.GetComponentsInChildren<Renderer>(true);
                bool hasSelfRenderer = tag.GetComponent<Renderer>() != null;
                int affectedCount = 0;
                foreach (var r in childRenderers)
                {
                    var cg = r.gameObject;
                    if (cg != tag.gameObject &&
                        cg.TryGetComponent<MeshOptimizationTag>(out var ct) && ct.Profile != null)
                        continue;
                    affectedCount++;
                }

                string msg = hasSelfRenderer
                    ? $"Applies to this object + {affectedCount - 1} child renderer(s). Root overrides propagate to all."
                    : $"No renderer here — applies to {affectedCount} child renderer(s). Overrides on this tag propagate to all.";
                EditorGUILayout.HelpBox(msg, MessageType.Info);
            }

            // ── Per-Object Overrides ──────────────────────────────────────
            EditorGUILayout.Space(6);

            int activeCount = CountActiveOverrides();
            string foldoutLabel = activeCount > 0
                ? $"Per-Object Overrides  ({activeCount} active)"
                : "Per-Object Overrides";

            _showOverrides = EditorGUILayout.BeginFoldoutHeaderGroup(_showOverrides, foldoutLabel);

            if (_showOverrides)
            {
                DrawLegend();
                EditorGUILayout.Space(2);

                _currentGroupIndex = 0;

                DrawGroup("Object", profile, new[]
                {
                    ("_layerOverride", "Layer", LayerMask.LayerToName(profile.Layer)),
                });
                DrawGroup("Shadows", profile, new[]
                {
                    ("_castShadowsOverride",    "Cast Shadows",    profile.CastShadows.ToString()),
                    ("_receiveShadowsOverride",  "Receive Shadows", profile.ReceiveShadows.ToString()),
                });
                DrawGroup("Global Illumination", profile, new[]
                {
                    ("_contributeGIOverride", "Contribute GI", profile.ContributeGI.ToString()),
                    ("_receiveGIOverride",     "Receive GI",    profile.ReceiveGlobalIllumination.ToString()),
                });
                DrawGroup("Occlusion & Batching", profile, new[]
                {
                    ("_staticBatchingOverride",  "Static Batching",  profile.StaticBatching.ToString()),
                    ("_occluderStaticOverride",   "Occluder Static",  profile.OccluderStatic.ToString()),
                    ("_occludeeStaticOverride",   "Occludee Static",  profile.OccludeeStatic.ToString()),
                });
                DrawGroup("Probes", profile, new[]
                {
                    ("_lightProbeUsageOverride",       "Light Probe Usage",       profile.LightProbeUsage.ToString()),
                    ("_reflectionProbeUsageOverride",   "Reflection Probe Usage",  profile.ReflectionProbeUsage.ToString()),
                });
                DrawGroup("Motion", profile, new[]
                {
                    ("_motionVectorsOverride",          "Motion Vectors",          profile.MotionVectors.ToString()),
                    ("_allowDynamicOcclusionOverride",   "Allow Dynamic Occlusion", profile.AllowDynamicOcclusion.ToString()),
                });
                DrawGroup("Mesh Import", profile, new[]
                {
                    ("_meshCompressionOverride",    "Mesh Compression",      profile.MeshCompression.ToString()),
                    ("_optimizeMeshOverride",        "Optimize Mesh",         profile.OptimizeMesh.ToString()),
                    ("_readWriteEnabledOverride",    "Read/Write Enabled",    profile.ReadWriteEnabled.ToString()),
                    ("_generateLightmapUVsOverride", "Generate Lightmap UVs", profile.GenerateLightmapUVs.ToString()),
                    ("_normalsModeOverride",         "Normals Mode",          profile.NormalsMode.ToString()),
                    ("_indexFormatOverride",         "Index Format",          profile.IndexFormat.ToString()),
                    ("_weldVerticesOverride",        "Weld Vertices",         profile.WeldVertices.ToString()),
                });

                EditorGUILayout.Space(4);
            }

            EditorGUILayout.EndFoldoutHeaderGroup();

            // ── Apply Buttons ─────────────────────────────────────────────
            EditorGUILayout.Space(8);

            string applyLabel = tag.ApplyToChildren ? "Apply to Self + Children" : "Apply Profile";
            if (GUILayout.Button(applyLabel, GUILayout.Height(28)))
            {
                if (tag.ApplyToChildren)
                    MeshOptimizerApplier.ApplyToGameObjectAndChildren(tag);
                else
                    MeshOptimizerApplier.ApplyToGameObject(tag);

                Debug.Log($"[MeshOptimizer] Applied '{profile.name}' to '{tag.gameObject.name}'.", tag);
            }

            EditorGUILayout.Space(2);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!tag.HasImportOverrides))
                {
                    if (GUILayout.Button(new GUIContent("Apply Import Settings",
                            "Modifies the source mesh asset and triggers a reimport. Cannot be undone."),
                        GUILayout.Height(22)))
                        MeshOptimizerApplier.ApplyImportSettings(tag);
                }
            }

            if (tag.HasImportOverrides)
            {
                EditorGUILayout.HelpBox(
                    "Import settings modify the source mesh asset and trigger a reimport. Cannot be undone.",
                    MessageType.Warning);
            }

            // ── Preview ───────────────────────────────────────────────────
            EditorGUILayout.Space(4);
            _showPreview = EditorGUILayout.BeginFoldoutHeaderGroup(_showPreview, "Preview Changes");
            if (_showPreview) DrawPreview(tag);
            EditorGUILayout.EndFoldoutHeaderGroup();

            serializedObject.ApplyModifiedProperties();
        }

        // ── Legend ───────────────────────────────────────────────────────

        private void DrawLegend()
        {
            var rect = EditorGUILayout.GetControlRect(false, 16f);
            float x = rect.x + AccentBarWidth + 4f + ToggleWidth + 2f;

            var col = new Color(0.55f, 0.55f, 0.55f, 1f);
            var style = new GUIStyle(EditorStyles.miniLabel)
                { normal = { textColor = col }, fontStyle = FontStyle.Italic };

            GUI.Label(new Rect(x, rect.y, LabelWidth, rect.height), "Setting", style);
            GUI.Label(new Rect(x + LabelWidth, rect.y, ProfileValueWidth, rect.height), "Profile Value", style);
            GUI.Label(new Rect(x + LabelWidth + ProfileValueWidth + 4f, rect.y, 80f, rect.height), "Override", style);
        }

        // ── Group ────────────────────────────────────────────────────────

        private void DrawGroup(string groupName, MeshOptimizationProfile profile,
            (string field, string label, string profileValue)[] rows)
        {
            EditorGUILayout.Space(8);

            var (accent, bgColor) = GroupPalette[_currentGroupIndex % GroupPalette.Length];
            _currentGroupIndex++;

            // Colored header background
            var headerRect = EditorGUILayout.GetControlRect(false, GroupHeaderHeight);
            EditorGUI.DrawRect(headerRect, bgColor);

            // Left accent bar
            EditorGUI.DrawRect(new Rect(headerRect.x, headerRect.y, AccentBarWidth, headerRect.height), accent);

            // Group label
            float labelX = headerRect.x + AccentBarWidth + 6f;
            var headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 11,
                normal = { textColor = EditorGUIUtility.isProSkin
                    ? new Color(accent.r * 0.9f + 0.1f, accent.g * 0.9f + 0.1f, accent.b * 0.9f + 0.1f, 1f)
                    : new Color(accent.r * 0.5f, accent.g * 0.5f, accent.b * 0.5f, 1f) }
            };
            EditorGUI.LabelField(
                new Rect(labelX, headerRect.y, headerRect.width - labelX, headerRect.height),
                groupName, headerStyle);

            int rowIndex = 0;
            foreach (var (field, label, profileValue) in rows)
                DrawOverrideRow(field, label, profileValue, rowIndex++);
        }

        // ── Row ──────────────────────────────────────────────────────────

        private void DrawOverrideRow(string fieldName, string label, string profileValue, int rowIndex)
        {
            var prop = serializedObject.FindProperty(fieldName);
            if (prop == null) return;

            var useOverrideProp = prop.FindPropertyRelative("useOverride");
            var valueProp       = prop.FindPropertyRelative("value");
            bool isActive       = useOverrideProp.boolValue;

            var rowRect = EditorGUILayout.GetControlRect(false, RowHeight);

            // Zebra stripe for even rows (inactive only — active has its own tint)
            if (!isActive && rowIndex % 2 == 0)
                EditorGUI.DrawRect(rowRect, ZebraRowTint);
            if (isActive)
                EditorGUI.DrawRect(rowRect, OverrideRowTint);

            // Left accent continuity: thin line matching the group
            // (drawn over both tints so the group identity is always visible)
            // We can't easily know group color here, so we skip it on rows

            float x = rowRect.x + AccentBarWidth + 4f;
            float y = rowRect.y + (RowHeight - EditorGUIUtility.singleLineHeight) * 0.5f;
            float h = EditorGUIUtility.singleLineHeight;

            // Override toggle
            EditorGUI.BeginChangeCheck();
            bool newVal = EditorGUI.Toggle(new Rect(x, y, ToggleWidth, h), isActive);
            if (EditorGUI.EndChangeCheck())
                useOverrideProp.boolValue = newVal;
            x += ToggleWidth + 4f;

            // Setting label
            var labelStyle = isActive ? EditorStyles.boldLabel : EditorStyles.label;
            EditorGUI.LabelField(new Rect(x, y, LabelWidth, h), label, labelStyle);
            x += LabelWidth;

            float remaining = rowRect.xMax - x - InfoButtonWidth - 6f;

            if (!isActive)
            {
                // Profile value only
                var pvStyle = new GUIStyle(EditorStyles.label)
                    { normal = { textColor = ProfileValueColor }, fontSize = 12 };
                EditorGUI.LabelField(new Rect(x, y, remaining, h), profileValue, pvStyle);
            }
            else
            {
                // "was: X →" then the override field
                float wasWidth = Mathf.Min(ProfileValueWidth, remaining * 0.40f);
                var wasStyle = new GUIStyle(EditorStyles.miniLabel)
                    { normal = { textColor = WasValueColor }, alignment = TextAnchor.MiddleLeft };
                EditorGUI.LabelField(new Rect(x, y, wasWidth, h), profileValue, wasStyle);
                x += wasWidth + 4f;

                float fieldWidth = rowRect.xMax - x - InfoButtonWidth - 6f;
                var valueRect = new Rect(x, y, fieldWidth, h);
                if (CustomDrawers.TryGetValue(fieldName, out var customDraw))
                    customDraw(valueRect, valueProp);
                else
                    EditorGUI.PropertyField(valueRect, valueProp, GUIContent.none);
            }

            // Info (?) button
            float infoX = rowRect.xMax - InfoButtonWidth - 2f;
            if (!_infoExpanded.ContainsKey(fieldName))
                _infoExpanded[fieldName] = false;

            if (GUI.Button(new Rect(infoX, y, InfoButtonWidth, h),
                    EditorGUIUtility.IconContent("_Help"), EditorStyles.iconButton))
                _infoExpanded[fieldName] = !_infoExpanded[fieldName];

            if (_infoExpanded[fieldName])
                EditorGUILayout.HelpBox(SettingTooltips.Get(fieldName), MessageType.Info);
        }

        // ── Preview ───────────────────────────────────────────────────────

        private void DrawPreview(MeshOptimizationTag tag)
        {
            var diffs = MeshOptimizerApplier.PreviewChanges(tag);

            if (diffs.Count == 0)
            {
                string reason = tag.ApplyToChildren && tag.GetComponent<Renderer>() == null
                    ? "No child renderers found, or all children already match."
                    : "Everything already matches. Nothing to change.";
                EditorGUILayout.HelpBox(reason, MessageType.Info);
                return;
            }

            _previewScroll = EditorGUILayout.BeginScrollView(_previewScroll, GUILayout.MaxHeight(160));

            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Setting",  EditorStyles.miniLabel, GUILayout.Width(175));
            GUILayout.Label("Current",  EditorStyles.miniLabel, GUILayout.Width(90));
            GUILayout.Label("→",        EditorStyles.miniLabel, GUILayout.Width(16));
            GUILayout.Label("New",      EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            var newValueStyle = new GUIStyle(EditorStyles.miniLabel)
                { normal = { textColor = new Color(0.30f, 0.88f, 0.35f) } };

            foreach (var diff in diffs)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(diff.SettingName,   GUILayout.Width(175));
                GUILayout.Label(diff.CurrentValue,  EditorStyles.miniLabel, GUILayout.Width(90));
                GUILayout.Label("→",                GUILayout.Width(16));
                GUILayout.Label(diff.NewValue,      newValueStyle);
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndScrollView();
        }

        // ── Helpers ───────────────────────────────────────────────────────

        private int CountActiveOverrides()
        {
            string[] fields =
            {
                "_layerOverride",
                "_castShadowsOverride", "_receiveShadowsOverride",
                "_contributeGIOverride", "_receiveGIOverride",
                "_staticBatchingOverride", "_occluderStaticOverride", "_occludeeStaticOverride",
                "_lightProbeUsageOverride", "_reflectionProbeUsageOverride",
                "_motionVectorsOverride", "_allowDynamicOcclusionOverride",
                "_meshCompressionOverride", "_optimizeMeshOverride", "_readWriteEnabledOverride",
                "_generateLightmapUVsOverride", "_normalsModeOverride",
                "_indexFormatOverride", "_weldVerticesOverride",
            };

            int count = 0;
            foreach (var f in fields)
            {
                var p = serializedObject.FindProperty(f);
                if (p?.FindPropertyRelative("useOverride")?.boolValue == true)
                    count++;
            }
            return count;
        }
    }
}
