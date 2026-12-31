namespace Soulbound.Rules;

/// <summary>
/// The plate of a Gourmet: a cooked dish also lends whoever eats it one simple skill, for as long as the meal works. It is one they have begun to earn in this life and don't have yet, so the choice gives nothing away that they couldn't know of.
/// A dish for a guest, who then has one of the cook's own skills, waits for the shared world. <see cref="GeneralPowers.MealsLend"/> holds the rule for it.
/// </summary>
public sealed partial class LiveCombat
{
    private string? _lending;

    /// <summary>What a dish could lend this cook now, the closest to being earned first. Empty without the skill for it.</summary>
    public IReadOnlyList<string> Lendable => !Powers.LendsToTheCook ? []
        : [.. _c.GeneralSkills.ById.Values.Where(GeneralSkills.Lends).Select(s => _c.Skills.GetValueOrDefault(s.Id)).OfType<SkillDef>().Where(s => !LifeEngine.Knows(Life, s.Id) && Life.CanLearn(s))
            .Select(s => (s.Id, Way: Toward(s))).Where(s => s.Way is { Have: > 0, Need: > 0 }).OrderByDescending(s => s.Way.Have / s.Way.Need).ThenBy(s => s.Id, StringComparer.Ordinal).Select(s => s.Id)];
    /// <summary>What the next dish lends: what the cook has picked, or else the first of them.</summary>
    public string? Lending => Lendable is { Count: > 0 } all ? _lending is { } picked && all.Contains(picked) ? picked : all[0] : null;
    /// <summary>The cook picks another one.</summary>
    public void PickToLend(string skill) => _lending = skill;
    /// <summary>Whether this is a dish somebody has cooked. What was found on the way is none.</summary>
    public bool IsDish(string id) => _c.Materials.GetValueOrDefault(id) is { Use.Meal: not null, Kind: not "forage" };

    private void KeepLending(Keeper k)
    {
        _lending = k.It(_lending); var lent = Powers.Lent; var skill = k.It(lent?.Skill); var until = k.It(lent?.Until ?? 0); if (k.Loading) Powers.Lends(skill, until);
    }
}
