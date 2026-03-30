namespace DevCrow.Tools.MeshOptimizer.Editor
{
    /// <summary>
    /// Performance, visual, and usage guidance for each optimization setting.
    /// Shared between the Profile and Tag custom inspectors.
    /// </summary>
    internal static class SettingTooltips
    {
        public static string Get(string propertyName) => propertyName switch
        {
            "_layer" or "_layerOverride" =>
                "Sets which Unity layer this object belongs to.\n\n" +
                "RENDERING: Camera Culling Masks use layers to include/exclude objects per camera.\n" +
                "PHYSICS: Collision layers are defined in Physics Settings per layer pair.\n" +
                "LIGHTING: Light culling masks also filter by layer.\n\n" +
                "USE for: separating UI from world geometry, per-camera visibility groups, " +
                "water surfaces, transparent pass objects, or any object needing custom culling.",

            "_castShadows" or "_castShadowsOverride" =>
                "Controls whether this object casts shadows.\n\n" +
                "PERF: Disabling removes this object from the shadow pass, saving draw calls.\n" +
                "VISUAL: No shadow cast by this object.\n\n" +
                "DISABLE for: small props, particles, objects inside other geometry.\n" +
                "ENABLE for: characters, large structures, any object where missing shadows look wrong.",

            "_receiveShadows" or "_receiveShadowsOverride" =>
                "Controls whether shadows from other objects appear on this surface.\n\n" +
                "PERF: Disabling saves shadow map sampling per fragment.\n" +
                "VISUAL: No shadows rendered on this object's surface.\n\n" +
                "DISABLE for: always-shadowed objects, self-illuminated objects, very small props.\n" +
                "ENABLE for: floors, walls, characters.",

            "_contributeGI" or "_contributeGIOverride" =>
                "Marks object as a static GI contributor (ContributeGI static flag).\n\n" +
                "PERF: Increases lightmap bake time and lightmap memory.\n" +
                "VISUAL: Object influences indirect lighting in the scene.\n\n" +
                "ENABLE for: large static geometry that significantly bounces light.\n" +
                "DISABLE for: small props, dynamic objects.",

            "_receiveGI" or "_receiveGIOverride" =>
                "How this object receives global illumination.\n\n" +
                "LIGHTMAPS: Baked textures. Higher quality, more memory, needs UV2.\n" +
                "LIGHT PROBES: Interpolated probe data. Lower memory, good for smaller objects.\n\n" +
                "USE LIGHTMAPS for: large static surfaces where lighting detail matters.\n" +
                "USE LIGHT PROBES for: small props, objects reused across scenes.",

            "_staticBatching" or "_staticBatchingOverride" =>
                "Combines static meshes at build time to reduce draw calls.\n\n" +
                "PERF: Fewer draw calls (major GPU win). Increases memory (combined mesh copy).\n" +
                "VISUAL: No visual change.\n\n" +
                "ENABLE for: static geometry that never moves.\n" +
                "DISABLE for: moving objects, very large unique meshes.\n" +
                "NOTE: Has no effect on SkinnedMeshRenderers.",

            "_occluderStatic" or "_occluderStaticOverride" =>
                "Marks this object as a potential occluder for occlusion culling.\n\n" +
                "PERF: Allows this object to hide objects behind it, saving draw calls.\n" +
                "ENABLE for: large opaque walls, floors, buildings.\n" +
                "DISABLE for: small, transparent, or thin objects.\n" +
                "REQUIRES: Occlusion Culling baked.",

            "_occludeeStatic" or "_occludeeStaticOverride" =>
                "Marks this object as occludable — can be hidden by occluders.\n\n" +
                "PERF: Object skipped entirely when behind an occluder.\n" +
                "ENABLE for: most static objects that can be hidden behind walls.\n" +
                "DISABLE for: objects that must always render.\n" +
                "REQUIRES: Occlusion Culling baked.",

            "_lightProbeUsage" or "_lightProbeUsageOverride" =>
                "How this object uses Light Probes for indirect lighting.\n\n" +
                "OFF: No probe lighting.\n" +
                "BLEND PROBES: Blends the 4 nearest probes. Default for most objects.\n" +
                "PROXY VOLUME: Uses LPPV for large objects spanning multiple probe zones.\n\n" +
                "REQUIRES: Light Probe Groups placed in the scene.",

            "_reflectionProbeUsage" or "_reflectionProbeUsageOverride" =>
                "How this object uses Reflection Probes for specular reflections.\n\n" +
                "OFF: Skybox reflection only.\n" +
                "BLEND PROBES: Best quality, blends nearby probes.\n" +
                "SIMPLE: Nearest probe only. Cheaper.\n\n" +
                "USE OFF for: fully matte objects, small non-reflective props.\n" +
                "REQUIRES: Reflection Probes placed in the scene.",

            "_motionVectors" or "_motionVectorsOverride" =>
                "Controls motion vector generation for post-processing effects.\n\n" +
                "CAMERA: Camera motion only. Cheap, sufficient for static objects.\n" +
                "OBJECT: Per-object motion. Needed for motion blur on moving objects.\n" +
                "FORCE NO MOTION: Never generate. Breaks motion blur and TAA on this object.\n\n" +
                "USE CAMERA for: static objects and small props.\n" +
                "USE OBJECT for: characters, vehicles, anything needing per-object motion blur.",

            "_allowDynamicOcclusion" or "_allowDynamicOcclusionOverride" =>
                "Allows Unity's runtime occlusion system to dynamically cull this object.\n\n" +
                "PERF: Allows Unity to skip rendering when object is determined to be hidden.\n" +
                "DISABLE for: objects that must always render (main character, critical gameplay elements).",

            "_meshCompression" or "_meshCompressionOverride" =>
                "Compresses mesh data to reduce disk/download size.\n\n" +
                "OFF: No compression. Largest file, highest precision.\n" +
                "LOW/MEDIUM/HIGH: Smaller files, may introduce vertex snapping.\n\n" +
                "USE HIGH for: small decorative props, distant objects.\n" +
                "USE OFF for: hero assets, characters, objects where vertex precision matters.\n" +
                "NOTE: Does NOT affect runtime memory — only build/disk size.",

            "_optimizeMesh" or "_optimizeMeshOverride" =>
                "Reorders mesh vertices and indices for optimal GPU rendering.\n\n" +
                "PERF: Improves GPU vertex cache utilization. Almost always beneficial.\n" +
                "ENABLE for: virtually everything.\n" +
                "DISABLE for: rare cases where vertex order must be preserved.",

            "_readWriteEnabled" or "_readWriteEnabledOverride" =>
                "Keeps a CPU-readable copy of the mesh data in memory at runtime.\n\n" +
                "PERF: DOUBLES runtime memory for this mesh.\n" +
                "ENABLE for: meshes modified at runtime (procedural deformation, runtime mesh reading).\n" +
                "DISABLE for: everything else. One of the most common memory waste sources.",

            "_generateLightmapUVs" or "_generateLightmapUVsOverride" =>
                "Generates a secondary UV channel (UV2) for lightmapping.\n\n" +
                "ENABLE for: static objects that receive baked lightmaps.\n" +
                "DISABLE for: dynamic objects, objects using Light Probes, objects with hand-authored UV2.",

            "_normalsMode" or "_normalsModeOverride" =>
                "How mesh normals are handled during import.\n\n" +
                "IMPORT: Uses normals from the source file. Best for hand-authored normals.\n" +
                "CALCULATE: Unity recalculates normals. Saves file size.\n" +
                "NONE: No normals. Smallest size but breaks standard lighting.",

            "_indexFormat" or "_indexFormatOverride" =>
                "Controls the mesh index buffer format.\n\n" +
                "AUTO: Unity picks 16-bit or 32-bit based on vertex count. Best default.\n" +
                "16-BIT: Saves memory, limited to 65,535 vertices.\n" +
                "32-BIT: Required for meshes over 65k vertices.",

            "_weldVertices" or "_weldVerticesOverride" =>
                "Merges vertices that share the same position during import.\n\n" +
                "PERF: Reduces vertex count.\n" +
                "ENABLE for: most objects.\n" +
                "DISABLE for: meshes with intentional split vertices at the same position.",

            _ => "No description available."
        };
    }
}
