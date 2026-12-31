using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// "--map=FILE" writes down what a server has to know about the open Sunfields: what is solid, where creatures live, and how the player moves. Then it closes the game.
/// The numbers stay in <see cref="World"/>, <see cref="Land"/> and <see cref="Player"/>. The file, server/played/sunfields.json, is only a copy: write it again after changing any of them.
/// </summary>
public partial class Main
{
    /// <summary>Where a foe of a quest stands, as when the quest is taken.</summary>
    private Vector3 FoeAt(QuestFoes g, int i) { var at = QuestSpots[g.At] + Vector2.FromAngle(i * Mathf.Tau / Math.Max(1, g.Count)) * (g.Count > 1 ? 2.4f : 0); return _world.Clear(_world.On(at.X, at.Y), 1.2f); }

    private async void WriteMap(string file)
    {
        for (var i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);   // only then does the engine know what is solid
        static string N(float v) => MathF.Round(v, 3).ToString("0.###", CultureInfo.InvariantCulture);
        static string At(Vector2 p) => $"[{N(p.X)}, {N(p.Y)}]";
        static string Space(Vector3 p) => $"[{N(p.X)}, {N(p.Y)}, {N(p.Z)}]";
        static Vector3 There(Vector3 p) => Dungeon.Under(p) ? p + Dungeon.Apart : p;   // a server keeps the dungeon beside the land
        static string Text(string s) => $"\"{s}\"";
        var s = new StringBuilder("{\n");
        void Line(string name, string value) => s.Append($"  \"{name}\": {value},\n");
        void List(string name, string[] rows, bool last = false) => s.Append($"  \"{name}\": [\n    {string.Join(",\n    ", rows)}\n  ]{(last ? "" : ",")}\n");
        Line("layout", $"{World.Layout}"); Line("middle", At(Land.Middle)); Line("playRadius", N(Land.PlayRadius)); Line("town", At(Land.Town)); Line("townRadius", N(Land.TownRadius)); Line("shrineRadius", N(World.ShrineRadius));
        Line("start", At(new Vector2(StartAt.X, StartAt.Z)));
        Line("deep", $"[{string.Join(", ", _world.DeepWater.Select(At))}]"); Line("deepRadius", N(World.DeepRadius));
        var strikes = string.Join(", ", StrikeLook.Lengths.Select(s => $"\"{s.Skill}\": [{N(s.Look.Wind)}, {N(s.Look.Fall)}]"));
        Line("player", $"{{ \"run\": {N(Player.Run)}, \"sprint\": {N(Player.Sprint)}, \"gravity\": {N(Player.Gravity)}, \"jumpSpeed\": {N(Player.JumpSpeed)}, \"swingReach\": {N(Player.SwingReach)}, \"swingHalfAngle\": {N(Player.SwingHalfAngle)}, \"strikeFrom\": {N(Player.StrikeFrom)}, \"shuffle\": {N(Player.Shuffle)}, \"dodgeFast\": {N(Player.DodgeFast)}, \"dodgeSlow\": {N(Player.DodgeSlow)}, \"hitAt\": [{string.Join(", ", Player.HitAt.Select(N))}], \"strikes\": {{ {strikes} }}, \"trainedLevel\": {TrainedLevel} }}");
        List("lamps", [.. _world.Lamps.Select(l => $"[{N(l.At.X)}, {N(l.At.Y)}, {N(l.At.Z)}, {N(l.Reach)}]")]);
        List("creatures", [.. _creatures.Where(c => c.Room < 0 && !c.Kind.Townsfolk).Select(c => $"{{ \"kind\": {Text(c.Kind.Id)}, \"at\": {At(new Vector2(c.Position.X, c.Position.Z))} }}")]);
        List("questFoes", [.. _content.Quests.Quests.SelectMany(q => q.Foes.SelectMany(g => Enumerable.Range(0, g.Count).Select(i => (Quest: q, Group: g, Number: i, At: FoeAt(g, i))))).Select(f => $"{{ \"quest\": {Text(f.Quest.Id)}, \"group\": {Text(f.Group.Id)}, \"number\": {f.Number}, \"kind\": {Text(f.Group.Creature)}, \"at\": {At(new Vector2(f.At.X, f.At.Z))}, \"yaw\": {N(f.Number * 2.1f)}, \"waits\": {(f.Group.Waits ? "true" : "false")} }}")]);
        List("spots", [.. QuestSpots.Keys.Select(id => (Id: id, At: SpotAt(id))).Append((Id: "board", At: _world.On(BoardAt.X, BoardAt.Y))).Select(p => $"{{ \"id\": {Text(p.Id)}, \"at\": [{N(p.At.X)}, {N(p.At.Y)}, {N(p.At.Z)}] }}")]);
        List("camps", [$"{{ \"at\": {At(new Vector2(Wilds[0].X, Wilds[0].Z))}, \"snares\": [{string.Join(", ", _snares.Take(CampSnares.Length).Select(s => $"[{N((float)s.Trap.X)}, {N((float)s.Trap.Y)}, {N((float)s.Trap.Z)}]"))}] }}", $"{{ \"at\": {At(new(There(_dungeon.GlobalPosition).X, There(_dungeon.GlobalPosition).Z))}, \"snares\": [{string.Join(", ", DoorSnares.Select(s => Space(There(_dungeon.GlobalPosition + new Vector3(s.X, 0, s.Y)))))}] }}"]);
        Line("door", $"[{N(_dungeon.Door.X)}, {N(_dungeon.Door.Y)}, {N(_dungeon.Door.Z)}, {N(_dungeon.DoorYaw)}]");
        List("growing", [.. _growing.All.Where(g => g.Find < 0).Select(g => $"{{ \"key\": {Text(g.Key)}, \"material\": {Text(g.Material)}, \"at\": {Space(There(g.At))}, \"reach\": {N(g.Reach)} }}")]);
        List("stations", [.. Stations.Places.Select(p => $"{{ \"id\": {Text(p.Id)}, \"at\": {At(p.At)} }}")]);
        List("stalls", [.. Town.Stalls.Select(p => $"{{ \"at\": {At(p)}, \"outside\": false }}"), $"{{ \"at\": {At(GateStall)}, \"outside\": true }}"]);
        List("wares", [.. _wares.All.Select(w => $"{{ \"id\": {Text(w.Place.Id)}, \"at\": [{N(w.At.X)}, {N(w.At.Y)}, {N(w.At.Z)}] }}")]);
        List("people", [.. _folk.Own.Select(p => { string Spot(Soulbound.World.Post s) => $"[{N(s.At.X)}, {N(s.At.Y)}, {N(s.Facing)}]"; var r = p.Rounds; return $"{{ \"id\": {Text(p.Def.Id)}, \"day\": {Spot(r.Day)}, \"evening\": {Spot(r.Evening)}, \"night\": {Spot(r.Night)}, \"ways\": [{string.Join(", ", r.Ways.Select(w => $"[{string.Join(", ", w.Points.Select(q => At(new Vector2(q.X, q.Y))))}]"))}] }}"; })]);
        List("posts", [.. Posts.Select(At)]); Line("raidFrom", At(RaidFrom));
        // To the last bit, because the dice that plant the woods ask for them.
        static string R(float v) => v.ToString("R", CultureInfo.InvariantCulture);
        List("built", [.. _world.Solid.Take(_world.Built).Select(o => $"[{R(o.At.X)}, {R(o.At.Y)}, {R(o.Radius)}]")]);
        // One long list, but one to a line, so that a change to the land is easy to read.
        List("solid", [.. _world.Solid.Where(o => o.At.DistanceTo(Land.Middle) < Land.PlayRadius + 8).Select(o => $"[{N(o.At.X)}, {N(o.At.Y)}, {N(o.Radius)}]")], last: true);
        File.WriteAllText(file, s.Append("}\n").ToString()); var solid = SolidThings(); var walls = Path.ChangeExtension(file, ".solid"); using (var to = File.Create(walls)) solid.Write(to); var kit = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file))!, "towns.solid"); using (var to = File.Create(kit)) TownThings().Write(to); GD.Print($"The map is in {file}, and what is solid in {walls}: {solid.Houses.Count} things of {solid.Hulls.Count} shapes, {solid.Trunks.Count} trunks and {solid.Rocks.Count} rocks."); Closing.Quit(GetTree(), await SameGround(walls) ? 0 : 1);
    }
}
