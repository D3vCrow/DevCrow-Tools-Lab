using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using DevCrow.Tools.MeshOptimizer;

namespace DevCrow.Tools.MeshOptimizer.Editor
{
    /// <summary>
    /// Builds a test scene that demonstrates every feature of the Mesh Optimizer tool:
    ///   - Four optimization profiles (Hero, Mid, Small, Background)
    ///   - Apply-to-Children tags (Room, Statue, Columns)
    ///   - Individual per-object tags (Small Props)
    ///   - Mixed hierarchies (Display Cases: case=Mid, item=Small)
    ///   - Per-object override (Featured Relic overrides Cast Shadows)
    ///
    /// Menu: Tools > DevCrow > Create Demo Scene
    /// </summary>
    public static class MeshOptimizerDemoSceneBuilder
    {
        private const string ScenePath    = "Assets/Tools/MeshOptimizer/DemoScene/MeshOptimizer_Demo.unity";
        private const string ProfilesPath = "Assets/Tools/MeshOptimizer/DemoScene/Profiles";

        // ── Colors ───────────────────────────────────────────────────────
        private static readonly Color ColFloor        = new(0.30f, 0.28f, 0.24f);
        private static readonly Color ColWall         = new(0.62f, 0.57f, 0.50f);
        private static readonly Color ColCeiling      = new(0.52f, 0.50f, 0.48f);
        private static readonly Color ColStatueGold   = new(0.83f, 0.68f, 0.18f);
        private static readonly Color ColPedestal     = new(0.55f, 0.52f, 0.48f);
        private static readonly Color ColColumn       = new(0.88f, 0.86f, 0.82f);
        private static readonly Color ColCase         = new(0.28f, 0.18f, 0.10f);
        private static readonly Color ColGem          = new(0.20f, 0.55f, 0.95f);
        private static readonly Color ColPropEarth    = new(0.55f, 0.40f, 0.28f);
        private static readonly Color ColPropStone    = new(0.50f, 0.48f, 0.45f);
        private static readonly Color ColRelicGold    = new(1.00f, 0.88f, 0.08f);

        // ── Entry Point ──────────────────────────────────────────────────

        [MenuItem("Tools/DevCrow/Create Demo Scene")]
        public static void Build()
        {
            if (!EditorUtility.DisplayDialog("Create Mesh Optimizer Demo Scene",
                    $"Builds a test scene at:\n{ScenePath}\n\n" +
                    "This creates 4 profiles and ~40 tagged objects to demonstrate the tool.\n\n" +
                    "Proceed?", "Create", "Cancel"))
                return;

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            Directory.CreateDirectory(ProfilesPath);
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var (hero, mid, small, bg) = CreateProfiles();

            SetupLighting();
            SetupCamera();
            CreateRoom(bg);
            CreateHeroStatue(hero);
            CreateColumns(mid);
            CreateDisplayCases(mid, small);
            CreateSmallProps(small);
            CreateFeaturedRelic(small);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            Debug.Log($"[MeshOptimizer] Demo scene saved: {ScenePath}");

            EditorUtility.DisplayDialog("Demo Scene Ready",
                "Scene: Assets/Tools/MeshOptimizer/DemoScene/MeshOptimizer_Demo.unity\n\n" +
                "What to try:\n" +
                "  1. Open  Tools > DevCrow > Mesh Optimizer\n" +
                "  2. Overview tab  — objects grouped by profile\n" +
                "  3. Audit tab     — validate project settings\n" +
                "  4. Select 'Relic' — see an active override (Cast Shadows)\n" +
                "  5. Bulk Ops tab  — apply all profiles at once\n\n" +
                "Note: Import settings won't apply to built-in primitives\n" +
                "(no .fbx source). Bring in your own FBX to test those.",
                "OK");
        }

        // ── Profiles ─────────────────────────────────────────────────────

        private static (MeshOptimizationProfile hero, MeshOptimizationProfile mid,
            MeshOptimizationProfile small, MeshOptimizationProfile bg) CreateProfiles()
        {
            var hero  = GetOrCreateProfile("Hero_Asset");
            var mid   = GetOrCreateProfile("Mid_Prop");
            var small = GetOrCreateProfile("Small_Prop");
            var bg    = GetOrCreateProfile("Background");

            //                          cast  rcvShad  contGI  rcvGI  stBatch occluder occludee  lpu  rpu  mv  dynOcc  cmp  optM  rw    uvs  nrm  idx  weld
            ConfigureProfile(hero,         1,  true,    true,   1,     false,  false,   true,      1,   1,   0,  true,   0,  true, false, true,  0,   0,  true);
            ConfigureProfile(mid,          1,  true,    false,  2,     true,   false,   true,      1,   2,   0,  true,   1,  true, false, false, 0,   0,  true);
            ConfigureProfile(small,        0,  false,   false,  2,     true,   false,   true,      1,   0,   0,  true,   3,  true, false, false, 1,   0,  true);
            ConfigureProfile(bg,           1,  true,    false,  2,     true,   true,    false,     0,   0,   2,  false,  2,  true, false, false, 0,   0,  true);

            AssetDatabase.SaveAssets();
            return (hero, mid, small, bg);
        }

