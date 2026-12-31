using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>"--race-senses": what forms of the playable races sense, foresee and know, and the faction that Silver Word speaks for, all in a world of a seed. It prints what worked. "--race-senses-shots=FOLDER" saves pictures of it.</summary>
public partial class Main
{
    private bool _tryRaceSenses;
    private string? _raceSenseShots;

    private async void TryRaceSenses() { try { Closing.Quit(GetTree(), await PlayRaceSenses()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayRaceSenses()
    {
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task Run(float seconds, Func<Intent>? want = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (++beats % 4 == 0) await Frame(); } }
        async Task Save(string name)
        {
            if (_raceSenseShots is null || OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',') is { } only && !only.Contains(name)) return; _skills?.Step(1); _bag?.Step(1); Directory.CreateDirectory(_raceSenseShots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_raceSenseShots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        if (_raceSenseShots is not null) RenderingServer.RenderLoopEnabled = false;
        async Task To(double x, double z) { var at = _world.Wide!.Here(x, z); Stand(_world.On(at.X, at.Y), 0); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position); i++) await Frame(); Stand(_world.On(at.X, at.Y), 0); await Run(0.6f); }
        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1); await Run(0.6f); var hid = SignChoice.Hidden; SignChoice.Hidden = false;
        var life = _fight.Life; var land = _world.Wide!; void Form(string? id) { life.FormsTaken.Clear(); _ = life.Powers.Armor; if (id is not null) life.FormsTaken.Add(id); } int Signs(SenseKind kind) => _sensed.Count(s => s.Kind == kind);
        void Quiet() { foreach (var c in _creatures) { if (c.Room < 0 && c.Position.DistanceTo(_player.Position) < 60) c.MoveTo(c.Position + new Vector3(120, 0, 0)); c.Forget(); } _fight.Advance(10); _fight.Advance(40); life.Hp = LifeEngine.Derive(life).MaxHp; }
        foreach (var id in life.Skills.Keys.ToList()) life.Skills.Remove(id);

        // Ore through the rock, and nothing else that grows.
        var vein = land.Life.Finds.First(f => _content.Materials[f.Material].Gather == "ore" && !land.Earth.IsDeep(f.Z)); await To(vein.X + 12, vein.Z); Quiet(); await Run(0.3f); var before = _sensed.Count; Form("stonereader"); await Run(0.3f);
        var near = _growing.All.Count(s => _growing.Here(s) && _content.Materials[s.Material].Gather == "ore" && s.At.DistanceTo(_player.Position) <= 40 && Dungeon.Under(s.At) == Dungeon.Under(_player.Position)); Check($"{vein.Material} in {vein.Land}: {Signs(SenseKind.Ore)} signs for {near} within 40 m, and {before} without Vein Sight", before == 0 && near > 0 && Signs(SenseKind.Ore) == Math.Min(near, _content.Config.Assumed.Senses.Signs)); await Save("ore");

        // Blood: near, behind the player, and only below half.
        Form("fang_warrior"); Quiet(); var boar = Spawn(Kind.Boar, _world.On(_player.Position.X, _player.Position.Z - 12)); boar.MoveTo(_world.On(_player.Position.X, _player.Position.Z - 12)); boar.Forget(); await Run(0.2f); Check("an unhurt boar has no scent", Signs(SenseKind.Dying) == 0);
        boar.Foe.Hp = boar.Foe.MaxHp * 0.4; await Run(0.2f); Check("a bleeding one behind the player has", Signs(SenseKind.Dying) == 1); await Save("blood"); Form(null); await Run(0.2f); Check("but not without the skill", Signs(SenseKind.Dying) == 0); boar.Foe.Hp = boar.Foe.MaxHp;

        // Steps in the stone.
        Form("deep_delver"); var where = _fight.Outside; async Task<int> Steps(bool below, bool walks) { for (var i = 0; i < 40; i++) { if (walks) boar.MoveTo(boar.Position + new Vector3(i % 20 < 10 ? 0.05f : -0.05f, 0, 0)); boar.Forget(); _fight.Outside = _fight.Outside with { Below = below }; Tick(Beat, new Intent()); } await Frame(); return Signs(SenseKind.Moves); }
        var meadow = await Steps(false, true); Check($"in {_fight.Region.Id} the ground says nothing, or it is a mountain: {meadow}", meadow == (_content.Lands.Lands.Find(l => l.Id == _fight.Region.Id)!.Terrain.Range > 0 ? 1 : 0));
        var spire = land.Earth.Places.First(p => !land.Earth.IsDeep(p.Z) && _content.Lands.Lands.Find(l => l.Id == p.Land)!.Terrain.Range > 0); await To(spire.X + spire.Radius + 90, spire.Z); Quiet(); boar = Spawn(Kind.Boar, _world.On(_player.Position.X, _player.Position.Z - 15)); boar.MoveTo(_world.On(_player.Position.X, _player.Position.Z - 15)); boar.Forget(); var felt = await Steps(false, true); Check($"in {_fight.Region.Id} a boar that walks behind the player is felt: {felt}", felt == 1); await Save("steps");
        Form(null); Check("not without the skill", await Steps(false, true) == 0); Form("deep_delver"); await Run(1.2f, () => { boar.MoveTo(boar.Position); return new Intent(); });

        // Spirits.
        Form(null); var ghost = Spawn(Kind.Wisps, _world.On(_player.Position.X, _player.Position.Z - 14)); Quiet(); ghost.MoveTo(_world.On(_player.Position.X, _player.Position.Z - 14)); ghost.Forget(); await Run(0.2f); var unseen = Signs(SenseKind.Spirit); Form("goblin_spiritseer"); ghost.Forget(); await Run(0.2f); Check($"a spirit behind the player shows, tags {string.Join(",", ghost.Foe.Def.Tags)}", unseen == 0 && Signs(SenseKind.Spirit) == 1); await Save("spirit");
        SignChoice.Hidden = true; await Run(0.1f); Check("the signs can be hidden", _sensed.Count == 0); SignChoice.Hidden = false; ghost.MoveTo(ghost.Position + new Vector3(160, 0, 0)); Quiet();

        // The map tells three days.
        _world.Hold = null; Form("starseer"); for (var i = 0; i < 1200 && !_chart!.IsCompleted; i++) await Frame(); async Task<string> Map(string? shot = null) { Quiet(); OpenMap(); for (var i = 0; i < 60 && _map!.Names.Count == 0; i++) await Frame(); var says = _map!.Side; if (shot is not null) await Save(shot); CloseMap(); await Frame(); return says; }
        var told = await Map("map"); Check($"the map says: {told}", told.Contains(Ui.Word(_content, "map.stars")) && told.Contains("Tomorrow:")); Form(null); Check("nothing of it without the skill", !(await Map()).Contains(Ui.Word(_content, "map.stars"))); _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1);

