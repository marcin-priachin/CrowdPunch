using System.IO;
using System;
using UnityEngine;

namespace CrowdPunch.Mono.Levels
{
    /// <summary>Selects the campaign save location, including an optional local Editor override.</summary>
    public static class CampaignSavePath
    {
        private const string LastSteamAccount = "CrowdPunch.Campaign.LastSteamAccount";

        internal static string ForPlayer(string localPath, ulong steamAccount, out bool guest, out bool uncertain, out string recovery)
        {
            bool hasPreviousSteamAccount = PlayerPrefs.HasKey(LastSteamAccount);
            string path = ForPlayer(localPath, steamAccount, hasPreviousSteamAccount, out guest, out uncertain, out recovery);
            if (steamAccount != 0 && PlayerPrefs.GetString(LastSteamAccount) != steamAccount.ToString())
            {
                PlayerPrefs.SetString(LastSteamAccount, steamAccount.ToString());
                PlayerPrefs.Save();
            }
            return path;
        }

        internal static string ForPlayer(string localPath, ulong steamAccount, bool hasPreviousSteamAccount, out bool guest)
            => ForPlayer(localPath, steamAccount, hasPreviousSteamAccount, out guest, out _, out _);

        internal static string ForPlayer(string localPath, ulong steamAccount, bool hasPreviousSteamAccount,
            out bool guest, out bool uncertain, out string recovery)
        {
            guest = uncertain = false;
            recovery = null;
            if (steamAccount != 0)
                return ResolveAccount(localPath, steamAccount, !hasPreviousSteamAccount, out uncertain, out recovery);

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
            => ResolveAccount(localPath, accountId, allowFirstAccountClaim, out _, out _);

        private static string ResolveAccount(string localPath, ulong accountId, bool allowFirstAccountClaim,
            out bool uncertain, out string recovery)
        {
            string ownerPath = localPath + ".owner";
            string account = accountId.ToString();
            string separate = Path.Combine(Path.GetDirectoryName(localPath), account, Path.GetFileName(localPath));
            uncertain = false;
            recovery = null;
            try
            {
                if (allowFirstAccountClaim && !MayHaveSteamOwner(localPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(localPath));
                    string temporary = ownerPath + "." + Guid.NewGuid().ToString("N");
                    try
                    {
                        using (var stream = File.Open(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        using (var writer = new StreamWriter(stream))
                        {
                            writer.Write(account);
                            writer.Flush();
                            stream.Flush(true);
                        }
                        // A competing first launch may have claimed it. Never replace its marker.
                        File.Move(temporary, ownerPath);
                    }
                    catch (IOException) when (File.Exists(ownerPath)) { }
                    finally { File.Delete(temporary); }
                }

                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        string marker = File.ReadAllText(ownerPath);
                        if (marker == account)
                        {
                            if (File.Exists(separate) || File.Exists(separate + ".bak")) recovery = separate;
                            return localPath;
                        }
                        uncertain = !ulong.TryParse(marker, out ulong owner) || owner == 0 || marker != owner.ToString();
                        return separate;
                    }
                    catch (IOException) when (attempt < 3) { System.Threading.Thread.Sleep(10 << attempt); }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                uncertain = true;
                Debug.LogWarning("Could not identify the original campaign owner: " + exception.Message);
                return separate;
            }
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
