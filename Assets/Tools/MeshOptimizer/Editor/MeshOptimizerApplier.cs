using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DevCrow.Tools.MeshOptimizer.Editor
{
    /// <summary>
    /// Represents a single setting difference between current state and what will be applied.
    /// </summary>
    public struct SettingDiff
    {
        public string SettingName;
        public string CurrentValue;
        public string NewValue;
        public GameObject Target;
    }

    /// <summary>
    /// Applies MeshOptimizationProfile settings to renderers and static flags.
    /// Resolves per-object overrides from MeshOptimizationTag before applying.
    /// </summary>
    public static class MeshOptimizerApplier
    {
        // ── Public API ───────────────────────────────────────────────────

        /// <summary>
        /// Applies the tag's profile + any per-object overrides to its GameObject.
        /// </summary>
        public static void ApplyToGameObject(MeshOptimizationTag tag)
        {
            if (tag == null || tag.Profile == null) return;
            ApplyResolved(tag.Profile, tag, tag.gameObject);
        }

        /// <summary>
        /// Applies a profile directly to a GameObject with no per-object overrides.
        /// </summary>
        public static void ApplyToGameObject(MeshOptimizationProfile profile, GameObject go)
        {
            if (profile == null || go == null) return;
            ApplyResolved(profile, null, go);
        }

        /// <summary>
        /// Applies the tag to itself and all children with renderers.
        /// Root tag overrides propagate to untagged children.
        /// Children with their own tag (and non-null profile) are skipped.
        /// </summary>
        public static void ApplyToGameObjectAndChildren(MeshOptimizationTag rootTag)
        {
            if (rootTag == null || rootTag.Profile == null) return;

            int undoGroup = Undo.GetCurrentGroup();
            var renderers = rootTag.GetComponentsInChildren<Renderer>(true);

            foreach (var renderer in renderers)
            {
                var childGo = renderer.gameObject;

                if (childGo != rootTag.gameObject &&
                    childGo.TryGetComponent<MeshOptimizationTag>(out var childTag) &&
                    childTag.Profile != null)
                {
                    continue;
                }

                // Root and all untagged children share the root tag's overrides.
                // If the root has no renderer, ApplyResolved exits early — no harm done.
                ApplyResolved(rootTag.Profile, rootTag, childGo);
            }

            Undo.SetCurrentGroupName("Apply Mesh Profile to Children");
            Undo.CollapseUndoOperations(undoGroup);
        }

        /// <summary>
        /// Applies import settings from the tag (profile + overrides) to the source mesh asset.
        /// Shows a confirmation dialog for shared meshes. Returns true if reimport occurred.
        /// </summary>
        public static bool ApplyImportSettings(MeshOptimizationTag tag)
        {
            if (tag == null || tag.Profile == null) return false;

            var renderer = tag.GetComponent<Renderer>();
            if (renderer == null) return false;

            string meshPath = GetMeshAssetPath(renderer);
            if (string.IsNullOrEmpty(meshPath)) return false;

            var importer = AssetImporter.GetAtPath(meshPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[MeshOptimizer] No ModelImporter for '{meshPath}'.");
                return false;
            }

            int usageCount = CountMeshUsagesInScene(meshPath);
            string fileName = System.IO.Path.GetFileName(meshPath);
            string body = usageCount > 1
                ? $"'{fileName}' is used by {usageCount} objects. Reimporting affects ALL instances in ALL scenes.\n\nThis cannot be undone."
                : $"Import settings will change for '{fileName}'.\n\nThis cannot be undone with Ctrl+Z.";

            if (!EditorUtility.DisplayDialog("Apply Import Settings", body, "Apply", "Cancel"))
                return false;

            var p = tag.Profile;
            bool changed = false;

            // Resolve: tag override → profile value
            var compression = Resolve(tag.MeshCompressionOverride, p.MeshCompression);
            if (importer.meshCompression != compression) { importer.meshCompression = compression; changed = true; }

            var normals = Resolve(tag.NormalsModeOverride, p.NormalsMode);
            if (importer.importNormals != normals) { importer.importNormals = normals; changed = true; }

            var indexFormat = Resolve(tag.IndexFormatOverride, p.IndexFormat);
            if (importer.indexFormat != indexFormat) { importer.indexFormat = indexFormat; changed = true; }

            bool optimize = Resolve(tag.OptimizeMeshOverride, p.OptimizeMesh);
            if (importer.optimizeMeshVertices != optimize || importer.optimizeMeshPolygons != optimize)
            {
                importer.optimizeMeshVertices = optimize;
                importer.optimizeMeshPolygons = optimize;
                changed = true;
            }

            bool rw = Resolve(tag.ReadWriteEnabledOverride, p.ReadWriteEnabled);
            if (importer.isReadable != rw) { importer.isReadable = rw; changed = true; }

            bool lightmapUVs = Resolve(tag.GenerateLightmapUVsOverride, p.GenerateLightmapUVs);
            if (importer.generateSecondaryUV != lightmapUVs) { importer.generateSecondaryUV = lightmapUVs; changed = true; }

            bool weld = Resolve(tag.WeldVerticesOverride, p.WeldVertices);
            if (importer.weldVertices != weld) { importer.weldVertices = weld; changed = true; }

            if (changed)
            {
                importer.SaveAndReimport();
                Debug.Log($"[MeshOptimizer] Reimported '{meshPath}'.");
            }

            return changed;
        }

        /// <summary>
        /// Returns what would change if the tag were applied. Non-destructive.
        /// When ApplyToChildren is true, aggregates unique diffs across all affected renderers.
        /// </summary>
        public static List<SettingDiff> PreviewChanges(MeshOptimizationTag tag)
        {
            var diffs = new List<SettingDiff>();
            if (tag?.Profile == null) return diffs;

            if (tag.ApplyToChildren)
            {
                // Deduplicate by setting name — show each setting once (first renderer wins)
                var seen = new HashSet<string>();
                foreach (var renderer in tag.GetComponentsInChildren<Renderer>(true))
                {
                    var childGo = renderer.gameObject;
                    if (childGo != tag.gameObject &&
                        childGo.TryGetComponent<MeshOptimizationTag>(out var childTag) &&
                        childTag.Profile != null)
                        continue;

                    var batch = new List<SettingDiff>();
                    PreviewRendererDiffs(tag, renderer, batch);
                    PreviewStaticFlagDiffs(tag, renderer, batch);
                    foreach (var d in batch)
                        if (seen.Add(d.SettingName)) diffs.Add(d);
                }
                // Import diffs only apply to the root's own mesh (if it has a renderer)
                var rootRenderer = tag.GetComponent<Renderer>();
                if (rootRenderer != null)
                    PreviewImportDiffs(tag, rootRenderer, diffs);
            }
            else
            {
                var renderer = tag.gameObject.GetComponent<Renderer>();
                if (renderer == null) return diffs;
                PreviewRendererDiffs(tag, renderer, diffs);
                PreviewStaticFlagDiffs(tag, renderer, diffs);
                PreviewImportDiffs(tag, renderer, diffs);
            }

            return diffs;
        }

        // ── Core Resolution & Application ────────────────────────────────

        private static void ApplyResolved(
            MeshOptimizationProfile profile, MeshOptimizationTag tag, GameObject go)
        {
            var renderer = go.GetComponent<Renderer>();
            if (renderer == null) return;

            const string undoName = "Apply Mesh Optimization Profile";

            Undo.RecordObject(renderer, undoName);

            renderer.shadowCastingMode = tag != null
                ? Resolve(tag.CastShadowsOverride, profile.CastShadows)
                : profile.CastShadows;

            renderer.receiveShadows = tag != null
                ? Resolve(tag.ReceiveShadowsOverride, profile.ReceiveShadows)
                : profile.ReceiveShadows;

            renderer.lightProbeUsage = tag != null
                ? Resolve(tag.LightProbeUsageOverride, profile.LightProbeUsage)
                : profile.LightProbeUsage;

            renderer.reflectionProbeUsage = tag != null
                ? Resolve(tag.ReflectionProbeUsageOverride, profile.ReflectionProbeUsage)
                : profile.ReflectionProbeUsage;

            renderer.motionVectorGenerationMode = tag != null
                ? Resolve(tag.MotionVectorsOverride, profile.MotionVectors)
                : profile.MotionVectors;

            renderer.allowOcclusionWhenDynamic = tag != null
                ? Resolve(tag.AllowDynamicOcclusionOverride, profile.AllowDynamicOcclusion)
                : profile.AllowDynamicOcclusion;

            // receiveGI is MeshRenderer-only
            if (renderer is MeshRenderer meshRenderer)
            {
                meshRenderer.receiveGI = tag != null
                    ? Resolve(tag.ReceiveGIOverride, profile.ReceiveGlobalIllumination)
                    : profile.ReceiveGlobalIllumination;
            }

            EditorUtility.SetDirty(renderer);

            // GameObject properties (layer + static flags share one RecordObject call)
            Undo.RecordObject(go, undoName);

            go.layer = tag != null
                ? Resolve(tag.LayerOverride, profile.Layer)
                : profile.Layer;

            var flags = GameObjectUtility.GetStaticEditorFlags(go);

            bool staticBatching = tag != null
                ? Resolve(tag.StaticBatchingOverride, profile.StaticBatching)
                : profile.StaticBatching;

            if (staticBatching && renderer is SkinnedMeshRenderer)
                Debug.LogWarning(
                    $"[MeshOptimizer] Static Batching on SkinnedMeshRenderer '{go.name}' has no effect.", go);

            flags = SetFlag(flags, StaticEditorFlags.BatchingStatic, staticBatching);
            flags = SetFlag(flags, StaticEditorFlags.OccluderStatic,
                tag != null ? Resolve(tag.OccluderStaticOverride, profile.OccluderStatic) : profile.OccluderStatic);
            flags = SetFlag(flags, StaticEditorFlags.OccludeeStatic,
                tag != null ? Resolve(tag.OccludeeStaticOverride, profile.OccludeeStatic) : profile.OccludeeStatic);
            flags = SetFlag(flags, StaticEditorFlags.ContributeGI,
                tag != null ? Resolve(tag.ContributeGIOverride, profile.ContributeGI) : profile.ContributeGI);

            GameObjectUtility.SetStaticEditorFlags(go, flags);

            if (PrefabUtility.IsPartOfPrefabInstance(go))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            }
        }

        // ── Preview Helpers ──────────────────────────────────────────────

        private static void PreviewRendererDiffs(
            MeshOptimizationTag tag, Renderer renderer, List<SettingDiff> diffs)
        {
            var p = tag.Profile;
            var go = tag.gameObject;

            CheckDiff(diffs, "Cast Shadows",
                renderer.shadowCastingMode.ToString(),
                Resolve(tag.CastShadowsOverride, p.CastShadows).ToString(), go);

            CheckDiff(diffs, "Receive Shadows",
                renderer.receiveShadows.ToString(),
                Resolve(tag.ReceiveShadowsOverride, p.ReceiveShadows).ToString(), go);

            CheckDiff(diffs, "Light Probe Usage",
                renderer.lightProbeUsage.ToString(),
                Resolve(tag.LightProbeUsageOverride, p.LightProbeUsage).ToString(), go);

            CheckDiff(diffs, "Reflection Probe Usage",
                renderer.reflectionProbeUsage.ToString(),
                Resolve(tag.ReflectionProbeUsageOverride, p.ReflectionProbeUsage).ToString(), go);

            CheckDiff(diffs, "Motion Vectors",
                renderer.motionVectorGenerationMode.ToString(),
                Resolve(tag.MotionVectorsOverride, p.MotionVectors).ToString(), go);

            CheckDiff(diffs, "Allow Dynamic Occlusion",
                renderer.allowOcclusionWhenDynamic.ToString(),
                Resolve(tag.AllowDynamicOcclusionOverride, p.AllowDynamicOcclusion).ToString(), go);

            if (renderer is MeshRenderer mr)
                CheckDiff(diffs, "Receive GI",
                    mr.receiveGI.ToString(),
                    Resolve(tag.ReceiveGIOverride, p.ReceiveGlobalIllumination).ToString(), go);
        }

        private static void PreviewStaticFlagDiffs(
            MeshOptimizationTag tag, Renderer renderer, List<SettingDiff> diffs)
        {
            var p = tag.Profile;
            var go = tag.gameObject;
            var flags = GameObjectUtility.GetStaticEditorFlags(go);

            int newLayer = Resolve(tag.LayerOverride, p.Layer);
            if (go.layer != newLayer)
                diffs.Add(new SettingDiff
                {
                    SettingName = "Layer",
                    CurrentValue = LayerMask.LayerToName(go.layer),
                    NewValue = LayerMask.LayerToName(newLayer),
                    Target = go
                });

            CheckFlagDiff(diffs, "Static Batching", flags, StaticEditorFlags.BatchingStatic,
                Resolve(tag.StaticBatchingOverride, p.StaticBatching), go);
            CheckFlagDiff(diffs, "Occluder Static", flags, StaticEditorFlags.OccluderStatic,
                Resolve(tag.OccluderStaticOverride, p.OccluderStatic), go);
            CheckFlagDiff(diffs, "Occludee Static", flags, StaticEditorFlags.OccludeeStatic,
                Resolve(tag.OccludeeStaticOverride, p.OccludeeStatic), go);
            CheckFlagDiff(diffs, "Contribute GI", flags, StaticEditorFlags.ContributeGI,
                Resolve(tag.ContributeGIOverride, p.ContributeGI), go);
        }

        private static void PreviewImportDiffs(
            MeshOptimizationTag tag, Renderer renderer, List<SettingDiff> diffs)
        {
            string meshPath = GetMeshAssetPath(renderer);
            if (string.IsNullOrEmpty(meshPath)) return;

            var importer = AssetImporter.GetAtPath(meshPath) as ModelImporter;
            if (importer == null) return;

            var p = tag.Profile;
            var go = tag.gameObject;

            CheckDiff(diffs, "Mesh Compression (Import)",
                importer.meshCompression.ToString(),
                Resolve(tag.MeshCompressionOverride, p.MeshCompression).ToString(), go);

            CheckDiff(diffs, "Normals Mode (Import)",
                importer.importNormals.ToString(),
                Resolve(tag.NormalsModeOverride, p.NormalsMode).ToString(), go);

            CheckDiff(diffs, "Index Format (Import)",
                importer.indexFormat.ToString(),
                Resolve(tag.IndexFormatOverride, p.IndexFormat).ToString(), go);

            CheckDiff(diffs, "Optimize Mesh (Import)",
                importer.optimizeMeshVertices.ToString(),
                Resolve(tag.OptimizeMeshOverride, p.OptimizeMesh).ToString(), go);

            CheckDiff(diffs, "Read/Write Enabled (Import)",
                importer.isReadable.ToString(),
                Resolve(tag.ReadWriteEnabledOverride, p.ReadWriteEnabled).ToString(), go);

            CheckDiff(diffs, "Generate Lightmap UVs (Import)",
                importer.generateSecondaryUV.ToString(),
                Resolve(tag.GenerateLightmapUVsOverride, p.GenerateLightmapUVs).ToString(), go);

            CheckDiff(diffs, "Weld Vertices (Import)",
                importer.weldVertices.ToString(),
                Resolve(tag.WeldVerticesOverride, p.WeldVertices).ToString(), go);
        }

        // ── Utilities ────────────────────────────────────────────────────

        /// <summary>Returns the override value if active, otherwise the profile value.</summary>
        public static T Resolve<T>(OverridableSetting<T> tagOverride, T profileValue)
            => tagOverride.useOverride ? tagOverride.value : profileValue;

        private static StaticEditorFlags SetFlag(
            StaticEditorFlags current, StaticEditorFlags flag, bool enabled)
            => enabled ? current | flag : current & ~flag;

        private static void CheckDiff(
            List<SettingDiff> diffs, string name, string current, string next, GameObject go)
        {
            if (current != next)
                diffs.Add(new SettingDiff
                    { SettingName = name, CurrentValue = current, NewValue = next, Target = go });
        }

        private static void CheckFlagDiff(
            List<SettingDiff> diffs, string name, StaticEditorFlags flags,
            StaticEditorFlags flag, bool newValue, GameObject go)
        {
            bool current = (flags & flag) != 0;
            if (current != newValue)
                diffs.Add(new SettingDiff
                {
                    SettingName = name, CurrentValue = current.ToString(),
                    NewValue = newValue.ToString(), Target = go
                });
        }

        public static string GetMeshAssetPath(Renderer renderer)
        {
            Mesh mesh = renderer is SkinnedMeshRenderer smr
                ? smr.sharedMesh
                : renderer.GetComponent<MeshFilter>()?.sharedMesh;

            if (mesh == null) return null;

            string path = AssetDatabase.GetAssetPath(mesh);
            if (string.IsNullOrEmpty(path)) return null;

            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            return (ext == ".fbx" || ext == ".obj" || ext == ".dae" ||
                    ext == ".3ds" || ext == ".blend" || ext == ".gltf" || ext == ".glb")
                ? path : null;
        }

        public static int CountMeshUsagesInScene(string meshAssetPath)
        {
            int count = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (GetMeshAssetPath(r) == meshAssetPath) count++;
            return count;
        }
    }
}
