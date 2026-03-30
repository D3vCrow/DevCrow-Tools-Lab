# Mesh Optimizer — User Guide

**Version:** 1.0.0
**Menu:** Tools > DevCrow > Mesh Optimizer
**Unity:** 6 LTS (6000.3.x) | URP

## What It Does

Mesh Optimizer lets you define reusable optimization profiles for 3D objects. Instead of manually tweaking shadow, GI, occlusion, batching, and import settings on every MeshRenderer/SkinnedMeshRenderer, you create named profiles (e.g., "Small Prop", "Hero Asset") and apply them in bulk.

---

## Quick Start

### 1. Create a Profile

**Right-click in Project** > Create > DevCrow > Mesh Optimization Profile

This creates a ScriptableObject. Select it to configure settings in the Inspector.

### 2. Configure Settings

Each setting has three parts:
- **Override toggle** (checkbox on the left) — when OFF, this setting is left untouched on the target object
- **Value** — the setting value to apply (greyed out when override is OFF)
- **Info button** (?) — click to expand performance pros/cons and usage guidance

Settings are grouped into:
- **Shadows** — Cast/Receive Shadows
- **Global Illumination** — Contribute GI, Receive GI mode
- **Occlusion & Batching** — Static Batching, Occluder/Occludee Static flags
- **Probes** — Light Probe Usage, Reflection Probe Usage
- **Motion** — Motion Vectors, Allow Dynamic Occlusion
- **Mesh Import** — Compression, Optimize, Read/Write, Lightmap UVs, Normals, Index Format, Weld Vertices

### 3. Tag Objects

Add the component: **Add Component > DevCrow > Mesh Optimization Tag**

Or use the Bulk Ops tab in the Mesh Optimizer window to tag multiple selected objects at once.

### 4. Apply Profiles

**From the Tag component Inspector:**
- Click "Apply Profile" to apply renderer/static flag settings
- Enable "Apply to Children" to include all child renderers
- Click "Apply Import Settings" (if the profile has import overrides) — this modifies the source .fbx/.obj

**From the Mesh Optimizer window (Tools > DevCrow > Mesh Optimizer):**
- **Bulk Ops tab** > "Apply All Profiles" to apply everything in the scene
- **Bulk Ops tab** > "Apply to Selection" for selected objects only

---

## The Editor Window

### Overview Tab
Shows all tagged objects grouped by their assigned profile. Click any object name to ping/select it in the Hierarchy.

### Bulk Ops Tab
- **Tag Selected Objects** — adds the tag component and assigns the chosen profile to all selected GameObjects with renderers
- **Apply All Profiles** — applies every tagged object's profile in the scene
- **Apply to Selection** — applies profiles only on selected tagged objects
- **Apply Import Settings to Selection** — applies import overrides (triggers reimport)

### Audit Tab
- **Validate Project Settings** — checks if Unity settings match what your profiles expect (static batching enabled, light probes present, GI enabled, etc.)
- **Find Untagged Renderers** — lists all renderers in the scene without a profile
- **Find Read/Write Enabled Meshes** — finds all model assets with Read/Write on (common memory waste)

### Preview Tab
Select a tagged object, click "Refresh Preview" to see a diff of what would change before applying.

---

## Important Notes

### Undo Support
All renderer and static flag changes support Ctrl+Z. Bulk operations are collapsed into a single undo step.

### Import Settings Are Different
Import settings modify the **source asset** (.fbx/.obj), not the scene instance. This means:
- Changes affect ALL instances of that mesh in ALL scenes
- A confirmation dialog appears if the mesh is used by multiple objects
- **Reimport cannot be undone with Ctrl+Z**

### Apply to Children
When enabled, the profile is applied to all child renderers. Children that have their own MeshOptimizationTag with a profile assigned are **skipped** — their own profile takes priority.

### Build Stripping
The MeshOptimizationTag component is completely stripped from builds. It has zero runtime overhead.

### SkinnedMeshRenderer Limitations
- `Receive GI` mode is not available on SkinnedMeshRenderers (MeshRenderer only)
- Static Batching on SkinnedMeshRenderers has no effect — a warning is logged

---

## Example Profiles

| Profile | Shadows | GI | Batching | Probes | Import |
|---|---|---|---|---|---|
| **Small Prop** | Cast Off, Receive Off | No Contribute, Light Probes | Static Batch On, Occludee On | Blend Probes, Reflection Off | High Compression, R/W Off |
| **Hero Asset** | Cast On, Receive On | Contribute On, Lightmaps | Occluder On, Occludee On | Blend Probes, Blend Reflections | No Compression, R/W Off |
| **Background** | Cast Off, Receive Off | No Contribute, Light Probes | Static Batch On | Off, Off | High Compression, R/W Off |
