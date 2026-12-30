namespace Soulbound.Rules;

/// <summary>The body that tries skills out: an average one in Standard gear, at the stage where somebody has a skill of this tier.</summary>
public sealed record Sparrer(int Level, double Health, double Core, double Will, double Attack, double Armor, double LevelFactor, bool Spirit)
{
    public static Sparrer Of(ContentSet c, string tier, bool spirit = false)
    {
        var spec = c.Config.Spec; var stage = c.Gauntlet.Sparring.StageOfTier[tier]; var level = Formulas.LifeLevelAtStage(spec.Levels, stage); var lf = Formulas.LevelFactor(spec.Levels, level); var form = Formulas.FormMultiplier(spec, stage); var body = spec.StartStats.Average;
        return new(level, (spirit ? spec.StartStats.SpiritResonance : body.Hp) * form * lf, Formulas.CoreAt(spec.Levels, body.Core * form, level), Formulas.MaxWill(spec.Will, Formulas.ResolveAt(spec.Levels, body.Resolve * form, level)), lf * form,
            c.Config.Assumed.Combat.PlayerBaseArmorByKind[spirit ? "spirit" : "body"] * lf * form, lf, spirit);
    }
}

/// <summary>
/// What skills come to in the same few fights (checks 8 and 10), against what the budget of their tier buys anyone: 1 is as good, 1.2 is a fifth better.
/// </summary>
/// <param name="Damage">How much sooner one foe falls, <paramref name="Group"/> how much sooner three do, <paramref name="Endurance"/> how much more harm its user can take meanwhile.</param>
/// <param name="Held">The share of its blows that one foe never gets to strike.</param>
/// <param name="AloneSeconds">How long it stands alone against one, with nothing to guard it but these skills.</param>
public sealed record Measured(string Tier, double Damage, double Group, double Endurance, double Held, double AloneSeconds)
{
    public double Most => Math.Max(Damage, Math.Max(Group, Endurance));
    public string MostIn => Most == Damage ? "damage" : Most == Endurance ? "endurance" : "group";
}

/// <summary>
/// Fights without dice and without a player: the same skills always come to the same result. They use the rules of real fights for damage, status effects, reactions, caps and prices.
/// Whoever fights knows all that is going on and plays well, so what comes out is close to the most that skills can do. It doesn't move, dodge or block by choice.
/// </summary>
public static class Sparring
{
    private const double Step = 0.25;
    private enum Plays { Damage, Buffs, Lives, Holds }
    private enum Bouts { Dummies, Alone, Endures, Held }

    /// <summary>Tries these skills together. Which of them a life can hold at once is up to the caller: <see cref="Interactions.Together"/>.</summary>
    public static Measured Of(ContentSet c, IReadOnlyList<SkillTraits> kit, bool spirit = false)
    {
        var rules = c.Gauntlet.Sparring; var tier = kit.MaxBy(t => rules.StageOfTier[t.Tier])!.Tier; spirit |= Interactions.OnSpirit(c, kit);
        string[] pays = spirit ? ["resonance"] : [.. kit.SelectMany(t => t.Moves).Select(m => m.Pays).OfType<string>().Distinct().Order(StringComparer.Ordinal)]; if (pays.Length == 0) pays = ["motes", "will"];
        var area = kit.Any(t => t.Moves.Any(m => m.Everyone || m.Jumps > 0)); var usual = Usual(c, tier, pays); var known = Known(c, tier, pays, spirit);
        var body = Sparrer.Of(c, tier, spirit); SkillTraits[] all = [.. usual, .. kit];
        // Nobody has to use a skill, so one more never makes anyone weaker: the best of all ways to fight counts, and so does the one without it.
        double Deals(int count) { var (even, elite) = Dealt(c, body, all, count, Plays.Damage, Plays.Buffs); var by = count > 1 ? known.Group : known.One; return Math.Max(1, (even / by.Even + elite / by.Elite) / 2); }
        var saves = kit.Any(t => t.Moves.Any(m => m.Shields > 0 || m.Heals > 0 || m.MotesStop > 0 || m.WardHits > 0 || m.AwaySeconds > 0 || m.StaggerSeconds > 0 || m.While.Any(p => p.Stat == "takes_less") || m.Statuses.Any(x => c.Config.Spec.Status.Effects.GetValueOrDefault(x.Status)?.Control == true))); var damage = Deals(1); var alone = new[] { Plays.Lives, Plays.Buffs }.Max(p => new Bout(c, body, [.. Bare(usual), .. kit], "calamity", 1, p, Bouts.Alone, rules.LongestSeconds).Seconds);
        var held = kit.Any(t => t.Is(Families.Control)) ? new Bout(c, body, kit, "common", 1, Plays.Holds, Bouts.Held, rules.HoldSeconds).Held : 0;
        return new(tier, damage, area ? Deals(3) : damage, Math.Max(1, Withstands(c, body, saves ? all : [.. Bare(usual), .. kit], Plays.Lives, Plays.Buffs) / (saves ? known.Shielded : known.Bare)), held, alone);
    }

