using UnityEditor;

namespace CrowdPunch.Editor
{
    internal static class SteamMockMenu
    {
        private const string Item = "Crowd Punch/Steam Mock/Use Polish on next Play";
        private const string PolishPreference = "CrowdPunch.SteamMock.Polish";

        [MenuItem(Item)]
        private static void TogglePolish() => EditorPrefs.SetBool(PolishPreference, !EditorPrefs.GetBool(PolishPreference));

        [MenuItem(Item, true)]
        private static bool UpdatePolishMenu()
        {
            Menu.SetChecked(Item, EditorPrefs.GetBool(PolishPreference));
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}
