using System;
using System.Collections.Generic;
using System.IO;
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
            string name = string.Join("_", composition.name.Split(Path.GetInvalidFileNameChars()));
            string folder = Path.Combine(Root, $"{name} - {DateTime.Now:yyyyMMdd-HHmmss-fff}");
            int count = 0;
            try
            {
                foreach (var output in outputs)
                {
                    if (interactive && EditorUtility.DisplayCancelableProgressBar("Marketing Studio", output.Label,
                        (float)count / Output.All.Length)) break;
                    var image = StudioRenderer.Render(composition, output, scale, transparent, false);
                    try
                    {
                        Directory.CreateDirectory(folder);
                        string path = Path.Combine(folder, $"{output.Name} - {image.width}x{image.height}.png");
                        using var stream = new FileStream(path, FileMode.CreateNew);
                        var data = image.EncodeToPNG();
                        stream.Write(data, 0, data.Length);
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
    }
}