    /// <summary>What foes that never fall took by the time at which an even one and an Elite are meant to.</summary>
    private static (double Even, double Elite) Dealt(ContentSet c, Sparrer body, SkillTraits[] kit, int count, params Plays[] plays)
    {
        double By(string target) => plays.Max(p => new Bout(c, body, kit, "common", count, p, Bouts.Dummies, Target(c, target)).Dealt);
        return (By("even"), By("elite"));
    }
    private static double Target(ContentSet c, string foe) => c.Config.Spec.Combat.TtkTargetsSeconds[foe].Average();

    /// <summary>All the harm that the fighter can take in the time in which an Elite is meant to fall, before anything lessens it.</summary>
    private static double Withstands(ContentSet c, Sparrer body, SkillTraits[] kit, params Plays[] plays) => plays.Max(p => new Bout(c, body, kit, "calamity", 1, p, Bouts.Endures, Target(c, "elite")).Withstood);

    private sealed record Reference((double Even, double Elite) One, (double Even, double Elite) Group, double Shielded, double Bare);
    /// <summary>Without the plain shield: who brings nothing that guards by being used is measured against somebody who has none either.</summary>
    private static SkillTraits[] Bare(SkillTraits[] usual) => [.. usual.Select(t => t with { Moves = [.. t.Moves.Where(m => m.Shields <= 0)] })];
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ContentSet, System.Collections.Concurrent.ConcurrentDictionary<string, Reference>> Kept = [];

    /// <summary>How the same body does with nothing but what its tier's budget buys: a plain hit and a plain shield.</summary>
    private static Reference Known(ContentSet c, string tier, string[] pays, bool spirit) => Kept.GetOrCreateValue(c).GetOrAdd($"{tier}:{string.Join("+", pays)}:{spirit}", _ =>
    {
        var usual = Usual(c, tier, pays); var body = Sparrer.Of(c, tier, spirit);
        return new(Dealt(c, body, usual, 1, Plays.Damage), Dealt(c, body, usual, 3, Plays.Damage), Withstands(c, body, usual, Plays.Lives), Withstands(c, body, Bare(usual), Plays.Lives));
    });

    private static SkillTraits[] Usual(ContentSet c, string tier, string[] pays)
    {
        var power = c.Config.Spec.PowerBudgets.ForTier(tier); if (power <= 0) return []; var beat = c.Config.Assumed.Combat.PlayerAttackIntervalSeconds;
        return [.. pays.Select(p =>
        {
            var hit = new TraitMove(p, PriceOf(c, p, power), beat) { Power = power, AtOnce = power };
            return new SkillTraits($"plain_{p}", "skill", tier, "none", [], [], Buckets.Skill) { Moves = [hit, hit with { AtOnce = power * c.RaceSkills.AreaShare, Everyone = true }, hit with { AtOnce = 0, Shields = power }] };
        })];
    }

    /// <summary>The least that so much power costs: a technique's price, or the smallest weave of one aspect that still holds together.</summary>
    private static double PriceOf(ContentSet c, string pays, double power)
    {
        if (pays == "will") return Formulas.WillCost(c.Config.Spec.Will, power); var range = c.Config.Spec.Mana.WeaveCostMotes; var weave = Math.Clamp(Math.Ceiling(power / c.Magic.Stability.HotAbove) + 1, range[0], range[1]);
        return pays == "motes" ? weave : Math.Min(weave * c.Gauntlet.Proposals.AstralCostTimes, Formulas.MoteCost(c.Config.Spec, c.Config.Assumed, power));
    }

