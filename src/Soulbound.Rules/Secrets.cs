using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soulbound.Rules;

/// <summary>
/// One hidden place for each land, the same in every world that has the land. This repository is public, so what they are and where they lie is never in it: they are read from
/// <see cref="File"/>, which git ignores. Without that file a world has none, and everything else works.
/// </summary>
public sealed class SecretSet
{
    public const string File = "private/secrets.json";
    public List<SecretDef> Secrets { get; set; } = [];

    public static SecretSet Load(string path) => !System.IO.File.Exists(path) ? new() : JsonSerializer.Deserialize<SecretSet>(System.IO.File.ReadAllText(path), GameConfig.JsonOptions) ?? new();

    /// <summary>The ones in this world: the area each lies in, and which of the spots made by hand for it the seed picks.</summary>
    public IEnumerable<PlacedSecret> In(WorldFacts world) => Secrets.Where(s => s.Land == LandSet.Wellspring || world.Has(s.Land)).Select(s => new PlacedSecret(s.Land, s.Area, (int)(SeedDraw.Share(world.Seed, "secret." + s.Land, 0) * s.Spots)));
}

public sealed class SecretDef
{
    public string Land { get; set; } = "";
    /// <summary>Nothing at the Wellspring, which has no areas.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))] public AreaKind? Area { get; set; }
    public int Spots { get; set; } = 1;
}

public sealed record PlacedSecret(string Land, AreaKind? Area, int Spot);
