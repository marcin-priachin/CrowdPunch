using CrowdPunch.Configuration;
using UnityEditor;
using UnityEngine;

namespace CrowdPunch.Editor
{
    [CustomEditor(typeof(CampaignMusicSettings))]
    public sealed class CampaignMusicSettingsEditor : UnityEditor.Editor
    {
        private CampaignCatalog catalog;

        private void OnEnable()
        {
            catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("musicOutput"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("volume"), new GUIContent("Music Volume"));
            EditorGUILayout.HelpBox("Assign a repeating Loop to each slot. Clear Intro when using a standalone track. " +
                "Trim adjusts both clips in dB. Clip and trim changes can be heard in Play Mode.", MessageType.Info);
            DrawCue(serializedObject.FindProperty("mainMenuCue"), "Main Menu");

            var chapters = serializedObject.FindProperty("chapterCues");
            int count = catalog != null ? catalog.chapterNames?.Length ?? 0 : 0;
            if (chapters.arraySize != count || count == 0)
                EditorGUILayout.PropertyField(chapters.FindPropertyRelative("Array.size"), new GUIContent("Chapter Count"));
            for (int i = 0; i < chapters.arraySize; i++)
            {
                string title = $"Chapter {i + 1}";
                if (i < count)
                {
                    int first = catalog.ChapterStart(i) + 1;
                    int last = catalog.ChapterEnd(i);
                    string levels = first == last ? $"Level {first}" : $"Levels {first}-{last}";
                    title += $" - {catalog.chapterNames[i]} ({levels})";
                }
                DrawCue(chapters.GetArrayElementAtIndex(i), title);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Level Clear & Victory", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("victorySting"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("victoryVolume"), new GUIContent("Relative Volume"));
            serializedObject.ApplyModifiedProperties();
        }

        private static void DrawCue(SerializedProperty cue, string title)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(cue.FindPropertyRelative("intro"));
            EditorGUILayout.PropertyField(cue.FindPropertyRelative("loop"));
            EditorGUILayout.PropertyField(cue.FindPropertyRelative("trimDb"), new GUIContent("Trim (dB)"));
        }
    }
}
