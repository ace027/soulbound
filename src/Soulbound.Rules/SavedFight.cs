namespace Soulbound.Rules;

/// <summary>
/// The parts of a fight that are still running, saved and loaded with the life: Will, waits, burns, staggers, a blow already being swung. Without them, leaving and coming back would clear what the player wanted gone.
/// Every field of <see cref="LiveCombat"/> that can change must be here; a test looks for ones that aren't.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>Part of the running play, so its version is <see cref="SavedGame.PlayFormat"/>.</summary>
    public void Keep(Keeper k)
    {
        Time = k.It(Time); Will = k.It(Will);

        // the fight itself
        k.All(_foes, k.Who); Keep(k, _result); _startHpFraction = k.It(_startHpFraction); _fightStart = k.It(_fightStart); _lastBlow = k.It(_lastBlow);

        // what the player is doing
        _busyUntil = k.It(_busyUntil); _lastSwingEnd = k.It(_lastSwingEnd); _guardSince = k.It(_guardSince); _guardEnd = k.It(_guardEnd); _dodgeSince = k.It(_dodgeSince); _nextStep = k.It(_nextStep);
        Guarding = k.It(Guarding); _guardCanBeTimed = k.It(_guardCanBeTimed); _instinctUsed = k.It(_instinctUsed); if (k.Loading) _ambushed = _foes.Exists(f => f.Def.Behavior == "ambusher");
        CurrentSwing = k.Maybe(CurrentSwing, s => Keep(k, s)); CurrentTechnique = k.Maybe(CurrentTechnique, t => Keep(k, t));

        // falling
        _fallenAt = k.It(_fallenAt); _letGo = k.It(_letGo); KilledBy = k.It(KilledBy);

        // skills
        k.All(_shaken, k.Who, k.It); if (k.Loading) foreach (var (foe, until) in _shaken) foe.ShakenUntil = until; _cryUntil = k.It(_cryUntil); _stoppedAt = k.It(_stoppedAt); _counterReadyAt = k.It(_counterReadyAt); _untouchableUntil = k.It(_untouchableUntil);
        _retreatReadyAt = k.It(_retreatReadyAt); _gustReadyAt = k.It(_gustReadyAt); _shieldUntil = k.It(_shieldUntil); _gasping = k.It(_gasping); _windSpent = k.It(_windSpent); _low = k.It(_low); _rushing = k.It(_rushing);
        k.All(_bonusUsed); _frenzyUntil = k.It(_frenzyUntil);

        // magic
        if (k.Since(3)) k.All(_ailing, k.Who, a => Keep(k, a)); else Burns(k); if (k.Loading) foreach (var (foe, a) in _ailing) { foe.Ailing = a; foreach (var it in a.Running.Values) it.Whose = _me; }
        _lastAspect = k.It(_lastAspect);

        // status effects on the player, healing and the belt
        if (k.Since(3))
        {
            Keep(k, _own); _wardLeft = k.It(_wardLeft); _wardUntil = k.It(_wardUntil); _taking = k.It(_taking); _takenAt = k.It(_takenAt); _potionReadyAt = k.It(_potionReadyAt);
            _mendUntil = k.It(_mendUntil); _mendPerSecond = k.It(_mendPerSecond); _mendInPeace = k.It(_mendInPeace); _atHand = k.It(_atHand);
        }

        // stamina, breath and sneaking
        if (k.Since(4))
        {
            Effort.Keep(k); Sneaking = k.It(Sneaking); _dim = k.It(_dim); _meldedUntil = k.It(_meldedUntil); CriticalBlow = k.It(CriticalBlow); _caught = k.It(_caught);
            k.All(_watches, k.Who, w => { w ??= new Watch(); w.Keep(k); return w; }); k.All(_unwarned, k.Who); _unseen.Keep(k); _unseenNow = k.It(_unseenNow); _unseenSince = k.It(_unseenSince);
        }
        if (k.Since(5)) { var dice = k.It(_criticalDice?.State ?? 0); if (_criticalDice is not null) _criticalDice.State = dice; }
        if (k.Since(6))
        {
            var dice = k.It(_hazardDice?.State ?? 0); if (_hazardDice is not null) _hazardDice.State = dice;
            var land = Dangers ?? new Hazards(Life, new SavedLuck(0)); land.Keep(k);
        }

        if (k.Since(7)) { Deep = k.It(Deep); Under = k.It(Under); _swamSince = k.It(_swamSince); _nearlyDrownedOn = k.It(_nearlyDrownedOn); }
        if (k.Since(9)) { _endedBy = k.It(_endedBy); _lastHazard = k.It(_lastHazard); }

        // gathering, work, and what potions do
        if (k.Since(10))
        {
            _gathering = k.It(_gathering); _gatheredAt = k.It(_gatheredAt); _work = k.It(_work); _workLeft = k.It(_workLeft); _repairedAt = k.It(_repairedAt); k.All(_belt); k.All(_lost, k.Who, k.It);
            var at = k.It(_repairing is { } g && Life.Belongings is { } has ? has.All.ToList().IndexOf(g) : -1); if (k.Loading) _repairing = at < 0 ? null : Life.Belongings?.All.ElementAtOrDefault(at);
            _boost = k.It(_boost); _boostUntil = k.It(_boostUntil); _boostBy = k.It(_boostBy);
        }

        // beasts
        if (k.Since(12))
        {
            Pack.KeepRunning(k, each: !Mirrors); k.All(_hurtAt, k.Who, k.It); _beastHurtAt = k.It(_beastHurtAt); _courted = k.It(_courted); var passes = _courted is { CalledBy: not null }; var court = k.Maybe(passes ? null : _courting, c => { c ??= new Courtship(Life, _courted!.Def); c.Waited = k.It(c.Waited); return c; }); if (k.Loading || !passes) _courting = court;
            _mountAt = k.It(_mountAt); Riding = k.It(Riding); _sawCruelty = k.It(_sawCruelty);
        }

        if (k.Since(14)) KeepTraps(k);

        // weaves in items
        if (k.Since(19)) KeepImbuing(k);

        // techniques on their way, a stance, a Surge
        if (k.Since(23)) KeepWill(k);
        if (k.Since(27)) _heavySince = k.It(_heavySince);

        // the birthright
        k.All(_provoked, k.Who); k.All(_hitsByType, k.Text, k.It); k.All(_past, p => (k.It(p.Time), k.It(p.Hp)));
        _giftReadyAt = k.It(_giftReadyAt); _duelUntil = k.It(_duelUntil); _anchorUntil = k.It(_anchorUntil); _borrowedUntil = k.It(_borrowedUntil); _unpractised = k.It(_unpractised); _momentum = k.It(_momentum);
        _secondWindUsed = k.It(_secondWindUsed); _borrowedFall = k.It(_borrowedFall); _borrowedFrom = k.It(_borrowedFrom); _lastStriker = k.It(_lastStriker); _duel = k.It(_duel); Marked = k.It(Marked);

        // whom the player has wronged
        if (k.Since(8)) { k.All(_cameForMe, k.Who); k.All(_wronged, k.Who, k.It); }
        // who gave up when, and who of them was let go
        if (k.Since(8)) { k.All(_gaveUp, k.Who, k.It); k.All(_result.Spared, k.Who); }
        // whether the guards are after the player
        if (k.Since(13)) Alarmed = k.It(Alarmed);
        if (k.Loading && Alarmed) Life.Towns.Here = Reputation.LastShut(Life);   // their gate was the last to shut, wherever the player has run since
        // a hand in something that isn't theirs
        if (k.Since(15))
        {
            _robbing = k.It(_robbing?.Id) is { } place ? Theft.Place(_c, place) : null; _pocket = k.It(_pocket);
            _purse = k.It(_purse); _robbedAt = k.It(_robbedAt); _robbedIn = k.It(_robbedIn);
        }
        // the marks of spells, and ground that reactions set alight
        if (k.Since(16))
        {
            foreach (var (foe, a) in _ailing) if (foe.CalledBy is null) foe.Marks = k.Maybe(foe.Marks, m => { m ??= new Marks(); m.Keep(k, a); return m; });
            _myMarks.Keep(k, _own);
            // the trail of a spell, before its pieces
            if (k.Since(17))
            {
                _trail = k.It(_trail); if (k.Loading && _trail is { } lays && !(k.Content.Skills.ContainsKey(lays) && LeavesTrail(lays))) throw new UnknownContentException(lays);
                _trailUntil = k.It(_trailUntil); _trailTimes = k.It(_trailTimes); k.All(_trailMet, k.Who);
                var laid = k.It(_trailAt is not null); var (tx, ty, tz) = _trailAt ?? default; tx = k.It(tx); ty = k.It(ty); tz = k.It(tz); _trailAt = laid ? (tx, ty, tz) : null;
            }
            k.All(_patches, p =>
            {
                var id = k.Text(p?.Reaction!); var pool = k.Content.RaceSkills.ById.GetValueOrDefault(id) is { Leaves: not null }; var trail = !pool && !k.Content.Magic.Reactions.Kinds.ContainsKey(id); if (k.Loading && trail && !(k.Content.Skills.ContainsKey(id) && LeavesTrail(id))) throw new UnknownContentException(id);
                var x = k.It(p?.X ?? 0); var y = k.It(p?.Y ?? 0); var z = k.It(p?.Z ?? 0); var until = k.It(p?.Until ?? 0); var power = k.It(p?.Power ?? 0); p ??= new Patch(id, x, y, z, until, power, trail ? _trailMet : null); k.All(p.Met, k.Who); return p;
            });
        }
        if (k.Since(18)) { KeepGeneral(k); _result.PoisonDamage = k.It(_result.PoisonDamage); }
        if (k.Since(20)) KeepSenses(k);
        if (k.Since(21)) KeepGifts(k);
        if (k.Since(24)) KeepWays(k);
        if (k.Since(25)) KeepMoreGifts(k);
        if (k.Since(28)) KeepMagicGifts(k);
        if (k.Since(29)) KeepPeople(k);
        if (k.Since(31)) KeepSenseGifts(k);
        if (k.Since(32)) KeepOaths(k);
        if (k.Since(33)) KeepDeeds(k);
        if (k.Since(34)) KeepActives(k);
        if (k.Since(35)) KeepRace(k);
        if (k.Since(36)) { KeepTreating(k); KeepLending(k); }
        if (k.Since(37)) KeepMoreRace(k);
        if (k.Since(38)) KeepCasting(k);
    }

    private static Ailing Keep(Keeper k, Ailing? a)
    {
        a ??= new Ailing(); a.Controls = k.It(a.Controls); a.ControlEnds = k.It(a.ControlEnds);
        k.All(a.Running, id => k.Text(id) is var e && k.Loading && !k.Content.Config.Spec.Status.Effects.ContainsKey(e) ? throw new UnknownContentException(e) : e, i =>
        {
            i ??= new Ailment(); i.Until = k.It(i.Until); i.Next = k.It(i.Next); i.Left = k.It(i.Left); i.Power = k.It(i.Power); i.Stacks = k.It(i.Stacks); i.By = k.It(i.By);
            return i;
        });
        return a;
    }

    /// <summary>Before there were other effects, a fight kept only what burned.</summary>
    private void Burns(Keeper k)
    {
        var burns = new Dictionary<Foe, (double Next, int Left, double Power)>(); k.All(burns, k.Who, b => (k.It(b.Next), k.It(b.Left), k.It(b.Power)));
        _ailing.Clear(); foreach (var (foe, b) in burns) { var a = _ailing[foe] = new Ailing(); a.Running["burn"] = new Ailment { Next = b.Next, Left = b.Left, Power = b.Power, Until = b.Next + b.Left - 1 }; }
    }

    /// <summary>A swing, or the arrow it let go, for whoever flies it.</summary>
    public static Swing Keep(Keeper k, Swing? s)
    {
        var step = k.It(s?.Step ?? 0); var seconds = k.It(s?.Seconds ?? 0); var share = k.It(s?.Share ?? 0); var counter = k.It(s?.Counter ?? false);
        var power = s?.Power ?? share * k.Content.Config.Assumed.Combat.BasicAttackPower; var shot = s?.Shot ?? false; var staggers = s?.Staggers ?? false; if (k.Since(2)) { power = k.It(power); shot = k.It(shot); staggers = k.It(staggers); } var bleeds = s?.Bleeds ?? 0; if (k.Since(3)) bleeds = k.It(bleeds); var pierces = s?.Pierces ?? 0; if (k.Since(25)) pierces = k.It(pierces);
        var heavy = false; var held = false; double charge = 0, drawn = 0, lands = -1; if (k.Since(27)) { heavy = k.It(s?.Heavy ?? false); held = k.It(s?.Held ?? false); charge = k.It(s?.Charge ?? 0); drawn = k.It(s?.Drawn ?? 0); lands = k.It(s?.LandsAt ?? -1); }
        s ??= new Swing(step, seconds, share) { Counter = counter, Power = power, Shot = shot, Staggers = staggers, Bleeds = bleeds, Heavy = heavy, Held = held, Charge = charge, Drawn = drawn, LandsAt = lands < 0 ? null : lands, Pierces = pierces }; s.Answers = k.It(s.Answers); k.All(s.Landed, k.Who);
        return s;
    }

    private static Technique Keep(Keeper k, Technique? t)
    {
        var id = k.Text(t?.Id!); var seconds = k.It(t?.Seconds ?? 0); var ready = k.It(t?.ReadyAt ?? 0); var charge = k.Since(19) ? k.It(t?.Charge) : null; var sooner = k.Since(21) ? k.It(t?.Sooner ?? 1) : 1; var stolen = k.Since(28) && k.It(t?.Stolen ?? false);
        t ??= new Technique(id, seconds) { ReadyAt = ready, Charge = charge, Sooner = sooner, Stolen = stolen }; t.Landed = k.It(t.Landed); t.Critical = k.It(t.Critical); if (k.Since(16)) t.Times = k.It(t.Times); if (k.Since(23)) t.LandsIn = k.It(t.LandsIn ?? -1) is >= 0 and var soon ? soon : null;
        return t;
    }

    /// <summary>The swing or strike a body is still showing. Mostly it is the one the fight counts, and then it stays the same one after loading.</summary>
    public Swing? Shown(Keeper k, Swing? swing) => k.It(swing is not null && ReferenceEquals(swing, CurrentSwing)) ? CurrentSwing : k.Maybe(swing, s => Keep(k, s));
    public Technique? Shown(Keeper k, Technique? strike) => k.It(strike is not null && ReferenceEquals(strike, CurrentTechnique)) ? CurrentTechnique : k.Maybe(strike, t => Keep(k, t));

    private static void Keep(Keeper k, FightResult r)
    {
        r.Won = k.It(r.Won); r.Fled = k.It(r.Fled); r.Died = k.It(r.Died); r.Seconds = k.It(r.Seconds); r.FinalHp = k.It(r.FinalHp); r.MinHpFraction = k.It(r.MinHpFraction);
        r.DamageTaken = k.It(r.DamageTaken); r.PlayerDamage = k.It(r.PlayerDamage); r.TotalDamage = k.It(r.TotalDamage); r.FireDamage = k.It(r.FireDamage); r.ColdDamage = k.It(r.ColdDamage);
        r.RangedHits = k.It(r.RangedHits); r.UsedMagic = k.It(r.UsedMagic); r.TerrorFaced = k.It(r.TerrorFaced); r.KilledBy = k.It(r.KilledBy);
        k.All(r.Blocked, k.Who); k.All(r.SkillUses, k.Text, k.It); k.All(r.HitBy); k.All(r.Killed, k.Who); if (k.Since(2)) r.Ranged = k.It(r.Ranged);
    }

    /// <summary>A spell on its way, for whoever flies it.</summary>
    public static Bolt Keep(Keeper k, Bolt? bolt)
    {
        var id = k.Text(bolt?.Spell.Id!);
        bolt ??= new Bolt(k.Content.Skills.GetValueOrDefault(id) ?? throw new UnknownContentException(id)); bolt.Landed = k.It(bolt.Landed); if (k.Since(16)) bolt.Times = k.It(bolt.Times);
        if (k.Since(17)) { var through = k.It(bolt.Through); var area = k.It(bolt.AreaMeters); if (k.Loading) bolt = bolt with { Through = through, AreaMeters = area }; k.All(bolt.Met, k.Who); } if (k.Loading) bolt = bolt with { Meters = k.Content.GrownSpell(id)?.Skill.Meters ?? k.Content.Config.Assumed.LiveCombat.BoltMeters }; if (k.Since(18)) { var item = k.It(bolt.FromItem); if (k.Loading) bolt = bolt with { FromItem = item }; }
        return bolt;
    }

    /// <summary>Things that lie on the ground, for whoever remembers where.</summary>
    public static Find Keep(Keeper k, Find? find)
    {
        var c = k.Content; string Known(string id, bool known) => known || !k.Loading ? id : throw new UnknownContentException(id);
        find ??= new Find(); find.Coin = k.It(find.Coin); k.All(find.Goods, id => k.Text(id) is var m ? Known(m, c.Materials.ContainsKey(m)) : m, k.It);
        k.All(find.Gear, g =>
        {
            var kind = k.Text(g?.Kind!); var material = k.Text(g?.Material!); var quality = k.Text(g?.Quality!); var aspect = k.It(g?.Aspect); var condition = k.It(g?.Condition ?? 0); var starting = k.It(g?.Starting ?? false); var held = g?.In; if (k.Since(19)) held = k.Maybe(held, i => Imbued.Keep(k, i)); var by = g?.By ?? Maker.Unknown; if (k.Since(31)) by = k.Pick(by);
            return g ?? new Gear { Kind = Known(kind, c.Gear.ContainsKey(kind)), Material = Known(material, c.Materials.ContainsKey(material)), Quality = Known(quality, c.Config.Spec.Items.Quality.ContainsKey(quality)), Aspect = aspect, Condition = condition, Starting = starting, In = held, By = by };
        });
        return find;
    }

    /// <summary>
    /// After loading somewhere those creatures aren't, such as a region that was started again: nobody is being fought any more, nothing is won or lost by it, and the hands are empty.
    /// Will, waits, wounds and what the body suffers from stay. Everything here that points to a creature must be let go of; a test looks for what isn't.
    /// </summary>
    public void Alone()
    {
        StopHandling(); StopEnchanting(); CurrentSwing = null; CurrentTechnique = null; Guarding = false; _taking = null; _treating = null; _treats = null; _gathering = _work = null; _foragedAt = null; _repairing = null; _workLeft = 0; _busyUntil = Math.Min(_busyUntil, Time);
        _foes.Clear(); _patches.Clear(); _trail = null; _trailUntil = 0; _trailAt = null; _trailMet = []; _result = new(); _later.Clear(); _wave = null; _cowed.Clear(); _stance = null; _ambushed = _windSpent = _instinctUsed = false; _bonusUsed.Clear(); Shared?.Clear();
        _ailing.Clear(); _shaken.Clear(); _warShaken.Clear(); _arrows.Clear(); _arcs.Clear(); DrawsAfterFight(); _watches.Clear(); _provoked.Clear(); _hurtAt.Clear(); _lost.Clear(); _gaveUp.Clear(); _wronged.Clear(); _snared.Clear(); _cameForMe.Clear(); _unwarned.Clear(); _taughtByTrap.Clear(); _lessons.Clear(); _unseen.Forget();
        _lastStriker = _duel = _caught = _courted = _purse = null; Marked = null; _courting = null; _robbing = null; _pocket = null; Alarmed = false; GeneralAlone(); GiftsAlone(); DeedsAlone(); RaceAfterFight(); foreach (var a in _own.Running.Values) { a.By = null; }
    }

    /// <summary>Time went by outside the game while the player lay fallen. The hour in which they can be brought back is a real one, so it kept running. Nothing else did.</summary>
    public void PassedWhileAway(double seconds) { if (Fallen && !_letGo && seconds > 0) _fallenAt -= seconds; }
}