    /// <summary>One fight, a quarter of a second at a time.</summary>
    private sealed class Bout
    {
        private sealed class Target(Foe foe) { public readonly Foe Foe = foe; public readonly Ailing Ails = new(); public readonly Marks Marks = new(); public double Next, Tick; }
        private sealed class Ready(TraitMove move, SkillTraits of) { public readonly TraitMove Move = move; public readonly SkillTraits Of = of; public double At, Until; }

        private readonly ContentSet _c; private readonly Sparrer _me; private readonly Plays _plays; private readonly List<Target> _foes = []; private readonly List<Ready> _moves; private readonly (PassivePart Part, string Bucket)[] _parts; private readonly double[] _partAt;
        private readonly Bouts _kind; private readonly double _limit, _beat, _through, _gap, _part;
        private double _now, _next, _hp, _most, _motes, _core, _will, _shield, _shieldUntil, _awayUntil, _shares, _hpPerMote, _motesUntil, _mends, _mendsUntil, _blows, _soaked, _harm, _reached; private double _ward, _struck; private bool _saved;
        /// <summary>What the cast that lands now may still give back to its caster: a spirit gets only a share of what it paid.</summary>
        private double _back = double.PositiveInfinity;
        private readonly Dictionary<string, double> _turned = [];

        /// <summary>How long the fighter stood.</summary>
        public double Seconds { get; private set; }
        public double Held { get; }
        public double Dealt { get; private set; }
        /// <summary>Its health and all that healed or shielded it, over the share of the harm that reached it.</summary>
        public double Withstood => (_most + _soaked) * _harm / Math.Max(_reached, _harm * 0.01);

        public Bout(ContentSet c, Sparrer me, IReadOnlyList<SkillTraits> kit, string foe, int count, Plays plays, Bouts kind, double limit)
        {
            _c = c; _me = me; _plays = plays; _kind = kind; _limit = limit; _beat = c.Config.Assumed.Combat.PlayerAttackIntervalSeconds;
            // Alone against a Calamity, its blows come in many small parts, so that one blow more or less doesn't decide what a skill is worth.
            _gap = c.Config.Assumed.Combat.CreatureAttackIntervalSeconds; _part = kind is Bouts.Alone or Bouts.Endures ? Step / _gap : 1;
            _moves = [.. kit.SelectMany(t => t.Moves.Select(m => new Ready(m, t)))]; _parts = [.. kit.SelectMany(t => t.Parts.Select(p => (p, t.Bucket)))]; _partAt = new double[_parts.Length];
            _most = me.Health * (1 + More("health")); _hp = _most; _core = me.Core * (1 + More("core")); _motes = _core; _through = 1 - Formulas.Mitigation(c.Config.Spec.Combat, me.Armor * (1 + More("armor")), me.LevelFactor);
            for (var i = 0; i < count; i++) _foes.Add(new(Combat.MakeFoe(c, new CreatureDef { Id = foe, Tier = foe }, me.Level)) { Next = _gap * _part });
            Seconds = limit;
            for (_now = 0; _now < _limit; _now += Step)
            {
                Passes(); if (_now >= _next) Act();
                foreach (var f in _foes) { _harm += Harm(f) * _part * Step / (_gap * _part); if (_now >= f.Next) Strikes(f); } if (_hp <= 0) { Seconds = Math.Max(Step, _now); break; }
            }
            var all = Math.Ceiling(Seconds / _gap) - 1; Held = all > 0 ? Math.Max(0, 1 - _blows / all) : 0;
        }

        // ---- bonuses ------------------------------------------------------------------------------------------------

