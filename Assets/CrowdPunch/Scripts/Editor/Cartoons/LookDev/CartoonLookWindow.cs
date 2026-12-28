using System;
using System.IO;
using CrowdPunch.Editor.Marketing;
using UnityEditor;
using UnityEngine;

namespace CrowdPunch.Editor.Cartoons
{
    internal sealed class CartoonLookWindow : EditorWindow
    {
        enum View { Studio, Original, Split }
        static readonly string[] Tabs = { "Lighting", "Fighter", "Goblins", "Village" };
        [SerializeField] int frame = 68, tab, range;
        static readonly string[] Ranges = { "01   Standoff", "02   One careful step", "03   Two eager helpers", "04   Perfect alignment", "05   Moral support", "06   Oh.", "07   Liftoff", "01 - 07   All" };
        int First => range switch { 1 => 180, 2 => 300, 3 => 420, 4 => 516, 5 => 600, 6 => 684, _ => 0 };
        int Last => range switch { 0 => 179, 1 => 299, 2 => 419, 3 => 515, 4 => 599, 5 => 683, _ => 719 };
        [SerializeField] View view;
        [SerializeField] float split = .5f;
        [SerializeField] string session;
        [SerializeField] Vector2 scroll;
        MarketingComposition art;
        CartoonLookScene shot;
        Texture2D styled, original;
        int originalFrame = -1;
        bool dirty = true;
        readonly CartoonLookLoop loop = new();
        string error;

        [MenuItem("Crowd Punch/Cartoons/Panel 1 Look Studio")]
        static void Open() => ShowPanel(0);

        [MenuItem("Crowd Punch/Cartoons/Panel 2 Look Studio")]
        static void OpenStep() => ShowPanel(1);

        [MenuItem("Crowd Punch/Cartoons/Panel 3 Look Studio")]
        static void OpenHelpers() => ShowPanel(2);

        [MenuItem("Crowd Punch/Cartoons/Panel 4 Look Studio")]
        static void OpenAlignment() => ShowPanel(3);

        [MenuItem("Crowd Punch/Cartoons/Panel 5 Look Studio")]
        static void OpenSupport() => ShowPanel(4);

        [MenuItem("Crowd Punch/Cartoons/Panel 6 Look Studio")]
        static void OpenReaction() => ShowPanel(5);

        [MenuItem("Crowd Punch/Cartoons/Panel 7 Look Studio")]
        static void OpenFlight() => ShowPanel(6);

        static void ShowPanel(int panel)
        {
            var window = GetWindow<CartoonLookWindow>("Cartoon Look Studio");
            window.SelectRange(panel);
            window.Show();
            window.Focus();
        }

        void SelectRange(int next)
        {
            loop.Clear();
            range = next;
            frame = range switch { 0 => 68, 1 => 235, 2 => 328, 3 => 453, 4 => 558, 5 => 654, 6 => 716, _ => 0 };
            Refresh();
        }

        void OnEnable()
        {
            minSize = new Vector2(740, 530);
            EditorApplication.playModeStateChanged += OnPlayMode;
            Undo.undoRedoPerformed += LookChanged;
            dirty = true;
        }

        void Refresh()
        {
            loop.Pause();
            dirty = true;
            Repaint();
        }

        void LookChanged()
        {
            loop.Clear();
            if (view == View.Original) view = View.Studio;
            Refresh();
        }

