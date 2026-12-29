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
        Guarding = k.It(Guarding); _guardCanBeTimed = k.It(_guardCanBeTimed); _instinctUsed = k.It(_instinctUsed);
        CurrentSwing = k.Maybe(CurrentSwing, s => Keep(k, s)); CurrentTechnique = k.Maybe(CurrentTechnique, t => Keep(k, t));

        // falling
        _fallenAt = k.It(_fallenAt); _letGo = k.It(_letGo); KilledBy = k.It(KilledBy);

        // skills
        k.All(_shaken, k.Who, k.It); _cryUntil = k.It(_cryUntil); _stoppedAt = k.It(_stoppedAt); _counterReadyAt = k.It(_counterReadyAt); _untouchableUntil = k.It(_untouchableUntil);
        _retreatReadyAt = k.It(_retreatReadyAt); _gustReadyAt = k.It(_gustReadyAt); _shieldUntil = k.It(_shieldUntil); _gasping = k.It(_gasping); _windSpent = k.It(_windSpent); _low = k.It(_low); _rushing = k.It(_rushing);
        k.All(_bonusUsed); _frenzyUntil = k.It(_frenzyUntil);

        // magic
        k.All(_burning, k.Who, b => (k.It(b.Next), k.It(b.Left), k.It(b.Power))); _lastAspect = k.It(_lastAspect);

        // the birthright
        k.All(_provoked, k.Who); k.All(_hitsByType, k.Text, k.It); k.All(_past, p => (k.It(p.Time), k.It(p.Hp)));
        _giftReadyAt = k.It(_giftReadyAt); _duelUntil = k.It(_duelUntil); _anchorUntil = k.It(_anchorUntil); _borrowedUntil = k.It(_borrowedUntil); _sprintUnpractised = k.It(_sprintUnpractised); _momentum = k.It(_momentum);
        _secondWindUsed = k.It(_secondWindUsed); _borrowedFall = k.It(_borrowedFall); _borrowedFrom = k.It(_borrowedFrom); _lastStriker = k.It(_lastStriker); _duel = k.It(_duel); Marked = k.It(Marked);
    }

    /// <summary>A swing, or the arrow it let go, for whoever flies it.</summary>
    public static Swing Keep(Keeper k, Swing? s)
    {
        var step = k.It(s?.Step ?? 0); var seconds = k.It(s?.Seconds ?? 0); var share = k.It(s?.Share ?? 0); var counter = k.It(s?.Counter ?? false);
        var power = s?.Power ?? share * k.Content.Config.Assumed.Combat.BasicAttackPower; var shot = s?.Shot ?? false; var staggers = s?.Staggers ?? false; if (k.Since(2)) { power = k.It(power); shot = k.It(shot); staggers = k.It(staggers); }
        s ??= new Swing(step, seconds, share) { Counter = counter, Power = power, Shot = shot, Staggers = staggers }; s.Answers = k.It(s.Answers); k.All(s.Landed, k.Who);
        return s;
    }

    private static Technique Keep(Keeper k, Technique? t)
    {
        var id = k.Text(t?.Id!); var seconds = k.It(t?.Seconds ?? 0); var ready = k.It(t?.ReadyAt ?? 0);
        t ??= new Technique(id, seconds) { ReadyAt = ready }; t.Landed = k.It(t.Landed); t.Critical = k.It(t.Critical);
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
        bolt ??= new Bolt(k.Content.Skills.GetValueOrDefault(id) ?? throw new UnknownContentException(id)); bolt.Landed = k.It(bolt.Landed);
        return bolt;
    }

    /// <summary>Things that lie on the ground, for whoever remembers where.</summary>
    public static Find Keep(Keeper k, Find? find)
    {
        var c = k.Content; string Known(string id, bool known) => known || !k.Loading ? id : throw new UnknownContentException(id);
        find ??= new Find(); find.Coin = k.It(find.Coin); k.All(find.Goods, id => k.Text(id) is var m ? Known(m, c.Materials.ContainsKey(m)) : m, k.It);
        k.All(find.Gear, g =>
        {
            var kind = k.Text(g?.Kind!); var material = k.Text(g?.Material!); var quality = k.Text(g?.Quality!); var aspect = k.It(g?.Aspect); var condition = k.It(g?.Condition ?? 0); var starting = k.It(g?.Starting ?? false);
            return g ?? new Gear { Kind = Known(kind, c.Gear.ContainsKey(kind)), Material = Known(material, c.Materials.ContainsKey(material)), Quality = Known(quality, c.Config.Spec.Items.Quality.ContainsKey(quality)), Aspect = aspect, Condition = condition, Starting = starting };
        });
        return find;
    }

    /// <summary>Time went by outside the game while the player lay fallen. The hour in which they can be brought back is a real one, so it kept running. Nothing else did.</summary>
    public void PassedWhileAway(double seconds) { if (Fallen && !_letGo && seconds > 0) _fallenAt -= seconds; }
}
