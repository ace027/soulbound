using Soulbound.Rules;

namespace Soulbound.Sim;

/// <summary>
/// Companions in the shared world ("--off companions" leaves them out), by the rules of <see cref="Taming"/> and <see cref="Pack"/>. ASSUMED: every beast a bot goes to is a new one of its own level that stays calm;
/// a bot that knows how to tame looks for a companion as soon as it has room for one; it pays for food when it has no meat; mounts, bandages and revival potions are left out.
/// </summary>
public sealed partial class SharedWorld
{
    private TamingSpec Tames => _c.Config.Spec.Taming;
    private double FoodPrice => ItemRules.GradePrices["food"];

    private bool HasFood(BotAgent bot) => bot.World.Gear.Units.GetValueOrDefault("food") > 0 || bot.World.Wallet.Coin >= FoodPrice;
    private void TakeFood(BotAgent bot)
    {
        var g = bot.World.Gear; if (g.Units.GetValueOrDefault("food") > 0) g.Units["food"]--; else Market.Burn(bot.World.Wallet, FoodPrice, "beast food");
    }

    private bool WouldFollow(LifeState l, CreatureDef beast) => l.Pack.Companions.Count < (Taming.Bond(l)?.Companions ?? 0) && Taming.ToTame(l, l.Pack, beast, "a new one") == TamingBar.None;

    /// <summary>The beasts here that would become a companion, for a bot that wants one.</summary>
    public List<CreatureDef> BeastsWanted(BotAgent bot, IEnumerable<CreatureDef> here) => On.Companions && Taming.Bond(bot.Life) is not null && HasFood(bot) ? here.Where(c => WouldFollow(bot.Life, c)).ToList() : [];

    /// <summary>A bot fed a wild beast from its hand. It is a friend now, and may follow.</summary>
    public void OnTame(BotAgent bot, CreatureDef beast)
    {
        var l = bot.Life; if (!On.Companions || Taming.ToBefriend(_c, beast) != TamingBar.None || !HasFood(bot)) return;
        TakeFood(bot); var who = l.Pack.NameFor(beast.Id); var tries = WouldFollow(l, beast);
        l.Pack.Befriend(who, beast); l.Bump(LiveCounters.BeastsBefriended); Tally(bot, "befriended");
        if (!tries) return;
        Tally(bot, "asked to follow"); if (l.Pack.Tame(who, beast, l.LifeLevel, bot.World.Rng) is null) return;
        if (bot.World.HadCompanion != l) { bot.World.HadCompanion = l; Tally(bot, "lives with a companion"); }
        Tally(bot, "tamed");
    }

    /// <summary>Time passes for those who follow: they rest when their tamer does, eat once a day, and leave when they had enough.</summary>
    private void TendCompanions(BotAgent bot, double seconds)
    {
        var l = bot.Life; if (!On.Companions || l.Pack.Companions.Count == 0) return;
        Tally(bot, "minutes beside", seconds / 60);
        var rested = Math.Max(0, seconds - (bot.LastAction == "hunt" ? bot.World.FightSeconds + _c.Config.Spec.Healing.RestAfterSeconds : 0));
        foreach (var b in l.Pack.Companions) if (b.FellAt is null) b.Health = Math.Min(1, b.Health + rested * _c.Config.Assumed.Pacing.RestHpRegenPerSecond);
        foreach (var b in l.Pack.Companions.Where(b => b.FellAt is null && !b.FedToday).ToList()) if (HasFood(bot) && l.Pack.Feed(b, Tames.Beasts[b.Kind].Eats[0])) TakeFood(bot);
        var before = l.Pack.Companions.Count; l.Pack.Advance(); Tally(bot, "left", before - l.Pack.Companions.Count);
    }

    /// <summary>Companions in a fight that is over.</summary>
    private void CompanionsFought(BotAgent bot, FightResult fight, CompanionTally beside)
    {
        bot.World.FightSeconds = fight.Seconds; if (!On.Companions || bot.Life.Pack.Companions.Count == 0) return;
        if (fight.Won) bot.Life.Pack.Won();
        Tally(bot, "fell", beside.Fell); if (beside.Damage > 0) Tally(bot, "fights beside");
    }

    private static void Tally(BotAgent bot, string what, double by = 1) { if (by != 0) bot.World.Beasts[what] = bot.World.Beasts.GetValueOrDefault(what) + by; }
}
