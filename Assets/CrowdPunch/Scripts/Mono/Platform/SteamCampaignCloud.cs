#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Text;
using CrowdPunch.Mono.Levels;
using Steamworks;
using UnityEngine;

namespace CrowdPunch.Mono.Platform
{
    internal sealed class SteamCampaignCloud : ICampaignCloud
    {
        private const string Filename = "campaign-v1.json";
        private const int MaxBytes = 1024 * 1024;
        private readonly ulong accountId;

        internal SteamCampaignCloud(ulong accountId) => this.accountId = accountId;

        public bool Online => SteamUser.GetSteamID().m_SteamID == accountId && SteamUser.BLoggedOn();

        public bool Disabled => Online
            && (!SteamRemoteStorage.IsCloudEnabledForAccount() || !SteamRemoteStorage.IsCloudEnabledForApp());

        private bool Available => Online && SteamRemoteStorage.IsCloudEnabledForAccount()
            && SteamRemoteStorage.IsCloudEnabledForApp();

        public bool TryRead(out string json)
        {
            json = null;
            if (!Available) return false;
            if (!SteamRemoteStorage.FileExists(Filename)) return true;
            int size = SteamRemoteStorage.GetFileSize(Filename);
            if (size > 0 && size <= MaxBytes)
            {
                var bytes = new byte[size];
                if (SteamRemoteStorage.FileRead(Filename, bytes, size) == size)
                {
                    json = Encoding.UTF8.GetString(bytes);
                    return true;
                }
            }
            Debug.LogWarning("[Steam Cloud] Could not read the campaign file. Sync deferred.");
            return false;
        }

        public bool TryWrite(string json)
        {
            if (!Available) return false;
            var bytes = Encoding.UTF8.GetBytes(json);
            if (bytes.Length <= MaxBytes && SteamRemoteStorage.FileWrite(Filename, bytes, bytes.Length)) return true;
            Debug.LogWarning("[Steam Cloud] Campaign upload failed. Progress is saved locally.");
            return false;
        }
    }
}
#endif
