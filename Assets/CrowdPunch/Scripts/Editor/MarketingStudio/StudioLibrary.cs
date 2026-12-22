using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrowdPunch.Editor.Marketing
{
    internal static class StudioLibrary
    {
        public static MarketingComposition[] List(bool presets)
        {
            return AssetDatabase.FindAssets("t:MarketingComposition", new[] { MarketingComposition.Folder })
                .Select(id => AssetDatabase.LoadAssetAtPath<MarketingComposition>(AssetDatabase.GUIDToAssetPath(id)))
                .Where(asset => asset && asset.preset == presets).OrderBy(asset => asset.name).ToArray();
        }

        public static MarketingComposition Save(MarketingComposition draft, MarketingComposition existing, bool preset)
        {
            string folder = preset ? "Presets" : "Compositions";
            string directory = MarketingComposition.Folder + "/" + folder;
            if (!AssetDatabase.IsValidFolder(directory)) AssetDatabase.CreateFolder(MarketingComposition.Folder, folder);
            string path = AssetDatabase.GetAssetPath(existing);
            if (!existing || !path.StartsWith(directory + "/", StringComparison.Ordinal))
            {
                string name = string.Join("_", draft.name.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');
                if (name.Length == 0) name = "Untitled";
                path = AssetDatabase.GenerateUniqueAssetPath(directory + "/" + name + ".asset");
                existing = Object.Instantiate(draft);
                existing.hideFlags = HideFlags.None;
                existing.preset = preset;
                AssetDatabase.CreateAsset(existing, path);
            }
            else
            {
                EditorUtility.CopySerialized(draft, existing);
                existing.hideFlags = HideFlags.None;
                existing.preset = preset;
                existing.name = Path.GetFileNameWithoutExtension(path);
                EditorUtility.SetDirty(existing);
            }
            if (!AssetDatabase.Contains(existing)) throw new IOException("Unable to save " + path);
            AssetDatabase.SaveAssetIfDirty(existing);
            return existing;
        }
    }
}
