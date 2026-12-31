using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--town-raids": every town of the seed is raided once, and everything that lies about in it is taken once. "--only=raids,part,saving,away,champion,goods" plays some of it, "--world=N" in another world.</summary>
public partial class Main
{
    private bool _tryTownRaids;
    private async void TryTownRaids() { try { await PlayTownRaids(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayTownRaids()
    {
        const float beat = 1 / 60f; var bad = 0; var only = Asked("--only")?.Split(','); bool Part(string name) => only is null || only.Contains(name);
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f && until?.Invoke() != true; t += beat) { Tick(beat, want?.Invoke() ?? new Intent()); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        var today = 0; void Hour(double h) { var day = _world.Days.DayMinutes * 60; _world.Age = (today + (h - _world.Days.StartHour) / WorldClock.Hours) * day; }
        void Heal() => _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp;
        void Quiet() { foreach (var c in _creatures) if (c.Foe.Person is null && !c.Foe.Raids) c.Forget(); Heal(); }
        Vector2 Flat(Vector3 v) => new(v.X, v.Z);
        async Task To(Vector2 at, float yaw = 0) { Stand(_world.On(at.X, at.Y), yaw); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position); i++) { _towns.Step(0.02f, _player.Position, 0, false); await Frame(); } var land = _world.On(at.X, at.Y); Stand(land with { Y = _world.Floor(land + Vector3.Up * 0.5f) }, yaw); await Run(0.1f); }

        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); await Run(0.2f); var land = _world.Wide!; var plans = land.Towns.Where(t => t.Place.Kind == PlaceKind.Haven).ToDictionary(t => t.Place.Id); var towns = plans.Keys.Order(StringComparer.Ordinal).ToList(); var seed = _world.Seed;
        async Task Fresh(int day) { if (_talk is not null) CloseTalk(); CloseFallen(); var born = Holding(null); born.World = _fight.Life.World! with { }; BeginLife(born); await Frame(); today = day; Hour(8); _bellRungOn = _raidOver = -1; foreach (var f in _content.Factions.Factions) _fight.Life.Standings[f.Id] = new Soulbound.Rules.Standing { Now = 0 }; }
        // Inside the gate that is raided, from where the bell is heard and nobody is in the way.
        async Task Before(string town, double hour)
        {
            Hour(hour); var middle = land.Here(plans[town].Place.X, plans[town].Place.Z); await To(middle + Vector2.Right * 4); await Run(2, until: () => _folk.Stands(_player.Position)); var f = FieldOf(town, wait: true)!; await To(f.Posts[1] - f.Out * 40);
        }
        int Next(string town, bool champion = false) => Enumerable.Range(0, 40).First(d => Raids.On(_content, seed, town, d) && Raids.ByAChampion(_content, seed, town, d) == champion);
        double Comes(string town) => Raids.Hour(_content, seed, town, today);
        async Task Meet(string town, bool champion = false, bool near = false)
        {
            await Fresh(Next(town, champion)); await Before(town, Raids.BellHour(_content, seed, town, today) - 0.2); await Run(0.2f); Check($"{town}, day {today}: quiet before the bell", !Rang(town, today) && _fight.Life.Quests.Raid is null && RaidNote() is null); Hour(Raids.BellHour(_content, seed, town, today) + 0.02); await Run(0.2f);
            Check($"  the bell rings: {_hud.Told} {string.Join(" / ", _hud.Tracked)}", Rang(town, today) && RaidNote() is { } n && n.Name.Contains(Areas.PlaceName(_content, town))); var who = Defenders; await Run(90, Watch, () => who.Select((_, i) => i).All(i => !Guard(i).Marches && Flat(Guard(i).Position).DistanceTo(_field.Posts[i]) < 1)); Check($"  {who.Length} guards at the gate: {string.Join(", ", who.Select((_, i) => $"{Flat(Guard(i).Position).DistanceTo(_field.Posts[i]):0.0} m"))}", who.Length == 4 && who.Select((_, i) => i).All(i => Flat(Guard(i).Position).DistanceTo(_field.Posts[i]) < 1));
            Hour(Comes(town) + 0.02); _bellFor = 0; await Run(20, Watch); Check("  nobody comes to somebody who has only just arrived", _fight.Life.Quests.Raid is null); if (near) await To(_field.Posts[1] - _field.Out * 3); _bellFor = RaidRules.AfterArrival; await Run(0.3f); var raid = _fight.Life.Quests.Raid; Check($"  they come: {raid?.Foes.Count} with {raid?.Foes[^1]}, {_hud.Told}", raid is not null && raid.Town == town && Raiders.Count() == raid.Foes.Count); Check($"  the player is {Flat(_player.Position).DistanceTo(_field.Posts[1]):0} m from this gate, and that is {(near ? "" : "not ")}at their post", _fight.Life.Deeds.Strayed != near);
        }
        Intent Watch() { Quiet(); return new Intent(); }
        async Task Back(string town) { var out_ = _mustered.ToList(); await Run(200, Watch, () => _mustered.Count == 0); Check($"  and the guards are back at their day: {string.Join(", ", _mustered)}", out_.Count == 4 && _mustered.Count == 0 && out_.TrueForAll(id => _folk.All.FirstOrDefault(p => p.Def.Id == id) is not { Led: not null })); }

        if (Part("raids")) foreach (var town in towns)
        {
            // The guards win alone, and whoever only watches has no part in it.
            await Meet(town); var from = _fight.Time; var least = 1.0; var turned = 0; var life = _fight.Life; await Run(420, Watch, () => { if (life.Quests.Raid is { } r) least = Math.Min(least, r.Guards.Min()); turned = Math.Max(turned, Raiders.Count(c => c.Angry)); return life.Quests.Raid is null; });
            Check($"  the guards win alone in {_fight.Time - from:0} s, the worst of them down to {least:0.00}, {turned} raiders minded the player: {_hud.Told}", life.Quests.Raid is null && life.Towns.Raided[town] == today && life.Counter(Counters.TownsDefended) == 0); await Back(town);
        }

        if (Part("part"))
        {
            // Whoever does their part has defended the town, and its rulers know it.
            var town = towns[0]; await Meet(town, near: true); var life = _fight.Life; var ruler = Reputation.RulerOf(_content, town); foreach (var c in Raiders.Take(4).ToList()) { c.Provoke(); await Run(0.05f); _fight.Inflict(c.Foe, "bleed", 1); c.Foe.Hp = Math.Min(c.Foe.Hp, 0.5); }
            await Run(420, () => { Heal(); return new Intent(); }, () => life.Quests.Raid is null && !_fight.InFight); Check($"{town} is defended: {life.Counter(Counters.TownsDefended)}, {Reputation.Of(life, ruler):+0.#;-0.#} with {ruler}, {_hud.Told}", life.Counter(Counters.TownsDefended) == 1 && Reputation.Of(life, ruler) > 0);
        }

        if (Part("saving"))
        {
            var town = towns[^1]; await Meet(town); await Run(25, Watch); string Now2() => $"{string.Join(" ", Raiders.Select(c => $"{c.Foe.Def.Id} {c.Foe.Hp:0.0}"))}; {_fight.Life.Quests.Raid!.Town} {string.Join(" ", _fight.Life.Quests.Raid.Guards.Select(g => $"{g:0.00}"))} {string.Join(" ", _fight.Life.Quests.Raid.Defenders)}";
            var before = Now2(); var parts = SavedGame.Read(_content, Now().Write(_content)); BeginLife(parts.Life!, again: true); await Frame(); PutBack(parts); await Run(beat); Check($"a raid that was saved goes on: {Now2()}", Now2() == before && !_moved); if (Now2() != before) GD.Print($"    before: {before}"); await Run(420, Watch, () => _fight.Life.Quests.Raid is null); Check("  and ends as always", _fight.Life.Quests.Raid is null && _fight.Life.Towns.Raided[town] == today);
            parts = SavedGame.Read(_content, Now().Write(_content)); Check("  which is kept too", parts.Life!.Towns.Raided[town] == today);
        }

        if (Part("away"))
        {
            // Nobody hears a bell from another town, and whoever comes too late finds the gate held.
            var town = towns[0]; await Fresh(Next(town)); var other = towns.First(t => t != town && !Raids.On(_content, seed, t, today)); await Before(other, Raids.BellHour(_content, seed, town, today) + 0.02); await Run(0.3f); Check($"in {other} nobody hears of the raid on {town}: {string.Join(" / ", _hud.Tracked)}", RaidNote() is null && !Rang(town, today) && _mustered.Count == 0);
            await Before(town, Comes(town) + 0.3); await Run(0.3f); _bellFor = 90; await Run(1); Check("who comes after it finds the town at its day", _fight.Life.Quests.Raid is null && _fight.Life.Towns.Raided[town] == today && RaidNote() is null);
            await Fresh(Next(town)); await Before(town, Raids.BellHour(_content, seed, town, today) + 0.05); await Run(3); Check("who comes after the bell is told of it", Rang(town, today) && RaidNote() is not null); await To(land.Here(plans[town].Place.X, plans[town].Place.Z) + _field.Out * -400); await Run(0.2f); Check("  and it doesn't follow anybody who leaves", RaidNote() is null); Hour(Comes(town) + 0.1); await Run(0.3f); Check("  the guards hold", _fight.Life.Quests.Raid is null && _fight.Life.Towns.Raided[town] == today);
            // Two worlds of days: half of the towns on one, half on the other.
            Check($"on two days in a row {towns.Count(t => Raids.On(_content, seed, t, 4))} and {towns.Count(t => Raids.On(_content, seed, t, 5))} of {towns.Count} towns are raided", Math.Abs(towns.Count(t => Raids.On(_content, seed, t, 4)) - towns.Count(t => Raids.On(_content, seed, t, 5))) <= 1);
        }

        if (Part("champion"))
        {
            var town = towns[towns.Count / 2]; await Meet(town, champion: true); var life = _fight.Life; var from = _fight.Time; await Run(900, Watch, () => life.Quests.Raid is null); Check($"  the guards hold against {_content.Name("creature", RaidRules.Champion)} for {_fight.Time - from:0} s: {_hud.Told}", life.Quests.Raid is null); await Back(town);
        }

        if (Part("goods")) foreach (var town in towns)
        {
            var taken = new List<string>(); var seen = 0;
            foreach (var place in _content.Factions.Rules.Theft.In(town))
            {
                await Fresh(0); Theirs? last = null; _fight.Stole += t => last = t; var life = _fight.Life; Hour(23); await To(land.Here(plans[town].Place.X, plans[town].Place.Z) + Vector2.Right * 4); await Run(2, until: () => _folk.Stands(_player.Position)); await Run(0.1f);
                if (_wares.All.FirstOrDefault(w => w.Place.Id == place.Id) is not { } ware) { Check($"{place.Id} is there", false); continue; } var at = Flat(ware.At);
                // From one side or another it is the goods that the key means, not the bench or the person beside them.
                for (var i = 0; i < 16; i++) { var p = at + Vector2.FromAngle(i * Mathf.Tau / 16) * 1.2f; if (!_world.Free(p, 0.45f) || plans[town].Blocks(land.There(p.X, p.Y).X, land.There(p.X, p.Y).Z, 0.45)) continue; await To(p, Mathf.Atan2(at.X - p.X, at.Y - p.Y)); Quiet(); await Run(0.1f); if (_hud.Offered?.StartsWith("Hold to") == true) break; }
                await Run(0.3f); var says = _hud.Offered; var most = 0.0; await Run(12, () => { Quiet(); most = Math.Max(most, _fight.StealingShare); return new Intent { Using = true, Use = !_fight.Stealing }; }, () => last is not null); if (last is null) GD.Print($"    {_fight.MaySteal(ware.Place)}, held to {most:0.00}, peace {_fight.AtPeace}, talk {_talk?.Who.Id}, offered {_hud.Offered}"); if (last?.SeenBy.Count > 0) seen++;
                var owner = _content.People.ById[place.Owner!].Faction; var good = says?.StartsWith("Hold to") == true && last?.From == place.Id && !Theft.Here(life, ware.Place) && (!place.Locked || last.Got.Coin > 0) && (last.SeenBy.Count == 0) == (Reputation.Of(life, owner) == 0); if (!good) Check($"{place.Id}: \"{says}\", got {(last is null ? "nothing" : string.Join(", ", Things.Lines(_content, last.Got)))}, seen by {last?.SeenBy.Count}, {Reputation.Of(life, owner)} with {owner}", false); else taken.Add(place.Id[(town.Length + 1)..]);
            }
            Check($"{town}: {string.Join(", ", taken)} taken at night, {seen} of them seen", taken.Count == _content.Factions.Rules.Theft.Town.Count);
        }
        GD.Print(bad == 0 ? "The towns hold their gates." : $"{bad} checks failed."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }
}