        private static MeshOptimizationProfile GetOrCreateProfile(string name)
        {
            string path = $"{ProfilesPath}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<MeshOptimizationProfile>(path);
            if (existing != null) return existing;

            var p = ScriptableObject.CreateInstance<MeshOptimizationProfile>();
            AssetDatabase.CreateAsset(p, path);
            return p;
        }

        /// <param name="castShadows">ShadowCastingMode int (0=Off 1=On 2=TwoSided 3=ShadowsOnly)</param>
        /// <param name="receiveGI">ReceiveGI int (1=Lightmaps 2=LightProbes)</param>
        /// <param name="lpu">LightProbeUsage int (0=Off 1=BlendProbes 2=UseProxyVolume)</param>
        /// <param name="rpu">ReflectionProbeUsage int (0=Off 1=BlendProbes 2=Simple)</param>
        /// <param name="mv">MotionVectorGenerationMode int (0=Camera 1=Object 2=ForceNoMotion)</param>
        /// <param name="cmp">ModelImporterMeshCompression int (0=Off 1=Low 2=Medium 3=High)</param>
        /// <param name="nrm">ModelImporterNormals int (0=Import 1=Calculate 2=None)</param>
        /// <param name="idx">ModelImporterIndexFormat int (0=Auto 1=16bit 2=32bit)</param>
        private static void ConfigureProfile(MeshOptimizationProfile p,
            int castShadows, bool rcvShadows, bool contGI, int receiveGI,
            bool staticBatch, bool occluder, bool occludee,
            int lpu, int rpu, int mv, bool dynOcc,
            int cmp, bool optMesh, bool rw, bool uvs, int nrm, int idx, bool weld)
        {
            var so = new SerializedObject(p);

            so.FindProperty("_castShadows").intValue              = castShadows;
            so.FindProperty("_receiveShadows").boolValue          = rcvShadows;
            so.FindProperty("_contributeGI").boolValue            = contGI;
            so.FindProperty("_receiveGI").intValue                = receiveGI;
            so.FindProperty("_staticBatching").boolValue          = staticBatch;
            so.FindProperty("_occluderStatic").boolValue          = occluder;
            so.FindProperty("_occludeeStatic").boolValue          = occludee;
            so.FindProperty("_lightProbeUsage").intValue          = lpu;
            so.FindProperty("_reflectionProbeUsage").intValue     = rpu;
            so.FindProperty("_motionVectors").intValue            = mv;
            so.FindProperty("_allowDynamicOcclusion").boolValue   = dynOcc;
            so.FindProperty("_meshCompression").intValue          = cmp;
            so.FindProperty("_optimizeMesh").boolValue            = optMesh;
            so.FindProperty("_readWriteEnabled").boolValue        = rw;
            so.FindProperty("_generateLightmapUVs").boolValue     = uvs;
            so.FindProperty("_normalsMode").intValue              = nrm;
            so.FindProperty("_indexFormat").intValue              = idx;
            so.FindProperty("_weldVertices").boolValue            = weld;

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(p);
        }

        // ── Lighting ─────────────────────────────────────────────────────

        private static void SetupLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.11f, 0.14f);

