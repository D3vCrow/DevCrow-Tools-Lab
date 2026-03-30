# Mesh Optimizer — Lessons Learned

## Failures & Limitations

### 1. `ModelImporter*` types in Runtime scripts
**Problem:** `ModelImporterMeshCompression`, `ModelImporterNormals`, `ModelImporterIndexFormat` are `UnityEditor`-only types. Placing them in a Runtime `.cs` file causes CS0246 compile errors.
**Solution:** Wrap fields, properties, and any `HasImportOverrides` logic that references them in `#if UNITY_EDITOR`.

### 2. Property name collision with `UnityEngine.Rendering` enum types
**Problem:** Naming public properties `LightProbeUsage` and `ReflectionProbeUsage` (same as the enum types from `UnityEngine.Rendering`) causes CS0236 — field initializers resolve the name to the instance property instead of the type.
**Solution:** Fully qualify the enum type in the initializer: `new(UnityEngine.Rendering.LightProbeUsage.BlendProbes)`.

### 3. `PlayerSettings.GetBatchingForPlatform` removed in Unity 6
**Problem:** `PlayerSettings.GetBatchingForPlatform(BuildTarget, out int, out int)` does not exist in Unity 6 LTS. Calling it directly causes a CS0117 compile error.
**Solution:** Use reflection (`typeof(PlayerSettings).GetMethod("GetBatchingForPlatform", ...)`) to call it if present, with a fallback info message directing users to check manually.

### 4. Override toggles belong on the Tag, not the Profile
**Problem:** Initial design put `OverridableSetting<T>` (toggle + value) on the Profile SO. The intent was for overrides to be per-object, visible on the GameObject's Inspector, not on the shared profile asset.
**Solution:** Profile holds plain baseline values. MeshOptimizationTag holds `OverridableSetting<T>` fields for each setting. Applier resolves: tag override if active → profile value otherwise. Profile Inspector shows plain grouped fields; Tag Inspector shows profile value + override toggle + override value per row.

### 5. MCP auto-connected to wrong Unity project
**Problem:** The Unity MCP tool auto-connects to whichever Unity instance is running. If the wrong project is open, scripts get written to it instead of Tools Lab.
**Solution:** Always use the Write tool directly for file creation. Only use MCP tools after verifying the correct project is selected via `unity_list_instances` + `unity_select_instance`.
