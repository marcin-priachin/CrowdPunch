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
            availableLocales.GetLocale(LocaleCode(PlatformSession.Current?.GameLanguage))
            ?? availableLocales.GetLocale("en");

        internal static string LocaleCode(string language) => language?.Trim().ToLowerInvariant() switch
        {
            "arabic" or "ar" => "ar",
            "bulgarian" or "bg" => "bg",
            "schinese" or "zh-cn" => "zh-CN",
            "tchinese" or "zh-tw" => "zh-TW",
            "czech" or "cs" => "cs",
            "danish" or "da" => "da",
            "dutch" or "nl" => "nl",
            "finnish" or "fi" => "fi",
            "french" or "fr" => "fr",
            "german" or "de" => "de",
            "greek" or "el" => "el",
            "hungarian" or "hu" => "hu",
            "indonesian" or "id" => "id",
            "italian" or "it" => "it",
            "japanese" or "ja" => "ja",
            "koreana" or "ko" => "ko",
            "malay" or "ms" => "ms",
            "norwegian" or "no" or "nb" => "nb",
            "polish" or "pl" => "pl",
            "portuguese" or "pt" or "pt-pt" => "pt-PT",
            "brazilian" or "pt-br" => "pt-BR",
            "romanian" or "ro" => "ro",
            "russian" or "ru" => "ru",
            "spanish" or "es" or "es-es" => "es-ES",
            "latam" or "es-419" => "es-419",
            "swedish" or "sv" => "sv",
            "thai" or "th" => "th",
            "turkish" or "tr" => "tr",
            "ukrainian" or "uk" => "uk",
            "vietnamese" or "vi" => "vi",
            _ => "en"
        };
    }
}
