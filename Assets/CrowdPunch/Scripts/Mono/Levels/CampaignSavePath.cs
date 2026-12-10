using System.IO;
using System;
using UnityEngine;

namespace CrowdPunch.Mono.Levels
{
    /// <summary>Selects the campaign save location, including an optional local Editor override.</summary>
    public static class CampaignSavePath
    {
        private const string LastSteamAccount = "CrowdPunch.Campaign.LastSteamAccount";

        internal static string ForPlayer(string localPath, ulong steamAccount)
        {
            if (steamAccount == 0)
                ulong.TryParse(PlayerPrefs.GetString(LastSteamAccount), out steamAccount);
            else if (PlayerPrefs.GetString(LastSteamAccount) != steamAccount.ToString())
            {
                PlayerPrefs.SetString(LastSteamAccount, steamAccount.ToString());
                PlayerPrefs.Save();
            }
            return steamAccount == 0 ? localPath : ForSteamAccount(localPath, steamAccount);
        }

        internal static string ForSteamAccount(string localPath, ulong accountId)
        {
            // The first Steam account keeps the existing campaign, including its backup.
            string ownerPath = localPath + ".owner";
            string account = accountId.ToString();
            try
            {
                if (!File.Exists(ownerPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(localPath));
                    try
                    {
                        using var owner = new StreamWriter(new FileStream(ownerPath, FileMode.CreateNew, FileAccess.Write));
                        owner.Write(account);
                    }
                    catch (IOException) when (File.Exists(ownerPath)) { }
                }
                if (File.ReadAllText(ownerPath) == account) return localPath;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning("Could not identify the original campaign owner: " + exception.Message);
            }
            return Path.Combine(Path.GetDirectoryName(localPath), account, Path.GetFileName(localPath));
        }

        public static string Resolve(bool editorPreview = false)
        {
            string directory = Application.persistentDataPath;
#if UNITY_EDITOR
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string configuration = Path.Combine(projectRoot, "UserSettings", "CampaignSaveDirectory.txt");
            if (File.Exists(configuration))
            {
                string configuredDirectory = File.ReadAllText(configuration).Trim();
                // A broken override must never silently write into the personal campaign save.
                if (string.IsNullOrWhiteSpace(configuredDirectory))
                    throw new InvalidDataException("CampaignSaveDirectory.txt must contain a save directory.");
                directory = Path.GetFullPath(Path.Combine(projectRoot, configuredDirectory));
            }
#endif
            return Path.Combine(directory, editorPreview ? "campaign-editor-preview.json" : "campaign-v1.json");
        }
    }
}
