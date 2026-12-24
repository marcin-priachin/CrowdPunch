using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrowdPunch.Editor.Marketing
{
    public static class StudioExport
    {
        public static string Root => Path.GetFullPath("MarketingExports");

        public static string Write(MarketingComposition composition, IEnumerable<Output> outputs,
            int scale, bool transparent, bool interactive = false)
        {
            var batch = outputs.Select(o => o.Resolve(composition)).ToArray();
            foreach (var output in batch)
                if (output.IsLibrary && output.Key != Format.LibraryHero && !SteamLibrary.HasTitle(composition, output))
                    throw new InvalidOperationException($"Set a visible text or image layer's Library role to Title for {output.Name}.");
            string name = string.Join("_", composition.name.Split(Path.GetInvalidFileNameChars()));
            string folder = Path.Combine(Root, $"{name} - {DateTime.Now:yyyyMMdd-HHmmss-fff}");
            int count = 0;
            try
            {
                foreach (var output in batch)
                {
                    if (interactive && EditorUtility.DisplayCancelableProgressBar("Marketing Studio", output.Label,
                        (float)count / batch.Length)) break;
                    var image = StudioRenderer.Render(composition, output, output.FixedSize ? 1 : scale, transparent, false);
                    try
                    {
                        if (output.Key == Format.LibraryLogo) CheckTransparency(image);
                        Directory.CreateDirectory(folder);
                        bool jpg = output.Key == Format.AppIcon;
                        string path = Path.Combine(folder, $"{output.Name} - {image.width}x{image.height}" + (jpg ? ".jpg" : ".png"));
                        using var stream = new FileStream(path, FileMode.CreateNew);
                        var data = jpg ? image.EncodeToJPG(98) : image.EncodeToPNG();
                        stream.Write(data, 0, data.Length);
                        if (output.Key == Format.Shortcut256)
                            SteamIcon.WriteIco(Path.Combine(folder, output.Name + ".ico"), image, data);
                        count++;
                    }
                    finally { Object.DestroyImmediate(image); }
                }
            }
            finally
            {
                if (interactive) EditorUtility.ClearProgressBar();
            }
            return count > 0 ? folder : null;
        }

        static void CheckTransparency(Texture2D logo)
        {
            bool clear = false, ink = false;
            foreach (var pixel in logo.GetPixelData<Color32>(0))
            {
                clear |= pixel.a == 0;
                ink |= pixel.a > 0;
                if (clear && ink) return;
            }
            throw new InvalidOperationException("The Library Logo needs visible artwork and a transparent background. Check its placement and opacity.");
        }
    }
}
