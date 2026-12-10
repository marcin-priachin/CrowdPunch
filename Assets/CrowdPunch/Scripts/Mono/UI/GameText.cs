using System.Globalization;
using UnityEngine.Localization.Settings;

namespace CrowdPunch.Mono.UI
{
    internal static class GameText
    {
        internal const string TableName = "CrowdPunch UI";

        internal static bool IsPolish => LocalizationSettings.HasSettings
            && LocalizationSettings.SelectedLocale?.Identifier.Code == "pl";

        internal static string Get(string source)
        {
            if (string.IsNullOrEmpty(source) || !IsPolish) return source;
            return LocalizationSettings.StringDatabase.GetTable(TableName)?.GetEntry(source)?.LocalizedValue ?? source;
        }

        internal static string Format(string source, params object[] values) =>
            string.Format(IsPolish ? CultureInfo.GetCultureInfo("pl-PL") : CultureInfo.CurrentCulture, Get(source), values);
    }
}
