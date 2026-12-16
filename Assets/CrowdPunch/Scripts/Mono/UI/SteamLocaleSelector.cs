using System;
using System.Globalization;
using CrowdPunch.Mono.Platform;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace CrowdPunch.Mono.UI
{
    [Serializable]
    internal sealed class SteamLocaleSelector : IStartupLocaleSelector
    {
        public Locale GetStartupLocale(ILocalesProvider availableLocales)
        {
            string code = StartupCode(PlatformSession.Current?.GameLanguage, CultureInfo.CurrentUICulture.Name,
                Application.systemLanguage);
            return availableLocales.GetLocale(code) ?? availableLocales.GetLocale("en");
        }

        internal static string StartupCode(string steam, string culture, SystemLanguage system)
        {
            if (!string.IsNullOrWhiteSpace(steam)) return LocaleCode(steam);

            // The UI culture retains regional information that SystemLanguage can lose.
            string tag = culture?.Replace('_', '-').ToLowerInvariant() ?? string.Empty;
            string language = tag.Split('-')[0];
            if (language == "zh")
            {
                if (tag.StartsWith("zh-hant") || tag is "zh-tw" or "zh-hk" or "zh-mo") return "zh-TW";
                if (tag == "zh" && system == SystemLanguage.ChineseTraditional) return "zh-TW";
                return "zh-CN";
            }
            if (language == "es") return tag is "es" or "es-es" or "es-gq" ? "es-ES" : "es-419";
            if (language == "pt") return tag == "pt-br" ? "pt-BR" : "pt-PT";
            if (language == "nn") return "nb";
            string code = LocaleCode(language);
            if (code != "en" || language == "en") return code;

            return system switch
            {
                SystemLanguage.Chinese or SystemLanguage.ChineseSimplified => "zh-CN",
                SystemLanguage.ChineseTraditional => "zh-TW",
                SystemLanguage.Korean => "ko",
                _ => LocaleCode(system.ToString())
            };
        }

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
