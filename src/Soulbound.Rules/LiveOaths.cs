namespace Soulbound.Rules;

/// <summary>
/// Oaths in a played fight and out of it (Oaths, Quests, and Titles tab, "Oaths"). What would break one is held back a single time, with a warning; a second press breaks it, but only once the player has had time to read.
/// The rest of <see cref="LiveCombat"/> asks here in one line before a blow, a technique, a weave or a draught. What each oath forbids and gives stands in <see cref="Oaths"/>.
/// A mirror holds back as well, so that nothing flickers, and never breaks anything: that is for the region to say.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>What this life has sworn.</summary>
    public Oaths Vows => Life.Vows;
    /// <summary>What the player did would have broken this oath and was held back, or, for leaving a fight, let pass this once.</summary>
    public event Action<string>? OathWarned;
    /// <summary>A mirror held something back: what, and with which aspects. The region has to hear of it, because it saw no press.</summary>
    public event Action<string, string[]>? HeldThere;
    /// <summary>This oath is broken.</summary>
    public event Action<string>? OathBroken;
    /// <summary>Something is overhead, out of doors. The caller sees that. Whether there is a sky at all is known (<see cref="UnderSky"/>), and so is whether it is day (<see cref="AtNight"/>).</summary>
    public bool Roofed { get; set; }
    /// <summary>Some ally who is in danger is too far away: see <see cref="Oaths.LeavesAlly"/>. A region says so.</summary>
    public bool AllyLeft { get; set; }
    /// <summary>The player's own game can't be reached. Nothing that happens now is their choice.</summary>
    public bool Away { get; set; }
    /// <summary>The oaths that break soon if things go on as they are, with the seconds left.</summary>
    public IReadOnlyList<(string Oath, double SecondsLeft)> OathsInDanger { get; private set; } = [];

    private double _heldUntil = double.NegativeInfinity, _outOfSun, _blowSeen = double.NegativeInfinity;
    private (double X, double Y, double Z)? _blowAt;

    /// <summary>The player is about to do something. True if an oath holds it back. Then nothing may happen, and nothing is spent.</summary>
    /// <param name="begins">It is only the beginning, and what breaks the oath is the end of it: see <see cref="Finishes"/>.</param>
    private bool HeldBack(string act, bool begins, params string[] of)
    {
        if (!Vows.Any || Vows.Against(act, of) is not { Count: > 0 } against) return false;
        if (Time < _heldUntil) return true;
        var warned = Vows.Warns(act, of); if (warned.Count > 0) { _heldUntil = Time + _c.Oaths.AgainAfterSeconds - (Shared is null || Mirrors ? 0 : OathLeeway); if (Mirrors) HeldThere?.Invoke(act, of); foreach (var id in warned) OathWarned?.Invoke(id); return true; }
        if (!begins && !Mirrors) Broken(Vows.Does(act, of)); return false;
    }
    /// <summary>The player's own game and the region hear of the first press at different moments.</summary>
    private const double OathLeeway = 0.3;

    /// <summary>The player's own game has held this back. It was their warning.</summary>
    public void HeldBackThere(string act, params string[] of) { if (!Mirrors && Vows.Any && act != OathAct.Retreat && Vows.Warns(act, of).Count > 0) _heldUntil = Time + _c.Oaths.AgainAfterSeconds - OathLeeway; }

    /// <summary>What the player had been warned about when it began is done now.</summary>
    private void Finishes(string act, params string[] of) { if (Vows.Any && !Mirrors) Broken(Vows.Happened(act, of)); }

    private void Broken(OathAnswer came) { if (came.Broke) foreach (var id in came.Oaths) OathBroken?.Invoke(id); }

    // ---- what breaks one ----------------------------------------------------------------------------

    private bool Armed => Life.Belongings is { } own && (own.Main is not null || own.Off is not null);
    /// <summary>A plain swing or shot.</summary>
    private bool OathStopsBlow() => Armed && HeldBack(OathAct.ArmedBlow, false);
    /// <summary>Anything that is paid for with Will. A blow of it is one with what is in the hand as well.</summary>
    private bool OathStopsTechnique(bool strikes) => HeldBack(OathAct.Technique, false) || strikes && OathStopsBlow();
    /// <summary>A technique with a blow. The spell that is set onto it is a weave as well, and it is woven once the blow lands.</summary>
    private bool OathStopsStrike(string id) => OathStopsTechnique(strikes: true) || CarriedBy(id) is { } spell && OathStopsWeave(spell);
    /// <summary>A heavy attack is held back when it is drawn, and only the blow itself breaks an oath: it can still be lowered.</summary>
    private bool OathStopsHeavy() => Armed && HeldBack(OathAct.ArmedBlow, begins: true);
    private void OathStruck() { if (Armed) Finishes(OathAct.ArmedBlow); }
    /// <summary>A weave that is done at once, or one that takes shape first.</summary>
    private bool OathStopsWeave(string id, bool begins = true) => Vows.Any && HeldBack(OathAct.Weave, begins, [.. _c.AspectsOf(id)]);
    /// <summary>A weave is finished, whether or not it hits anything.</summary>
    /// <param name="own">Out of the player's own motes, and not out of an item or a spell that was somebody else's.</param>
    private void OathWeaves(string id, bool own) { if (Mirrors) return; if (own) CountCast(id); if (!Vows.Any) return; Finishes(OathAct.Weave, [.. _c.AspectsOf(id)]); if (own) OathCounts(OathCount.SpellCast); }

    /// <summary>A lie, whether or not it is believed. A promise that is broken has its warning on the page where it is given up, and one that runs out of time has none.
    /// Words are chosen on a page, where the clock of a fight stands still, so the next lie may follow at once.</summary>
    private bool OathStopsWords(MannerDef manner)
    {
        if (manner.Kind != "lie" || !Vows.Any) return false;
        var warned = Vows.Warns(OathAct.Lie); foreach (var id in warned) OathWarned?.Invoke(id); if (warned.Count > 0) return true;
        Broken(Vows.Does(OathAct.Lie)); return false;
    }

    /// <summary>Food and spells are fine, and so is what only gives motes or strength.</summary>
    private bool OathStops(UseDef use) => use.Meal is null && !OnFoes(use) && use.Each.Any(u => u.Health > 0 || u.Ends.Any(_own.Has)) && HeldBack(OathAct.HealingItem, false);

    /// <summary>A bite of anything but meat or fish that this life got itself.</summary>
    private bool OathStopsMeal(string id) => HasHunted(id) <= 0 && HeldBack(OathAct.AteOther, false);
    /// <summary>What this work makes would break an oath with the first bite, so the page says it before anything goes into the pot.</summary>
    public string? OathAgainstDish(Recipe r) => r.Craft != Crafting.Cooking || AllHunted(r) ? null : Vows.Against(OathAct.AteOther).FirstOrDefault();

    /// <summary>The last day of its own play that was looked at, for an oath that counts what a life owns when a day ends.</summary>
    private const string OathDay = "oath_day";
    private void OathEndsDay()
    {
        if (!Vows.Kept.Any(o => _c.Oaths.ById[o.Id].BrokenBy == OathAct.Owned && !Vows.Rests(o))) { if (Life.Counters.ContainsKey(OathDay)) Life.Counters.Remove(OathDay); return; }
        if (!Life.Counters.TryGetValue(OathDay, out var day) || day > Today) { Life.Counters[OathDay] = Today; return; } if (day == Today) return;
        Life.Counters[OathDay] = Today; var came = Vows.DayEnds(Life.Belongings?.Coin ?? 0, Vows.OwnsAHome); if (came.HeldBack) foreach (var id in came.Oaths) OathWarned?.Invoke(id); Broken(came);
    }

    /// <summary>This life struck somebody down: with a blow, a spell, what that left behind, a trap or a companion.</summary>
    private void OathKills(Foe foe, bool byHand) { if (!Vows.Any || Mirrors) return; Broken(Vows.Killed(foe.Def, level: foe.Level)); if (byHand && !Armed && foe.Person is null) OathCounts(OathCount.UnarmedKill); }

    /// <summary>A person or a soldier has died whom this life had struck in the same fight, by somebody else's last blow. It has killed them just as much.</summary>
    private void OathShares(CreatureDef who) { if (Vows.Any && !Mirrors) Broken(Vows.Killed(who)); }

    /// <summary>Something that counts toward the skill that an oath opens.</summary>
    private void OathCounts(string what) { if (!Vows.Any || Mirrors) return; Vows.Counts(what); if (LifeEngine.CheckUnlocks(Life) is { Count: > 0 } learned) Learned?.Invoke(learned); }
    /// <summary>An ally was brought back from the edge. A region sees that.</summary>
    public void SavesAlly() => OathCounts(OathCount.AllySaved);

    /// <summary>
    /// The fight ended without a winner. It was a retreat if a foe that came for the player still wants to fight and the player is no longer where the last blow fell. If they stayed, it was the foe who turned back.
    /// It has happened already, so the first time there is only the warning.
    /// </summary>
    private void OathAfterFight(IReadOnlyList<Foe> foes)
    {
        if (!Vows.Any || Mirrors || !_result.Fled || Away || _blowAt is not { } from || Ground?.Me is not { } now || !foes.Any(f => f.Fights && _cameForMe.Contains(f))) return;
        if (Math.Sqrt((now.X - from.X) * (now.X - from.X) + (now.Z - from.Z) * (now.Z - from.Z)) < _c.Oaths.RetreatMeters) return;
        var came = Vows.Does(OathAct.Retreat); if (came.HeldBack) foreach (var id in came.Oaths) OathWarned?.Invoke(id); Broken(came);
    }

    // ---- what goes on for a while -------------------------------------------------------------------

    private void AdvanceOaths(double seconds)
    {
        RestsAfterVow();
        if (_blowSeen != _lastBlow) { _blowSeen = _lastBlow; _blowAt = Ground?.Me; }
        if (!Vows.Any || Fallen) { OathsInDanger = []; return; } if (Mirrors) return;   // the region says how long is left
        CountOaths(); OathEndsDay();
        var sun = _sky is not null && !Roofed && AtNight?.Invoke() == false; _outOfSun = sun ? 0 : _outOfSun + seconds;
        var danger = Vows.Pass(Away ? 0 : seconds, out var broken, sun ? true : _outOfSun < _c.Oaths.ShadeSeconds ? null : false, AllyLeft && !Away); OathsInDanger = danger; foreach (var id in broken) OathBroken?.Invoke(id);
    }
    /// <summary>A mirror is told what its region counts.</summary>
    public void ShowOaths(IReadOnlyList<(string Oath, double SecondsLeft)> danger) => OathsInDanger = danger;

    /// <summary>Swear an oath now, at a wayshrine. The skills whose deed it halves are looked at once more.</summary>
    public OathRefusal Swear(string id, string? chosen = null)
    {
        if (!AtPeace) return OathRefusal.NotFree; if (!Oaths.Offered(_c, Shared is not null).Any(o => o.Id == id)) return OathRefusal.Waits; var refused = Vows.Swear(id, atBirth: false, chosen); if (refused == OathRefusal.None) { Life.Unlocks.Again(); Earns(); } return refused;
    }

    // ---- Purity -------------------------------------------------------------------------------------

    private readonly Dictionary<string, double> _purer = [];
    /// <summary>How much more a spell of a single aspect does with energy levels that cost nothing. 1 for every other, and without the skill.</summary>
    private double Purer(SkillDef spell)
    {
        if (!Powers.Skills.Any(s => s.PureLevels > 0) || _c.WeaveOf(spell.Id) is not { } w) return 1;
        if (!_purer.TryGetValue(spell.Id, out var times)) _purer[spell.Id] = times = Powers.PurerTimes(w, spell.Tier); return times;
    }

    // ---- Guardian's Vow -----------------------------------------------------------------------------

    private const string GuardiansVow = "guardians_vow";
    /// <summary>The player has vowed to stand in for an ally in this fight.</summary>
    public bool Vowing => Powers.Vowed;
    /// <summary>The vow is spoken, or taken back. It costs nothing and takes no time. Not once something has kept the player on their feet in this fight.</summary>
    private SkillUse SpeakVow() => Powers.Vows(_saved) is null ? SkillUse.Busy : SkillUse.Started;

    /// <summary>Who takes a blow for the player that would end them: the foe, and what the blow would do to a body without armor. A region sees who stands near and has vowed to.</summary>
    public Func<Foe, double, bool>? StoodInFor { get; set; }
    /// <summary>Nothing of the player's own has kept them on their feet. Somebody else may.</summary>
    private bool OthersTake(Foe foe, double damage, Stats stats) => !Mirrors && damage >= Life.Hp && StoodInFor?.Invoke(foe, damage / (1 - Formulas.Mitigation(Spec.Combat, stats.Armor, stats.LevelFactor))) == true;

    /// <summary>The player takes this blow for an ally, if they have vowed to and are near enough. They never fall to it. Whether they do.</summary>
    /// <param name="bare">What it would do to a body without armor.</param>
    /// <param name="meters">How far off the ally is.</param>
    public bool StandsIn(Foe foe, double bare, double meters)
    {
        if (Mirrors || Fallen || !Powers.Vowed) return false; var stats = LifeEngine.Derive(Life); var before = Life.Hp;
        if (Powers.StandsIn(before, bare * (1 - Formulas.Mitigation(Spec.Combat, stats.Armor, stats.LevelFactor)), meters, true, _saved) is not { } left) return false;
        // Those who came for somebody else stay their affair: whoever stands in isn't hunted for it, and is in no fight with them.
        var mine = Concerns(foe); if (mine) Join(foe, attacks: true); _saved = true; Shared?.StoodIn = Time; Life.Hp = left; var took = before - left; _lastBlow = Time; WearArmor(took, stats.MaxHp);
        if (InFight) { _result.DamageTaken += took; if (mine) _result.HitBy.Add(foe.Def.Id); _result.MinHpFraction = Math.Min(_result.MinHpFraction, left / stats.MaxHp); }
        CountUse(GuardiansVow); SkillStirred?.Invoke(GuardiansVow); return true;
    }

    /// <summary>Whoever stood in for somebody else without a fight of their own may do so again once a fight would have ended for want of blows.</summary>
    private void RestsAfterVow() { if (!InFight && Shared is { } shared && Time - shared.StoodIn >= Live.LeaveFightSeconds) { shared.StoodIn = double.PositiveInfinity; _saved = false; } }

    private void KeepOaths(Keeper k)
    {
        Powers.VowStands = k.It(Powers.VowStands);
        _heldUntil = k.It(_heldUntil); _outOfSun = k.It(_outOfSun); _blowSeen = k.It(_blowSeen); var at = _blowAt ?? default; var has = k.It(_blowAt is not null); at = (k.It(at.X), k.It(at.Y), k.It(at.Z)); _blowAt = has ? at : null;
    }
}
