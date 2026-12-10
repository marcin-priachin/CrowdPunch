using System;
using CrowdPunch.Mono.Platform;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace CrowdPunch.Mono.UI
{
    [Serializable]
    internal sealed class SteamLocaleSelector : IStartupLocaleSelector
    {
        public Locale GetStartupLocale(ILocalesProvider availableLocales) =>
            availableLocales.GetLocale(LocaleCode(PlatformSession.Current?.GameLanguage));

        internal static string LocaleCode(string language) => language?.ToLowerInvariant() switch
        {
            "polish" or "pl" => "pl",
            _ => "en"
        };
    }
}
