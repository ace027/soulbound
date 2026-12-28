using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// The body a race walks in. A race gets its own as soon as models/RACE.glb exists; until then the Human stands in, at the race's size.
/// Sizes are for looks, the camera and what the body bumps into. They never change speed, reach or damage.
/// </summary>
public sealed record Body(string Model, bool Own, float Tall, float Wide)
{
    /// <summary>What to stretch the model by. A race's own model is made at its real size.</summary>
    public Vector3 Stretch => Own ? Vector3.One : new Vector3(Wide, Tall, Wide);

    /// <summary>How long its steps are against the clips' own. Clips made for the body itself fit as they are.</summary>
    public float Step => Own ? 1 : Tall;

    public static Body Of(ContentSet content, RaceDef race)
    {
        var size = content.Config.Assumed.Slice.BodyOf(race); var own = ResourceLoader.Exists($"res://models/{race.Id}.glb");
        return new Body(own ? race.Id : "human", own, (float)size.Tall, (float)size.Wide);
    }

    /// <summary>What a card says about a race: its skill, its limit, how much of that works here, and whether its body is still a stand-in.</summary>
    public static (string Traits, string Notes) Tell(ContentSet content, RaceDef race)
    {
        var body = Of(content, race); var skill = race.LockedSkill.Id;
        var traits = Ui.Word(content, "race.skill", content.Name("skill", skill), content.Text("skill", skill, "effect")) + "\n" + Ui.Word(content, "drift.limit", content.Text("race", race.Id, "hardLimit"));
        var notes = content.Strings[$"race.{race.Id}.now"];
        if (!body.Own) notes += "\n" + Ui.Word(content, "race.stand_in");
        return (traits, notes);
    }
}
