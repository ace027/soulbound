namespace Soulbound.Rules;

/// <summary>
/// The skills of the player's race and forms in a played fight. <see cref="RacePowers"/> says what each does, and this asks it at the right moment. Only what is named in <see cref="RaceSkillSet.Connected"/> answers.
/// </summary>
public sealed partial class LiveCombat
{
    private RacePowers Body => Life.Powers.Race;

    /// <summary>Where and when the player stands, for the skills that ask for it.</summary>
    private RaceMoment Here => new(InTheWild: InTheWild) { Night = AtNight?.Invoke() == true, Dim = Dim, Forest = InForest, Underground = Outside.Below, Fighting = InFight };
    private bool InForest => !Outside.Below && _c.Lands.Lands.Exists(l => l.Id == Region.Id && l.Forest);

    // ---- as time passes ------------------------------------------------------------------------------

    /// <summary>What standing still, the night and the forest give. Health from several skills doesn't add up: the best of them counts.</summary>
    private void AdvanceRace(double seconds)
    {
        if (Fallen || Body.Skills.Count == 0) return; Fades(); var still = Still;
        if (still is { Will: > 0 and var will }) GainWill(will * seconds);
        if (Mirrors || _own.StopsHealing(Status) || Drowning) return;
        var at = Here; var share = Math.Max((still?.Health ?? 0) * seconds, Body.Mends(seconds, at: at, place: at.Forest ? "forest" : null)); if (share <= 0) return;
        var most = LifeEngine.Derive(Life).MaxHp; Life.Hp = Math.Max(Life.Hp, Math.Min(most, Life.Hp + share * most));
    }
    private RaceCalmFlow? Still => Body.Still(StillSeconds, InFight);
    /// <summary>How fast motes come to somebody who stands still.</summary>
    private double Calm => Still?.Motes ?? 1;

    // ---- what reaches the player ---------------------------------------------------------------------

    /// <summary>One foe, and nobody who helps.</summary>
    private bool Duel => _foes.Count(f => f.Fights && Concerns(f)) == 1 && _helpers.Count == 0 && (Shared?.Players ?? 1) <= 1 && !_foes.Any(f => f.Fights && Shared?.OthersHurt?.Invoke(f) == true) && !Life.Pack.Followers.Any(b => !b.Down && Life.Pack.Fights(b));

    private int _aimedAtStill;
    /// <summary>A blow is aimed at the player, and it would reach. Every so many of them miss a body that stands still. They are counted and not rolled.</summary>
    private bool MissesTheStill()
    {
        var still = StillSeconds; if (!Body.Skills.Any(s => s.MissedStill is { } m && still >= m.AfterSeconds)) return false;
        return Body.Misses(++_aimedAtStill, still);
    }

    /// <summary>The armor that counts against this blow.</summary>
    /// <param name="crushes">The heavy blow of a bruiser, or the big one that a boss deals with its body.</param>
    private Stats Against(Stats stats, bool crushes) => crushes && Body.ArmorAgainst(Crush) is > 1 and var times ? stats with { Armor = stats.Armor * times } : stats;
    private static readonly string[] Crush = ["crush"];

    /// <summary>A blow of a foe's weapon or claw has landed on the player. It wears the foe down: its armor, and its next blows.</summary>
    private void Touched(Foe foe) { Corrodes(foe); if (!Body.Skills.Any(s => s.Dulls is not null)) return; foe.Wears(FoesTime); foe.Dulled = Math.Max(foe.Dulled, 1 - Body.BlowsLeft(_landed[foe] = _landed.GetValueOrDefault(foe) + 1)); foe.WornUntil = FoesTime + Live.LeaveFightSeconds; }
    /// <summary>The player's body touched a foe, by a blow of either.</summary>
    private void Corrodes(Foe foe) { if (!Body.Skills.Any(s => s.Corrodes is not null)) return; foe.Wears(FoesTime); foe.Corroded = Math.Max(foe.Corroded, 1 - Body.ArmorLeft(_touches[foe] = _touches.GetValueOrDefault(foe) + 1)); foe.WornUntil = FoesTime + Live.LeaveFightSeconds; }
    private readonly Dictionary<Foe, int> _touches = [], _landed = [];
    /// <summary>What is left of a foe's armor, whoever wore it down.</summary>
    private double ArmorLeft(Foe foe) => FoesTime < foe.WornUntil ? 1 - foe.Corroded : 1;
    /// <summary>What is left of the worth of its blows.</summary>
    private double BlowsLeft(Foe foe) => FoesTime < foe.WornUntil ? 1 - foe.Dulled : 1;

    private double _filledAt = double.NegativeInfinity;
    /// <summary>A foe's spell has hit the player.</summary>
    private void SpellFills() { if (Body.SpellsFill(Time - _filledAt) is not (> 0 and var motes) || Gifts.Hollow) return; _filledAt = Time; Life.Motes = Math.Min(MaxMotes, Life.Motes + motes); }

    // ---- what the player does ------------------------------------------------------------------------

    private double _parriedAt = double.NegativeInfinity;
    /// <summary>A parry. The next technique may cost less.</summary>
    private void Parried() { _parriedAt = Time; if (Body.Skills.FirstOrDefault(s => s.ParryCheapens is not null) is { } s) SkillStirred?.Invoke(s.Id); }

    private int _blows;
    /// <summary>A blow of the player's own has landed.</summary>
    private void BlowLeaves(Foe foe, bool shot) { if (!shot) Corrodes(foe); if (foe.Fights && Body.Skills.Any(s => s.EveryBlow is not null) && Body.Blow(++_blows) is { } left) Inflict(foe, left.Status, seconds: left.Seconds); }

    /// <summary>A foe fell by the player's hand.</summary>
    private void KillGives(Foe foe) { Infects(foe); VanishesFrom(); if (foe.CalledBy is null && Body.KillMends(foe.Level, Here) is > 0 and var share) Heal(share * LifeEngine.Derive(Life).MaxHp); }

    private void RaceAfterFight() { _touches.Clear(); _landed.Clear(); _blows = _aimedAtStill = 0; _parriedAt = double.NegativeInfinity; MoreRaceAfterFight(); }

    private void KeepRace(Keeper k) { _aimedAtStill = k.It(_aimedAtStill); _blows = k.It(_blows); _filledAt = k.It(_filledAt); _parriedAt = k.It(_parriedAt); k.All(_touches, k.Who, k.It); k.All(_landed, k.Who, k.It); }
}
