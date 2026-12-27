using Soulbound.Rules;

namespace Soulbound.StatsTest;

/// <summary>Players who only change each other's stats: no movement, network, saving or graphics. Everyone acts once a second, spread evenly over the server's updates.</summary>
public sealed class Crowd
{
    /// <summary>From the server load test plan (assumptions for the test, not spec rules).</summary>
    public const int UpdatesPerSecond = 20, TargetsPerAction = 5;
    private const double ActionPower = 6;   // a Basic skill, such as Ember Touch

    private sealed class Player { public required LifeState Life { get; set; } public double Will { get; set; } }

    private readonly ContentSet _c;
    private readonly Random _rng;
    private readonly Player[] _players;
    private readonly CreatureDef[] _creatures;
    private readonly RegionDef[] _regions;
    private int _update;

    public long Actions { get; private set; }
    public long StatChanges { get; private set; }
    public long Unlocks { get; private set; }

    public Crowd(ContentSet c, int players, int seed)
    {
        _c = c; _rng = new Random(seed);
        _creatures = c.SimulatedCreatures.ToArray(); _regions = c.Regions.Values.ToArray();
        var races = c.Races.Values.ToArray();
        _players = Enumerable.Range(0, players).Select(_ => new Player { Life = LifeEngine.Create(c, races[_rng.Next(races.Length)], 0) }).ToArray();
        foreach (var p in _players) LifeEngine.GainXp(p.Life, _rng.NextDouble() * 3000);   // a mix of levels
    }

    public void Update()
    {
        for (var i = _update % UpdatesPerSecond; i < _players.Length; i += UpdatesPerSecond) Act(_players[i]);
        _update++;
    }

    private void Act(Player me)
    {
        var l = me.Life; var spec = _c.Config.Spec;
        LifeEngine.Advance(l, 1 / 60.0, playing: true);
        var mine = LifeEngine.Derive(l);
        var foe = _creatures[_rng.Next(_creatures.Length)]; var region = _regions[_rng.Next(_regions.Length)];

        for (var hit = 0; hit < TargetsPerAction; hit++)
        {
            var target = _players[_rng.Next(_players.Length)]; var t = target.Life; var theirs = LifeEngine.Derive(t);
            var damage = Formulas.Damage(spec.Combat, ActionPower, mine.LevelFactor, Formulas.Mitigation(spec.Combat, theirs.Armor, theirs.LevelFactor));
            t.Hp -= damage; t.Bump(Counters.DamageTaken, damage);
            target.Will = Math.Min(MaxWill(theirs), target.Will + damage / theirs.MaxHp / 0.05 * spec.Will.DamagePerFivePercentMaxHp);
            me.Will = Math.Min(MaxWill(mine), me.Will + spec.Will.Hit);
            StatChanges += 3;
            if (t.Hp > 0) continue;
            t.Hp = theirs.MaxHp; target.Will = 0;   // back on their feet at once, so the crowd stays the same size
            l.Bump(Counters.Kills); l.AddDistinct("species", foe.Id);
        }

        // What the action teaches: affinity, XP, mastery, skills and evolution. The creature only lends its tags, for variety.
        string[] tags = ["combat", _rng.Next(2) == 0 ? "magic" : "melee", .. foe.Tags];
        var ev = LifeEngine.AddEvent(l, tags, spec.Affinity.Base["hit"], 1, Formulas.Context("hit", foe.Id, region.Id), spec.Affinity.Outcome.Success, 1);
        LifeEngine.GainXp(l, ev.Xp);
        l.Bump(_rng.Next(2) == 0 ? Counters.RangedHits : Counters.BlocksMade);
        foreach (var skill in l.Skills.Keys) { LifeEngine.Practice(l, skill, _c.Config.Assumed.SkillEffects.MasteryPointsPerUse); break; }
        Unlocks += LifeEngine.CheckUnlocks(l).Count;
        if (LifeEngine.AtGate(l)) LifeEngine.Evolve(l);
        Actions++;
    }

    private double MaxWill(Stats s) => s.Resolve * _c.Config.Spec.Will.MeterAtResolve100 / 100;

    /// <summary>A fingerprint of every player's stats. The same seed must always end with the same one.</summary>
    public string Fingerprint()
    {
        var hash = 14695981039346656037UL;
        void Mix(ulong v) { hash ^= v; hash *= 1099511628211UL; }
        void MixNumber(double v) => Mix((ulong)BitConverter.DoubleToInt64Bits(v));
        void MixText(string s) { foreach (var ch in s) Mix(ch); }
        foreach (var p in _players)
        {
            var l = p.Life;
            MixNumber(l.Hp); MixNumber(p.Will); MixNumber(l.XpEarned); Mix((ulong)l.LifeLevel); MixText(l.FormId);
            foreach (var (tag, v) in l.Current) { MixText(tag); MixNumber(v); }
            foreach (var (tag, v) in l.Lifetime) { MixText(tag); MixNumber(v); }
            foreach (var (name, v) in l.Counters) { MixText(name); MixNumber(v); }
            foreach (var (id, s) in l.Skills) { MixText(id); MixNumber(s.Points); }
        }
        return hash.ToString("x16");
    }
}
