using System;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// The body a race walks in. A race gets its own as soon as models/RACE.glb exists. Until then a temporary body stands in if models/stand_ins/RACE.glb
/// is there (it never is in the repository, see "Stand-in bodies" in the README), and otherwise the Human at the race's size.
/// Sizes are for looks, the camera and what the body bumps into. They never change speed, reach or damage.
/// </summary>
public sealed record Body(string Model, bool Own, float Tall, float Wide, bool Temporary = false)
{
    /// <summary>What to stretch the model by. A race's own model is made at its real size, and so is a temporary one.</summary>
    public Vector3 Stretch => Own ? Vector3.One : new Vector3(Wide, Tall, Wide);

    /// <summary>How long its steps are against the clips' own. Clips made for the body itself fit as they are.</summary>
    public float Step => Own && !Temporary ? 1 : Tall;

    public static Body Of(ContentSet content, RaceDef race)
    {
        var size = content.Config.Assumed.Slice.BodyOf(race); var own = ResourceLoader.Exists($"res://models/{race.Id}.glb"); var temporary = !own && ResourceLoader.Exists($"res://models/stand_ins/{race.Id}.glb");
        return new Body(own ? race.Id : temporary ? $"stand_ins/{race.Id}" : "human", own || temporary, (float)size.Tall, (float)size.Wide, temporary);
    }

    /// <summary>Says once, when the game starts, which races don't have their final body, so nobody takes a stand-in for the real look or for a missing file.</summary>
    public static void Report(ContentSet content)
    {
        var bodies = content.Races.Values.Where(r => content.Config.Assumed.Slice.Bodies.ContainsKey(r.Id)).Select(r => (r.Id, Body: Of(content, r))).ToList();
        string List(Func<Body, bool> which) => string.Join(", ", bodies.Where(b => which(b.Body)).Select(b => b.Id)) is { Length: > 0 } names ? names : "none";
        GD.Print($"Bodies not final: temporary stand-in for {List(b => b.Temporary)}; the Human stands in for {List(b => !b.Own)}");
    }

    /// <summary>What a card says about a race: its skill, its limit, how much of that works here, and whether its body is still a stand-in.</summary>
    public static (string Traits, string Notes) Tell(ContentSet content, RaceDef race)
    {
        var body = Of(content, race); var skill = race.LockedSkill.Id;
        var traits = Ui.Word(content, "race.skill", content.Name("skill", skill), content.Text("skill", skill, "effect")) + "\n" + Ui.Word(content, "drift.limit", content.Text("race", race.Id, "hardLimit"));
        var notes = content.Strings[$"race.{race.Id}.now"];
        if (body.Temporary) notes += "\n" + Ui.Word(content, "race.temporary"); else if (!body.Own) notes += "\n" + Ui.Word(content, "race.stand_in");
        return (traits, notes);
    }
}