        // The page of skills.
        async Task<SkillsScreen> Skills() { Quiet(); if (_skills is not null) CloseSkills(); OpenSkills(); await Frame(); return _skills!; } int Later(SkillsScreen page) => page.Open.Keys.Count(k => k.StartsWith(SkillsScreen.Could));
        life.Bump(Counters.BlocksMade); var page = await Skills(); Check("without the skill the page lists nothing to come", Later(page) == 0); Form("philosopher"); page = await Skills(); page.Fixed[$"tab:{Of("parry")}"].EmitSignal(BaseButton.SignalName.Pressed); await Frame(); var parry = SkillsScreen.Could + "parry";
        Check($"a Lucid Mind finds Parry on its tab, {Later(page)} in all", page.Open.ContainsKey(parry)); page.Open[parry].GrabFocus(); await Frame(); Check($"and reads: {page.Told}", page.Told.Contains("1 of")); var few = Later(page); await Save("begun");
        Form("sage"); page = await Skills(); page.Fixed[$"tab:{Of("parry")}"].EmitSignal(BaseButton.SignalName.Pressed); await Frame(); Check($"the Truth of the World shows more: {Later(page)}", Later(page) > few); var spilt = Ui.Spilling(page); Check($"nothing spills over: {string.Join(", ", spilt)}", spilt.Count == 0); await Save("truth"); CloseSkills(); await Frame(); SkillGroup Of(string id) => _content.GeneralSkills.Groups.Of(_content, id);

        // The faction that Silver Word speaks for.
        async Task<BagScreen> Factions() { Quiet(); if (_bag is not null) CloseBag(); OpenBag(); await Frame(); _bag!.Standing!.EmitSignal(BaseButton.SignalName.Pressed); await Frame(); return _bag!; }
        Form(null); var bag = await Factions(); Check("without the skill there is nothing to choose", !bag.Actions.Keys.Any(k => k.StartsWith("speak:"))); Form("envoy"); life.Standings["bone_court"].Now = -30; bag = await Factions(); Check($"with it, every faction can be chosen: {bag.Actions.Count}", bag.Actions.Keys.Count(k => k.StartsWith("speak:")) == _content.Factions.Factions.Count);
        void Press(string id) => bag.Actions[$"speak:{id}"].EmitSignal(BaseButton.SignalName.Pressed); Press("bone_court"); await Frame(); var warned = bag.Rows.Find(r => r.Contains("hostile to you")); Check($"a hostile one is named in a warning first: {warned}", warned is not null && warned.Contains(_content.Name("faction", "bone_court")) && _fight.SpeaksFor is null); spilt = Ui.Spilling(bag); Check($"nothing spills over: {string.Join(", ", spilt)}", spilt.Count == 0); await Save("factions");
        Press("the_crown"); await Frame(); Check("the Crown is chosen at once", _fight.SpeaksFor == "the_crown" && !bag.Actions.Keys.Any(k => k.StartsWith("speak:")) && bag.Rows.Exists(r => r.Contains("Your Silver Word"))); await Save("chosen"); CloseBag(); await Frame();
        life.Standings["the_crown"].Now = 0; Reputation.Deed(life, "the_crown", 1); Check($"a small thanks is worth {Reputation.Of(life, "the_crown")}", Reputation.Of(life, "the_crown") == 1.25);

        SignChoice.Hidden = hid; GD.Print(bad == 0 ? "All good." : $"{bad} went wrong."); return bad == 0 ? 0 : 1;
    }
}
