using System;
using UnityEngine;

namespace CrowdPunch.Configuration
{
    [CreateAssetMenu(menuName = "Crowd Punch/Campaign Catalog")]
    public sealed class CampaignCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Level
        {
            public string id;
            public string title;
            public string objective;
            [Tooltip("Empty until this encounter is implemented.")]
            public string scenePath;
            public bool Available => !string.IsNullOrEmpty(scenePath);
        }

        public string[] chapterNames;
        public int[] chapterStarts;
        public Level[] levels;
        // A demo has one navigation group, but retains each encounter's art and audio chapter.
        internal int[] SourceChapters { get; set; }
        // Unity can restore a null array as an empty array during Editor reloads.
        internal bool IsDemo => SourceChapters is { Length: > 0 };
        internal int SourceChapterFor(int index) => IsDemo && index >= 0 && index < Count
            ? SourceChapters[index] : ChapterFor(index);

        public int Count => levels?.Length ?? 0;
        public Level Get(int index) => index >= 0 && index < Count ? levels[index] : null;
        public int ChapterStart(int chapter) => chapterStarts != null && chapterStarts.Length == chapterNames.Length
            ? chapterStarts[chapter] : chapter * 10;
        public int ChapterEnd(int chapter) => chapter + 1 < chapterNames.Length ? ChapterStart(chapter + 1) : Count;
        public int ChapterFor(int level)
        {
            for (int i = chapterNames.Length - 1; i >= 0; i--) if (level >= ChapterStart(i)) return i;
            return 0;
        }
    }
}
