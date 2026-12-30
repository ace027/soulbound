using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What the people of the seed's towns ask for: where it takes place, and who stands there while the player is near. <see cref="Soulbound.Rules.Errands"/> says what it is, and Questing.cs does with it what it does with the quests of Dawnwick.</summary>
public partial class Main
{
    /// <summary>From how far off the foes of an errand are there, and how far behind the player they are gone.</summary>
    private const float ErrandComes = 150, ErrandGoes = 220;
    /// <summary>How near a town is when its places are looked for, so that they are known before anybody asks for something.</summary>
    private const float ErrandsAhead = 500;
    private WideLand? _errandLand;
    /// <summary>Looking for the places of a town takes up to seconds, so it is done beside the game.</summary>
    private readonly Dictionary<string, Task> _errandTowns = [];
    private readonly Dictionary<string, Vector3> _errandSpots = [];
    private float _errandsIn;

    private void BeginErrands() { _errandsIn = 0; _fight.Life.Towns.HasGround = def => _errandLand?.Errands is not { } ground || !ground.Known(def.Town) || ground.Has(def.From!); if (_errandLand == _world.Wide) return; _errandLand = _world.Wide; _errandTowns.Clear(); _errandSpots.Clear(); }

    /// <summary>Whether the places around a town are known. Asking begins the search.</summary>
    private bool KnowsErrands(string town)
    {
        if (_errandLand is not { } land) return false; if (!_errandTowns.TryGetValue(town, out var search)) _errandTowns[town] = search = Task.Run(() => { land.Errands.Of(town); });
        if (search.IsFaulted) search.GetAwaiter().GetResult(); return search.IsCompleted;
    }

    private Vector2? ErrandAt(QuestDef def, string at) => KnowsErrands(def.Town) && _errandLand!.Errands.At(def.From!, at) is { } m ? _errandLand.Here(m.X, m.Z) : null;

    /// <summary>The closest free ground to a place of an errand. It is settled once the ground there is solid.</summary>
    private Vector3? ErrandSpotOn(QuestDef def, string at)
    {
        var key = $"{def.Id}/{at}"; if (_errandSpots.TryGetValue(key, out var known)) return known; if (ErrandAt(def, at) is not { } middle) return null;
        var spot = _world.Clear(_world.On(middle.X, middle.Y), 0.6f); spot = _world.On(spot.X, spot.Z); if (_world.Far?.Solid(spot) != true || Engine.GetPhysicsFrames() <= 2) return spot;
        return _errandSpots[key] = spot with { Y = _world.Floor(spot + Vector3.Up * 0.5f) };
    }

    /// <summary>The foes of an errand are there while the player is near. Those who are after somebody stay.</summary>
    private void StepErrands(float dt)
    {
        if (_errandLand is null || (_errandsIn -= dt) > 0) return; _errandsIn = LookEvery; if (_world.Below is not null) return;
        if (_towns.Close(_player.Position, ErrandsAhead) is { } near) KnowsErrands(near); var here = new Vector2(_player.Position.X, _player.Position.Z); var came = false;
        foreach (var q in _fight.Life.Quests.Held)
        {
            if (Quests.Def(_fight.Life, q) is not { From: not null } def || Quests.Choosing(_fight.Life, q)) continue;
            foreach (var group in def.Foes)
            {
                if (ErrandAt(def, group.At) is not { } at) continue; var gap = at.DistanceTo(here); var there = FoesOf(q.Id, group.Id).ToList();
                if (there.Count == 0) { if (gap < ErrandComes) { PutGroup(q, group, at); came = true; } }
                else if (gap > ErrandGoes && there.TrueForAll(c => !c.Angry && !c.Yields && c.Position.DistanceTo(_player.Position) > ErrandComes)) foreach (var c in there) { _creatures.Remove(c); c.QueueFree(); }
            }
        }
        if (came) InOrder();
    }

    private IEnumerable<Person> LedElsewhere => _folk.All.Where(p => p.Led is not null && !_folk.Own.Contains(p) && !p.Away);
    private bool ErrandsThere => _errandLand is not null && (_fight.Life.Quests.Held.Exists(q => Quests.Def(_fight.Life, q).From is not null) || LedElsewhere.Any());
    /// <summary>Which foes of errands are there, and where those are who were brought along from other towns. A part of the save of its own, read before the rest of the play.</summary>
    private void KeepErrands(Keeper k)
    {
        var held = _fight.Life.Quests.Held; var there = k.Loading ? [] : _creatures.Select(c => c.Foe.ForQuest?.Split(':')).OfType<string[]>().Select(m => (Quest: m[0], Group: m[1])).Distinct().Where(m => held.Find(q => q.Id == m.Quest) is { } q && Quests.Def(_fight.Life, q).From is not null).ToList();
        var many = k.It(there.Count); for (var i = 0; i < many; i++)
        {
            var (quest, group) = k.Loading ? ("", "") : there[i]; quest = k.Text(quest); group = k.Text(group); if (!k.Loading) continue;
            var q = held.Find(h => h.Id == quest) ?? throw new System.IO.InvalidDataException("foes without a quest"); var def = Quests.Def(_fight.Life, q); _errandLand!.Errands.Of(def.Town); var of = def.Foes.Find(f => f.Id == group) ?? throw new System.IO.InvalidDataException("unknown foes"); var at = _errandLand.Errands.At(def.From!, of.At)!.Value; PutGroup(q, of, _errandLand.Here(at.X, at.Z));
        }
        if (k.Loading) InOrder(); var led = LedElsewhere.ToList(); many = k.It(led.Count);
        for (var i = 0; i < many; i++) { var p = k.Loading ? null : led[i]; var id = k.Text(p?.Def.Id ?? ""); var at = k.It(p?.Led ?? Vector3.Zero); var yaw = k.It(p?.LedYaw ?? 0); if (!k.Loading) continue; p = _folk.Of(id, _fight.Life); p.Led = at; p.LedYaw = yaw; }
    }
}
