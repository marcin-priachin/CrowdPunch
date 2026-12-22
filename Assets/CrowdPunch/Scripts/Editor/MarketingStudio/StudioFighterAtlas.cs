using System.IO;
using UnityEditor;
using UnityEngine;

namespace CrowdPunch.Editor.Marketing
{
    // Bypass platform compression for the painted close-up without reimporting the game texture.
    internal static class StudioFighterAtlas
    {
        const string Path = "Assets/CrowdPunch/Models/Player/texture/base.png";
        static Texture2D atlas;
        static Hash128 version;

        static StudioFighterAtlas()
        {
            AssemblyReloadEvents.beforeAssemblyReload += Release;
            EditorApplication.quitting += Release;
        }

        public static Texture Resolve(Texture source)
        {
            if (!source || AssetDatabase.GetAssetPath(source) != Path) return source;
            var hash = AssetDatabase.GetAssetDependencyHash(Path);
            if (atlas && version == hash) return atlas;
            var bytes = File.ReadAllBytes(Path);
            Release();
            atlas = new Texture2D(2, 2, TextureFormat.RGBA32, true, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                name = "Marketing Studio - fighter paint",
                wrapMode = source.wrapMode,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            if (!ImageConversion.LoadImage(atlas, bytes, true))
            {
                Release();
                return source;
            }
            version = hash;
            return atlas;
        }

        static void Release()
        {
            if (atlas) Object.DestroyImmediate(atlas);
            atlas = null;
        }
    }
}
