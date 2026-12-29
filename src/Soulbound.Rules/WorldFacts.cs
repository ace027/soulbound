namespace Soulbound.Rules;

/// <summary>The little that other systems need to know about a world without its map: its seed, which lands it has, and the anomaly that twists it.</summary>
/// <param name="Lands">6 to 9 ids such as "sunfields". The Wellspring is in every world and isn't listed.</param>
/// <param name="Anomaly">Such as "rift_bloom", or "quiet_turning" for none.</param>
public sealed record WorldFacts(ulong Seed, IReadOnlyList<string> Lands, string Anomaly)
{
    public bool Has(string land) => Lands.Contains(land);
}
