using UnityEngine;

namespace CrowdPunch.Configuration
{
    [System.Serializable]
    public sealed class GoblinTrooperSounds
    {
        [Header("Shared")]
        public AudioClip[] Punch;
        public AudioClip[] Bump;
        public AudioClip[] Bank;
        public AudioClip[] CartoonLaunch;
        public AudioClip[] LongLaunch;

        [Header("Ranged")]
        public AudioClip[] Windup;
        public AudioClip[] Cast;
        public AudioClip[] Surprise;
        public AudioClip[] Indignant;

        [Header("Armored")]
        public AudioClip[] Block;
        public AudioClip[] Taunt;
        public AudioClip[] HelmetLost;
        public AudioClip[] ShieldLost;
        public AudioClip[] Panic;
        public AudioClip[] ShieldKnock;
        public AudioClip[] HelmetDrop;
        public AudioClip[] ShieldSplit;

        [Header("Linked Pair")]
        public AudioClip[] HitA;
        public AudioClip[] HitB;
        public AudioClip[] SwingA;
        public AudioClip[] SwingB;
        public AudioClip[] ReplyA;
        public AudioClip[] ReplyB;
        public AudioClip[] Survivor;
        public AudioClip[] Taut;
        public AudioClip[] Shock;
        public AudioClip[] Snap;
    }
}
