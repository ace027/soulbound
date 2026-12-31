namespace Soulbound.Rules;

/// <summary>
/// The general skills that work by themselves in a played fight, with the deeds that earn them. What each does stands in general-skills.json, and <see cref="GeneralPowers"/> puts them together.
/// The rest of <see cref="LiveCombat"/> asks in one line each. A mirror asks the same, but it throws no dice, counts no deed and spends nothing.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>What the skills and the race of this life make of it.</summary>
    public GeneralPowers Powers => Life.Powers;
    private GeneralSkillSet General => _c.GeneralSkills;

    private double _stoodSince = double.NegativeInfinity, _nothingHurtsUntil = double.NegativeInfinity, _drankAt = double.NegativeInfinity, _drank, _walkedSince;
    /// <summary>The death save of this fight has fired. There is one, whatever gives it.</summary>
    private bool _saved;
    /// <summary>What hits have woken in the body, by skill, and until when.</summary>
    private readonly Dictionary<string, double> _woken = [];
    /// <summary>What still holds the body or bleeds it, and what of that this life has outlived in this fight, for each foe once.</summary>
    private readonly Dictionary<string, Foe?> _enduring = [];
    private readonly Dictionary<Foe, int> _outlived = [];
    private bool _nightOut, _night;

    private IEnumerable<GeneralAfter> Woken => _woken.Where(w => Time < w.Value).Select(w => General.ById[w.Key].After!);

    /// <summary>The skills of this kind have just done something. A dormant one wakes, and works the next time.</summary>
    private void Practised(Func<GeneralSkillDef, bool> which) { if (Mirrors) return; foreach (var id in Life.Skills.Keys.Where(id => General.ById.TryGetValue(id, out var s) && which(s) && !Asleep(id)).ToList()) if (InFight) Bonus(id); else Stirs(id); }

    /// <summary>
    /// A skill that works by itself is used far less often than one from the bar, so it also learns from every in-game day of play in which it did something.
    /// </summary>
    private void LearnsToday(string id)
    {
        if (Mirrors || Asleep(id) || !Life.Skills.ContainsKey(id) || _c.Skills[id].Category is not ("passive" or "resistance" or "sense" or "social" or "craft")) return;
        var day = Today; if (Life.LearnedOn.TryGetValue(id, out var last) && last >= day) return;
        Life.LearnedOn[id] = day; LifeEngine.Practice(Life, id, Spec.Mastery.PassivePerDay);
    }

    /// <summary>
    /// What a fight has taught skills without a moment of their own in it. Armor and toughness work when a foe of about its own level hurt the body, a skill that holds it up when it was nearly beaten and lived, a resistance when its harm came, and Danger Sense when somebody lay in wait.
    /// </summary>
    private void LearnFromFight()
    {
        if (_nearlyBeaten && !Fallen) foreach (var id in Life.Skills.Keys.Where(id => General.ById.TryGetValue(id, out var s) && s.Holds is not null).ToList()) LearnsToday(id);
        if (_hurtInEarnest) { foreach (var id in (string[])["stone_skin", "pain_tolerance", "endurance"]) LearnsToday(id); Practised(s => s.ArmorMore > 0); }
        if (_result.FireDamage > 0) LearnsToday("fire_resistance"); if (_result.ColdDamage > 0) LearnsToday("cold_resistance");
        if (_result.TerrorFaced > 0) { LearnsToday("fear_resistance"); Practised(s => s.ResolveMore > 0); }
        if (_ambushed) { LearnsToday("danger_sense"); Practised(s => s.Unveils is { Only: "moving" }); }
        if (_foes.Exists(InEarnest)) Practised(s => s.Analyzes is not null);
    }

    // ---- walking -------------------------------------------------------------------------------------

    /// <summary>For how long the body has stood still.</summary>
    public double StillSeconds => Time - _stoodSince;

    /// <summary>The body got this far on its own feet in this time. The caller sees that, every step.</summary>
    public void Walked(double meters, double seconds)
    {
        if (Fallen || seconds <= 0) return; if (meters <= StillUpTo * seconds) return;
        _stoodSince = Time; StopResting(); if (Mirrors || Riding || Deep) return;
        if (InTheWild) _underSky += meters; if (Overloaded) Life.Bump(LiveCounters.MinutesOverloaded, seconds / 60); if (Sneaking) return;
        Life.Bump(LiveCounters.MetersRun, meters); if ((_walkedSince += meters) >= 25) { _walkedSince = 0; Earns(); }
    }
    /// <summary>A minute of sprinting in one in-game day is what a skill for it learns from, and that once a day.</summary>
    private void SprintedLong(double seconds)
    {
        if (Mirrors) return; if (Today != _sprintDay) { _sprintDay = Today; _sprinted = 0; }
        var had = _sprinted; _sprinted += seconds; if (had < 60 && _sprinted >= 60) Practised(s => s.SprintsFaster > 0);
    }
    private double _sprinted; private int _sprintDay = -1;
    private int Today => (int)(Life.PlayMinutes / Spec.Time.InGameDayRealMinutes);
    private const double StillUpTo = 0.3;   // meters a second. A body that sways or is pushed by the wind still stands

    /// <summary>A deed was done outside a fight. In one, skills are earned when it ends.</summary>
    private void Earns() { if (!InFight && LifeEngine.CheckUnlocks(Life) is { Count: > 0 } earned) EarnedInPeace?.Invoke(earned); }

    /// <summary>A night outside, from dusk to dawn: in a land that is hard on a body, and one without a light.</summary>
    private void PassNight()
    {
        if (AtNight is not { } dark || Mirrors) return; var night = dark(); var hard = !Outside.Safe && !Sheltered && !Fallen && _c.Lands.Lands.Find(l => l.Id == Region.Id) is { Harsh: true };
        if (night && !_night) _nightOut = _nightDark = true; if (!hard) _nightOut = false; if (Outside.Safe || Sheltered || Fallen || LitFor > 0) _nightDark = false;
        if (!night && _night && _nightOut) { _nightOut = false; Life.Bump(LiveCounters.HarshNights); Practised(s => s.LingersLater > 1); Earns(); }
        if (!night && _night && _nightDark) { _nightDark = false; Life.Bump(LiveCounters.NightsWithoutLight); Practised(s => s.SeesInDark); Earns(); }
        _night = night;
    }

    // ---- blows of its own ----------------------------------------------------------------------------

    /// <summary>What skills make of the damage of a blow, a spell, or what one of them left burning.</summary>
    private double Adds(Foe foe, bool physical, double skilled = 0)
    {
        var undead = foe.Def.Tags.Contains("undead"); var share = foe.Hp / foe.MaxHp;
        var worth = Powers.Deals(foe.Def.Id, physical, Here, undead: undead, healthShare: share, woken: Woken, own: physical ? SkillDamage(skilled) - 1 : 0);
        Practised(s => s.Deals is { } d && (d.Against == "undead" ? undead : d.Against == "wounded" && share < d.Below) || s.After is { Deals: > 0 } && _woken.GetValueOrDefault(s.Id) > Time || s.UnarmedIgnoresArmor > 0 && physical && Unarmed || s.InTheWild is not null && InTheWild && InEarnest(foe));
        return worth;
    }

    /// <summary>The chance that a blow is critical, and whether it surely is.</summary>
    private double CritChance(bool ranged, bool weakSpot)
    {
        var first = ranged && _result.RangedHits == 1; var still = Body.AimsMoving ? double.PositiveInfinity : StillSeconds; var chance = Gifts.CritChance(Spec.Critical.Chance, ranged, first, still, weakSpot);
        if (ranged) Practised(s => first && s.FirstShotCrits || s.Aims is { } a && still >= a.AfterSeconds);
        return chance;
    }

    /// <summary>What a blow out of hiding is worth, against a plain one. The blow has landed, so this is where it counts.</summary>
    private double OutOfHiding() { if (!Mirrors) Life.Bump(LiveCounters.StrikesFromHiding); var times = Powers.Ambush(Sneaky.StrikeFromHiding); Practised(s => s.AmbushTimes > 0); return times; }

    // ---- what reaches it -----------------------------------------------------------------------------

    /// <summary>What skills leave of a hit. Where one that every life could learn before has grown into one of these, the better of the two counts.</summary>
    private double Resisted(double damage, Foe? by, IReadOnlyCollection<string> tags, bool spell, bool breath = false, bool blow = false)
    {
        var fx = _c.Config.Assumed.SkillEffects; bool Has(string id) => LifeEngine.IsActive(Life, id); var before = 1.0;
        if (tags.Contains("fire") && Has("fire_resistance")) before *= 1 - fx.FireResistanceReduction; if (tags.Contains("ice") && Has("cold_resistance")) before *= 1 - fx.ColdResistanceReduction;
        var left = Math.Min(damage * before, Powers.Struck(damage, tags, spell, !spell, by?.Def.Tier, Here, also: blow && Has("pain_tolerance") ? 1 - fx.PainToleranceReduction : 1).Damage);
        Practised(s => s.Resists is { } r && r.Tags.Any(tags.Contains)); return left * Titles.DamageTaken(Life, tags, breath) * GiftResists(tags);
    }

    /// <summary>What reaches the body of a blow: the part that is a plain blow, and the part that is of the foe's own nature. Few foes strike with both; of most the whole blow is of their nature.</summary>
    private (double Plain, double OfNature) Reaches(Foe foe, double damage, string[] tags, bool spell, bool breath)
    {
        double Left(double part, string[] of) => part <= 0 ? 0 : Resisted(part * Life.DamageTakenFrom(of), foe, of, spell, breath, blow: true);
        if (spell || _c.Config.Assumed.LiveCreatures.PlainBlows.GetValueOrDefault(foe.Def.Id) is not { } two) return (0, Left(damage, tags));
        return (Left(damage * two.Share, [.. tags.Except(two.Without)]), Left(damage * (1 - two.Share), tags));
    }

    /// <summary>A foe that is no child's play for this life has hurt it. Only that teaches the body to bear blows, or to hold on when nearly beaten.</summary>
    private void HurtBy(Foe foe, double maxHp)
    {
        if (!InEarnest(foe)) return;
        _hurtInEarnest = _wounded = true; if (!Fallen && Life.Hp < maxHp * Teetering) _nearlyBeaten = true;
    }
    /// <summary>Not so far below this life that a fight with it is no lesson.</summary>
    private bool InEarnest(Foe foe) => foe.Level >= Life.LifeLevel - _c.Config.Assumed.LiveCreatures.TeachesDownTo;
    private const double Teetering = 0.25;
    private bool _hurtInEarnest, _nearlyBeaten;

    /// <summary>What a hit with these tags wakes in the body.</summary>
    private void Wakens(IReadOnlyCollection<string> tags) { foreach (var s in Powers.Skills.Where(s => s.After is { } a && tags.Contains(a.Tag)).ToList()) { var had = _woken.GetValueOrDefault(s.Id); _woken[s.Id] = Time + Lasts(s.After!.Seconds); if (_woken[s.Id] - had >= 1) SkillStirred?.Invoke(s.Id); } Practised(s => s.After is { } a && tags.Contains(a.Tag)); }
    /// <summary>The server says that a skill has stirred. If a hit wakes it, it is awake here too.</summary>
    private void WokeToo(string id) { if (id == GuardiansVow) { Powers.VowStands = false; _saved = true; Shared?.StoodIn = Time; } if (General.ById.TryGetValue(id, out var s) && s.After is { } a) _woken[id] = Time + Lasts(a.Seconds); if (_c.RaceSkills.ById.TryGetValue(id, out var own)) { if (own.ParryCheapens is not null) _parriedAt = Time; if ((own.VanishesBelow?.Seconds ?? own.VanishesAfterKill?.Seconds) is { } hides) _vanishedUntil = Time + hides; } }

    /// <summary>A small hit that heals instead. False if it hurts like any other.</summary>
    /// <param name="hit">All that it would take, its lasting harm included.</param>
    private bool Drinks(double hit, IReadOnlyCollection<string> tags, double maxHp)
    {
        if (Time - _drankAt >= 1) { _drankAt = Time; _drank = 0; }
        if (Powers.HealsFrom(hit / maxHp, tags, _drank, false) is not { } share) return false;
        _drank += share; Practised(s => s.SmallHeals is not null); if (share > 0) Heal(share * maxHp); return true;
    }

    /// <summary>A blow would end this life, and a skill keeps the last of its health. Then nothing hurts it for a moment.</summary>
    private bool HoldsOn(double damage)
    {
        if (Mirrors || Life.Hp > damage || Powers.Holds(_saved) is not { } seconds) return false;
        _saved = true; _nothingHurtsUntil = Time + seconds; Practised(s => s.Holds is not null); if ((Life.Skills.Keys.FirstOrDefault(id => General.ById.TryGetValue(id, out var s) && s.Holds is not null) ?? Body.Skills.FirstOrDefault(s => s.Holds is not null)?.Id) is { } held) SkillStirred?.Invoke(held);
        return true;
    }
    /// <summary>Nothing hurts the player right after a skill has kept them alive.</summary>
    public bool NothingHurts => Time < _nothingHurtsUntil;

    /// <summary>For how much of its time an effect holds the player. 0: it never begins.</summary>
    private double Lasting(string effect, Foe? by) { string[] tags = [effect, .. TagsOf(effect), .. by?.Def.Tags ?? []]; if (!Body.Suffers(effect, Duel)) return 0; var lasts = Gifts.Lasts(effect, tags, by?.Def.Tier); Practised(s => s.Shortens.Keys.Any(tags.Contains)); return lasts; }

    /// <summary>Effects that ended while the player stood, for the deeds that ask to have outlived some. One foe counts once in a fight for each deed.</summary>
    private void Outlives()
    {
        if (Mirrors || _enduring.Count == 0 && _own.Running.Count == 0) return;
        foreach (var (id, by) in _enduring.Where(e => !_own.Running.ContainsKey(e.Key)).ToList())
        {
            _enduring.Remove(id); if (Fallen || by is null) continue; int had;
            if (id is "bleed" or "poison" && Holds("thick_blood") && ((had = _outlived.GetValueOrDefault(by)) & (id == "bleed" ? 8 : 16)) == 0) { _outlived[by] = had | (id == "bleed" ? 8 : 16); GiftOutlived(); } if (id == "bleed") Once(1, LiveCounters.BleedsSurvived); if (id == "sleep") Once(2, LiveCounters.SleepsWokenFrom); if (id is "sleep" or "fear") Once(4, LiveCounters.MindEffectsResisted);
            void Once(int bit, string deed) { var was = _outlived.GetValueOrDefault(by); if ((was & bit) != 0) return; _outlived[by] = was | bit; Life.Bump(deed); }
        }
        foreach (var (id, it) in _own.Running) if (id is "bleed" or "poison" or "sleep" or "fear") _enduring[id] = it.By;
    }

    /// <summary>The land struck, and the player lives.</summary>
    private void OutlivesHazard(string hazard) { if (Mirrors || Fallen || hazard != "lightning_strike") return; Life.Bump(LiveCounters.LightningSurvived); Earns(); }

    private bool _twoWeapons;
    private void GeneralAfterFight() { Powers.FightEnds(); Shared?.StoodIn = double.PositiveInfinity; if (_twoWeapons && !Mirrors) Life.Bump(LiveCounters.TwoWeaponFights); _twoWeapons = _saved = _hurtInEarnest = _nearlyBeaten = false; _outlived.Clear(); SensesAfterFight(); }

    private void GeneralAlone() { SensesAfterFight(); _twoWeapons = _saved = _hurtInEarnest = _nearlyBeaten = false; _outlived.Clear(); _enduring.Clear(); }

    private void CountUndead(Foe foe) { if (Mirrors || !Counts(foe) || !foe.Def.Tags.Contains("undead")) return; Life.Bump(LiveCounters.UndeadDestroyed); Life.AddDistinct(LiveCounters.Undead, foe.Def.Id); }

    /// <summary>The tags of what an effect does, for whoever resists it.</summary>
    private static string[] TagsOf(string effect) => effect switch { "burn" => ["fire"], "chill" => ["ice"], _ => [effect] };

    private void KeepGeneral(Keeper k)
    {
        _stoodSince = k.It(_stoodSince); _nothingHurtsUntil = k.It(_nothingHurtsUntil); _drankAt = k.It(_drankAt); _drank = k.It(_drank); _saved = k.It(_saved); _nightOut = k.It(_nightOut); _night = k.It(_night); _walkedSince = k.It(_walkedSince); _twoWeapons = k.It(_twoWeapons); _hurtInEarnest = k.It(_hurtInEarnest); _nearlyBeaten = k.It(_nearlyBeaten); _sprinted = k.It(_sprinted); _sprintDay = k.It(_sprintDay);
        k.All(_woken, k.Text, k.It); k.All(_outlived, k.Who, k.It); k.All(_enduring, k.Text, k.It);
    }
}
