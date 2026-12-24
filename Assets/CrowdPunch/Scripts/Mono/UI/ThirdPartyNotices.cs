using System;
using System.IO;
using UnityEngine;

namespace CrowdPunch.Mono.UI
{
    internal static class ThirdPartyNotices
    {
        internal static string[] Read()
        {
            // The Windows depot and the reader use the same UTF-8 notice file.
            var path = Path.Combine(Application.streamingAssetsPath, "ThirdPartyLicenses", "ThirdPartyNotices.txt");
            try
            {
                var parts = File.ReadAllText(path).Replace("\r\n", "\n").Split(new[] { "\n## " }, StringSplitOptions.None);
                if (parts.Length < 2) throw new InvalidDataException("No notice headings.");
                var sections = new string[parts.Length - 1];
                for (int i = 0; i < sections.Length; i++)
                {
                    var text = parts[i + 1].Trim();
                    if (text.IndexOf('\n') <= 0) throw new InvalidDataException("Missing notice text.");
                    sections[i] = text;
                }
                return sections;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                Debug.LogError($"Cannot read {path}. {error.Message}");
                return new[] { "Third-Party Licenses\n" + path };
            }
        }
    }
}
