using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DevCrow.Tools.MeshOptimizer.Editor
{
    /// <summary>
    /// Severity and category for audit warnings.
    /// </summary>
    public struct AuditWarning
    {
        public string Category;
        public string Message;
        public MessageType Severity;
    }

    /// <summary>
    /// Validates project settings and scene setup against MeshOptimizationProfile expectations.
    /// Detects configurations where profile settings would be silently ignored by Unity.
    /// </summary>
    public static class MeshOptimizerAuditor
    {
        /// <summary>
        /// Checks project and scene settings for issues that would make
        /// certain profile options ineffective.
        /// </summary>
        public static List<AuditWarning> ValidateProjectSettings()
        {
            var warnings = new List<AuditWarning>();

            CheckStaticBatching(warnings);
            CheckLightProbes(warnings);
            CheckReflectionProbes(warnings);
            CheckOcclusionCulling(warnings);
            CheckGlobalIllumination(warnings);

            return warnings;
        }

        /// <summary>
        /// Finds all renderers in the active scene that are not covered by a tag.
        /// A renderer is covered if it has its own tag with a profile, OR an ancestor
        /// has a tag with a profile AND ApplyToChildren enabled.
        /// </summary>
        public static List<Renderer> FindUncoveredRenderers()
        {
            var uncovered = new List<Renderer>();
            foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!IsCoveredByTag(renderer.gameObject))
                    uncovered.Add(renderer);
            }
            return uncovered;
        }

        /// <summary>
        /// Finds all mesh assets in the project that have Read/Write enabled.
        /// Returns asset paths and their readable status.
        /// </summary>
        public static List<(string assetPath, long fileSizeBytes)> FindReadWriteMeshes()
        {
            var results = new List<(string, long)>();
            string[] modelGuids = AssetDatabase.FindAssets("t:Model");

            foreach (string guid in modelGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;

                if (importer != null && importer.isReadable)
                {
                    var fileInfo = new System.IO.FileInfo(path);
                    long size = fileInfo.Exists ? fileInfo.Length : 0;
                    results.Add((path, size));
                }
            }

            return results;
        }

        /// <summary>
        /// Finds all scene renderers that reference meshes from a given asset path.
        /// Useful for checking how many objects would be affected by a reimport.
        /// </summary>
        public static List<Renderer> FindSharedMeshAssets(string meshAssetPath)
        {
            var shared = new List<Renderer>();
            var allRenderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);

            foreach (var renderer in allRenderers)
            {
                string path = MeshOptimizerApplier.GetMeshAssetPath(renderer);
                if (path == meshAssetPath)
                    shared.Add(renderer);
            }

            return shared;
        }

        // ── Validation Checks ────────────────────────────────────────────

        private static void CheckStaticBatching(List<AuditWarning> warnings)
        {
            // GetBatchingForPlatform was removed in Unity 6 — use reflection with a graceful fallback.
            var method = typeof(PlayerSettings).GetMethod(
                "GetBatchingForPlatform",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);

            if (method != null)
            {
                var args = new object[] { EditorUserBuildSettings.activeBuildTarget, 0, 0 };
                method.Invoke(null, args);

                if ((int)args[1] == 0)
                {
                    warnings.Add(new AuditWarning
                    {
                        Category = "Static Batching",
                        Message = "Static Batching is disabled in Player Settings for the active build target. " +
                                  "Any profile with Static Batching enabled will have no effect.\n" +
                                  "Enable it at: Edit > Project Settings > Player > Other Settings > Static Batching.",
                        Severity = MessageType.Warning
                    });
                }
            }
            else
            {
                warnings.Add(new AuditWarning
                {
                    Category = "Static Batching",
                    Message = "Could not automatically detect Static Batching status in Unity 6. " +
                              "Verify manually: Edit > Project Settings > Player > Other Settings > Static Batching.",
                    Severity = MessageType.Info
                });
            }
        }

        private static void CheckLightProbes(List<AuditWarning> warnings)
        {
            var probeGroups = Object.FindObjectsByType<LightProbeGroup>(FindObjectsSortMode.None);

            if (probeGroups.Length == 0)
            {
                warnings.Add(new AuditWarning
                {
                    Category = "Light Probes",
                    Message = "No Light Probe Groups found in the current scene. " +
                              "Profiles with Light Probe Usage set to BlendProbes or UseProxyVolume " +
                              "will fall back to ambient light only.\n" +
                              "Add Light Probe Groups via: GameObject > Light > Light Probe Group.",
                    Severity = MessageType.Warning
                });
            }
        }

        private static void CheckReflectionProbes(List<AuditWarning> warnings)
        {
            var reflectionProbes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);

            if (reflectionProbes.Length == 0)
            {
                warnings.Add(new AuditWarning
                {
                    Category = "Reflection Probes",
                    Message = "No Reflection Probes found in the current scene. " +
                              "Profiles with Reflection Probe Usage set to BlendProbes or Simple " +
                              "will use the skybox reflection only.\n" +
                              "Add Reflection Probes via: GameObject > Light > Reflection Probe.",
                    Severity = MessageType.Warning
                });
            }
        }

        private static void CheckOcclusionCulling(List<AuditWarning> warnings)
        {
            if (StaticOcclusionCulling.umbraDataSize == 0)
            {
                warnings.Add(new AuditWarning
                {
                    Category = "Occlusion Culling",
                    Message = "Occlusion Culling data has not been baked for this scene. " +
                              "Occluder/Occludee Static flags in profiles will have no effect " +
                              "until occlusion data is baked.\n" +
                              "Bake via: Window > Rendering > Occlusion Culling > Bake.",
                    Severity = MessageType.Info
                });
            }
        }

        private static void CheckGlobalIllumination(List<AuditWarning> warnings)
        {
            bool bakedGI = Lightmapping.bakedGI;
            bool realtimeGI = Lightmapping.realtimeGI;

            if (!bakedGI && !realtimeGI)
            {
                warnings.Add(new AuditWarning
                {
                    Category = "Global Illumination",
                    Message = "Neither Baked GI nor Realtime GI is enabled in Lighting Settings. " +
                              "Profiles with Contribute GI enabled or Receive GI set to Lightmaps " +
                              "will have no visible effect.\n" +
                              "Enable via: Window > Rendering > Lighting > Scene > Mixed Lighting / Lightmapping Settings.",
                    Severity = MessageType.Warning
                });
            }
        }

        // ── Helpers ──────────────────────────────────────────────────────

        /// <summary>
        /// Returns true when the renderer will have settings applied to it:
        ///  - Own tag with a non-null profile, OR
        ///  - An ancestor tag that has a profile AND ApplyToChildren enabled.
        /// A tag without a profile, or a parent tag with ApplyToChildren off,
        /// does NOT count as coverage.
        /// </summary>
        private static bool IsCoveredByTag(GameObject go)
        {
            // Own tag with a profile
            if (go.TryGetComponent<MeshOptimizationTag>(out var ownTag) && ownTag.Profile != null)
                return true;

            // Ancestor tag with profile + ApplyToChildren
            var parent = go.transform.parent;
            while (parent != null)
            {
                if (parent.TryGetComponent<MeshOptimizationTag>(out var parentTag) &&
                    parentTag.Profile != null && parentTag.ApplyToChildren)
                    return true;
                parent = parent.parent;
            }

            return false;
        }
    }
}
