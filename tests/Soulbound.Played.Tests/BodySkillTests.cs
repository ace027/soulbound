using Soulbound.PlayedBots;
using Soulbound.Rules;

namespace Soulbound.Played.Tests;

/// <summary>Skills that work by themselves, and creatures that hold or bleed a player, over a made-up network: the region decides, and every game shows the same.</summary>
public class BodySkillTests
{
    private static readonly string[] Body = ["sprint", "ambush", "quick_draw", "dual_wield", "heavy_lifting", "clotting", "sleep_resistance", "iron_will", "storm_body", "frost_heart", "undying_will", "executioner", "undead_bane", "iron_body"];
    /// <summary>The boar's place, and somebody else in it.</summary>
    private static Map With(string kind) { var map = Given.Boar.On(Given.Map); return map with { Creatures = [.. map.Creatures.Select(c => c with { Kind = kind })] }; }

    [Theory]
    [InlineData("lamia", "sleep")]
    [InlineData("banshee", "fear")]
    [InlineData("cave_bear", "bleed")]
    [InlineData("glass_scorpion", "poison")]
    [InlineData("thunderhorn_stag", null)]
    [InlineData("tide_elemental", null)]
    public void TwoPlayersAndTheRegionSeeTheSame(string kind, string? leaves)
    {
        foreach (var also in new[] { [], Body })
        {
            var table = new Table(Given.Stubborn, With(kind), Network.Usual, 3, also); for (ulong i = 0; i < 2; i++) table.Sit($"Bot {i}", "human", 30 + i, false);
            var seen = new HashSet<string>(); var shown = new HashSet<string>(); var waits = leaves is not null && also.Length == 0;   // some of these are rare, so it goes on until one has come
            table.Run(waits ? 2000 : 200, () => { var foe = table.Region.Beasts[0].Foe; if (foe.Hp < foe.MaxHp / 2) foe.Hp = foe.MaxHp; foreach (var f in table.Region.Fighters) { if (f.Life.Hp < f.Most() / 2 && !f.Fight.Fallen) f.Life.Hp = f.Most(); foreach (var a in f.Fight.OwnAils) seen.Add(a.Effect); } foreach (var s in table.Seats) if (s.Link?.Fight is { } mirror) foreach (var a in mirror.OwnAils) shown.Add(a.Effect); return waits && table.Region.Now > 200 && shown.Contains(leaves!); });
            // Everybody is put in their place once at the start. Somebody put to sleep may have begun a lunge before they heard of it, and that is taken back.
            Assert.Equal(0, table.Different); Assert.All(table.Seats, s => Assert.InRange(s.PlacedBack, 0, leaves == "sleep" ? 2 : 1)); if (waits) { Assert.Contains(leaves!, seen); Assert.Contains(leaves!, shown); }
        }
    }
}
