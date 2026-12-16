namespace CrowdPunch.Mono.Levels
{
    internal interface ICampaignCloud
    {
        bool Online { get; }
        bool Disabled { get; }
        // A successful read with null content means the account has no campaign file yet.
        bool TryRead(out string json);
        bool TryWrite(string json);
    }
}