            // Sun
            var sun = MakeGo("Sun");
            var dl = sun.AddComponent<Light>();
            dl.type = LightType.Directional;
            dl.color = new Color(1f, 0.93f, 0.78f);
            dl.intensity = 1.1f;
            dl.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, -28f, 0f);

            // Warm fill — left alcove
            AddPointLight("PointLight_Warm", new Vector3(-5.5f, 3.2f, 0f),
                new Color(1f, 0.65f, 0.30f), 7f, 13f);

            // Cool fill — right alcove
            AddPointLight("PointLight_Cool", new Vector3(5.5f, 3.2f, 0f),
                new Color(0.35f, 0.55f, 1f), 5f, 13f);

            // Accent — statue spotlight
            AddPointLight("PointLight_Statue", new Vector3(0f, 4.5f, -1.5f),
                new Color(1f, 0.95f, 0.85f), 3.5f, 7f);

            // Relic highlight
            AddPointLight("PointLight_Relic", new Vector3(0f, 1.8f, 3.5f),
                new Color(1f, 0.90f, 0.30f), 2.5f, 5f);
        }

        private static void AddPointLight(string name, Vector3 pos, Color color, float intensity, float range)
        {
            var go = MakeGo(name, pos);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
        }

        // ── Camera ───────────────────────────────────────────────────────

        private static void SetupCamera()
        {
            var go = MakeGo("Main Camera", new Vector3(0f, 5.5f, -11f));
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            go.transform.rotation = Quaternion.Euler(22f, 0f, 0f);
        }

        // ── Room — Background profile, apply-to-children ─────────────────
        // Demonstrates: tag on root with no renderer, children inherit profile.

        private static void CreateRoom(MeshOptimizationProfile bg)
        {
            var root = MakeGo("=== Room ===");
            TagGo(root, bg, applyToChildren: true);   // ← tag is on root

            // Floor
            Paint(Prim(PrimitiveType.Plane, "Floor",
                new Vector3(0f, 0f, 0f), new Vector3(1.6f, 1f, 1.6f), root), ColFloor);

            // Ceiling
            var ceil = Prim(PrimitiveType.Plane, "Ceiling",
                new Vector3(0f, 6f, 0f), new Vector3(1.6f, 1f, 1.6f), root);
            ceil.transform.localEulerAngles = new Vector3(180f, 0f, 0f);
            Paint(ceil, ColCeiling);

            // Walls
            (string n, Vector3 pos, Vector3 euler)[] walls =
            {
                ("Wall_North", new Vector3(0f,  3f,  8f), new Vector3(90f,   0f, 0f)),
                ("Wall_South", new Vector3(0f,  3f, -8f), new Vector3(90f, 180f, 0f)),
                ("Wall_East",  new Vector3( 8f, 3f,  0f), new Vector3(90f, -90f, 0f)),
                ("Wall_West",  new Vector3(-8f, 3f,  0f), new Vector3(90f,  90f, 0f)),
            };

            foreach (var (n, pos, euler) in walls)
            {
                var w = Prim(PrimitiveType.Plane, n, pos, new Vector3(1.6f, 1f, 0.6f), root);
                w.transform.localEulerAngles = euler;
                Paint(w, ColWall);
            }
        }

        // ── Hero Statue — Hero_Asset profile, apply-to-children ──────────
        // Demonstrates: grouped hierarchy, one tag controls all children.

        private static void CreateHeroStatue(MeshOptimizationProfile hero)
        {
            var root = MakeGo("=== Hero Statue ===", Vector3.zero);
            TagGo(root, hero, applyToChildren: true);   // ← tag on root, no renderer here

            Paint(Prim(PrimitiveType.Cube,     "Pedestal",       new Vector3(0f, 0.40f, 0f), new Vector3(1.80f, 0.80f, 1.80f), root), ColPedestal);
            Paint(Prim(PrimitiveType.Cube,     "Pedestal_Trim",  new Vector3(0f, 0.85f, 0f), new Vector3(1.60f, 0.10f, 1.60f), root), ColStatueGold);
            Paint(Prim(PrimitiveType.Cylinder, "Shaft",          new Vector3(0f, 1.80f, 0f), new Vector3(0.35f, 0.90f, 0.35f), root), ColPedestal);
            Paint(Prim(PrimitiveType.Capsule,  "Body",           new Vector3(0f, 3.30f, 0f), new Vector3(0.65f, 1.00f, 0.65f), root), ColStatueGold);
            Paint(Prim(PrimitiveType.Sphere,   "Head",           new Vector3(0f, 4.70f, 0f), new Vector3(0.48f, 0.48f, 0.48f), root), ColStatueGold);
            Paint(Prim(PrimitiveType.Cylinder, "Crown",          new Vector3(0f, 5.02f, 0f), new Vector3(0.44f, 0.04f, 0.44f), root), ColStatueGold);
            // Orb held aloft (small offset to one side)
            Paint(Prim(PrimitiveType.Sphere,   "Orb",            new Vector3(0.5f, 3.8f, 0.3f), new Vector3(0.22f, 0.22f, 0.22f), root), ColGem);
        }

        // ── Columns — Mid_Prop profile, each column applies to children ───
        // Demonstrates: repeated grouped hierarchy pattern.

        private static void CreateColumns(MeshOptimizationProfile mid)
        {
            var root = MakeGo("=== Columns ===");

            Vector3[] positions = { new(-6f, 0f, -6f), new(6f, 0f, -6f), new(-6f, 0f, 6f), new(6f, 0f, 6f) };

            for (int i = 0; i < positions.Length; i++)
                BuildColumn($"Column_{i + 1}", positions[i], mid, root);
        }

        private static void BuildColumn(string name, Vector3 basePos, MeshOptimizationProfile profile, GameObject parent)
        {
            var col = MakeGo(name, basePos, parent);
            TagGo(col, profile, applyToChildren: true);   // ← tag on column root

            Paint(Prim(PrimitiveType.Cube,     "Base",    basePos + new Vector3(0f, 0.25f, 0f),  new Vector3(0.90f, 0.50f, 0.90f), col), ColColumn);
            Paint(Prim(PrimitiveType.Cylinder, "Shaft",   basePos + new Vector3(0f, 3.00f, 0f),  new Vector3(0.28f, 2.25f, 0.28f), col), ColColumn);
            Paint(Prim(PrimitiveType.Cube,     "Capital", basePos + new Vector3(0f, 5.60f, 0f),  new Vector3(0.70f, 0.20f, 0.70f), col), ColColumn);
        }

        // ── Display Cases — mixed: case=Mid, item=Small ───────────────────
        // Demonstrates: children in the same hierarchy can have different profiles.
        // The parent has NO tag — children are tagged individually.

        private static void CreateDisplayCases(MeshOptimizationProfile mid, MeshOptimizationProfile small)
        {
            var root = MakeGo("=== Display Cases ===");
            BuildDisplayCase("DisplayCase_Left",  new Vector3(-3.5f, 0f, 0f), mid, small, root);
            BuildDisplayCase("DisplayCase_Right", new Vector3( 3.5f, 0f, 0f), mid, small, root);
        }

        private static void BuildDisplayCase(string name, Vector3 pos,
            MeshOptimizationProfile caseProfile, MeshOptimizationProfile itemProfile, GameObject parent)
        {
            var root = MakeGo(name, pos, parent);
            // No tag on root — children tagged individually with different profiles

            var body = Prim(PrimitiveType.Cube, "Case_Body", pos + new Vector3(0f, 0.50f, 0f), new Vector3(1.2f, 1.00f, 0.8f), root);
            var top  = Prim(PrimitiveType.Cube, "Case_Top",  pos + new Vector3(0f, 1.05f, 0f), new Vector3(1.2f, 0.05f, 0.8f), root);
            var item = Prim(PrimitiveType.Sphere, "Gem",     pos + new Vector3(0f, 1.40f, 0f), new Vector3(0.28f, 0.28f, 0.28f), root);

            Paint(body, ColCase);
            Paint(top,  new Color(0.6f, 0.7f, 0.8f, 0.4f));  // faint glass
            Paint(item, ColGem);

            TagGo(body, caseProfile);   // Mid_Prop
            TagGo(top,  caseProfile);   // Mid_Prop
            TagGo(item, itemProfile);   // Small_Prop  ← different profile in same hierarchy
        }

        // ── Small Props — individual per-object tags ──────────────────────
        // Demonstrates: bulk tagging of many similar objects.

        private static void CreateSmallProps(MeshOptimizationProfile small)
        {
            var root = MakeGo("=== Small Props ===");

            (string name, Vector3 pos, Vector3 scale, PrimitiveType type, Color col)[] props =
            {
                ("Vase_1",     new Vector3(-5.0f, 0.35f, -1.5f), new Vector3(0.22f, 0.55f, 0.22f), PrimitiveType.Cylinder, ColPropEarth),
                ("Vase_2",     new Vector3( 5.0f, 0.28f, -1.5f), new Vector3(0.18f, 0.44f, 0.18f), PrimitiveType.Cylinder, ColPropEarth),
                ("Vase_3",     new Vector3(-5.3f, 0.30f,  2.0f), new Vector3(0.20f, 0.48f, 0.20f), PrimitiveType.Cylinder, new Color(0.6f, 0.35f, 0.15f)),
                ("Rock_1",     new Vector3(-3.8f, 0.18f,  3.8f), new Vector3(0.42f, 0.28f, 0.36f), PrimitiveType.Sphere,   ColPropStone),
                ("Rock_2",     new Vector3(-4.2f, 0.12f,  4.2f), new Vector3(0.28f, 0.20f, 0.32f), PrimitiveType.Sphere,   ColPropStone),
                ("Rock_3",     new Vector3( 3.9f, 0.16f,  3.7f), new Vector3(0.35f, 0.24f, 0.40f), PrimitiveType.Sphere,   ColPropStone),
                ("Crate_A",    new Vector3(-6.2f, 0.30f,  2.5f), new Vector3(0.60f, 0.60f, 0.60f), PrimitiveType.Cube,     new Color(0.45f, 0.30f, 0.15f)),
                ("Crate_B",    new Vector3(-6.0f, 0.90f,  2.5f), new Vector3(0.50f, 0.50f, 0.50f), PrimitiveType.Cube,     new Color(0.42f, 0.28f, 0.14f)),
                ("Barrel",     new Vector3( 6.2f, 0.50f,  2.5f), new Vector3(0.40f, 0.80f, 0.40f), PrimitiveType.Cylinder, new Color(0.38f, 0.22f, 0.10f)),
                ("Candle_1",   new Vector3(-1.5f, 0.05f,  5.5f), new Vector3(0.08f, 0.30f, 0.08f), PrimitiveType.Cylinder, new Color(0.95f, 0.92f, 0.85f)),
                ("Candle_2",   new Vector3( 1.5f, 0.05f,  5.5f), new Vector3(0.08f, 0.22f, 0.08f), PrimitiveType.Cylinder, new Color(0.95f, 0.92f, 0.85f)),
                ("Coin_Pile",  new Vector3( 0.0f, 0.04f,  3.8f), new Vector3(0.50f, 0.04f, 0.50f), PrimitiveType.Cylinder, new Color(0.85f, 0.72f, 0.12f)),
            };

            foreach (var (n, pos, scale, type, col) in props)
            {
                var go = Prim(type, n, pos, scale, root);
                Paint(go, col);
                TagGo(go, small);
            }
        }

        // ── Featured Relic — Small_Prop + Cast Shadows override ───────────
        // Demonstrates: per-object override. Relic uses Small_Prop (shadows OFF)
        // but overrides Cast Shadows to ON because it's the hero small object.

        private static void CreateFeaturedRelic(MeshOptimizationProfile small)
        {
            var root = MakeGo("=== Featured Relic [Override Demo] ===");

            var relicBase = Prim(PrimitiveType.Cube,   "Relic_Pedestal", new Vector3(0f, 0.12f, 3.5f), new Vector3(0.52f, 0.24f, 0.52f), root);
            var relic     = Prim(PrimitiveType.Sphere, "Relic",          new Vector3(0f, 0.48f, 3.5f), new Vector3(0.32f, 0.32f, 0.32f), root);

            Paint(relicBase, ColPedestal);
            Paint(relic,     ColRelicGold);

            TagGo(relicBase, small);

            // Tag relic with Small_Prop, then override Cast Shadows → On
            var tag = TagGo(relic, small);
            var so = new SerializedObject(tag);
            var castProp = so.FindProperty("_castShadowsOverride");
            castProp.FindPropertyRelative("useOverride").boolValue = true;
            castProp.FindPropertyRelative("value").intValue        = 1; // ShadowCastingMode.On
            so.ApplyModifiedProperties();

            // Log so user sees the example in console
            Debug.Log("[MeshOptimizer] 'Relic' object uses Small_Prop profile but overrides " +
                      "Cast Shadows → On. Select it to see the override in its Inspector.");
        }

        // ── Helpers ───────────────────────────────────────────────────────

        private static GameObject MakeGo(string name, Vector3 pos = default, GameObject parent = null)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            if (parent != null) go.transform.parent = parent.transform;
            return go;
        }

        private static GameObject Prim(PrimitiveType type, string name,
            Vector3 worldPos, Vector3 scale, GameObject parent)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.position = worldPos;
            go.transform.localScale = scale;
            go.transform.parent = parent.transform;
            return go;
        }

        private static void Paint(GameObject go, Color color)
        {
            var r = go.GetComponent<Renderer>();
            if (r != null) r.material.color = color;
        }

        private static MeshOptimizationTag TagGo(
            GameObject go, MeshOptimizationProfile profile, bool applyToChildren = false)
        {
            var tag = go.AddComponent<MeshOptimizationTag>();
            var so  = new SerializedObject(tag);
            so.FindProperty("_profile").objectReferenceValue   = profile;
            so.FindProperty("_applyToChildren").boolValue      = applyToChildren;
            so.ApplyModifiedProperties();
            return tag;
        }
    }
}
