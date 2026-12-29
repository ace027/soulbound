using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Godot;

namespace Soulbound.Game;

/// <summary>
/// "--map=FILE" writes down what a server has to know about the open Sunfields: what is solid, where creatures live, how each kind moves and strikes, and how the player does. Then it closes the game.
/// The numbers stay in <see cref="World"/>, <see cref="Land"/>, <see cref="Kind"/> and <see cref="Player"/>. The file, server/played/sunfields.json, is only a copy: write it again after changing any of them.
/// </summary>
public partial class Main
{
    private void WriteMap(string file)
    {
        static string N(float v) => MathF.Round(v, 3).ToString("0.###", CultureInfo.InvariantCulture);
        static string At(Vector2 p) => $"[{N(p.X)}, {N(p.Y)}]";
        static string Text(string s) => $"\"{s}\"";
        static string Yes(bool b) => b ? "true" : "false";
        var s = new StringBuilder("{\n");
        void Line(string name, string value) => s.Append($"  \"{name}\": {value},\n");
        void List(string name, string[] rows, bool last = false) => s.Append($"  \"{name}\": [\n    {string.Join(",\n    ", rows)}\n  ]{(last ? "" : ",")}\n");
        Line("layout", $"{World.Layout}"); Line("middle", At(Land.Middle)); Line("playRadius", N(Land.PlayRadius)); Line("town", At(Land.Town)); Line("townRadius", N(Land.TownRadius)); Line("shrineRadius", N(World.ShrineRadius));
        Line("start", At(new Vector2(StartAt.X, StartAt.Z)));
        Line("deep", $"[{string.Join(", ", _world.DeepWater.Select(At))}]"); Line("deepRadius", N(World.DeepRadius));
        var strike = StrikeLook.Of("power_strike");
        Line("player", $"{{ \"run\": {N(Player.Run)}, \"sprint\": {N(Player.Sprint)}, \"gravity\": {N(Player.Gravity)}, \"jumpSpeed\": {N(Player.JumpSpeed)}, \"swingReach\": {N(Player.SwingReach)}, \"swingHalfAngle\": {N(Player.SwingHalfAngle)}, \"strikeFrom\": {N(Player.StrikeFrom)}, \"shuffle\": {N(Player.Shuffle)}, \"dodgeFast\": {N(Player.DodgeFast)}, \"dodgeSlow\": {N(Player.DodgeSlow)}, \"hitAt\": [{string.Join(", ", Player.HitAt.Select(N))}], \"strikeWind\": {N(strike.Wind)}, \"strikeFall\": {N(strike.Fall)}, \"trainedLevel\": {TrainedLevel} }}");
        List("creatures", [.. _creatures.Where(c => c.Room < 0 && !c.Kind.Townsfolk).Select(c => $"{{ \"kind\": {Text(c.Kind.Id)}, \"at\": {At(new Vector2(c.Position.X, c.Position.Z))} }}")]);
        List("kinds", [.. _creatures.Where(c => c.Room < 0 && !c.Kind.Townsfolk).Select(c => c.Kind).Distinct().Select(k =>
            $"{{ \"id\": {Text(k.Id)}, \"scale\": {N(k.Scale)}, \"bulk\": {N(k.Bulk)}, \"walk\": {N(k.Walk)}, \"run\": {N(k.Run)}, \"turn\": {N(k.Turn)}, \"notice\": {N(k.Notice)}, \"giveUp\": {N(k.GiveUp)}, \"warns\": {N(k.Warns)}, \"returns\": {N(k.Returns)}, \"roams\": {N(k.Roams)}, \"fourLegs\": {Yes(k.FourLegs)}, \"moves\": [\n"
            + string.Join(",\n", k.Moves.Select(m => $"      {{ \"shape\": {Text(m.Shape.ToString())}, \"length\": {N(m.Length)}, \"width\": {N(m.Width)}, \"windUp\": {N(m.WindUp)}, \"impact\": {N(m.Impact)}, \"seconds\": {N(m.Seconds)}, \"from\": {N(m.From)}, \"tooNear\": {N(m.TooNear)}, \"lunge\": {N(m.Lunge)}, \"open\": {N(m.Open)}, \"melee\": {Yes(m.Melee)} }}")) + "\n    ] }")]);
        // One long list, but one to a line, so that a change to the land is easy to read.
        List("solid", [.. _world.Solid.Where(o => o.At.DistanceTo(Land.Middle) < Land.PlayRadius + 8).Select(o => $"[{N(o.At.X)}, {N(o.At.Y)}, {N(o.Radius)}]")], last: true);
        File.WriteAllText(file, s.Append("}\n").ToString()); GD.Print($"The map is in {file}.");
    }
}