        /// <summary>Everything that raises one thing now. Bonuses of one bucket add up, of a race's own the best counts, and the buckets multiply.</summary>
        private double More(string stat, bool less = false)
        {
            var share = _most > 0 ? _hp / _most : 1; Span<double> sums = stackalloc double[6];
            void Add(Span<double> into, PassivePart p, string bucket)
            {
                if (p.Does != "bonus" || p.Stat != stat || p.Below > 0 && share >= p.Below || p.Against is not null && less) return;   // harm of one kind only isn't what these foes do; a foe it is good against is
                var x = p.Amount * (p.Rises ? Math.Clamp(1 - share / p.Below, 0, 1) : 1); var i = Array.IndexOf(Buckets.All, bucket); into[i] = bucket == Buckets.Race ? Math.Max(into[i], x) : into[i] + x;
            }
            foreach (var (p, bucket) in _parts) Add(sums, p, bucket);
            if (_moves is not null) foreach (var m in _moves) if (_now < m.Until) foreach (var p in m.Move.While) Add(sums, p, m.Of.Bucket);
            var all = 1.0; foreach (var x in sums) all *= less ? 1 - Math.Min(1, x) : 1 + x; return less ? 1 - all : all - 1;
        }
        private GeneralCaps Caps => _c.GeneralSkills.Caps;
        private double Price(TraitMove m) { var flat = m.Pays is "motes" or "resonance" ? _parts.Select(p => p.Part.Flat).DefaultIfEmpty(0).Max() : 0; return m.Cost <= 0 ? 0 : Caps.Price(Math.Max(Math.Min(1, m.Cost), m.Cost - flat), 1 - More("cost", true)); }

        // ---- time passes ----------------------------------------------------------------------------------------------

        private void Passes()
        {
            var spec = _c.Config.Spec; _motes = Math.Min(_core, _motes + spec.Mana.FlowMotesPerSecond * (1 + More("motes")) * Step); if (_now >= _shieldUntil) _shield = 0;
            for (var i = 0; i < _parts.Length; i++)
            {
                var p = _parts[i].Part; if (p.Does == "mend") Heal(p.Amount * _most * Step, false);
                if (p.Does == "aura") foreach (var f in _foes) Hurt(f, p.Amount * Step, 0, null, true, false);
            }
            if (_now < _mendsUntil) Heal(_mends * Step, false);
            foreach (var f in _foes) if (_now >= f.Tick) { f.Tick += 1; Suffers(f); }
        }

        /// <summary>What runs on a foe hurts it once a second, and ends.</summary>
        private void Suffers(Target f)
        {
            foreach (var (id, a) in f.Ails.Running.ToList()) if (_c.Config.Spec.Status.Effects[id].Harms && _now >= a.Next) { a.Next += 1; Hurt(f, a.Power * a.Stacks, 0, null, true, false); if (--a.Left <= 0) f.Ails.Running.Remove(id); }
            f.Ails.Fade(_c.Config.Spec.Status, _now);
        }

        // ---- the fighter ------------------------------------------------------------------------------------------------

        private void Act()
        {
            var move = Choose(); var haste = 1 + More("haste"); _next = Math.Max(_next, _now - Step) + (move?.Move.Seconds ?? _beat) / haste;   // what a blow is quicker than a whole step is kept for the next one
            if (move is null) { Hit(_foes[0], _c.Config.Assumed.Combat.BasicAttackPower, 0, null, 0); Fires("hit", _foes[0]); return; }
            var m = move.Move; if (m.Pays == "resonance") _back = Price(m) * _c.RaceSkills.Spirit.CastGivesBack; Pay(m); move.At = _now + Caps.Rests(m.WaitSeconds, 1 - More("cooldown", true)); if (m.LastsSeconds > 0) move.Until = _now + Math.Max(m.LastsSeconds, m.Seconds);
            if (m.AwaySeconds > 0) _awayUntil = _now + m.AwaySeconds;
            if (m.HealsOver > 0) { var all = Math.Min(_back, Worth(m)); _back -= all; (_mends, _mendsUntil) = (all / m.HealsOver, _now + m.HealsOver); } else if (m.Heals > 0) Mends(Worth(m));
            if (m.Shields > 0) { _shield = Math.Max(_shield, m.Shields * _c.Config.Spec.Status.ShieldPerPower * _me.Attack); _shieldUntil = _now + _c.Config.Spec.Status.ShieldSeconds; }
            if (m.WardHits > 0) _ward = m.WardHits; if (m.MotesStop > 0) (_shares, _hpPerMote, _motesUntil) = (m.MotesStop, m.HealthPerMote, _now + m.LastsSeconds);
            if (m.Hurts || m.StaggerSeconds > 0)
            {
                for (var i = 0; i < _foes.Count; i++)
                {
                    if (i == 0 || m.Everyone) Hit(_foes[i], m.AtOnce, m.IgnoresArmor, m, m.Drains);
                    else if (i <= m.Jumps) Hurt(_foes[i], m.AtOnce * m.JumpShare, m.IgnoresArmor, null, true, true);
                }
                _back = double.PositiveInfinity; Fires("hit", _foes[0]);
            }
            _back = double.PositiveInfinity; if (m.Pays is "motes" or "resonance") Fires("cast", _foes[0]);
        }

