using UnityEngine;

namespace CrowdPunch.Configuration
{
    [CreateAssetMenu(fileName = "CreditsSettings", menuName = "Crowd Punch/Credits Settings")]
    public sealed class CreditsSettings : ScriptableObject
    {
        [SerializeField] private string gameDesignAndDevelopment = "Marcin Priachin";

        [Tooltip("Enter names or a short message. Line breaks are preserved. Leave blank to hide this credit.")]
        [SerializeField, TextArea(3, 10)] private string specialThanks = "";

        public string GameDesignAndDevelopment => gameDesignAndDevelopment;
        public string SpecialThanks => specialThanks;
    }
}
