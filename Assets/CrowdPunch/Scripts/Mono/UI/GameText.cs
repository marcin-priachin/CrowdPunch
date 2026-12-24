using System;
using System.Globalization;
using CrowdPunch.Configuration;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace CrowdPunch.Mono.UI
{
    internal static class GameText
    {
        internal const string TableName = "CrowdPunch UI";

        internal static Locale Locale => LocalizationSettings.HasSettings ? LocalizationSettings.SelectedLocale : null;
        internal static bool IsLocalized => Locale is { } locale && locale.Identifier.Code != "en";
        internal static IFormatProvider FormatProvider =>
            Locale is { } locale && locale.Identifier.Code != "en" ? locale : CultureInfo.CurrentCulture;

        internal static string Get(string source)
        {
            if (string.IsNullOrEmpty(source) || !IsLocalized) return source;
            string translation = LocalizationSettings.StringDatabase.GetTable(TableName)?.GetEntry(source)?.LocalizedValue;
            return string.IsNullOrEmpty(translation) ? source : translation;
        }

        internal static string Format(string source, params object[] values) =>
            string.Format(FormatProvider, Get(source), values);

        internal static string CampaignLevelTag(CampaignCatalog catalog, int levelIndex, bool includeChapter = true)
        {
            if (levelIndex < 0 || levelIndex >= catalog.Count) return string.Empty;

            int chapter = catalog.ChapterFor(levelIndex);
            int level = levelIndex - catalog.ChapterStart(chapter) + 1;
            string levelTag = Format("LEVEL {0:00}", level);
            return includeChapter && !catalog.IsDemo ? Format("CHAPTER {0:00} / {1}", chapter + 1, levelTag) : levelTag;
        }
    }
}