        private double Worth(TraitMove m) => m.Heals * _c.Config.Spec.Healing.PerPower * _me.Attack * (1 + More("healing"));

        private Ready? Choose()
        {
            Ready? best = null; var most = _c.Config.Assumed.Combat.BasicAttackPower / _beat; var count = _foes.Count;
            foreach (var r in _moves)
            {
                var m = r.Move; if (_now < r.At || !Affords(m)) continue;
                if (_plays is Plays.Lives && (m.Shields > 0 && _shield <= 0 || m.MotesStop > 0 && _now >= _motesUntil || m.WardHits > 0 && _ward == 0 || m.Heals > 0 && m.Pays != "resonance" && _most - _hp >= Math.Min(_most / 2, Worth(m)) && _now >= _mendsUntil || m.AwaySeconds > 0)) return r;
                if (_plays is Plays.Lives or Plays.Buffs && m.While.Count > 0 && _now >= r.Until) return r;
                if (_plays is Plays.Holds or Plays.Lives && Holds(m)) return r;
                if (m.AwaySeconds > 0 || !m.Hurts) continue;
                var worth = (m.AtOnce * (1 + m.IgnoresArmor * 0.1) + m.Statuses.Sum(s => s.Power)) * (m.Everyone ? count : 1 + Math.Min(m.Jumps, count - 1) * m.JumpShare) / m.Seconds; if (worth > most) { most = worth; best = r; }
            }
            return best;
        }

        /// <summary>Whether it would keep a foe from striking that strikes now.</summary>
        private bool Holds(TraitMove m)
        {
            var f = _foes[0]; if (f.Next > _now + _beat) return false; var s = _c.Config.Spec.Status;
            return (f.Ails.Controls < s.ControlShares.Length || _now >= f.Ails.ControlEnds + s.ControlClearsSeconds)
                && (m.StaggerSeconds > 0 || m.Statuses.Any(x => s.Effects[x.Status] is { Helpless: true } e && !e.NotOn.Contains(f.Foe.Def.Tier)));
        }

        private bool Affords(TraitMove m)
        {
            var price = Price(m); if (Pool(m.Pays) >= price && (m.Pays != "resonance" || _hp - price > _most * 0.2)) return true;
            return m.Pays is { } to && Turns(to) is { } p && Pool(p.From!) - (price - Pool(to)) / Full(to) / p.Amount * Full(p.From!) > Full(p.From!) * 0.35;
        }
        private PassivePart? Turns(string to) => _parts.Select(p => p.Part).FirstOrDefault(p => p.Does == "convert" && p.To == to && p.Amount > 0 && _now >= _turned.GetValueOrDefault(p.From!, double.NegativeInfinity) + _c.Gauntlet.ConvertBackSeconds);
        private void Pay(TraitMove m)
        {
            if (m.Pays is not { } pool) return; var price = Price(m); var missing = price - Pool(pool);
            if (missing > 0 && Turns(pool) is { } p) { Take(p.From!, missing / Full(pool) / p.Amount * Full(p.From!)); Take(pool, -missing); _turned[pool] = _now; }
            Take(pool, price);
        }
        private double Pool(string? pool) => pool switch { "motes" => _motes, "will" => _will, "health" or "resonance" => _hp, _ => double.PositiveInfinity };
        private double Full(string pool) => pool switch { "motes" => _core, "will" => _me.Will, _ => _most };
        private void Take(string pool, double much) { if (pool == "motes") _motes -= much; else if (pool == "will") _will -= much; else _hp -= much; }

