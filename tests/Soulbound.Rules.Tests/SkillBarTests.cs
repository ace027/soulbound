using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The four bars of a life, the dot on new skills, and the tabs of the Skills page.</summary>
public class SkillBarTests
{
    // Parry works by itself, so nine of them can stand on a bar.
    private static readonly string[] Ten = ["power_strike", "parry", "battle_cry", "ember_touch", "frost_grip", "static_palm", "light_flare", "ember_bolt", "tide_bolt", "stone_bolt"];
    private static LiveCombat Start(params string[] skills)
    {
        var life = NewLife(); life.Skills.Clear(); foreach (var id in skills.Length > 0 ? skills : Ten) life.Skills[id] = new SkillState { Id = id };
        return New(life);
    }
    private static LiveCombat New(LifeState life) => new(Content, life, Content.Regions["sunfields"], new Random(1));
    private static LifeState Again(LifeState l) { var room = new MemoryStream(); SavedLife.Write(l, new BinaryWriter(room)); room.Position = 0; return SavedLife.Read(Content, new BinaryReader(room)); }
    private static ItemUse Do(LiveCombat f, ChoreKind what, string id = "", int place = -1) => f.Do(new Chore(what, id, Place: place), out _);
    private static Foe Beast() => new() { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 100, MaxHp = 100 };

    [Fact]
    public void EachBarKeepsWhatWasLaidOnIt()
    {
        var f = Start(); var usual = f.SkillBar.ToList(); Assert.Equal(8, usual.Count);
        Assert.True(f.TakeBar(1)); Assert.Equal(usual, f.SkillBar);   // a new one begins as the one before it
        Assert.True(f.Arrange("stone_bolt", 0)); var mage = f.SkillBar.ToList(); Assert.Equal("stone_bolt", mage[0]);
        Assert.True(f.TakeBar(0)); Assert.Equal(usual, f.SkillBar); Assert.Equal(9, f.Usable.Count); Assert.True(f.TakeBar(1)); Assert.Equal(mage, f.SkillBar);
        Assert.False(f.TakeBar(SavedBars.Most)); Assert.False(f.TakeBar(-1)); Assert.Equal(1, f.Life.Bars.Now);
        var back = New(Again(f.Life)); Assert.Equal(1, back.Life.Bars.Now); Assert.Equal(mage, back.SkillBar); Assert.True(back.TakeBar(0)); Assert.Equal(usual, back.SkillBar);
    }

    [Fact]
    public void NobodyChangesTheBarInAFight()
    {
        var f = Start(); f.Engage(Beast()); Assert.False(f.TakeBar(1));
        Assert.Equal(ItemUse.NotNow, Do(f, ChoreKind.Bar, place: 1)); Assert.False(f.Arrange("stone_bolt", 0));
        Assert.Equal(ItemUse.Done, Do(f, ChoreKind.Seen, "parry"));   // looking is no change
    }

    [Fact]
    public void ASkillThatIsLostLeavesARoomAndANewOneTakesAFreePlace()
    {
        var f = Start("power_strike", "backstab", "battle_cry"); f.TakeBar(1); f.Life.Skills["ember_bolt"] = new SkillState { Id = "ember_bolt" }; Assert.Equal(4, f.SkillBar.Count);
        f.TakeBar(0); Assert.Equal(["power_strike", "backstab", "battle_cry", "ember_bolt"], f.SkillBar); f.Life.Skills.Remove("backstab"); f.TakeBar(1); Assert.Equal(["power_strike", "battle_cry", "ember_bolt"], f.SkillBar); f.TakeBar(0); Assert.DoesNotContain("backstab", f.SkillBar);
    }

    /// <summary>A skill that has become another is followed on every bar, and leaves them if the new one works by itself.</summary>
    [Fact]
    public void AGrownSkillTakesThePlaceOnEveryBar()
    {
        var bars = new SavedBars(); bars.Laid[1].AddRange(["parry", "ember_touch", "light_flare"]); bars.Laid[2].AddRange(["flame_burst", "ember_touch"]);
        bars.Becomes("ember_touch", "flame_burst", pressed: true); Assert.Equal(["parry", "flame_burst", "light_flare"], bars.Laid[1]); Assert.Equal(["flame_burst"], bars.Laid[2]);
        bars.Becomes("parry", "counterblow", pressed: false); Assert.Equal(["flame_burst", "light_flare"], bars.Laid[1]);
    }

    [Fact]
    public void ANewSkillCarriesADotUntilItIsLookedAt()
    {
        var f = Start("parry", "power_strike"); Assert.True(f.IsNew("parry")); Assert.False(f.IsNew("ember_bolt"));
        Assert.Equal(ItemUse.Done, f.Do(Chore.Seen(["parry", "ember_bolt", "nonsense"]), out _)); Assert.False(f.IsNew("parry")); Assert.True(f.IsNew("power_strike")); Assert.Equal(["parry"], f.Life.Bars.Looked);
        Assert.Equal(ItemUse.NotHere, Do(f, ChoreKind.Seen, "parry")); Assert.False(New(Again(f.Life)).IsNew("parry")); Assert.True(New(Again(f.Life)).IsNew("power_strike"));
    }

    /// <summary>What a server is asked does the same as the page does alone.</summary>
    [Fact]
    public void TheWishesOfThePageWork()
    {
        var f = Start();
        Assert.Equal(ItemUse.Done, Do(f, ChoreKind.Bar, place: 3)); Assert.Equal(3, f.Life.Bars.Now); Assert.Equal(ItemUse.NotHere, Do(f, ChoreKind.Bar, place: 4));
        f.Life.Belongings = null; Assert.Equal(ItemUse.Done, Do(f, ChoreKind.Bar, place: 0));   // a body without a bag has skills too
    }

    [Fact]
    public void EverySkillStandsOnATab()
    {
        SkillGroup Tab(string id) => Content.GeneralSkills.Groups.Of(Content, id);
        foreach (var (id, tab) in new[] { ("power_strike", SkillGroup.Fight), ("tech:sweep:crush", SkillGroup.Fight), (WillPlaces.Surge, SkillGroup.Fight), ("ember_bolt", SkillGroup.Magic), ("flame_burst", SkillGroup.Magic), ("endurance", SkillGroup.Body), ("poison_resistance", SkillGroup.Body), ("keen_eye", SkillGroup.Senses), ("foraging", SkillGroup.Senses), ("haggle", SkillGroup.People), ("animal_taming", SkillGroup.People), ("cooking", SkillGroup.Crafts), ("master_smith", SkillGroup.Crafts) }) Assert.Equal(tab, Tab(id));
        foreach (var tab in Enum.GetValues<SkillGroup>()) Assert.InRange(Content.Skills.Keys.Union(Content.GeneralSkills.ById.Keys).Count(id => Tab(id) == tab), 8, 70);
    }
}
