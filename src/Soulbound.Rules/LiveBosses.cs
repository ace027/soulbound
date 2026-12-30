namespace Soulbound.Rules;

/// <summary>What a boss does to a player. When and where is up to the boss: Soulbound.World/BossFight.cs.</summary>
public sealed partial class LiveCombat
{
    private readonly List<(double At, double Share)> _bossTook = [];

    /// <summary>A boss's blow lands on the player, who stood in its mark. Several can come in one breath, so the boss's own clock says when, and not <see cref="Foe.NextAttack"/>.</summary>
    public Blow? BossStrikes(Foe boss, BossBlow blow) => Teaches(boss, true, Strikes(boss, true, blow.Melee, true, blow));

    /// <summary>The player stands in fire, blight or heat that a boss left. No guard stops it, and it is no blow that could be answered. Returns the damage.</summary>
    /// <param name="power">Against an ordinary blow of a Calamity, for all the time that passed.</param>
    public double BossGround(Foe boss, double power)
    {
        if (!boss.Fights || Fallen || Untouchable || NothingHurts || Mirrors) return 0; Join(boss, attacks: true);
        var stats = LifeEngine.Derive(Life); var damage = Math.Min(BlowOf(boss, stats) * power * Life.DamageTakenFrom(boss.Made(false)), MostFrom(boss, null, stats)); TakenBy(boss, damage, stats);
        var least = KeepsStanding(boss, damage) ? 1 : 0; if (least == 0 && OthersTake(boss, damage, stats)) damage = 0; Life.Hp = Math.Max(least, Life.Hp - damage); _lastBlow = Time; _result.DamageTaken += damage; _result.HitBy.Add(boss.Def.Id); _result.MinHpFraction = Math.Min(_result.MinHpFraction, Life.Hp / stats.MaxHp);
        if (Fallen) Falls(boss); return damage;
    }

    /// <summary>A boss threw the player off its ledge. The fall ends on a lower one and never kills.</summary>
    /// <param name="share">Of full health, at most.</param>
    public double BossThrowsDown(Foe boss, double share)
    {
        if (Fallen || NothingHurts || Mirrors) return 0; Join(boss, attacks: true); var damage = Math.Min(share * LifeEngine.Derive(Life).MaxHp, Math.Max(0, Life.Hp - 1)); Life.Hp -= damage; _lastBlow = Time; _result.DamageTaken += damage; return damage;
    }

    /// <summary>Something near the player takes their motes.</summary>
    /// <param name="share">Of all they can hold.</param>
    public void BossDrains(double share) { if (!Fallen && !Mirrors) Life.Motes = Math.Max(0, Life.Motes - share * LifeEngine.Derive(Life).MaxMotes); }

    /// <summary>What a boss had called or made is gone, and nobody killed it.</summary>
    public void Vanishes(Foe foe) { _foes.Remove(foe); _shaken.Remove(foe); Forgets(foe); }

    private void TakenBy(Foe foe, double damage, Stats stats) => _bossTook.Add((Time, damage / stats.MaxHp / Stronger(foe, stats)));
    /// <summary>How much stronger a boss is than the player. For one of its own level the limits hold as they are.</summary>
    private static double Stronger(Foe foe, Stats stats) => Math.Max(1, foe.Lf / stats.LevelFactor);

    /// <summary>The most that a boss, or a helper it called, may take from the player now. What comes within a second counts as one blow, so nobody who was well falls at once.</summary>
    private double MostFrom(Foe foe, BossBlow? blow, Stats stats)
    {
        var r = _c.Bosses.Rules; _bossTook.RemoveAll(b => Time - b.At >= r.AsOneSeconds);
        return Math.Min(blow is { Big: false } ? r.OrdinaryMost : r.BigMost, Math.Max(0, r.BigMost - _bossTook.Sum(b => b.Share))) * Stronger(foe, stats) * stats.MaxHp;
    }
}