        /// <summary>A blow or a spell of its own reaches a foe.</summary>
        private void Hit(Target f, double power, double ignores, TraitMove? m, double drains)
        {
            Hurt(f, power, ignores, m?.Mark is { } aspect ? (aspect, m.Power) : null, false, true, drains); _will = Math.Min(_me.Will, _will + (_me.Spirit ? 0 : _c.Config.Spec.Will.Hit * (1 + More("will")))); if (m is null) return;
            foreach (var s in m.Statuses.Where(s => !_c.Config.Spec.Status.Effects.GetValueOrDefault(s.Status)?.NotOn.Contains(f.Foe.Def.Tier) ?? false)) Ails(f, s.Status, s.Power * (1 + More("damage")), s.Stacks, s.Seconds);
            if (m.StaggerSeconds > 0 && f.Ails.Stagger(_c.Config.Spec.Status, _now, m.StaggerSeconds) is > 0 and var held) f.Next = Math.Max(f.Next, _now + held);
        }

        private void Ails(Target f, string status, double power, int stacks = 1, double? seconds = null)
        {
            var s = _c.Config.Spec.Status; if (!s.Effects.TryGetValue(status, out var e)) return; var had = f.Ails.Has(status);
            if (f.Ails.Begin(s, status, _now, power, stacks, s.ControlOnTier.GetValueOrDefault(f.Foe.Def.Tier, 1), length: seconds) > 0 && !had && e.Harms) f.Ails.Running[status].Next = _now + 1;
        }

        /// <param name="triggered">Something else did it, so it sets nothing off.</param>
        /// <param name="direct">A hit, which can be a critical one, and wakes a sleeper. Damage over time does only the second.</param>
        private void Hurt(Target f, double power, double ignores, (string Aspect, double Power)? mark, bool triggered, bool direct, double drains = 0)
        {
            var spec = _c.Config.Spec; var critical = direct ? 1 + (Math.Min(Caps.CriticalChance, spec.Critical.Chance + More("critical")) * (spec.Critical.Multiplier - 1)) : 1 + spec.Critical.Chance * (spec.Critical.Multiplier - 1);
            var bonus = direct || triggered ? 1 + More("damage") : 1; var damage = Formulas.Damage(spec.Combat, power * bonus * critical, _me.Attack, Formulas.Mitigation(spec.Combat, f.Foe.Armor * (1 - ignores), f.Foe.Lf));
            Dealt += damage; if (damage > 0) foreach (var id in f.Ails.Running.Keys.Where(id => spec.Status.Effects[id].EndsWhenHurt).ToList()) f.Ails.Running.Remove(id);
            if (!triggered) Mends(damage * Math.Min(Caps.OwnDamageHeals, drains + More("leech")));
            if (mark is { } by && f.Marks.Hit(_c, f.Ails, by.Aspect, by.Power, _now, triggered) is { } reaction) { if (reaction.Damage > 0) Hurt(f, reaction.Damage, 0, null, true, true); f.Marks.Suffer(_c, f.Ails, reaction, _now, lasts: spec.Status.ControlOnTier.GetValueOrDefault(f.Foe.Def.Tier, 1), tier: f.Foe.Def.Tier); }
        }

        private void Mends(double health) { var before = _hp; Heal(Math.Min(_back, health), false); _back -= _hp - before; }
        private void Heal(double health, bool share) { var before = _hp; _hp = Math.Min(_most, _hp + (share ? health * _most : health)); _soaked += _hp - before; }

