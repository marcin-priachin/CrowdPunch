using System.Collections.Generic;
using CrowdPunch.Configuration;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class CampaignMusicTests
    {
        private const string Data = "Assets/CrowdPunch/Data/";

        [Test]
        public void Loop010_MenuAndEveryPlayableChapterHaveDistinctLoops()
        {
            var music = AssetDatabase.LoadAssetAtPath<CampaignMusicSettings>(Data + "Settings/CampaignMusicSettings.asset");
            var catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(Data + "Campaign/Campaign.asset");
            Assert.That(music.MusicOutput, Is.Not.Null);
            Assert.That(music.VictorySting, Is.Not.Null);
            Assert.That(music.MainMenuCue.Loop, Is.Not.Null);
            var loops = new HashSet<AudioClip> { music.MainMenuCue.Loop };
            for (int chapter = 0; chapter < catalog.chapterNames.Length; chapter++)
            {
                var cue = music.GetChapterCue(chapter);
                Assert.That(cue.Loop, Is.Not.Null, catalog.chapterNames[chapter]);
                Assert.That(loops.Add(cue.Loop), Is.True, catalog.chapterNames[chapter]);
                for (int level = catalog.ChapterStart(chapter); level < catalog.ChapterEnd(chapter); level++)
                    Assert.That(music.GetChapterCue(catalog.ChapterFor(level)).Loop, Is.SameAs(cue.Loop));
            }
        }

        [Test]
        public void Loop010_ChangingOneSlotToStandalonePlaybackLeavesOtherSlotsIntact()
        {
            var source = AssetDatabase.LoadAssetAtPath<CampaignMusicSettings>(Data + "Settings/CampaignMusicSettings.asset");
            var copy = Object.Instantiate(source);
            try
            {
                using var settings = new SerializedObject(copy);
                var slot = settings.FindProperty("chapterCues").GetArrayElementAtIndex(0);
                slot.FindPropertyRelative("intro").objectReferenceValue = null;
                slot.FindPropertyRelative("loop").objectReferenceValue = source.MainMenuCue.Loop;
                slot.FindPropertyRelative("trimDb").floatValue = -9f;
                settings.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(copy.GetChapterCue(0).Intro, Is.Null);
                Assert.That(copy.GetChapterCue(0).Loop, Is.SameAs(source.MainMenuCue.Loop));
                Assert.That(copy.GetChapterCue(0).TrimDb, Is.EqualTo(-9f));
                Assert.That(copy.GetChapterCue(1).Loop, Is.SameAs(source.GetChapterCue(1).Loop));
                Assert.That(copy.GetChapterCue(-1).Loop, Is.Null);
                Assert.That(copy.VictorySting, Is.SameAs(source.VictorySting));
            }
            finally { Object.DestroyImmediate(copy); }
        }
    }
}
