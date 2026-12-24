using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrowdPunch.Configuration
{
    // LOOP-007. The build encodes the lineup in the player scene table after Bootstrap.
    public sealed class DemoCampaign : ScriptableObject
    {
        public const int Capacity = 2 * Mono.UI.VersusSelectLayout.RowsPerColumn;
        public string[] levelIds;

        internal static CampaignCatalog.Level[] Resolve(CampaignCatalog source, string[] entries, bool scenePaths = false)
        {
            if (source == null || source.Count == 0)
                throw new InvalidOperationException("Demo requires the full Campaign catalog on Bootstrap.");
            if (entries == null || entries.Length == 0 || entries.Length > Capacity)
                throw new InvalidOperationException($"Set DemoCampaign to 1-{Capacity} levels to fit Level Select.");
            var levels = new CampaignCatalog.Level[entries.Length];
            var seen = new HashSet<string>();
            for (int i = 0; i < entries.Length; i++)
            {
                string key = entries[i];
                var level = Array.Find(source.levels, l => l != null && (scenePaths ? l.scenePath : l.id) == key);
                string context = $"DemoCampaign entry {i + 1} '{key}'";
                if (string.IsNullOrWhiteSpace(key) || level == null)
                    throw new InvalidOperationException($"{context} is unknown. Choose an ID from Campaign.");
                if (!level.Available) throw new InvalidOperationException($"{context} is unavailable. Choose a playable level.");
                if (!seen.Add(level.id)) throw new InvalidOperationException($"{context} is duplicated. Remove the repeat.");
                levels[i] = level;
            }
            return levels;
        }

        internal static CampaignCatalog FromScenes(CampaignCatalog source, string[] paths)
        {
            var selected = Resolve(source, paths, scenePaths: true);
            var result = CreateInstance<CampaignCatalog>();
            result.levels = selected;
            result.chapterStarts = new[] { 0 };
            result.chapterNames = new[] { "DEMO" };
            result.SourceChapters = Array.ConvertAll(selected, l => source.ChapterFor(Array.IndexOf(source.levels, l)));
            return result;
        }
    }
}