        /// <summary>What sets off by itself. None of it sets off anything else, none does so oftener than its gap allows, and none that its user's own hit or spell sets off gives anything back that skills are paid with.</summary>
        private void Fires(string cause, Target? at)
        {
            for (var i = 0; i < _parts.Length; i++)
            {
                var p = _parts[i].Part; if (p.Does != "trigger" || p.On != cause || _now < _partAt[i] || p.Below > 0 && _hp >= p.Below * _most) continue;
                _partAt[i] = p.OnceAFight ? double.PositiveInfinity : _now + Math.Max(_c.Gauntlet.Triggers.LeastGapSeconds, p.GapSeconds);
                switch (p.Gives)
                {
                    case "damage": if (at is not null && p.Status is null) Hurt(at, p.Amount, 0, null, true, true); else if (at is not null) Ails(at, p.Status!, p.Amount); break;
                    case "status": if (at is not null) Ails(at, p.Status!, 0); break;
                    case "heal": Heal(p.Amount * _c.Config.Spec.Healing.PerPower * _me.Attack, false); break;
                    case "shield": _shield = Math.Max(_shield, p.Amount * _c.Config.Spec.Status.ShieldPerPower * _me.Attack); _shieldUntil = _now + _c.Config.Spec.Status.ShieldSeconds; break;
                    case "health": Heal(p.Amount, true); break;
                    case "will" when cause is not ("hit" or "cast"): _will = Math.Min(_me.Will, _will + p.Amount); break;
                    case "motes" when cause is not ("hit" or "cast"): _motes = Math.Min(_core, _motes + p.Amount); break;
                }
            }
        }

        // ---- a foe ------------------------------------------------------------------------------------------------------

        /// <summary>What one whole blow of a foe would do to a body without armor.</summary>
        private double Harm(Target f) => Formulas.Damage(_c.Config.Spec.Combat, _c.Config.Assumed.Combat.CreatureTiers[f.Foe.Def.Tier].Power, f.Foe.Lf, 0);

        private void Strikes(Target f)
        {
            var s = _c.Config.Spec.Status; if (f.Ails.HelplessFor(s, _now) is > 0 and var wait) { f.Next = _now + wait; return; }
            f.Next = Math.Max(f.Next, _now - Step) + _gap * _part / f.Ails.Acts(s); _blows++; if (_now < _awayUntil) return; if (_ward > 0) { _ward -= _part; return; }
            var spec = _c.Config.Spec; var avoided = Caps.Avoid(More("avoid", true), f.Ails.Misses(s));
            var through = Math.Max(1 - spec.Combat.MitigationCap, _through * (1 - More("takes_less", true))); var damage = Harm(f) * _part * f.Ails.Deals(s) * (1 - avoided) * through; var whole = damage;
            _reached += damage; if (_kind is Bouts.Dummies or Bouts.Held) damage = 0;   // these fights only ask what the fighter does, but being struck fills the Will and sets things off all the same
            if (_now < _motesUntil) { var each = _hpPerMote * _most; var stops = Math.Min(damage * _shares, _motes * each); _motes -= stops / each; damage -= stops; _soaked += stops; }
            var shielded = Math.Min(_shield, damage); _shield -= shielded; damage -= shielded; _soaked += shielded; _hp -= damage;
            if (!_me.Spirit) _will = Math.Min(_me.Will, _will + Formulas.WillFromDamage(spec.Will, _kind is Bouts.Alone or Bouts.Endures ? damage : whole, _most, Math.Max(0, _hp) / _most));
            // One death save in a fight, whoever has how many. That rule is what keeps them in check, so they don't count as endurance.
            if (_hp <= 0 && _kind == Bouts.Alone && !_saved && _parts.Select(p => p.Part).Where(p => p.Does == "save").MaxBy(p => p.Amount) is { } save) { _saved = true; _hp = Math.Max(1, save.Amount * _most); }
            if (_hp <= 0) { if (_kind != Bouts.Endures) return; _hp = 1; }   // there it only counts what it can take, so it stays on its feet
            foreach (var back in _parts.Select(p => p.Part).Where(p => p.Gives == "reflect").Take(1)) Hurt(f, whole * back.Amount / spec.Combat.DamagePowerMultiplier / _me.Attack, 0, null, true, false);
            Fires("hurt", f); Fires("low_health", f); if ((_struck += _part * _c.Config.Assumed.Combat.BlockChance) >= 1) { _struck = 0; Fires("block", f); }
        }
    }
}
