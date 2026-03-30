using System;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DevCrow.Tools.MeshOptimizer
{
    /// <summary>
    /// A serializable setting with an override toggle.
    /// Used by MeshOptimizationTag to override individual profile values per object.
    /// </summary>
    [Serializable]
    public struct OverridableSetting<T>
    {
        public bool useOverride;
        public T value;

        public OverridableSetting(T defaultValue)
        {
            useOverride = false;
            value = defaultValue;
        }
    }

    /// <summary>
    /// Baseline optimization settings for a category of mesh objects.
    /// Assign to a MeshOptimizationTag component. Individual settings can be
    /// overridden per-object directly on the tag component in the Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "New Mesh Optimization Profile",
        menuName = "DevCrow/Mesh Optimization Profile", order = 100)]
    public class MeshOptimizationProfile : ScriptableObject
    {
        public const string Version = "1.0.0";

        // ── Object ───────────────────────────────────────────────────────
        [SerializeField] private int _layer = 0; // 0 = Default layer

        // ── Shadows ──────────────────────────────────────────────────────
        [SerializeField] private ShadowCastingMode _castShadows = ShadowCastingMode.On;
        [SerializeField] private bool _receiveShadows = true;

        // ── Global Illumination ──────────────────────────────────────────
        [SerializeField] private bool _contributeGI = false;
        [SerializeField] private ReceiveGI _receiveGI = ReceiveGI.LightProbes;

        // ── Occlusion & Batching ─────────────────────────────────────────
        [SerializeField] private bool _staticBatching = false;
        [SerializeField] private bool _occluderStatic = false;
        [SerializeField] private bool _occludeeStatic = false;

        // ── Probes ───────────────────────────────────────────────────────
        [SerializeField] private UnityEngine.Rendering.LightProbeUsage _lightProbeUsage =
            UnityEngine.Rendering.LightProbeUsage.BlendProbes;
        [SerializeField] private UnityEngine.Rendering.ReflectionProbeUsage _reflectionProbeUsage =
            UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;

        // ── Motion ───────────────────────────────────────────────────────
        [SerializeField] private MotionVectorGenerationMode _motionVectors =
            MotionVectorGenerationMode.Camera;
        [SerializeField] private bool _allowDynamicOcclusion = true;

        // ── Mesh Import Settings ─────────────────────────────────────────
#if UNITY_EDITOR
        [SerializeField] private ModelImporterMeshCompression _meshCompression =
            ModelImporterMeshCompression.Off;
        [SerializeField] private ModelImporterNormals _normalsMode = ModelImporterNormals.Import;
        [SerializeField] private ModelImporterIndexFormat _indexFormat = ModelImporterIndexFormat.Auto;
#endif
        [SerializeField] private bool _optimizeMesh = true;
        [SerializeField] private bool _readWriteEnabled = false;
        [SerializeField] private bool _generateLightmapUVs = false;
        [SerializeField] private bool _weldVertices = true;

        // ── Properties ───────────────────────────────────────────────────

        public int Layer => _layer;

        public ShadowCastingMode CastShadows => _castShadows;
        public bool ReceiveShadows => _receiveShadows;
        public bool ContributeGI => _contributeGI;
        public ReceiveGI ReceiveGlobalIllumination => _receiveGI;
        public bool StaticBatching => _staticBatching;
        public bool OccluderStatic => _occluderStatic;
        public bool OccludeeStatic => _occludeeStatic;
        public UnityEngine.Rendering.LightProbeUsage LightProbeUsage => _lightProbeUsage;
        public UnityEngine.Rendering.ReflectionProbeUsage ReflectionProbeUsage => _reflectionProbeUsage;
        public MotionVectorGenerationMode MotionVectors => _motionVectors;
        public bool AllowDynamicOcclusion => _allowDynamicOcclusion;

#if UNITY_EDITOR
        public ModelImporterMeshCompression MeshCompression => _meshCompression;
        public ModelImporterNormals NormalsMode => _normalsMode;
        public ModelImporterIndexFormat IndexFormat => _indexFormat;
#endif
        public bool OptimizeMesh => _optimizeMesh;
        public bool ReadWriteEnabled => _readWriteEnabled;
        public bool GenerateLightmapUVs => _generateLightmapUVs;
        public bool WeldVertices => _weldVertices;
    }
}
