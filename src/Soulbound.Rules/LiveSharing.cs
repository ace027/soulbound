namespace Soulbound.Rules;

/// <summary>
/// A meal shared by two players: what Gourmet is for. The cook offers, the guest agrees, both eat a dish of the same kind from the cook's bag, and as long as the guest's meal works they have one of the cook's simple skills.
/// Who stands near whom, and whether the guest has said yes, is asked by the server. Alone there is nobody to share with, so the skill does nothing there.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>How long an offer stands, in seconds.</summary>
    public const double OfferSeconds = 10;
    private string? _dish, _lending;

    /// <summary>The dishes of which there is one for each of the two, the dearest first.</summary>
    public IReadOnlyList<string> Shareable => Life.Belongings is not { } own || !Powers.MealsLend.Any() ? []
        : [.. own.Goods.Where(g => g.Value >= 2 && IsDish(g.Key)).Select(g => g.Key).OrderByDescending(id => Outfit.Price(_c, _c.Materials[id])).ThenBy(id => id, StringComparer.Ordinal)];
    /// <summary>Whether this is a dish somebody has cooked. What was found on the way is no meal for a guest.</summary>
    public bool IsDish(string id) => _c.Materials.GetValueOrDefault(id) is { Use.Meal: not null, Kind: not "forage" };
    /// <summary>What the cook would share now, and what it would lend: what they picked, or else the best dish and the first skill.</summary>
    public (string Dish, string Skill)? Shares
    {
        get
        {
            var dishes = Shareable; if (dishes.Count == 0) return null; var skills = Powers.MealsLend.ToList();
            return (_dish is { } d && dishes.Contains(d) ? d : dishes[0], _lending is { } s && skills.Contains(s) ? s : skills[0]);
        }
    }
    /// <summary>The cook picks the dish and the skill.</summary>
    public void PickToShare(string dish, string skill) => (_dish, _lending) = (dish, skill);

    /// <summary>Nothing is in the way of a meal: on their feet, out of a fight, with free hands.</summary>
    public bool MayEat => !Stuck && AtPeace && Time >= _busyUntil && !Dodging && Outfit.Helps(Life) > 0;
    /// <summary>Whether this cook can offer this dish with this skill.</summary>
    public bool CanShare(string dish, string skill) => MayEat && Shareable.Contains(dish) && Powers.MealsLend.Contains(skill);
    /// <summary>Whether this one already has the skill by themselves. Lending it would do nothing, so the dish is kept.</summary>
    public bool HasAwake(string skill) => Life.Skills.ContainsKey(skill) && !Asleep(skill);

    /// <summary>Both eat, in the same moment. False, and nothing is used up, if anything has changed since the offer.</summary>
    public static bool ShareMeal(LiveCombat cook, LiveCombat guest, string dish, string skill)
    {
        if (cook == guest || cook.Mirrors || guest.Mirrors || !cook.CanShare(dish, skill) || !guest.MayEat || guest.HasAwake(skill)) return false;
        Spend(cook.Life.Belongings!, dish, 2); foreach (var one in new[] { cook, guest }) { one.StopGathering(); one.LowerGuard(); one.Works(dish, cook._c.Materials[dish].Use!, null); }
        guest.Powers.Eats(skill); cook.Took?.Invoke(dish); guest.Took?.Invoke(dish); return true;
    }

    private void KeepSharing(Keeper k)
    {
        _dish = k.It(_dish); _lending = k.It(_lending); var lent = Powers.Lent; var skill = k.It(lent?.Skill); var until = k.It(lent?.Until ?? 0); if (k.Loading) Powers.Lends(skill, until);
    }
}
