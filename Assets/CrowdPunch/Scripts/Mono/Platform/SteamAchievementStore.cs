using System;
using CrowdPunch.Components;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using Steamworks;
#endif

namespace CrowdPunch.Mono.Platform
{
    // ACH-001. Keep awards separate from campaign resets and never give one account another's queue.
    internal sealed class SteamAchievementStore : IDisposable
    {
        internal static readonly string[] ApiNames =
        {
            "ACH_FIRST_IMPRESSIONS",
            "ACH_THE_BIGGER_THEY_ARE",
            "ACH_STOP_DROP_AND_ROLL",
            "ACH_SPELL_BROKEN",
            "ACH_KNOCK_KNOCK",
            "ACH_BRING_DOWN_THE_SKY",
            "ACH_THREE_FOR_ONE",
            "ACH_CROWD_CONTROL",
            "ACH_WHOLESALE_VIOLENCE",
            "ACH_SECOND_OPINION",
            "ACH_DOUBLE_TROUBLE",
            "ACH_CHAIN_REACTION",
            "ACH_LASER_SHOW",
            "ACH_NEEDLEWORK",
            "ACH_CUT_THE_CORD",
            "ACH_TAILSPIN",
            "ACH_FRIENDLY_FIRE",
            "ACH_SPECIAL_DELIVERY",
            "ACH_ECONOMY_OF_MOTION",
            "ACH_UNTOUCHABLE",
            "ACH_TIMBER",
            "ACH_BEFORE_YOU_ROLL",
            "ACH_RETURN_TO_SENDER",
            "ACH_HANDS_OFF",
            "ACH_GROUNDED",
        };

        private readonly Func<ulong> currentAccount;
        private readonly Func<string, bool> alreadyUnlocked;
        private readonly Func<string, bool> setAchievement;
        private readonly Func<bool> storeStats;
        private readonly ulong account;
        private readonly string key;
        private int earned;
        private int pending;
        private int inFlight;
        private int outstanding;
        private double nextAttempt;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private readonly Callback<UserStatsStored_t> callback;

        internal SteamAchievementStore(ulong account)
            : this(account, () => SteamUser.GetSteamID().m_SteamID,
                name => SteamUserStats.GetAchievement(name, out bool unlocked) && unlocked,
                SteamUserStats.SetAchievement, SteamUserStats.StoreStats)
        {
            callback = Callback<UserStatsStored_t>.Create(result =>
            {
                if (result.m_nGameID == PlatformSession.SteamAppId)
                    OnStored(result.m_eResult == EResult.k_EResultOK, Time.unscaledTimeAsDouble);
            });
        }
#endif

        internal SteamAchievementStore(ulong account, Func<ulong> currentAccount, Func<string, bool> alreadyUnlocked,
            Func<string, bool> setAchievement, Func<bool> storeStats)
        {
            this.account = account;
            this.currentAccount = currentAccount;
            this.alreadyUnlocked = alreadyUnlocked;
            this.setAchievement = setAchievement;
            this.storeStats = storeStats;
            key = "CrowdPunch.Achievements.Pending." + account;
            pending = PlayerPrefs.GetInt(key) & ((1 << ApiNames.Length) - 1);
        }

        // Coalesce same-frame awards. Keep disk and Steam calls out of ECS presentation.
        internal void Unlock(CampaignAchievement id) => earned |= 1 << (int)id;

        internal void FlushEarned()
        {
            if (earned == 0) return;
            int fresh = earned & ~pending;
            earned = 0;
            if (currentAccount() == account)
                for (int i = 0; i < ApiNames.Length; i++)
                    if ((fresh & (1 << i)) != 0 && alreadyUnlocked(ApiNames[i])) fresh &= ~(1 << i);
            if (fresh == 0) return;
            pending |= fresh;
            Persist();
            if (outstanding == 0) nextAttempt = 0;
        }

        internal void Pump(double now)
        {
            if (earned == 0 && (pending == 0 || now < nextAttempt)) return;
            if (currentAccount() != account) return;
            FlushEarned();
            if (pending == 0 || now < nextAttempt) return;
            int submitted = 0;
            for (int i = 0; i < ApiNames.Length; i++)
            {
                int bit = 1 << i;
                if ((pending & bit) != 0 && setAchievement(ApiNames[i])) submitted |= bit;
            }
            nextAttempt = now + 60;
            if (submitted == 0 || !storeStats()) return;
            // StoreStats has no request ID. After a timeout, only bits in every outstanding
            // submission can safely be acknowledged, regardless of callback order.
            inFlight = outstanding == 0 ? submitted : inFlight & submitted;
            outstanding++;
        }

        internal void OnStored(bool success, double now)
        {
            if (outstanding == 0 || currentAccount() != account) return;
            outstanding--;
            if (success && (pending & inFlight) != 0)
            {
                pending &= ~inFlight;
                Persist();
            }
            if (outstanding != 0) return;
            inFlight = 0;
            if (success && pending != 0) nextAttempt = now + 5;
        }

        private void Persist()
        {
            PlayerPrefs.SetInt(key, pending);
            PlayerPrefs.Save();
        }

        public void Dispose()
        {
            if (earned != 0)
            {
                pending |= earned;
                Persist();
            }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            callback?.Dispose();
#endif
        }
    }
}
