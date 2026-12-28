using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrowdPunch.Editor.Marketing
{
    internal static class StudioInspector
    {
        static void Heading(string label)
        {
            GUILayout.Space(8);
            GUILayout.Label(label, EditorStyles.boldLabel);
        }

        static T Asset<T>(string label, T value) where T : Object
        {
            var next = (T)EditorGUILayout.ObjectField(label, value, typeof(T), false);
            return !next || AssetDatabase.GetAssetPath(next).StartsWith("Assets/") ? next : value;
        }

        static Color Swatch(string label, Color value, bool alpha = false) =>
            EditorGUILayout.ColorField(new GUIContent(label), value, true, alpha, false);

        public static void Scene(MarketingComposition art, Output output)
        {
            if (output.Key == Format.LibraryLogo)
            {
                Heading("Transparent Library Logo");
                art.logoAspect = EditorGUILayout.Slider("Width / height", art.logoAspect, .25f, 8);
                if (GUILayout.Button("Reset to 1280 x 720")) { art.logoAspect = 1280f / 720; GUI.changed = true; }
                EditorGUILayout.HelpBox("The PNG will be 1280 px wide or 720 px tall. Check custom placements after changing the ratio.", MessageType.Info);
                return;
            }
            if (output.Key == Format.LibraryHero)
            {
                Heading("Hero framing");
                art.heroOffset = EditorGUILayout.Vector2Field("Shift all X / Y", art.heroOffset);
                EditorGUILayout.HelpBox("Shift the entire shot, including image layers. Check the edges for gaps.", MessageType.None);
            }
            Heading("Camera");
            var frame = art.Frame(output.Key);
            bool local = frame.format == output.Key && frame != art.cameraFrame;
            bool create = EditorGUILayout.ToggleLeft("Override camera for " + output.Name, local);
            if (create != local)
            {
                if (local) art.frames.Remove(frame);
                else art.frames.Add(frame.Copy(output.Key));
                frame = art.Frame(output.Key);
            }
            EditorGUI.BeginChangeCheck();
            if (output.IsIcon && !create) frame = frame.Copy(output.Key);
            frame.angle = EditorGUILayout.Vector2Field("Pitch / yaw", frame.angle);
            frame.pan = EditorGUILayout.Vector2Field("Pan X / Y", frame.pan);
            frame.zoom = EditorGUILayout.Slider("Zoom", frame.zoom, .1f, 4);
            frame.fieldOfView = EditorGUILayout.Slider("FOV (0 = ortho)", frame.fieldOfView, 0, 80);
            frame.wash = Swatch("Colour wash", frame.wash, true);
            if (EditorGUI.EndChangeCheck() && output.IsIcon && !create) art.frames.Add(frame);
            art.supersample = EditorGUILayout.Toggle(new GUIContent("Supersample", "Four subpixel samples on each model, in previews and exports."), art.supersample);
            EditorGUILayout.HelpBox("The camera frames all 3D layers. Text and images stay on the canvas.", MessageType.None);

            Lights(art);

            Heading("Backdrop");
            art.core = Swatch("Centre", art.core);
            art.edge = Swatch("Edge", art.edge);
            art.focus = EditorGUILayout.Vector2Field("Origin", art.focus);
            art.rays = EditorGUILayout.Slider("Rays", art.rays, 0, 1);
            art.dots = EditorGUILayout.Slider("Halftone", art.dots, 0, 1);
        }

        internal static void Lights(MarketingComposition art)
        {
            Heading("Studio lights");
            art.lightAngle = EditorGUILayout.Vector2Field("Key pitch / yaw", art.lightAngle);
            art.keyColor = Swatch("Key", art.keyColor);
            art.power = EditorGUILayout.Slider("Intensity", art.power, 0, 2);
            art.fill = EditorGUILayout.Slider("Fill", art.fill, 0, 1);
            if (!(art.crispLighting && art.portraitLighting && art.matteCartoon))
            {
                art.rimColor = Swatch("Rim", art.rimColor);
                art.rim = EditorGUILayout.Slider("Rim strength", art.rim, 0, 2);
            }
            art.crispLighting = EditorGUILayout.Toggle("Crisp lighting", art.crispLighting);
            if (art.crispLighting)
            {
                art.shadowStrength = EditorGUILayout.Slider("Self-shadow", art.shadowStrength, 0, 1);
                art.textureDetail = EditorGUILayout.Slider("Texture detail", art.textureDetail, 0, 1);
                art.portraitLighting = EditorGUILayout.Toggle("Portrait lighting", art.portraitLighting);
                if (art.portraitLighting)
                {
                    art.matteCartoon = EditorGUILayout.Toggle(new GUIContent("Matte cartoon",
                        "Flat cel bands with no specular reflections. Texture detail sharpens the fighter's original atlas."), art.matteCartoon);
                    art.fillColor = Swatch("Fill colour", art.fillColor);
                    if (!art.matteCartoon)
                    {
                        art.fillAngle = EditorGUILayout.Vector2Field("Fill pitch / yaw", art.fillAngle);
                        art.rimAngle = EditorGUILayout.Vector2Field("Rim pitch / yaw", art.rimAngle);
                    }
                    art.softness = EditorGUILayout.Slider("Band softness", art.softness, .035f, .3f);
                    if (!art.matteCartoon) art.highlights = EditorGUILayout.Slider("Highlights", art.highlights, 0, 1);
                }
            }
        }

        public static void Layer(ArtLayer item, Output output)
        {
            Heading(item.kind + " layer");
            item.label = EditorGUILayout.TextField("Name", item.label);
            if (item.kind == LayerKind.Model)
                item.libraryRole = EditorGUILayout.ToggleLeft("Exclude from Steam Library", item.libraryRole == LibraryRole.Exclude)
                    ? LibraryRole.Exclude : LibraryRole.Automatic;
            else item.libraryRole = (LibraryRole)EditorGUILayout.EnumPopup("Library role", item.libraryRole);
            if (output.IsLibrary)
            {
                if (item.kind != LayerKind.Model)
                    EditorGUILayout.HelpBox("Automatic recognises CROWD, PUNCH and CROWD PUNCH text. Mark custom wordmarks as Title. Other text stays out of Library exports.", MessageType.None);
                if (!SteamLibrary.Includes(item, output))
                    EditorGUILayout.HelpBox("Excluded from " + output.Name, MessageType.Info);
            }
            var position = item.At(output);
            bool local = item.overrides.Contains(position);
            if (EditorGUILayout.ToggleLeft("Override layout for " + output.Name, local) != local)
            {
                if (local) item.overrides.Remove(position);
                else item.overrides.Add(position.Copy(output.Key));
                position = item.At(output);
                local = !local;
            }
            EditorGUI.BeginChangeCheck();
            position.visible = EditorGUILayout.Toggle("Visible", position.visible);
            position.center = EditorGUILayout.Vector2Field("Centre X / Y", position.center);
            position.height = EditorGUILayout.Slider("Height", position.height, .005f, 5);
            position.tilt = EditorGUILayout.Slider("Tilt", position.tilt, -180, 180);
            if (item.kind == LayerKind.Model)
                position.rotation = EditorGUILayout.Vector3Field("Model rotation", position.rotation);
            if (EditorGUI.EndChangeCheck() && output.FixedSize && !local) item.overrides.Add(position);
            EditorGUILayout.HelpBox(local ? "Layout changes apply only to this size. Turn off to reset."
                : output.FixedSize ? "Editing this automatic layout creates an override for this size."
                : "Shared layout. Centre and height are fractions of the frame, measured from the top left.", MessageType.None);

            Heading("Source and style  /  all sizes");
            if (item.kind == LayerKind.Model) Model(item);
            else
            {
                if (item.kind == LayerKind.Image)
                {
                    item.image = Asset("Texture", item.image);
                    item.defocus = EditorGUILayout.Slider("Defocus", item.defocus, 0, 4);
                    item.redAsAlpha = EditorGUILayout.Toggle(new GUIContent("Red as alpha",
                        "Tint a grayscale effect using the red channel as opacity."), item.redAsAlpha);
                }
                else
                {
                    item.font = Asset("Font", item.font);
                    item.text = EditorGUILayout.TextArea(item.text, GUILayout.MinHeight(45));
                    item.spacing = EditorGUILayout.Slider("Tracking", item.spacing, -.15f, .5f);
                    item.bottom = Swatch("Bottom colour", item.bottom);
                }
                item.stretch = EditorGUILayout.Slider("Width", item.stretch, .25f, 4);
            }
            item.tint = Swatch(item.kind == LayerKind.Text ? "Top / opacity" : "Tint / opacity", item.tint, true);
            item.ink = Swatch("Ink", item.ink, true);
            item.outline = EditorGUILayout.Slider("Outline", item.outline, 0, .12f);
            item.shadow = EditorGUILayout.Slider("Shadow", item.shadow, 0, .15f);
        }

        internal static void Finish(ArtLayer item)
        {
            if (item.model.GetComponentInChildren<SkinnedMeshRenderer>(true))
            {
                item.smoothNormals = EditorGUILayout.Slider("Smooth normals", item.smoothNormals, 0, 1);
                item.correctPose = EditorGUILayout.Toggle("Pose correction", item.correctPose);
                if (item.correctPose)
                {
                    item.volume = EditorGUILayout.Slider("Arm volume", item.volume, 0, 1);
                    item.relax = EditorGUILayout.Slider("Joint smoothing", item.relax, 0, 1);
                    if (StudioPortrait.IsFighter(item.model))
                        item.foldRepair = EditorGUILayout.Slider("Fold repair", item.foldRepair, 0, 1);
                    item.subdivide = EditorGUILayout.Toggle("Subdivide", item.subdivide);
                }
                if (StudioPortrait.IsFighter(item.model))
                {
                    item.fighterFinish = EditorGUILayout.Toggle("Fighter finish", item.fighterFinish);
                    if (item.fighterFinish)
                    {
                        item.gaze.x = EditorGUILayout.Slider("Look right", item.gaze.x, -1, 1);
                        item.gaze.y = EditorGUILayout.Slider("Look up", item.gaze.y, -1, 1);
                        item.eyeLight = EditorGUILayout.Slider("Catchlight", item.eyeLight, 0, 1);
                        EditorGUILayout.HelpBox("Use Crisp lighting and Portrait lighting under Camera, lights & backdrop for material and eye shading.", MessageType.Info);
                    }
                }
            }
        }

        static void Model(ArtLayer item)
        {
            var source = Asset("Prefab / model", item.model);
            if (source != item.model)
            {
                item.model = source;
                item.bones.Clear();
                item.clip = null;
                item.fighterFinish = item.correctPose = item.subdivide = false;
            }
            item.clip = Asset("Pose clip", item.clip);
            if (item.clip)
                item.time = EditorGUILayout.Slider("Pose time", item.time, 0, 1);
            if (!item.model) return;
            Finish(item);
            var paths = item.model.GetComponentsInChildren<Transform>(true).Skip(1)
                .Select(t => AnimationUtility.CalculateTransformPath(t, item.model.transform)).ToArray();
            if (paths.Length == 0) return;
            Heading("Joint offsets");
            for (int i = 0; i < item.bones.Count; i++)
            {
                var joint = item.bones[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    int index = System.Array.IndexOf(paths, joint.path);
                    int next = EditorGUILayout.Popup(index, paths);
                    if (next >= 0) joint.path = paths[next];
                    if (GUILayout.Button("Remove", GUILayout.Width(64)))
                    {
                        item.bones.RemoveAt(i);
                        GUI.changed = true;
                        break;
                    }
                }
                joint.offset = EditorGUILayout.Vector3Field("Local rotation", joint.offset);
            }
            if (GUILayout.Button("Add joint"))
            {
                item.bones.Add(new BonePose { path = paths[0] });
                GUI.changed = true;
            }
        }
    }
}
