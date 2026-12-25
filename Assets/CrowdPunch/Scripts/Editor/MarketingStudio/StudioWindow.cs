using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CrowdPunch.Editor.Marketing
{
    public sealed class StudioWindow : EditorWindow
    {
        enum LogoPosition { Off, BottomLeft, TopCenter, MiddleCenter, BottomCenter }
        static readonly Output[] Sizes = Output.Standard.Append(Output.YouTubeBanner).Append(Output.Closeup).Concat(Output.Library).Concat(Output.Icons).ToArray();
        static readonly int LogoIndex = Array.FindIndex(Sizes, o => o.Key == Format.LibraryLogo);
        readonly string[] formats = Sizes.Select(o => o.Label).ToArray();
        [SerializeField] MarketingComposition draft, source;
        [SerializeField] int selected = -1, formatIndex = 2, scale = 1;
        [SerializeField] bool transparent, guides;
        Vector2 inspectorScroll, layerScroll;
        [SerializeField] LogoPosition logoPosition;
        [SerializeField] bool heroGuide = true, halfSize;
        Texture2D preview, logoPreview;
        bool previewPending;
        string error;
        Output Current => Sizes[formatIndex].Resolve(draft);
        ArtLayer Selection => selected >= 0 && selected < draft.layers.Count ? draft.layers[selected] : null;

        [MenuItem("Crowd Punch/Marketing Studio")]
        public static void Open() => GetWindow<StudioWindow>("Marketing Studio").Show();

        void OnEnable()
        {
            minSize = new Vector2(940, 530);
            saveChangesMessage = "Save changes to the composition in Marketing Studio?";
            Undo.undoRedoEvent += OnUndo;
            if (!draft) Load(StudioLibrary.List(false).FirstOrDefault());
            else QueuePreview();
        }

        void OnDisable()
        {
            Undo.undoRedoEvent -= OnUndo;
            if (preview) DestroyImmediate(preview);
            if (logoPreview) DestroyImmediate(logoPreview);
        }

        void OnDestroy()
        {
            if (draft) DestroyImmediate(draft);
        }

        void OnUndo(in UndoRedoInfo info)
        {
            if (draft && info.undoName == "Edit marketing composition") Changed();
        }

        void Changed()
        {
            hasUnsavedChanges = true;
            QueuePreview();
        }

        void QueuePreview()
        {
            previewPending = true;
            Repaint();
        }

        void Update()
        {
            if (previewPending && !EditorApplication.isCompiling) RefreshPreview();
        }

        void RefreshPreview()
        {
            previewPending = false;
            if (!this || !draft) return;
            if (preview) DestroyImmediate(preview);
            if (logoPreview) DestroyImmediate(logoPreview);
            try
            {
                preview = StudioRenderer.Render(draft, Current, 1, transparent);
                if (Current.Key == Format.LibraryHero && logoPosition != LogoPosition.Off)
                    logoPreview = StudioRenderer.Render(draft, Output.Logo);
                error = null;
            }
            catch (Exception ex) { error = ex.Message; }
            Repaint();
        }

        public void Load(MarketingComposition asset)
        {
            if (draft && hasUnsavedChanges)
            {
                int choice = EditorUtility.DisplayDialogComplex("Switch composition", saveChangesMessage,
                    "Save", "Cancel", "Discard");
                if (choice == 1) return;
                if (choice == 0) SaveChanges();
            }
            if (draft) DestroyImmediate(draft);
            source = asset && !asset.preset ? asset : null;
            draft = asset ? Instantiate(asset) : CreateInstance<MarketingComposition>();
            draft.name = asset ? asset.name : "Untitled";
            draft.preset = false;
            draft.hideFlags = HideFlags.HideAndDontSave;
            if (draft.cameraFrame.format is Format.Shortcut512 or Format.YouTubeBanner)
                formatIndex = Array.FindIndex(Sizes, o => o.Key == draft.cameraFrame.format);
            hasUnsavedChanges = false;
            selected = -1;
            inspectorScroll = layerScroll = Vector2.zero;
            QueuePreview();
        }

        public override void SaveChanges()
        {
            Save(false, source && draft.name == source.name ? source : null);
            base.SaveChanges();
        }

        void Save(bool preset, MarketingComposition target)
        {
            var saved = StudioLibrary.Save(draft, target, preset);
            if (!preset)
            {
                source = saved;
                draft.name = saved.name;
                hasUnsavedChanges = false;
            }
            ShowNotification(new GUIContent("Saved " + saved.name));
        }

        void Library(bool preset)
        {
            var menu = new GenericMenu();
            var assets = StudioLibrary.List(preset);
            if (assets.Length == 0) menu.AddDisabledItem(new GUIContent("Library empty"));
            foreach (var asset in assets)
                menu.AddItem(new GUIContent(asset.name), source == asset, () => Load(asset));
            menu.ShowAsContext();
        }

        void Toolbar()
        {
            using var bar = new EditorGUILayout.HorizontalScope(EditorStyles.toolbar);
            if (GUILayout.Button("New", EditorStyles.toolbarButton)) { Load(null); GUIUtility.ExitGUI(); }
            if (GUILayout.Button("Open", EditorStyles.toolbarDropDown)) Library(false);
            if (GUILayout.Button("From preset", EditorStyles.toolbarDropDown)) Library(true);
            EditorGUI.BeginChangeCheck();
            draft.name = EditorGUILayout.TextField(draft.name, EditorStyles.toolbarTextField, GUILayout.MinWidth(105));
            if (EditorGUI.EndChangeCheck()) hasUnsavedChanges = true;
            if (GUILayout.Button("Save", EditorStyles.toolbarButton)) SaveChanges();
            if (GUILayout.Button("Save copy", EditorStyles.toolbarButton)) Save(false, null);
            if (GUILayout.Button("Save preset", EditorStyles.toolbarButton)) Save(true, null);
            GUILayout.FlexibleSpace();
            EditorGUI.BeginChangeCheck();
            formats[LogoIndex] = Output.Logo.Resolve(draft).Label;
            formatIndex = EditorGUILayout.Popup(formatIndex, formats, EditorStyles.toolbarPopup, GUILayout.Width(250));
            if (EditorGUI.EndChangeCheck())
            {
                QueuePreview();
                GUIUtility.ExitGUI();
            }
        }

        void OnGUI()
        {
            if (!draft) return;
            Toolbar();
            if (Event.current.type is EventType.MouseDown or EventType.MouseDrag or EventType.KeyDown
                or EventType.ExecuteCommand or EventType.MouseUp or EventType.Used or EventType.ScrollWheel)
                Undo.RecordObject(draft, "Edit marketing composition");
            using (new EditorGUILayout.HorizontalScope())
            {
                Layers();
                Canvas();
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(300), GUILayout.ExpandHeight(true)))
                {
                    inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll);
                    float old = EditorGUIUtility.labelWidth;
                    EditorGUIUtility.labelWidth = 105;
                    EditorGUI.BeginChangeCheck();
                    if (Selection != null) StudioInspector.Layer(Selection, Current);
                    else StudioInspector.Scene(draft, Current);
                    if (EditorGUI.EndChangeCheck()) Changed();
                    EditorGUIUtility.labelWidth = old;
                    EditorGUILayout.EndScrollView();
                }
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                bool fixedAlpha = Current.IsLibrary || Current.Key == Format.AppIcon;
                using (new EditorGUI.DisabledScope(fixedAlpha))
                {
                    EditorGUI.BeginChangeCheck();
                    bool alpha = GUILayout.Toggle(fixedAlpha ? Current.Key == Format.LibraryLogo : transparent,
                        "Transparent backdrop", EditorStyles.toolbarButton);
                    if (EditorGUI.EndChangeCheck()) { transparent = alpha; QueuePreview(); }
                }
                if (Current.Key == Format.LibraryHero)
                    heroGuide = GUILayout.Toggle(heroGuide, "860 x 380 safe area", EditorStyles.toolbarButton);
                else guides = GUILayout.Toggle(guides, "Safe area", EditorStyles.toolbarButton);
                if (GUILayout.Button("Refresh", EditorStyles.toolbarButton)) QueuePreview();
                GUILayout.FlexibleSpace();
                if (!Current.FixedSize)
                    scale = EditorGUILayout.Popup(scale - 1, new[] { "1x", "2x", "3x", "4x" }, EditorStyles.toolbarPopup, GUILayout.Width(46)) + 1;
                int factor = Current.FixedSize ? 1 : scale;
                GUILayout.Label($"{Current.Encoding}   {Current.Width * factor} x {Current.Height * factor}", EditorStyles.miniLabel);
                using (new EditorGUI.DisabledScope(!preview || previewPending))
                {
                    if (GUILayout.Button("Export current", EditorStyles.toolbarButton)) Export(new[] { Current });
                    if (GUILayout.Button("Export icons", EditorStyles.toolbarButton)) Export(Output.Icons);
                    if (GUILayout.Button("Export Library", EditorStyles.toolbarButton)) Export(Output.Library);
                    if (GUILayout.Button("Batch export", EditorStyles.toolbarDropDown))
                    {
                        var menu = new GenericMenu();
                        menu.AddItem(new GUIContent($"All formats including icons (Library, YouTube and icons fixed, others {scale}x)"), false, () => Export(Output.All));
                        menu.AddItem(new GUIContent("Store, social and Library without icons"), false, () => Export(Output.Standard.Append(Output.YouTubeBanner).Concat(Output.Library).ToArray()));
                        menu.AddItem(new GUIContent($"Original 12 formats ({scale}x)"), false, () => Export(Output.Standard));
                        menu.ShowAsContext();
                    }
                }
            }
        }

        void Export(Output[] outputs)
        {
            try
            {
                var folder = StudioExport.Write(draft, outputs, scale, transparent, outputs.Length > 1);
                if (folder != null) EditorUtility.RevealInFinder(folder);
            }
            catch (Exception ex) { EditorUtility.DisplayDialog("Export stopped", ex.Message, "OK"); }
        }

        void Layers()
        {
            using var column = new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(202), GUILayout.ExpandHeight(true));
            GUILayout.Space(6);
            if (GUILayout.Toggle(selected == -1, "Camera, lights & backdrop", "Button", GUILayout.Height(26)) && selected != -1)
                Select(-1);
            GUILayout.Space(8);
            GUILayout.Label("LAYERS    /    FRONT FIRST", EditorStyles.miniBoldLabel);
            using (new EditorGUILayout.HorizontalScope())
                foreach (LayerKind kind in Enum.GetValues(typeof(LayerKind)))
                    if (GUILayout.Button("+ " + kind))
                    {
                        draft.layers.Add(new ArtLayer
                        {
                            label = kind.ToString(), kind = kind,
                            font = kind == LayerKind.Text ? AssetDatabase.LoadAssetAtPath<Font>(MarketingComposition.Typeface) : null,
                            layout = new Placement { height = kind == LayerKind.Text ? .15f : .65f }
                        });
                        Changed();
                        Select(draft.layers.Count - 1);
                    }

            using (var scroll = new EditorGUILayout.ScrollViewScope(layerScroll))
            {
                layerScroll = scroll.scrollPosition;
                for (int i = draft.layers.Count - 1; i >= 0; i--)
                {
                    var item = draft.layers[i];
                    using var line = new EditorGUILayout.HorizontalScope();
                    var p = item.At(Current);
                    bool included = SteamLibrary.Includes(item, Current);
                    using (new EditorGUI.DisabledScope(!included))
                    {
                        bool visible = GUILayout.Toggle(included && p.visible, GUIContent.none, GUILayout.Width(16));
                        if (included && visible != p.visible) { item.Editable(Current).visible = visible; Changed(); }
                    }
                    string label = (item.overrides.Contains(p) ? "* " : "") + item.label;
                    if (GUILayout.Toggle(i == selected, new GUIContent(label, item.kind.ToString()), "Button",
                        GUILayout.Height(23), GUILayout.Width(150)) && i != selected) Select(i);
                }
            }
            GUILayout.Label("*   Layout override for this size", EditorStyles.miniLabel);
            using (new EditorGUI.DisabledScope(Selection == null))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(selected == draft.layers.Count - 1))
                        if (GUILayout.Button("Forward")) Move(1);
                    using (new EditorGUI.DisabledScope(selected <= 0))
                        if (GUILayout.Button("Back")) Move(-1);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Duplicate"))
                    {
                        var copy = JsonUtility.FromJson<ArtLayer>(JsonUtility.ToJson(Selection));
                        copy.label += " copy";
                        draft.layers.Insert(selected + 1, copy);
                        Changed();
                        Select(selected + 1);
                    }
                    if (GUILayout.Button("Remove"))
                    {
                        draft.layers.RemoveAt(selected);
                        Changed();
                        Select(-1);
                    }
                }
            }
        }

        void Move(int step)
        {
            var item = Selection;
            draft.layers.RemoveAt(selected);
            draft.layers.Insert(selected + step, item);
            Changed();
            Select(selected + step);
        }

        void Select(int index)
        {
            selected = index;
            inspectorScroll = Vector2.zero;
            GUI.FocusControl(null);
            GUIUtility.ExitGUI();
        }

        void Canvas()
        {
            using var column = new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true));
            GUILayout.Space(10);
            GUILayout.Label(Current.Label, EditorStyles.boldLabel);
            GUILayout.Label(Current.Guide, EditorStyles.wordWrappedMiniLabel);
            bool hero = Current.Key == Format.LibraryHero;
            if (hero)
            {
                var next = (LogoPosition)EditorGUILayout.EnumPopup("Preview logo", logoPosition);
                if (next != logoPosition)
                {
                    logoPosition = next;
                    if (!logoPreview && next != LogoPosition.Off) QueuePreview();
                }
            }
            if (Current.Key == Format.LibraryCapsule)
                halfSize = EditorGUILayout.ToggleLeft("Half-size proof (300 x 450, fit to window)", halfSize);
            if (Current.IsLibrary && (!hero || logoPosition != LogoPosition.Off)
                && !SteamLibrary.HasTitle(draft, hero ? Output.Logo.Resolve(draft) : Current))
                EditorGUILayout.HelpBox("Select a visible text or image layer and set its Library role to Title.", MessageType.Warning);
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Warning);
            Rect area = GUILayoutUtility.GetRect(100, 100000, 80, 100000, GUILayout.ExpandHeight(true));
            EditorGUI.DrawRect(area, new Color(.105f, .105f, .115f));
            float ratio = Mathf.Min((area.width - 24) / Current.Width, (area.height - 24) / Current.Height);
            if (Current.Key == Format.LibraryCapsule && halfSize)
                ratio = Mathf.Min(ratio, .5f / EditorGUIUtility.pixelsPerPoint);
            var rect = new Rect(0, 0, Current.Width * ratio, Current.Height * ratio) { center = area.center };
            if (preview && ratio > 0)
            {
                EditorGUI.DrawTextureTransparent(rect, preview);
                if (hero && logoPreview && logoPosition != LogoPosition.Off)
                {
                    float fit = Mathf.Min(rect.height * .38f / logoPreview.height, rect.width * .35f / logoPreview.width);
                    var logo = new Rect(0, 0, logoPreview.width * fit, logoPreview.height * fit) { center = rect.center };
                    if (logoPosition == LogoPosition.BottomLeft) logo.x = rect.x + rect.width * .04f;
                    if (logoPosition == LogoPosition.TopCenter) logo.y = rect.y + rect.height * .05f;
                    if (logoPosition is LogoPosition.BottomLeft or LogoPosition.BottomCenter)
                        logo.y = rect.yMax - logo.height - rect.height * .05f;
                    GUI.DrawTexture(logo, logoPreview);
                }
                if (hero ? heroGuide : guides)
                {
                    var safe = hero ? new Rect(0, 0, 860 * ratio, 380 * ratio) { center = rect.center }
                        : new Rect(0, 0, rect.width * .9f, rect.height * .9f) { center = rect.center };
                    Handles.DrawSolidRectangleWithOutline(safe, Color.clear, new Color(1, 1, 1, .7f));
                }
                Drag(rect);
            }
            if (Current.Key == Format.Small && preview)
                GUILayout.Box(preview, GUIStyle.none, GUILayout.Width(231), GUILayout.Height(87));
            if (Current.IsIcon && preview)
            {
                using var proofs = new EditorGUILayout.HorizontalScope();
                foreach (int side in new[] { 16, 32, 64 })
                {
                    float points = side / EditorGUIUtility.pixelsPerPoint;
                    GUILayout.Box(preview, GUIStyle.none, GUILayout.Width(points), GUILayout.Height(points));
                    GUILayout.Label(side + " px", EditorStyles.miniLabel);
                }
            }
            GUILayout.Label("Select a layer and drag to move it. Scroll over the preview to resize.", EditorStyles.wordWrappedMiniLabel);
            GUILayout.Space(8);
        }

        void Drag(Rect rect)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive);
            var e = Event.current;
            if (Selection == null || !SteamLibrary.Includes(Selection, Current)) return;
            if (e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition))
            {
                GUIUtility.hotControl = id;
                e.Use();
            }
            if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id)
            {
                float zoom = Selection.kind == LayerKind.Model ? draft.Frame(Current.Key).zoom : 1;
                Selection.Editable(Current).center += new Vector2(e.delta.x / rect.width, e.delta.y / rect.height) / zoom;
                Changed();
                e.Use();
            }
            if (e.type == EventType.MouseUp && GUIUtility.hotControl == id)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }
            if (e.type == EventType.ScrollWheel && rect.Contains(e.mousePosition))
            {
                var p = Selection.Editable(Current);
                p.height = Mathf.Clamp(p.height * Mathf.Exp(-e.delta.y * .04f), .005f, 5);
                Changed();
                e.Use();
            }
        }
    }
}
