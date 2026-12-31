using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The second twenty: being hard to find, gear of one's own make, pools, sickness that spreads, and spells that go back.</summary>
public partial class LiveRaceTests
{
    /// <summary>Creatures on a line, and the player too.</summary>
    private sealed class Line : Dictionary<Foe, double>, IWhereabouts
    {
        public double Player { get; set; }
        public (double X, double Y, double Z) Me => (Player, 0, 0);
        public (double X, double Y, double Z) At(Foe foe) => (this.GetValueOrDefault(foe), 0, 0);
        public IEnumerable<Foe> Near((double X, double Y, double Z) place, double meters) => this.Where(p => Math.Abs(p.Value - place.X) <= meters).OrderBy(p => Math.Abs(p.Value - place.X)).Select(p => p.Key);
    }
    private static LiveCombat Owns(string race, string? form = null, string[]? skills = null, int seed = 3) { var f = Start(race, form, skills, seed); f.Life.Belongings = new Belongings(); return f; }
    private static LiveCombat With(string race, params string[] forms) { var f = Start(race); f.Life.FormsTaken.AddRange(forms); f.Ground = new Line(); Heal(f); return f; }
    private static Foe Stand(LiveCombat f, double at, string id = "dire_boar") { var foe = Endless(id); ((Line)f.Ground!)[foe] = at; return foe; }
    /// <summary>One blow away from its end.</summary>
    private static void Kill(LiveCombat f, Foe foe) { foe.Hp = 1; while (f.StartSwing() is null) f.Advance(0.05); f.SwingLands(foe); Assert.False(foe.Alive); }
    private static LiveCombat Again(LiveCombat f) { var back = new LiveCombat(Content, f.Life, f.Region, new Random(1)) { Ground = f.Ground }; Keeper.Load(Content, Keeper.Save(Content, SavedGame.PlayFormat, f.Keep), SavedGame.PlayFormat, back.Keep); return back; }

    // ---- Human and Elf -----------------------------------------------------------------------------------

    [Fact]
    public void OnlyHumansTrainMagicAndWillTogetherForNothing()
    {
        bool Divided(string race) { var f = Start(race); foreach (var id in Content.Skills.Values.Where(s => s.System is "magic" or "will").Select(s => s.Id)) f.Life.Skills[id] = new SkillState { Id = id, Points = 4000, Level = 5 }; return new WillArts(f.Life, new SkillGrowth(f.Life, f.Life.Growth), f.Life.Will).Divided; }
        Assert.False(Divided("human")); Assert.False(Start("human").Life.Powers.Race.Divided); Assert.True(Start("elf").Life.Powers.Race.Divided);
    }

    [Fact]
    public void TheBeastsOfAForestLeaveAWoodElfAloneUntilOneIsStruck()
    {
        var f = Start("elf", "wood_elf", land: "verdant_deep"); var wolf = Endless("forest_wolf"); Assert.True(f.LeavesAlone(wolf)); Assert.False(f.LeavesAlone(Endless("goblin_raider"))); Assert.False(f.LeavesAlone(Endless("roc")));
        Assert.False(f.LeavesAlone(new Foe { Def = wolf.Def, Level = 1, Lf = 1, Hp = 9, MaxHp = 9, Raids = true })); Assert.False(Start("elf", "wood_elf").LeavesAlone(wolf)); Assert.False(Start("elf", land: "verdant_deep").LeavesAlone(wolf));
        Land(f, wolf); Assert.False(f.LeavesAlone(wolf)); var other = Endless("forest_wolf"); Assert.True(f.LeavesAlone(other)); f.Engage(other); Assert.False(f.LeavesAlone(other));
    }

    [Fact]
    public void WhoIsHardToSeeAndToHearIsNoticedLater()
    {
        double Notice(string? form, Approach how) => Stealth.NoticeMeters(Start("elf", form).Life, 20, how); var (night, day) = (new Approach(false, 0, true), new Approach(false, 0, false));
        Assert.Equal((16, 20, 20), (Notice("dark_elf", night), Notice("dark_elf", day), Notice(null, night)));
        Approach behind = new(true, 180, false), aside = new(true, 90, false); Assert.Equal(0, Notice("nightblade", behind)); Assert.True(Notice(null, behind) > 0); Assert.Equal(Notice(null, aside), Notice("nightblade", aside)); Assert.Equal(20, Notice("nightblade", behind with { Sneaking = false }));
    }

