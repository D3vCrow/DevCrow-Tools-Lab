using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DevCrow.Tools.MeshOptimizer.Editor
{
    [CustomEditor(typeof(MeshOptimizationProfile))]
    public class MeshOptimizationProfileEditor : UnityEditor.Editor
    {
        // Same palette as TagEditor for visual consistency
        private static readonly (Color accent, Color bg)[] GroupPalette =
        {
            (new Color(0.20f, 0.85f, 0.80f, 1f), new Color(0.20f, 0.85f, 0.80f, 0.09f)), // Object
            (new Color(0.95f, 0.55f, 0.25f, 1f), new Color(0.95f, 0.55f, 0.25f, 0.09f)), // Shadows
            (new Color(0.95f, 0.80f, 0.18f, 1f), new Color(0.95f, 0.80f, 0.18f, 0.08f)), // GI
            (new Color(0.30f, 0.78f, 0.42f, 1f), new Color(0.30f, 0.78f, 0.42f, 0.08f)), // Occlusion
            (new Color(0.22f, 0.72f, 0.95f, 1f), new Color(0.22f, 0.72f, 0.95f, 0.08f)), // Probes
            (new Color(0.72f, 0.38f, 0.92f, 1f), new Color(0.72f, 0.38f, 0.92f, 0.08f)), // Motion
            (new Color(0.62f, 0.62f, 0.62f, 1f), new Color(0.62f, 0.62f, 0.62f, 0.07f)), // Import
        };

        private const float AccentBarWidth   = 3f;
        private const float GroupHeaderHeight = 22f;

        private int _groupIndex;
        private readonly Dictionary<string, bool> _infoExpanded = new();

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.LabelField(
                $"Mesh Optimization Profile  v{MeshOptimizationProfile.Version}",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "These are the baseline values for all objects using this profile. " +
                "Per-object overrides are set on the Mesh Optimization Tag component.",
                MessageType.None);

            _groupIndex = 0;

            DrawGroup("Object", new[]
            {
                ("_layer", "Layer"),
            });
            DrawGroup("Shadows", new[]
            {
                ("_castShadows",    "Cast Shadows"),
                ("_receiveShadows", "Receive Shadows"),
            });
            DrawGroup("Global Illumination", new[]
            {
                ("_contributeGI", "Contribute GI"),
                ("_receiveGI",    "Receive GI"),
            });
            DrawGroup("Occlusion & Batching", new[]
            {
                ("_staticBatching",  "Static Batching"),
                ("_occluderStatic",  "Occluder Static"),
                ("_occludeeStatic",  "Occludee Static"),
            });
            DrawGroup("Probes", new[]
            {
                ("_lightProbeUsage",      "Light Probe Usage"),
                ("_reflectionProbeUsage", "Reflection Probe Usage"),
            });
            DrawGroup("Motion", new[]
            {
                ("_motionVectors",        "Motion Vectors"),
                ("_allowDynamicOcclusion","Allow Dynamic Occlusion"),
            });
            DrawGroup("Mesh Import Settings", new[]
            {
                ("_meshCompression",    "Mesh Compression"),
                ("_optimizeMesh",       "Optimize Mesh"),
                ("_readWriteEnabled",   "Read/Write Enabled"),
                ("_generateLightmapUVs","Generate Lightmap UVs"),
                ("_normalsMode",        "Normals Mode"),
                ("_indexFormat",        "Index Format"),
                ("_weldVertices",       "Weld Vertices"),
            });

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawGroup(string groupName, (string propName, string label)[] settings)
        {
            EditorGUILayout.Space(8);

            var (accent, bg) = GroupPalette[_groupIndex % GroupPalette.Length];
            _groupIndex++;

            var headerRect = EditorGUILayout.GetControlRect(false, GroupHeaderHeight);
            EditorGUI.DrawRect(headerRect, bg);
            EditorGUI.DrawRect(new Rect(headerRect.x, headerRect.y, AccentBarWidth, headerRect.height), accent);

            var labelColor = EditorGUIUtility.isProSkin
                ? new Color(accent.r * 0.85f + 0.15f, accent.g * 0.85f + 0.15f, accent.b * 0.85f + 0.15f, 1f)
                : new Color(accent.r * 0.45f, accent.g * 0.45f, accent.b * 0.45f, 1f);
            var headerStyle = new GUIStyle(EditorStyles.boldLabel)
                { fontSize = 11, normal = { textColor = labelColor } };
            EditorGUI.LabelField(
                new Rect(headerRect.x + AccentBarWidth + 6f, headerRect.y, headerRect.width, headerRect.height),
                groupName, headerStyle);

            using (new EditorGUI.IndentLevelScope())
            {
                foreach (var (propName, label) in settings)
                {
                    var prop = serializedObject.FindProperty(propName);
                    if (prop == null) continue;

                    EditorGUILayout.BeginHorizontal();

                    // Layer uses LayerField instead of the default int field
                    if (propName == "_layer")
                    {
                        prop.intValue = EditorGUILayout.LayerField(
                            new GUIContent(label), prop.intValue);
                    }
                    else
                    {
                        EditorGUILayout.PropertyField(prop, new GUIContent(label));
                    }

                    if (!_infoExpanded.ContainsKey(propName))
                        _infoExpanded[propName] = false;

                    if (GUILayout.Button(EditorGUIUtility.IconContent("_Help"),
                            EditorStyles.iconButton, GUILayout.Width(20)))
                        _infoExpanded[propName] = !_infoExpanded[propName];

                    EditorGUILayout.EndHorizontal();

                    if (_infoExpanded[propName])
                        EditorGUILayout.HelpBox(SettingTooltips.Get(propName), MessageType.Info);
                }
            }
        }
    }
}
