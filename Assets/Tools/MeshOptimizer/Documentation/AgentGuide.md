# Mesh Optimizer — Agent Reference Guide

**Version:** 1.0.0

## Assemblies

| Assembly | Namespace | Platform |
|---|---|---|
| `DevCrow.Tools.MeshOptimizer` | `DevCrow.Tools.MeshOptimizer` | All (Runtime + Editor) |
| `DevCrow.Tools.MeshOptimizer.Editor` | `DevCrow.Tools.MeshOptimizer.Editor` | Editor only |

## Runtime Classes

### `OverridableSetting<T>` (struct)
Generic serializable struct for settings with override toggles.
- `bool useOverride` — when false, setting is not applied
- `T value` — the setting value

### `MeshOptimizationProfile` (ScriptableObject)
**Create via:** Assets > Create > DevCrow > Mesh Optimization Profile
**Version constant:** `MeshOptimizationProfile.Version`

**Renderer settings (read-only properties):**
- `CastShadows` → `OverridableSetting<ShadowCastingMode>`
- `ReceiveShadows` → `OverridableSetting<bool>`
- `ContributeGI` → `OverridableSetting<bool>` (maps to `StaticEditorFlags.ContributeGI`)
- `ReceiveGlobalIllumination` → `OverridableSetting<ReceiveGI>` (MeshRenderer only)
- `StaticBatching` → `OverridableSetting<bool>` (maps to `StaticEditorFlags.BatchingStatic`)
- `OccluderStatic` → `OverridableSetting<bool>`
- `OccludeeStatic` → `OverridableSetting<bool>`
- `LightProbeUsage` → `OverridableSetting<LightProbeUsage>`
- `ReflectionProbeUsage` → `OverridableSetting<ReflectionProbeUsage>`
- `MotionVectors` → `OverridableSetting<MotionVectorGenerationMode>`
- `AllowDynamicOcclusion` → `OverridableSetting<bool>` (maps to `Renderer.allowOcclusionWhenDynamic`)

**Import settings:**
- `MeshCompression` → `OverridableSetting<ModelImporterMeshCompression>`
- `OptimizeMesh` → `OverridableSetting<bool>` (sets both vertices + polygons)
- `ReadWriteEnabled` → `OverridableSetting<bool>` (maps to `ModelImporter.isReadable`)
- `GenerateLightmapUVs` → `OverridableSetting<bool>` (maps to `generateSecondaryUV`)
- `NormalsMode` → `OverridableSetting<ModelImporterNormals>`
- `IndexFormat` → `OverridableSetting<ModelImporterIndexFormat>`
- `WeldVertices` → `OverridableSetting<bool>`
- `HasImportOverrides` → `bool` (true if any import setting override is enabled)

### `MeshOptimizationTag` (MonoBehaviour)
**Component menu:** DevCrow > Mesh Optimization Tag
**Editor-only:** wrapped in `#if UNITY_EDITOR`, stripped from builds.
- `Profile` → `MeshOptimizationProfile` (read-only)
- `ApplyToChildren` → `bool` (read-only)

## Editor Classes

### `MeshOptimizerApplier` (static class)
Core logic for applying profiles.

**Methods:**
- `ApplyToGameObject(MeshOptimizationProfile profile, GameObject go)` — applies renderer settings + static flags with Undo
- `ApplyToGameObjectAndChildren(MeshOptimizationProfile profile, GameObject root)` — traverses children, skips children with own tag
- `ApplyImportSettings(MeshOptimizationProfile profile, Renderer renderer)` → `bool` — modifies ModelImporter, triggers reimport. Shows confirmation dialog. Returns true if reimport occurred.
- `PreviewChanges(MeshOptimizationProfile profile, GameObject go)` → `List<SettingDiff>` — non-destructive diff preview
- `GetMeshAssetPath(Renderer renderer)` → `string` — resolves source .fbx/.obj path
- `CountMeshUsagesInScene(string meshAssetPath)` → `int` — counts scene references

### `SettingDiff` (struct)
- `string SettingName`, `string CurrentValue`, `string NewValue`, `GameObject Target`

### `MeshOptimizerAuditor` (static class)
Project/scene validation.

**Methods:**
- `ValidateProjectSettings()` → `List<AuditWarning>` — checks static batching, light probes, reflection probes, occlusion culling, GI
- `FindUntaggedRenderers()` → `List<Renderer>` — renderers with no tag in hierarchy
- `FindReadWriteMeshes()` → `List<(string assetPath, long fileSizeBytes)>` — all R/W enabled model assets
- `FindSharedMeshAssets(string meshAssetPath)` → `List<Renderer>` — all renderers referencing a mesh path

### `AuditWarning` (struct)
- `string Category`, `string Message`, `MessageType Severity`

### `MeshOptimizerWindow` (EditorWindow)
**Menu:** Tools > DevCrow > Mesh Optimizer

### Custom Editors
- `MeshOptimizationProfileEditor` — `[CustomEditor(typeof(MeshOptimizationProfile))]`
- `MeshOptimizationTagEditor` — `[CustomEditor(typeof(MeshOptimizationTag))]`

## File Structure

```
Assets/Tools/MeshOptimizer/
  Runtime/
    DevCrow.Tools.MeshOptimizer.asmdef
    MeshOptimizationProfile.cs
    MeshOptimizationTag.cs
  Editor/
    DevCrow.Tools.MeshOptimizer.Editor.asmdef
    MeshOptimizerApplier.cs
    MeshOptimizerAuditor.cs
    MeshOptimizationProfileEditor.cs
    MeshOptimizationTagEditor.cs
    MeshOptimizerWindow.cs
  Documentation/
    UserGuide.md
    AgentGuide.md
```

## Known Limitations

1. `ReceiveGI` only works on `MeshRenderer`, not `SkinnedMeshRenderer`
2. Static Batching on `SkinnedMeshRenderer` is a no-op (warning logged)
3. Import settings reimport cannot be undone via Ctrl+Z
4. Import settings affect the source asset globally — all instances across all scenes
5. `allowOcclusionWhenDynamic` is the Unity API name (profile field is `AllowDynamicOcclusion`)
6. Per-LOD overrides not yet supported (planned for v2)