        void OnPlayMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) Release();
            if (state == PlayModeStateChange.EnteredEditMode) Refresh();
        }

        void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            Undo.undoRedoPerformed -= LookChanged;
            Release();
        }

        void Release()
        {
            loop.Clear();
            shot?.Dispose();
            shot = null;
            if (art)
            {
                session = CartoonLook.Serialize(art);
                DestroyImmediate(art);
            }
            if (original) DestroyImmediate(original);
            if (styled) DestroyImmediate(styled);
            originalFrame = -1;
        }

        void OnBecameInvisible()
        {
            if (loop.Running) Refresh();
        }

        void Update()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (!dirty && !loop.Running) return;
            dirty = false;
            try
            {
                if (loop.Running)
                {
                    frame = loop.Advance(shot, art);
                    Repaint();
                    return;
                }
                if (!art)
                {
                    var path = Path.Combine(CartoonLook.Reviews, "Standoff.json");
                    var initial = string.IsNullOrEmpty(session) && File.Exists(path) ? File.ReadAllText(path) : session;
                    art = CartoonLook.Create(string.IsNullOrEmpty(initial) ? null : initial);
                }
                shot ??= new CartoonLookScene();
                if (view != View.Studio && (originalFrame != frame || !original))
                {
                    if (original) DestroyImmediate(original);
                    original = shot.Render(art, frame, 960, true);
                    originalFrame = frame;
                }
                if (view != View.Original)
                {
                    if (styled) DestroyImmediate(styled);
                    styled = shot.Render(art, frame, 960, false);
                }
                error = null;
            }
            catch (Exception ex)
            {
                loop.Clear();
                error = ex.Message;
                Debug.LogException(ex);
            }
            Repaint();
        }

        void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Return to Edit Mode to preview the shot.", MessageType.Info);
                return;
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                int selection = EditorGUILayout.Popup(range, Ranges, EditorStyles.toolbarPopup, GUILayout.Width(140));
                if (selection != range) SelectRange(selection);
                EditorGUI.BeginChangeCheck();
                view = (View)GUILayout.Toolbar((int)view, new[] { "Studio", "Original", "Split" },
                    EditorStyles.toolbarButton, GUILayout.Width(220));
                if (EditorGUI.EndChangeCheck()) Refresh();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Reset to Haymaker", EditorStyles.toolbarButton))
                {
                    Replace(null);
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button("Load look", EditorStyles.toolbarButton)) Files(true);
                using (new EditorGUI.DisabledScope(!art))
                {
                    if (GUILayout.Button("Save look", EditorStyles.toolbarButton)) Files(false);
                    if (GUILayout.Button("Export PNG", EditorStyles.toolbarButton)) Export();
                }
            }
            if (error != null)
            {
                EditorGUILayout.HelpBox(error, MessageType.Warning);
                if (GUILayout.Button("Reload preview")) { Release(); Refresh(); }
            }
            if (!art || shot == null) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
                {
                    DrawPreview();
                    if (view == View.Split)
                    {
                        using var row = new EditorGUILayout.HorizontalScope();
                        GUILayout.Label("Original", GUILayout.Width(52));
                        split = GUILayout.HorizontalSlider(split, .01f, .99f);
                        GUILayout.Label("Studio", GUILayout.Width(44));
                    }
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(loop.Label, GUILayout.Width(110)))
                        {
                            if (loop.Running) Refresh();
                            else
                            {
                                view = View.Studio;
                                loop.Start(frame, First, Last);
                            }
                        }
                        EditorGUI.BeginChangeCheck();
                        frame = EditorGUILayout.IntSlider(frame, First, Last);
                        if (EditorGUI.EndChangeCheck()) Refresh();
                    }
                    GUILayout.Label("Silent loop at 30 fps   /   Studio PNG at 1080 x 1920",
                        EditorStyles.centeredGreyMiniLabel);
                }
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(360)))
                {
                    GUILayout.Space(8);
                    GUILayout.Label("Village Haymaker - Cartoon", EditorStyles.boldLabel);
                    int next = GUILayout.Toolbar(tab, Tabs);
                    if (tab != next) { tab = next; scroll = Vector2.zero; }
                    scroll = EditorGUILayout.BeginScrollView(scroll);
                    float prior = EditorGUIUtility.labelWidth;
                    EditorGUIUtility.labelWidth = 128;
                    try
                    {
                        if (Event.current.type is not (EventType.Layout or EventType.Repaint))
                            Undo.RecordObject(art, "Adjust cartoon look");
                        EditorGUI.BeginChangeCheck();
                        Controls();
                        if (EditorGUI.EndChangeCheck()) LookChanged();
                    }
                    finally
                    {
                        EditorGUIUtility.labelWidth = prior;
                        EditorGUILayout.EndScrollView();
                    }
                }
            }
        }

        void DrawPreview()
        {
            var area = GUILayoutUtility.GetRect(100, 100000, 100, 100000, GUILayout.ExpandHeight(true));
            EditorGUI.DrawRect(area, new Color(.075f, .079f, .09f));
            float h = Mathf.Min(area.height - 16, (area.width - 16) * 16 / 9);
            var rect = new Rect(0, 0, h * 9 / 16, h) { center = area.center };
            var image = loop.Running && loop.Current ? loop.Current : styled;
            if (view != View.Original && image) GUI.DrawTexture(rect, image);
            if (view == View.Original && original) GUI.DrawTexture(rect, original);
            if (view != View.Split || !original) return;
            rect.width *= split;
            GUI.DrawTextureWithTexCoords(rect, original, new Rect(0, 0, split, 1));
            EditorGUI.DrawRect(new Rect(rect.xMax, rect.y, 1, rect.height), Color.white);
        }

        void Controls()
        {
            GUILayout.Space(6);
            if (tab == 0)
            {
                art.supersample = EditorGUILayout.Toggle("Supersample", art.supersample);
                StudioInspector.Lights(art);
                art.cameraFrame.wash = EditorGUILayout.ColorField("Colour wash", art.cameraFrame.wash);
                if (art.crispLighting && art.portraitLighting && art.matteCartoon)
                    EditorGUILayout.HelpBox("Matte cartoon uses three flat bands. Turn it off to try rim light and highlights.", MessageType.None);
                return;
            }
            if (tab == 3)
            {
                var village = art.layers[0];
                village.defocus = EditorGUILayout.Slider("Defocus", village.defocus, 0, 4);
                village.tint = EditorGUILayout.ColorField("Tint / opacity", village.tint);
                EditorGUILayout.HelpBox("Reduce opacity to reveal the coloured backdrop behind the village.", MessageType.None);
                art.core = EditorGUILayout.ColorField("Centre", art.core);
                art.edge = EditorGUILayout.ColorField("Edge", art.edge);
                art.focus = EditorGUILayout.Vector2Field("Origin", art.focus);
                art.rays = EditorGUILayout.Slider("Rays", art.rays, 0, 1);
                art.dots = EditorGUILayout.Slider("Halftone", art.dots, 0, 1);
                return;
            }
            var actor = art.layers[tab];
            actor.tint = EditorGUILayout.ColorField("Tint / opacity", actor.tint);
            actor.ink = EditorGUILayout.ColorField("Ink", actor.ink);
            actor.outline = EditorGUILayout.Slider("Outline", actor.outline, 0, .12f);
            actor.shadow = EditorGUILayout.Slider("Shadow", actor.shadow, 0, .15f);
            StudioInspector.Finish(actor);
        }

        void Replace(string json)
        {
            var next = CartoonLook.Create(json);
            if (art)
            {
                Undo.RecordObject(art, "Replace cartoon look");
                EditorUtility.CopySerialized(next, art);
                DestroyImmediate(next);
            }
            else art = next;
            session = json;
            view = View.Studio;
            LookChanged();
        }

        void Files(bool load)
        {
            Refresh();
            try
            {
                Directory.CreateDirectory(CartoonLook.Reviews);
                string folder = Path.GetFullPath(CartoonLook.Reviews);
                string path = load ? EditorUtility.OpenFilePanel("Load cartoon look", folder, "json")
                    : EditorUtility.SaveFilePanel("Save cartoon look", folder, "Standoff", "json");
                if (string.IsNullOrEmpty(path)) return;
                if (load) Replace(File.ReadAllText(path));
                else File.WriteAllText(path, CartoonLook.Serialize(art));
            }
            catch (Exception ex) { EditorUtility.DisplayDialog("Cartoon look", ex.Message, "OK"); }
        }

        void Export()
        {
            Refresh();
            Texture2D frameImage = null;
            try
            {
                Directory.CreateDirectory(CartoonLook.Reviews);
                string path = EditorUtility.SaveFilePanel("Export Studio frame", Path.GetFullPath(CartoonLook.Reviews),
                    $"Cartoon-{frame:000}", "png");
                if (string.IsNullOrEmpty(path)) return;
                shot ??= new CartoonLookScene();
                frameImage = shot.Render(art, frame, 1920, false);
                File.WriteAllBytes(path, frameImage.EncodeToPNG());
                ShowNotification(new GUIContent("Studio frame saved"));
            }
            catch (Exception ex) { EditorUtility.DisplayDialog("Export Studio frame", ex.Message, "OK"); }
            finally { if (frameImage) DestroyImmediate(frameImage); }
        }
    }
}
