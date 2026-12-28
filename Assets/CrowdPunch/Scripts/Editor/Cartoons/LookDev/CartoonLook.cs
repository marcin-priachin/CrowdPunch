using System;
using System.IO;
using System.Linq;
using CrowdPunch.Editor.Marketing;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrowdPunch.Editor.Cartoons
{
    // Only the lighting, paint and filtering belong to a look. The shot owns every pose.
    internal static class CartoonLook
    {
        const string Header = "{\"standoffLookV1\":";
        internal const string Source = MarketingComposition.Folder + "/Compositions/Village Haymaker - Cartoon.asset";
        internal const string Reviews = "Reviews/A Little to the Left/Looks";

        internal static MarketingComposition Create(string json = null)
        {
            var source = AssetDatabase.LoadAssetAtPath<MarketingComposition>(Source);
            if (!source) throw new FileNotFoundException(Source);
            var art = Object.Instantiate(source);
            art.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var village = art.layers.Single(x => x.label == "Campaign 01");
                var fighter = art.layers.Single(x => x.label == "Fighter - guard");
                var goblin = art.layers.Single(x => x.label == "Baseline - launch");
                art.layers.Clear();
                art.frames.Clear();
                art.cameraFrame = new Framing { wash = source.cameraFrame.wash };
                foreach (var item in new[] { village, fighter, goblin })
                {
                    item.layout = new Placement { height = 1 };
                    item.overrides.Clear();
                    item.image = null;
                    item.clip = null;
                    item.bones.Clear();
                    art.layers.Add(item);
                }
                if (json != null)
                {
                    var hero = fighter.model;
                    var enemy = goblin.model;
                    json = json.Trim();
                    if (!json.StartsWith(Header, StringComparison.Ordinal) || !json.EndsWith("}", StringComparison.Ordinal))
                        throw new InvalidDataException("Choose a JSON look saved from Panel 1 Look Studio.");
                    JsonUtility.FromJsonOverwrite(json.Substring(Header.Length, json.Length - Header.Length - 1), art);
                    if (art.layers.Count != 3 || art.layers[0].label != village.label ||
                        art.layers[1].label != fighter.label || art.layers[2].label != goblin.label)
                        throw new InvalidDataException("Choose a cartoon look saved from this window.");
                    art.layers[1].model = hero;
                    art.layers[2].model = enemy;
                }
                return art;
            }
            catch
            {
                Object.DestroyImmediate(art);
                throw;
            }
        }

        internal static string Serialize(MarketingComposition art)
        {
            // Asset instance IDs change between sessions. Restore the two model references from the source.
            var copy = Object.Instantiate(art);
            try
            {
                foreach (var layer in copy.layers) layer.model = null;
                return Header + JsonUtility.ToJson(copy, true) + "}";
            }
            finally { Object.DestroyImmediate(copy); }
        }
    }
}