    [Fact]
    public void NobodyFollowsWhoLeavesNoTrail()
    {
        var plain = Start("elf"); var ranger = Start("elf", "ranger"); var boar = Endless(); Assert.Equal((1, 1, 0.5, 0.5), (plain.HuntedFor, Start("human", land: "verdant_deep").HuntedFor, Start("elf", land: "verdant_deep").HuntedFor, ranger.HuntedFor));
        Assert.Equal((null, 2, null), (plain.LosesTrackAfter(boar), ranger.LosesTrackAfter(boar), ranger.LosesTrackAfter(Endless("goblin_raider"))));
    }

    [Fact]
    public void ElvenArchersAimOnTheRunAndAroundTheirFoe()
    {
        Assert.Equal((0, 15), (Start("elf").ShotCurves, Start("elf", "gale_archer").ShotCurves)); var aims = Content.GeneralSkills.ById.Values.First(s => s.Aims is not null).Id;
        int Criticals(string? form, params string[] skills)
        {
            var life = LifeEngine.Create(Content, Content.Races["elf"], 0); life.Belongings = new Belongings(); if (form is not null) life.FormsTaken.Add(form); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id }; life.Belongings!.Main = new Gear { Kind = "bow", Material = "oak", Quality = "standard", Condition = 1 };
            var f = new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(3), new SavedLuck(5)); var foe = Endless(); var n = 0;
            for (var i = 0; i < 600; i++) { Heal(f); life.Belongings.Main.Condition = 1; f.Walked(1, 0.05); if (f.StartSwing() is not { } shot) { f.Advance(0.05); i--; continue; } f.ArrowLands(shot, foe); if (f.CriticalBlow) n++; f.Advance(0.05); }
            return n;
        }
        var usual = Criticals(null, aims); Assert.Equal(usual, Criticals("windrunner")); Assert.InRange(Criticals("windrunner", aims) - usual, 80, 160);
    }

    [Fact]
    public void AnElegantWeaveHoldsBetter()
    {
        double Holds(string? form) { var f = Owns("elf", form, ["ember_bolt"]); f.Life.Belongings!.Suit = new Gear { Kind = "plate", Material = "iron" }; return f.StabilityOf("ember_bolt"); }
        Assert.InRange(Holds(null), 0.1, 0.94); Assert.Equal(0.05, Holds("spellwright") - Holds(null), 6);
    }

    [Fact]
    public void AShadowDancerFadesOnceAFightAndABlowEndsIt()
    {
        var f = Start("elf", "shadow_dancer"); var told = new List<string>(); f.SkillStirred += told.Add; var foe = Endless(); f.Engage(foe); f.Life.Hp = MaxHp(f) * 0.31; f.Advance(0.05); Assert.True(f.Sees(foe));
        f.Life.Hp = MaxHp(f) * 0.29; f.Advance(0.05); Assert.False(f.Sees(foe)); Assert.True(f.Unseen); Assert.Equal(["fade"], told); foe.NextAttack = 0; Assert.Null(f.FoeStrikes(foe, true)); var back = Again(f); Assert.True(back.Vanished); Wait(back, 4.05); Assert.False(back.Vanished); Wait(f, 3.8); Assert.True(f.Unseen);
        Land(f, foe); Assert.False(f.Unseen); f.Life.Hp = 1; Wait(f, 1); Assert.True(f.Sees(foe)); Assert.Single(told);
        foe.NextAttack = 1e9; Wait(f, 9); Assert.False(f.InFight); f.Engage(foe); f.Life.Hp = 1; f.Advance(0.05); Assert.Equal(2, told.Count);
    }

    [Fact]
    public void AnEscapeCountsWhenEveryFoeLostSightAndNobodyDied()
    {
        double Escapes(bool strikes, bool kills)
        {
            var f = Start("elf", "shadow_dancer"); var (foe, other) = (Endless(), Endless()); f.Engage(foe); f.Engage(other); if (kills) Kill(f, other); f.Life.Hp = MaxHp(f) * 0.2; Wait(f, 4.5); if (strikes) { foe.NextAttack = 0; Assert.NotNull(f.FoeStrikes(foe, false)); }
            foe.NextAttack = other.NextAttack = 1e9; f.Life.Hp = MaxHp(f); Wait(f, 12); Assert.False(f.InFight); return f.Life.Counter(FormDeeds.EscapesUnseen);
        }
        Assert.Equal((1, 0, 0), (Escapes(false, false), Escapes(true, false), Escapes(false, true)));
    }

    // ---- Dwarf ---------------------------------------------------------------------------------------------

    [Fact]
    public void LivingMetalServesWhoForgedIt()
    {
        Gear Sword(Maker by) => new() { Kind = "sword", Material = "iron", By = by }; var f = Start("dwarf", "forge_master"); f.Life.LifeLevel = 20;
        Assert.Equal((1.1, 1.0, 1.0), (Outfit.Better(f.Life, Sword(Maker.Self)), Outfit.Better(f.Life, Sword(Maker.Smith)), Outfit.Better(Start("dwarf").Life, Sword(Maker.Self)))); var broken = Sword(Maker.Self); broken.Condition = 0; Assert.Equal(1, Outfit.Better(f.Life, broken));
        f.Life.LifeLevel = 100; Assert.Equal(1.3, Outfit.Better(f.Life, Sword(Maker.Self)), 9); var gift = Content.Birthrights["living_workshop"]; f.Life.Birthright = new BirthrightState { Id = gift.Id }; Assert.Equal(1.3, Outfit.Better(f.Life, Sword(Maker.Self)), 9);
    }

    [Fact]
    public void ARunelordsWeaponsComeWithARune()
    {
        Gear Makes(string? form, string kind, string quality)
        {
            for (var seed = 0; ; seed++)
            {
                var f = Owns("dwarf", form, ["smithing", "carpentry"], seed); var r = Content.Recipes.Values.First(x => x.Gear?.Kind == kind && Content.Materials[x.Gear.Material].Grade == "fine" && !x.Waits); if (r.Learn is { } lesson) f.Life.AddDistinct(Crafting.Learned, lesson); foreach (var s in (string[])["herbalism", "mining", "fishing", "cooking", "smithing", "alchemy", "tailoring", "carpentry"]) f.Life.Skills[s] = new SkillState { Id = s, Level = 10 };
                foreach (var (id, count) in r.Takes) f.Life.Belongings!.Goods[id] = count; Assert.Equal(WorkUse.Ready, f.StartWork(r.Id)); Finished? made = null; f.Made += m => made = m; f.Advance(r.Minutes * 60 + 1); Assert.NotNull(made); if (made.Quality == quality) return made.Got.Gear.Single(); Assert.True(seed < 3000, $"no {quality} {kind}");
            }
        }
        Assert.Equal(["rune_of_embers"], Makes("runelord", "sword", "fine").In!.Runes); Assert.Equal(["rune_of_dawn"], Makes("runelord", "staff", "fine").In!.Runes); Assert.Null(Makes("runelord", "sword", "standard").In); Assert.Null(Makes(null, "sword", "fine").In); Assert.Null(Makes("runelord", "shield", "fine").In);
    }

    [Fact]
    public void AForgeheartFeelsNoHeatAndAHeartdelverNeedsNoAir()
    {
        var (plain, forge, stone) = (Start("dwarf"), Start("dwarf", "forgeheart"), Start("dwarf", "heartdelver")); foreach (var f in (LiveCombat[])[plain, forge, stone]) f.Engage(Endless());
        Assert.Equal((true, false, true), (plain.Suffer("burn", 1), forge.Suffer("burn", 1), stone.Suffer("burn", 1))); Assert.True(plain.Seared(0.1, ["fire"], false, lava: true) > 0); Assert.Equal(0, forge.Seared(0.1, ["fire"], false, lava: true)); Assert.True(forge.Seared(0.1, ["fire"], false) > 0);
        Assert.Equal((false, true, false), (Hazards.Ignores(plain.Life, "heat"), Hazards.Ignores(forge.Life, "heat"), Hazards.Ignores(forge.Life, "cold"))); Assert.Equal((true, true, false), (Water.Breathes(plain.Life), Water.Breathes(forge.Life), Water.Breathes(stone.Life)));
        Assert.Equal((Config.Spec.Moving.Swimming.BottomSpeed, 1.0, 1.0), (Water.Speed(plain.Life, false), Water.Speed(forge.Life, false), Water.Speed(stone.Life, true)));
    }

    // ---- Slime ------------------------------------------------------------------------------------------------

    [Fact]
    public void AcidPoisonsWhoeverStandsInItForAsLongAsTheyDo()
    {
        var f = With("slime", "venom_slime"); var line = (Line)f.Ground!; var (foe, idle) = (Stand(f, 0.5), Stand(f, 0.6)); Wait(f, 1); Assert.Empty(f.Patches); f.Engage(foe); foe.NextAttack = 1e9; double all = 0; f.Harmed += (who, what, d) => { Assert.Same(foe, who); Assert.Equal("poison", what); all += d; };
        Wait(f, 6.4); var three = all; Assert.True(three > 0); Assert.DoesNotContain(idle, f.Foes); Assert.Equal(1, f.Life.Counter(FormDeeds.FoesInfected)); Assert.Single(f.Patches); Assert.True(f.IsPool(f.Patches[0])); Assert.False(f.IsTrail(f.Patches[0]));
        // Steps lay more pools, which don't add up. The first are gone after four seconds.
        all = 0; for (var i = 1; i <= 8; i++) { line.Player = 0.4 + i % 4 * 0.4; Wait(f, 0.8); } Assert.InRange(all / three, 0.7, 1.4); Assert.True(f.Patches.Count > 1); var back = Again(f); Assert.Equal(f.Patches.Count, back.Patches.Count); Assert.True(back.IsPool(back.Patches[0]));
        line[foe] = 30; Wait(f, 1.1); all = 0; Wait(f, 3); Assert.Equal(0, all); line.Player = 60; Wait(f, 9); Assert.False(f.InFight); Assert.Empty(f.Patches);
    }

    [Fact]
    public void PoisonPassesFromAKillToThoseNearIt()
    {
        var f = With("slime", "plague_slime"); var (foe, near, far) = (Stand(f, 0), Stand(f, 4), Stand(f, 6)); Assert.True(f.Inflict(foe, "poison", 20)); Wait(f, 3.05); var left = foe.Ailing!.Running["poison"]; var (seconds, power) = (left.Left, left.Power); Kill(f, foe);
        var passed = near.Ailing!.Running["poison"]; Assert.Equal((seconds, power), (passed.Left, Math.Round(passed.Power, 9))); Assert.True(far.Ailing?.Has("poison") != true); Assert.Equal(2, f.Life.Counter(FormDeeds.FoesInfected));
        var plain = With("slime"); var (one, two) = (Stand(plain, 0), Stand(plain, 1)); plain.Inflict(one, "poison", 20); Kill(plain, one); Assert.Null(two.Ailing);
    }

    [Fact]
    public void EveryThirdSpellGoesBackFromAPrism()
    {
        (List<int> Missed, List<(Foe, double)> Back, LiveCombat Fight) Cast(string foe, params string[] forms)
        {
            var f = With("slime", forms); var mage = Stand(f, 5, foe); Stand(f, 8); Stand(f, 9); Stand(f, 10); Stand(f, 30); List<int> missed = []; List<(Foe, double)> back = []; f.Burst += (who, what, d) => { Assert.Equal("prism_body", what); back.Add((who, d)); };
            for (var i = 1; i <= 7; i++) { Heal(f); if (Struck(f, mage, melee: false) is { Outcome: BlowOutcome.Missed, Damage: 0 }) missed.Add(i); } return (missed, back, f);
        }
        Assert.Empty(Cast("battlemage").Missed); var gem = Cast("battlemage", "gem_slime"); Assert.Equal([3, 6], gem.Missed); Assert.Equal(2, gem.Back.Count); Assert.All(gem.Back, b => Assert.Equal("battlemage", b.Item1.Def.Id)); Assert.Equal((2, 0), (gem.Fight.Life.Counter(FormDeeds.SpellsReflected), gem.Fight.Life.Counter(FormDeeds.GreatSpellsReflected)));
        var prism = Cast("battlemage", "gem_slime", "prism_slime"); Assert.Equal(6, prism.Back.Count); Assert.Equal(3, prism.Back.Take(3).Select(b => b.Item1).Distinct().Count()); Assert.InRange(prism.Back[0].Item2 / gem.Back[0].Item2, 0.25, 0.42);
        var f = With("slime", "gem_slime"); var boar = Stand(f, 1); for (var i = 0; i < 6; i++) { Heal(f); Assert.Equal(BlowOutcome.Hit, Struck(f, boar).Outcome); }
    }

    [Fact]
    public void ThreeSpellsParriedFromOneFoeCount()
    {
        var f = Start("human"); var mage = Endless("battlemage"); f.Engage(mage); for (var i = 0; i < 5; i++) { while (f.Time < mage.NextAttack - 0.1) f.Advance(0.05); f.RaiseGuard(); while (f.Time < mage.NextAttack) f.Advance(0.05); Assert.Equal(BlowOutcome.Parried, f.FoeStrikes(mage, true, melee: false)!.Value.Outcome); f.LowerGuard(); }
        Assert.Equal(3, f.Life.Counter(FormDeeds.SpellsReflected)); f.Life.LifeLevel = 40; var weak = Endless("battlemage"); f.Engage(weak); Wait(f, 1); while (f.Time < weak.NextAttack - 0.1) f.Advance(0.05); f.RaiseGuard(); while (f.Time < weak.NextAttack) f.Advance(0.05); f.FoeStrikes(weak, true, melee: false); Assert.Equal(3, f.Life.Counter(FormDeeds.SpellsReflected));
    }

    // ---- Goblin -------------------------------------------------------------------------------------------------

    [Fact]
    public void AGoblinGetsMoreOutOfThingsAndTakesWrecksApart()
    {
        Assert.All(Content.Gear.Values.Where(g => !g.Natural), g =>
        {
            int Gets(LifeState l) => Crafting.Salvage(l, new Gear { Kind = g.Id, Material = "iron" }); var bare = LifeEngine.Create(Content, Content.Races["goblin"], 0); Assert.Equal(Math.Min(g.Units, Gets(bare) + 1), Gets(Start("goblin").Life));
        });
        var f = Owns("goblin"); Assert.True(f.MayBreakUp("lair.0")); var had = f.Life.Belongings!.Goods.GetValueOrDefault("iron"); Assert.Equal((3, 3), f.BreaksUp("lair.0") is { } got ? (got.Found.Goods["iron"], got.Found.Goods["oak"]) : default); Assert.Equal(had + 3, f.Life.Belongings.Goods["iron"]);
        Assert.Null(f.BreaksUp("lair.0")); Assert.True(f.MayBreakUp("lair.1")); f.Engage(Endless()); Assert.False(f.MayBreakUp("lair.1")); Assert.False(Owns("human").MayBreakUp("lair.0"));
    }

    [Fact]
    public void AShadowbladeVanishesAfterAKill()
    {
        var f = Start("goblin", "goblin_shadowblade"); var (one, two, three, last) = (Endless(), Endless(), Endless(), Endless()); foreach (var foe in (Foe[])[one, two, three, last]) { f.Engage(foe); foe.NextAttack = 1e9; }
        Kill(f, one); Assert.False(f.Sees(last)); Assert.Equal(3, f.VanishedFor, 6); Wait(f, 3.05); Assert.True(f.Sees(last)); Kill(f, two); Assert.True(f.Sees(last)); Wait(f, 20); f.Engage(three); f.Engage(last); Kill(f, three); Assert.False(f.Sees(last)); Wait(f, 1.5); Assert.True(f.Unseen); Land(f, last); Assert.True(f.Sees(last));
    }
}
