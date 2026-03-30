using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DevCrow.Tools.MeshOptimizer.Editor
{
    public class MeshOptimizerWindow : EditorWindow
    {
        private enum Tab { Overview, BulkOps, Audit, Preview }

        // ── Colors ───────────────────────────────────────────────────────
        private static readonly Color StatsBarBg      = new(0.13f, 0.13f, 0.13f, 0.70f);
        private static readonly Color SectionBg       = new(0.18f, 0.18f, 0.18f, 0.45f);
        private static readonly Color SectionBorder   = new(0.35f, 0.35f, 0.35f, 0.50f);
        private static readonly Color ChildrenBadgeBg = new(0.28f, 0.56f, 1.00f, 0.22f);
        private static readonly Color ChildrenBadgeFg = new(0.55f, 0.75f, 1.00f, 1.00f);
        private static readonly Color UncoveredColor  = new(1.00f, 0.45f, 0.25f, 1.00f);

        private static readonly Color[] ProfileAccents =
        {
            new(0.28f, 0.56f, 1.00f, 1f),  // blue
            new(0.95f, 0.60f, 0.25f, 1f),  // orange
            new(0.30f, 0.78f, 0.42f, 1f),  // green
            new(0.72f, 0.38f, 0.92f, 1f),  // purple
            new(0.95f, 0.80f, 0.18f, 1f),  // amber
            new(0.22f, 0.72f, 0.95f, 1f),  // cyan
        };

        // ── State ────────────────────────────────────────────────────────
        [SerializeField] private Tab _activeTab;
        [SerializeField] private MeshOptimizationProfile _bulkProfile;

        private Dictionary<MeshOptimizationProfile, List<MeshOptimizationTag>> _tagsByProfile;
        private bool _cacheStale = true;

        // Scroll positions
        private Vector2 _overviewScroll;
        private Vector2 _auditScroll;
        private Vector2 _previewScroll;
        private Vector2 _uncoveredScroll;

        private readonly Dictionary<string, bool> _foldouts = new();

        // Audit results
        private List<AuditWarning>  _auditWarnings;
        private List<Renderer>      _uncoveredRenderers;
        private List<(string assetPath, long fileSizeBytes)> _readWriteMeshes;

        // Preview
        private List<SettingDiff> _previewDiffs;

        // ── Menu ─────────────────────────────────────────────────────────

        [MenuItem("Tools/DevCrow/Mesh Optimizer")]
        public static void ShowWindow()
        {
            var w = GetWindow<MeshOptimizerWindow>();
            w.titleContent = new GUIContent("Mesh Optimizer",
                EditorGUIUtility.IconContent("d_MeshRenderer Icon").image);
            w.minSize = new Vector2(460, 380);
        }

        // ── Lifecycle ────────────────────────────────────────────────────

        private void OnEnable()
        {
            EditorApplication.hierarchyChanged      += OnHierarchyChanged;
            EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
            _cacheStale = true;
        }

        private void OnDisable()
        {
            EditorApplication.hierarchyChanged      -= OnHierarchyChanged;
            EditorSceneManager.activeSceneChangedInEditMode -= OnSceneChanged;
        }

        private void OnHierarchyChanged() => _cacheStale = true;

        private void OnSceneChanged(
            UnityEngine.SceneManagement.Scene prev,
            UnityEngine.SceneManagement.Scene next)
        {
            _cacheStale         = true;
            _auditWarnings      = null;
            _uncoveredRenderers = null;
            _readWriteMeshes    = null;
        }

        // ── OnGUI ────────────────────────────────────────────────────────

        private void OnGUI()
        {
            if (_cacheStale) RebuildCache();

            DrawToolbar();
            DrawStatsBar();

            switch (_activeTab)
            {
                case Tab.Overview: DrawOverview();      break;
                case Tab.BulkOps:  DrawBulkOps();       break;
                case Tab.Audit:    DrawAudit();          break;
                case Tab.Preview:  DrawPreview();        break;
            }
        }

        // ── Toolbar ──────────────────────────────────────────────────────

        private void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            DrawTabButton(Tab.Overview, "Overview");
            DrawTabButton(Tab.BulkOps,  "Bulk Ops");
            DrawTabButton(Tab.Audit,    "Audit");
            DrawTabButton(Tab.Preview,  "Preview");

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton))
                RefreshAll();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawTabButton(Tab tab, string label)
        {
            if (GUILayout.Toggle(_activeTab == tab, label, EditorStyles.toolbarButton))
                _activeTab = tab;
        }

        // ── Stats Bar ────────────────────────────────────────────────────

        private void DrawStatsBar()
        {
            int profiles = _tagsByProfile?.Count ?? 0;
            int tagged   = _tagsByProfile?.Values.Sum(l => l.Count) ?? 0;

            var rect = EditorGUILayout.GetControlRect(false, 18f);
            EditorGUI.DrawRect(rect, StatsBarBg);

            var style = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                normal    = { textColor = new Color(0.65f, 0.65f, 0.65f, 1f) }
            };

            string uncoveredText = _uncoveredRenderers == null
                ? "? uncovered"
                : _uncoveredRenderers.Count == 0
                    ? "✓ all covered"
                    : $"{_uncoveredRenderers.Count} uncovered";

            var uncoveredStyle = new GUIStyle(style);
            if (_uncoveredRenderers != null && _uncoveredRenderers.Count > 0)
                uncoveredStyle.normal.textColor = UncoveredColor;

            // Draw three segments
            float w3 = rect.width / 3f;
            GUI.Label(new Rect(rect.x,          rect.y, w3, rect.height),
                $"{profiles} profile{(profiles != 1 ? "s" : "")}", style);
            GUI.Label(new Rect(rect.x + w3,     rect.y, w3, rect.height),
                $"{tagged} tagged", style);
            GUI.Label(new Rect(rect.x + w3 * 2, rect.y, w3, rect.height),
                uncoveredText, uncoveredStyle);
        }

        // ── Overview Tab ─────────────────────────────────────────────────

        private void DrawOverview()
        {
            EditorGUILayout.Space(6);

            if (_tagsByProfile == null || _tagsByProfile.Count == 0)
            {
                DrawEmptyState(
                    "No tagged objects in scene.",
                    "Use Bulk Ops to tag objects, or add a\n'Mesh Optimization Tag' component manually.");
                return;
            }

            _overviewScroll = EditorGUILayout.BeginScrollView(_overviewScroll);

            int profileIndex = 0;
            foreach (var kvp in _tagsByProfile)
            {
                var profile = kvp.Key;
                var tags    = kvp.Value;
                string key  = profile.name;

                var accent = ProfileAccents[profileIndex % ProfileAccents.Length];
                profileIndex++;

                if (!_foldouts.ContainsKey(key)) _foldouts[key] = true;

                // Colored profile header
                var headerRect = EditorGUILayout.GetControlRect(false, 24f);
                var bgColor = new Color(accent.r, accent.g, accent.b, 0.12f);
                EditorGUI.DrawRect(headerRect, bgColor);
                EditorGUI.DrawRect(new Rect(headerRect.x, headerRect.y, 3f, headerRect.height), accent);

                // Foldout arrow + label
                _foldouts[key] = EditorGUI.Foldout(
                    new Rect(headerRect.x + 8f, headerRect.y + 3f, headerRect.width - 100f, 18f),
                    _foldouts[key],
                    $"  {profile.name}",
                    true,
                    new GUIStyle(EditorStyles.foldout)
                        { fontStyle = FontStyle.Bold, normal = { textColor = accent } });

                // Object count badge
                string countLabel = $"{tags.Count} object{(tags.Count != 1 ? "s" : "")}";
                GUI.Label(
                    new Rect(headerRect.xMax - 90f, headerRect.y + 3f, 82f, 18f),
                    countLabel,
                    new GUIStyle(EditorStyles.miniLabel)
                        { alignment = TextAnchor.MiddleRight, normal = { textColor = accent } });

                if (!_foldouts[key]) continue;

                // Object rows
                foreach (var tag in tags)
                {
                    if (tag == null) continue;
                    DrawObjectRow(tag, accent);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawObjectRow(MeshOptimizationTag tag, Color accent)
        {
            var rowRect = EditorGUILayout.GetControlRect(false, 20f);
            float x = rowRect.x + 14f;

            // Ping / select on click
            if (Event.current.type == EventType.MouseDown && rowRect.Contains(Event.current.mousePosition))
            {
                EditorGUIUtility.PingObject(tag.gameObject);
                Selection.activeGameObject = tag.gameObject;
                Event.current.Use();
            }

            // Name
            var nameStyle = new GUIStyle(EditorStyles.label)
                { normal = { textColor = new Color(0.55f, 0.80f, 1.00f, 1f) } };
            GUI.Label(new Rect(x, rowRect.y + 1f, 200f, 18f), tag.gameObject.name, nameStyle);
            x += 205f;

            // (+children) pill
            if (tag.ApplyToChildren)
            {
                int childCount = tag.GetComponentsInChildren<Renderer>(true).Length;
                string badgeText = $"+{childCount} children";
                var badgeSize = new Vector2(EditorStyles.miniLabel.CalcSize(new GUIContent(badgeText)).x + 8f, 14f);
                var badgeRect = new Rect(x, rowRect.y + 3f, badgeSize.x, badgeSize.y);
                EditorGUI.DrawRect(badgeRect, ChildrenBadgeBg);
                GUI.Label(badgeRect, badgeText,
                    new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter,
                        normal = { textColor = ChildrenBadgeFg } });
            }
        }

        // ── Bulk Ops Tab ──────────────────────────────────────────────────

        private void DrawBulkOps()
        {
            EditorGUILayout.Space(6);

            // Profile selector
            BeginSection("Profile");
            _bulkProfile = (MeshOptimizationProfile)EditorGUILayout.ObjectField(
                "Active Profile", _bulkProfile, typeof(MeshOptimizationProfile), false);
            EndSection();

            if (_bulkProfile == null)
            {
                EditorGUILayout.HelpBox(
                    "Select a profile above to enable bulk operations.", MessageType.Info);
                return;
            }

            EditorGUILayout.Space(4);

            // Tag Objects
            BeginSection("Tag Objects");
            int selectedCount = Selection.gameObjects.Length;
            using (new EditorGUI.DisabledScope(selectedCount == 0))
            {
                if (GUILayout.Button(
                        selectedCount == 0
                            ? "Tag Selected Objects  (select objects first)"
                            : $"Tag Selected Objects  ({selectedCount} selected)",
                        GUILayout.Height(26)))
                    TagSelectedObjects(_bulkProfile);
            }
            EndSection();

            EditorGUILayout.Space(4);

            // Apply Settings
            BeginSection("Apply Settings");

            int taggedCount = _tagsByProfile?.Values.Sum(l => l.Count) ?? 0;
            using (new EditorGUI.DisabledScope(taggedCount == 0))
            {
                if (GUILayout.Button($"Apply All Profiles  ({taggedCount} objects)", GUILayout.Height(26)))
                    ApplyAllProfiles();
            }

            EditorGUILayout.Space(2);

            int selectedTaggedCount = Selection.gameObjects
                .Count(go => go.TryGetComponent<MeshOptimizationTag>(out var t) && t.Profile != null);
            using (new EditorGUI.DisabledScope(selectedTaggedCount == 0))
            {
                if (GUILayout.Button($"Apply to Selection  ({selectedTaggedCount} tagged)", GUILayout.Height(22)))
                    ApplyToSelection();
            }

            EndSection();

            EditorGUILayout.Space(4);

            // Import Settings (collapsed warning section)
            BeginSection("Import Settings  ⚠");
            EditorGUILayout.HelpBox(
                "Modifies the source mesh asset on disk and triggers a reimport. " +
                "Cannot be undone with Ctrl+Z. Shared meshes will prompt for confirmation.",
                MessageType.Warning);
            using (new EditorGUI.DisabledScope(selectedTaggedCount == 0))
            {
                if (GUILayout.Button("Apply Import Settings to Selection", GUILayout.Height(22)))
                    ApplyImportToSelection();
            }
            EndSection();
        }

        // ── Audit Tab ────────────────────────────────────────────────────

        private void DrawAudit()
        {
            EditorGUILayout.Space(6);
            _auditScroll = EditorGUILayout.BeginScrollView(_auditScroll);

            // ── Project Settings ─────────────────────────────────────────
            BeginSection("Project Settings");
            if (GUILayout.Button("Validate Project Settings", GUILayout.Height(24)))
                _auditWarnings = MeshOptimizerAuditor.ValidateProjectSettings();

            if (_auditWarnings != null)
            {
                if (_auditWarnings.Count == 0)
                    EditorGUILayout.HelpBox("All project settings look good!", MessageType.Info);
                else
                    foreach (var w in _auditWarnings)
                        EditorGUILayout.HelpBox($"[{w.Category}]  {w.Message}", w.Severity);
            }
            EndSection();

            EditorGUILayout.Space(6);

            // ── Uncovered Renderers ───────────────────────────────────────
            BeginSection("Coverage");

            if (GUILayout.Button("Find Uncovered Renderers", GUILayout.Height(24)))
                _uncoveredRenderers = MeshOptimizerAuditor.FindUncoveredRenderers();

            if (_uncoveredRenderers != null)
            {
                if (_uncoveredRenderers.Count == 0)
                {
                    EditorGUILayout.HelpBox("All renderers are covered by a tag.", MessageType.Info);
                }
                else
                {
                    var warningStyle = new GUIStyle(EditorStyles.boldLabel)
                        { normal = { textColor = UncoveredColor } };
                    EditorGUILayout.LabelField(
                        $"⚠  {_uncoveredRenderers.Count} uncovered renderer(s)", warningStyle);
                    EditorGUILayout.HelpBox(
                        "These renderers have no tag on themselves and no ancestor with " +
                        "Apply to Children enabled. They will be skipped by all Apply operations.",
                        MessageType.Warning);

                    _uncoveredScroll = EditorGUILayout.BeginScrollView(
                        _uncoveredScroll, GUILayout.MaxHeight(160));

                    foreach (var r in _uncoveredRenderers)
                    {
                        if (r == null) continue;
                        EditorGUILayout.BeginHorizontal();
                        if (GUILayout.Button(r.gameObject.name, EditorStyles.linkLabel))
                        {
                            EditorGUIUtility.PingObject(r.gameObject);
                            Selection.activeGameObject = r.gameObject;
                        }
                        string type = r is SkinnedMeshRenderer ? "Skinned" : "Mesh";
                        GUILayout.Label(type, EditorStyles.miniLabel, GUILayout.Width(50));
                        GUILayout.FlexibleSpace();
                        EditorGUILayout.EndHorizontal();
                    }

                    EditorGUILayout.EndScrollView();
                }
            }
            EndSection();

            EditorGUILayout.Space(6);

            // ── Read/Write Audit ─────────────────────────────────────────
            BeginSection("Memory Audit");

            if (GUILayout.Button("Find Read/Write Enabled Meshes", GUILayout.Height(24)))
                _readWriteMeshes = MeshOptimizerAuditor.FindReadWriteMeshes();

            if (_readWriteMeshes != null)
            {
                long totalBytes = _readWriteMeshes.Sum(m => m.fileSizeBytes);
                if (_readWriteMeshes.Count == 0)
                {
                    EditorGUILayout.HelpBox("No Read/Write enabled meshes found.", MessageType.Info);
                }
                else
                {
                    EditorGUILayout.LabelField(
                        $"{_readWriteMeshes.Count} mesh(es)  (~{FormatBytes(totalBytes)} on disk)",
                        EditorStyles.boldLabel);
                    EditorGUILayout.HelpBox(
                        "Read/Write keeps a CPU copy at runtime — doubles mesh memory cost. " +
                        "Disable unless the mesh is modified at runtime.",
                        MessageType.Warning);

                    foreach (var (path, size) in _readWriteMeshes)
                    {
                        EditorGUILayout.BeginHorizontal();
                        if (GUILayout.Button(System.IO.Path.GetFileName(path), EditorStyles.linkLabel))
                        {
                            var obj = AssetDatabase.LoadMainAssetAtPath(path);
                            EditorGUIUtility.PingObject(obj);
                            Selection.activeObject = obj;
                        }
                        GUILayout.Label(FormatBytes(size), EditorStyles.miniLabel, GUILayout.Width(60));
                        GUILayout.FlexibleSpace();
                        EditorGUILayout.EndHorizontal();
                    }
                }
            }
            EndSection();

            EditorGUILayout.EndScrollView();
        }

        // ── Preview Tab ──────────────────────────────────────────────────

        private void DrawPreview()
        {
            EditorGUILayout.Space(6);

            var selectedGo = Selection.activeGameObject;
            if (selectedGo == null)
            {
                DrawEmptyState("Nothing selected.",
                    "Select a tagged GameObject to preview\nwhat the profile would change.");
                return;
            }

            var tag = selectedGo.GetComponent<MeshOptimizationTag>();
            if (tag == null || tag.Profile == null)
            {
                DrawEmptyState($"'{selectedGo.name}' has no tag or no profile.",
                    "Assign a Mesh Optimization Tag component\nwith a profile to preview changes.");
                return;
            }

            if (GUILayout.Button("Refresh Preview", GUILayout.Height(24)))
                _previewDiffs = MeshOptimizerApplier.PreviewChanges(tag);

            if (_previewDiffs == null)
            {
                EditorGUILayout.HelpBox("Click Refresh Preview to see pending changes.", MessageType.Info);
                return;
            }

            if (_previewDiffs.Count == 0)
            {
                EditorGUILayout.HelpBox("All settings already match. Nothing to change.", MessageType.Info);
                return;
            }

            EditorGUILayout.Space(4);
            _previewScroll = EditorGUILayout.BeginScrollView(_previewScroll);

            // Header
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Setting", EditorStyles.miniLabel, GUILayout.Width(180));
            GUILayout.Label("Current", EditorStyles.miniLabel, GUILayout.Width(110));
            GUILayout.Label("→",       EditorStyles.miniLabel, GUILayout.Width(18));
            GUILayout.Label("New",     EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            var newStyle = new GUIStyle(EditorStyles.miniLabel)
                { normal = { textColor = new Color(0.30f, 0.88f, 0.35f) } };

            foreach (var diff in _previewDiffs)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(diff.SettingName, GUILayout.Width(180));
                GUILayout.Label(diff.CurrentValue, EditorStyles.miniLabel, GUILayout.Width(110));
                GUILayout.Label("→", GUILayout.Width(18));
                GUILayout.Label(diff.NewValue, newStyle);
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndScrollView();
        }

        // ── Actions ──────────────────────────────────────────────────────

        private void TagSelectedObjects(MeshOptimizationProfile profile)
        {
            int count = 0;
            foreach (var go in Selection.gameObjects)
            {
                if (go.GetComponent<Renderer>() == null) continue;

                if (!go.TryGetComponent<MeshOptimizationTag>(out var tag))
                    tag = Undo.AddComponent<MeshOptimizationTag>(go);

                var so = new SerializedObject(tag);
                so.FindProperty("_profile").objectReferenceValue = profile;
                so.ApplyModifiedProperties();
                count++;
            }

            _cacheStale = true;
            Debug.Log($"[MeshOptimizer] Tagged {count} object(s) with '{profile.name}'.");
        }

        private void ApplyAllProfiles()
        {
            if (_tagsByProfile == null) return;

            int undoGroup = Undo.GetCurrentGroup();
            int count = 0;

            foreach (var kvp in _tagsByProfile)
            {
                if (kvp.Key == null) continue;
                foreach (var tag in kvp.Value)
                {
                    if (tag == null) continue;
                    if (tag.ApplyToChildren)
                        MeshOptimizerApplier.ApplyToGameObjectAndChildren(tag);
                    else
                        MeshOptimizerApplier.ApplyToGameObject(tag);
                    count++;
                }
            }

            Undo.CollapseUndoOperations(undoGroup);
            Undo.SetCurrentGroupName("Apply All Mesh Profiles");
            Debug.Log($"[MeshOptimizer] Applied profiles to {count} tag(s).");
        }

        private void ApplyToSelection()
        {
            int undoGroup = Undo.GetCurrentGroup();
            int count = 0;

            foreach (var go in Selection.gameObjects)
            {
                if (!go.TryGetComponent<MeshOptimizationTag>(out var tag) || tag.Profile == null)
                    continue;

                if (tag.ApplyToChildren)
                    MeshOptimizerApplier.ApplyToGameObjectAndChildren(tag);
                else
                    MeshOptimizerApplier.ApplyToGameObject(tag);

                count++;
            }

            Undo.CollapseUndoOperations(undoGroup);
            Undo.SetCurrentGroupName("Apply Mesh Profiles to Selection");
            Debug.Log($"[MeshOptimizer] Applied to {count} selected tag(s).");
        }

        private void ApplyImportToSelection()
        {
            var processed = new HashSet<string>();
            foreach (var go in Selection.gameObjects)
            {
                if (!go.TryGetComponent<MeshOptimizationTag>(out var tag) || tag.Profile == null)
                    continue;

                var r = go.GetComponent<Renderer>();
                if (r == null) continue;

                string path = MeshOptimizerApplier.GetMeshAssetPath(r);
                if (string.IsNullOrEmpty(path) || !processed.Add(path)) continue;

                MeshOptimizerApplier.ApplyImportSettings(tag);
            }
        }

        // ── Cache ────────────────────────────────────────────────────────

        private void RebuildCache()
        {
            _tagsByProfile = new Dictionary<MeshOptimizationProfile, List<MeshOptimizationTag>>();

            foreach (var tag in FindObjectsByType<MeshOptimizationTag>(FindObjectsSortMode.None))
            {
                var profile = tag.Profile;
                if (profile == null) continue;

                if (!_tagsByProfile.TryGetValue(profile, out var list))
                {
                    list = new List<MeshOptimizationTag>();
                    _tagsByProfile[profile] = list;
                }
                list.Add(tag);
            }

            _cacheStale = false;
        }

        private void RefreshAll()
        {
            _cacheStale         = true;
            _auditWarnings      = null;
            _uncoveredRenderers = null;
            _readWriteMeshes    = null;
            _previewDiffs       = null;
            Repaint();
        }

        // ── UI Helpers ───────────────────────────────────────────────────

        private static void BeginSection(string title)
        {
            EditorGUILayout.Space(2);
            var rect = EditorGUILayout.BeginVertical();
            EditorGUI.DrawRect(rect, SectionBg);

            // 1px border
            EditorGUI.DrawRect(new Rect(rect.x,           rect.y,            rect.width, 1), SectionBorder);
            EditorGUI.DrawRect(new Rect(rect.x,           rect.yMax - 1,     rect.width, 1), SectionBorder);
            EditorGUI.DrawRect(new Rect(rect.x,           rect.y,            1,          rect.height), SectionBorder);
            EditorGUI.DrawRect(new Rect(rect.xMax - 1,    rect.y,            1,          rect.height), SectionBorder);

            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        private static void EndSection()
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(2);
        }

        private static void DrawEmptyState(string headline, string body)
        {
            EditorGUILayout.Space(24);
            GUILayout.Label(headline, new GUIStyle(EditorStyles.boldLabel)
                { alignment = TextAnchor.MiddleCenter, fontSize = 12 });
            GUILayout.Label(body, new GUIStyle(EditorStyles.wordWrappedMiniLabel)
                { alignment = TextAnchor.MiddleCenter });
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024f:F1} KB";
            return $"{bytes / (1024f * 1024f):F1} MB";
        }
    }
}
