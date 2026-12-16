namespace Jellyfin.Plugin.Doorman.Configuration;

#pragma warning disable CA1819
public class NetworkZone
{
    // Built-in zones, from the LAN networks configured in Jellyfin. Not to be redefined.
    public const string Lan = "LAN";
    public const string Remote = "Remote";

    private string[] _subnets = [];

    public string Name { get; set; } = string.Empty;

    // CIDR blocks ("100.64.0.0/10") or single addresses.
    public string[] Subnets
    {
        get => _subnets;
        set => _subnets = value ?? [];
    }
}
#pragma warning restore CA1819
