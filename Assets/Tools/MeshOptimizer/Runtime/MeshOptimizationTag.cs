#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DevCrow.Tools.MeshOptimizer
{
    /// <summary>
    /// Tags a GameObject with a MeshOptimizationProfile.
    /// Per-setting overrides allow individual objects to deviate from the profile baseline.
    /// Editor-only — completely stripped from builds.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("DevCrow/Mesh Optimization Tag")]
    public class MeshOptimizationTag : MonoBehaviour
    {
        [SerializeField] private MeshOptimizationProfile _profile;
        [SerializeField] private bool _applyToChildren;

        // ── Per-Object Override Layer ─────────────────────────────────────
        // When useOverride = true, this value is used instead of the profile's value.

        // Object
        [SerializeField] private OverridableSetting<int> _layerOverride;

        // Shadows
        [SerializeField] private OverridableSetting<ShadowCastingMode> _castShadowsOverride;
        [SerializeField] private OverridableSetting<bool> _receiveShadowsOverride;

        // Global Illumination
        [SerializeField] private OverridableSetting<bool> _contributeGIOverride;
        [SerializeField] private OverridableSetting<ReceiveGI> _receiveGIOverride;

        // Occlusion & Batching
        [SerializeField] private OverridableSetting<bool> _staticBatchingOverride;
        [SerializeField] private OverridableSetting<bool> _occluderStaticOverride;
        [SerializeField] private OverridableSetting<bool> _occludeeStaticOverride;

        // Probes
        [SerializeField] private OverridableSetting<LightProbeUsage> _lightProbeUsageOverride;
        [SerializeField] private OverridableSetting<ReflectionProbeUsage> _reflectionProbeUsageOverride;

        // Motion
        [SerializeField] private OverridableSetting<MotionVectorGenerationMode> _motionVectorsOverride;
        [SerializeField] private OverridableSetting<bool> _allowDynamicOcclusionOverride;

        // Mesh Import
        [SerializeField] private OverridableSetting<ModelImporterMeshCompression> _meshCompressionOverride;
        [SerializeField] private OverridableSetting<bool> _optimizeMeshOverride;
        [SerializeField] private OverridableSetting<bool> _readWriteEnabledOverride;
        [SerializeField] private OverridableSetting<bool> _generateLightmapUVsOverride;
        [SerializeField] private OverridableSetting<ModelImporterNormals> _normalsModeOverride;
        [SerializeField] private OverridableSetting<ModelImporterIndexFormat> _indexFormatOverride;
        [SerializeField] private OverridableSetting<bool> _weldVerticesOverride;

        // ── Public Properties ─────────────────────────────────────────────

        public MeshOptimizationProfile Profile => _profile;
        public bool ApplyToChildren => _applyToChildren;

        // Object
        public OverridableSetting<int> LayerOverride => _layerOverride;

        // Shadows
        public OverridableSetting<ShadowCastingMode> CastShadowsOverride => _castShadowsOverride;
        public OverridableSetting<bool> ReceiveShadowsOverride => _receiveShadowsOverride;

        // Global Illumination
        public OverridableSetting<bool> ContributeGIOverride => _contributeGIOverride;
        public OverridableSetting<ReceiveGI> ReceiveGIOverride => _receiveGIOverride;

        // Occlusion & Batching
        public OverridableSetting<bool> StaticBatchingOverride => _staticBatchingOverride;
        public OverridableSetting<bool> OccluderStaticOverride => _occluderStaticOverride;
        public OverridableSetting<bool> OccludeeStaticOverride => _occludeeStaticOverride;

        // Probes
        public OverridableSetting<LightProbeUsage> LightProbeUsageOverride => _lightProbeUsageOverride;
        public OverridableSetting<ReflectionProbeUsage> ReflectionProbeUsageOverride => _reflectionProbeUsageOverride;

        // Motion
        public OverridableSetting<MotionVectorGenerationMode> MotionVectorsOverride => _motionVectorsOverride;
        public OverridableSetting<bool> AllowDynamicOcclusionOverride => _allowDynamicOcclusionOverride;

        // Mesh Import
        public OverridableSetting<ModelImporterMeshCompression> MeshCompressionOverride => _meshCompressionOverride;
        public OverridableSetting<bool> OptimizeMeshOverride => _optimizeMeshOverride;
        public OverridableSetting<bool> ReadWriteEnabledOverride => _readWriteEnabledOverride;
        public OverridableSetting<bool> GenerateLightmapUVsOverride => _generateLightmapUVsOverride;
        public OverridableSetting<ModelImporterNormals> NormalsModeOverride => _normalsModeOverride;
        public OverridableSetting<ModelImporterIndexFormat> IndexFormatOverride => _indexFormatOverride;
        public OverridableSetting<bool> WeldVerticesOverride => _weldVerticesOverride;

        public bool HasImportOverrides =>
            _meshCompressionOverride.useOverride || _normalsModeOverride.useOverride ||
            _indexFormatOverride.useOverride || _optimizeMeshOverride.useOverride ||
            _readWriteEnabledOverride.useOverride || _generateLightmapUVsOverride.useOverride ||
            _weldVerticesOverride.useOverride;
    }
}
#endif
