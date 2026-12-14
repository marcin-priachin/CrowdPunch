using System.IO;
using System;
using UnityEngine;

namespace CrowdPunch.Mono.Levels
{
    /// <summary>Selects the campaign save location, including an optional local Editor override.</summary>
    public static class CampaignSavePath
    {
        private const string LastSteamAccount = "CrowdPunch.Campaign.LastSteamAccount";

        internal static string ForPlayer(string localPath, ulong steamAccount, out bool guest)
        {
            bool hasPreviousSteamAccount = PlayerPrefs.HasKey(LastSteamAccount);
            string path = ForPlayer(localPath, steamAccount, hasPreviousSteamAccount, out guest);
            if (steamAccount != 0 && PlayerPrefs.GetString(LastSteamAccount) != steamAccount.ToString())
            {
                PlayerPrefs.SetString(LastSteamAccount, steamAccount.ToString());
                PlayerPrefs.Save();
            }
            return path;
        }

        internal static string ForPlayer(string localPath, ulong steamAccount, bool hasPreviousSteamAccount, out bool guest)
        {
            guest = false;
            if (steamAccount != 0)
                return ForSteamAccount(localPath, steamAccount, allowFirstAccountClaim: !hasPreviousSteamAccount);

            // A previously seen account is only a reason to protect the old path. It cannot identify this launch.
            string guestDirectory = Path.Combine(Path.GetDirectoryName(localPath), "offline-guest");
            guest = hasPreviousSteamAccount || MayHaveSteamOwner(localPath) || Directory.Exists(guestDirectory);
            return guest ? Path.Combine(guestDirectory, Path.GetFileName(localPath)) : localPath;
        }

        private static bool MayHaveSteamOwner(string localPath)
        {
            try
            {
                File.GetAttributes(localPath + ".owner");
                return true;
            }
            catch (Exception exception) when (exception is FileNotFoundException || exception is DirectoryNotFoundException)
            {
                return false;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // An unreadable owner marker cannot authorize access to the original campaign.
                return true;
            }
        }

        internal static string ForSteamAccount(string localPath, ulong accountId, bool allowFirstAccountClaim = true)
        {
            // The first Steam account keeps the existing campaign, including its backup.
            string ownerPath = localPath + ".owner";
            string account = accountId.ToString();
            try
            {
                if (allowFirstAccountClaim && !File.Exists(ownerPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(localPath));
                    try
                    {
                        using var owner = new StreamWriter(new FileStream(ownerPath, FileMode.CreateNew, FileAccess.Write));
                        owner.Write(account);
                    }
                    catch (IOException) when (File.Exists(ownerPath)) { }
                }
                if (File.Exists(ownerPath) && File.ReadAllText(ownerPath) == account) return localPath;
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
