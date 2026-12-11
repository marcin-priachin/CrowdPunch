using System;
using System.Linq;
using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.UI;
using UnityEditor;
using UnityEditor.Localization;

namespace CrowdPunch.Editor
{
    internal sealed class SteamMockMenu : EditorWindow
    {
        [MenuItem("Crowd Punch/Steam Mock/Language for Next Play")]
        private static void Open() => GetWindow<SteamMockMenu>(utility: true, title: "Steam Mock Language");

        private void OnGUI()
        {
            var locales = LocalizationEditorSettings.GetLocales().OrderBy(locale => locale.LocaleName).ToArray();
            if (locales.Length == 0)
            {
                EditorGUILayout.HelpBox("The project has no configured locales.", MessageType.Info);
                return;
            }

            string language = SteamLocaleSelector.LocaleCode(MockSteamSession.EditorLanguage);
            int current = Math.Max(0, Array.FindIndex(locales, locale => locale.Identifier.Code == language));
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                int selected = EditorGUILayout.Popup("Language", current, locales.Select(locale => locale.LocaleName).ToArray());
                if (selected != current)
                    MockSteamSession.EditorLanguage = locales[selected].Identifier.Code;
            }
        }
    }
}
