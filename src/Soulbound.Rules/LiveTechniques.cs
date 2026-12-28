using System.Globalization;
using System.Text.RegularExpressions;

namespace Soulbound.Rules;

/// <summary>
/// The melee and defense skills that only the played game has: the deeds that earn them and what they do in a fight. Their numbers are in assumed.liveTechniques, one block for each skill.
/// The rest of <see cref="LiveCombat"/> only calls in here. How to add another one: .claude/skills/add-skill.
/// </summary>
public sealed partial class LiveCombat
{
    private const string Counterblow = "counterblow", SecondWind = "second_wind";
    private double _stoppedAt = double.NegativeInfinity, _counterReadyAt = double.NegativeInfinity;
    private bool _gasping, _windSpent;

    /// <summary>A passive skill has just done something worth showing.</summary>
    public event Action<string>? SkillStirred;
    /// <summary>A deed was finished outside a fight. These are the skills it earned.</summary>
    public event Action<IReadOnlyList<string>>? EarnedInPeace;

    private double Number(string skill, string name) => _c.Config.Assumed.LiveTechniques.Skills[skill][name];
    private double Number(string skill, string name, double otherwise) => _c.Config.Assumed.LiveTechniques.Skills.GetValueOrDefault(skill)?.GetValueOrDefault(name, otherwise) ?? otherwise;

    /// <summary>The moment for a passive skill has come. True if this life knows it and it isn't dormant. A dormant one wakes, and works the next time.</summary>
    private bool Stirs(string id)
    {
        var awake = LifeEngine.IsActive(Life, id); LifeEngine.Touch(Life, id);
        return awake;
    }

    // ---- strikes ---------------------------------------------------------------

    /// <summary>How long a strike takes. Unless its numbers say otherwise, as long as the simulator's one attack.</summary>
    private double StrikeSeconds(string id) => Number(id, "seconds", Assumed.PlayerAttackIntervalSeconds);
    /// <summary>Whether a strike throws its foe off balance. A spell's touch never does.</summary>
    public bool Staggers(string id) => !IsSpell(id) && Number(id, "staggers", 1) > 0;
    private bool IgnoresArmor(string id) => Number(id, "ignoresArmor", 0) > 0;

    // ---- Counterblow -------------------------------------------------------------

    /// <summary>A guard has just stopped a blade or a body.</summary>
    private void Stopped() => _stoppedAt = Time;
    private bool RightAfterABlock => Time - _stoppedAt <= Number(Counterblow, "windowSeconds");

    /// <summary>The swing that answers a block, or null when the next swing is like any other. It is quick and worth a full attack, and stands outside the chain.</summary>
    private Swing? Counter()
    {
        if (!RightAfterABlock || Time < _counterReadyAt || !Stirs(Counterblow)) return null;
        LowerGuard(); var seconds = Number(Counterblow, "swingSeconds"); _stoppedAt = double.NegativeInfinity; _counterReadyAt = Time + Number(Counterblow, "gapSeconds");
        _busyUntil = _lastSwingEnd = Time + seconds;
        return CurrentSwing = new Swing(0, seconds, 1) { Counter = true };
    }

    /// <summary>Whether a swing starting now answers a block. Each block is answered once.</summary>
    private bool TakeAnswer() { var answers = RightAfterABlock; _stoppedAt = double.NegativeInfinity; return answers; }

    private void SwingLanded(Swing swing, Foe foe)
    {
        if (swing.Answers) { swing.Answers = false; Life.Bump(LiveCounters.BlocksAnswered); }
        if (swing.Counter) { _provoked.Add(foe); if (swing.Landed.Count == 1) CountUse(Counterblow); }
    }

    // ---- Second Wind -------------------------------------------------------------

    /// <summary>A blow got through, and the player still stands.</summary>
    private void AfterBlow(Foe foe, Stats stats)
    {
        if (Life.Hp < Number(SecondWind, "gaspBelowHp") * stats.MaxHp) _gasping = true;
        GiftAfterBlow(foe, stats);
        // The birthright of the same name is the stronger of the two, and two effects of one name never stack.
        if (_windSpent || Life.Hp >= Number(SecondWind, "belowHp") * stats.MaxHp || Borrowing || Holds(SecondWind) || !Stirs(SecondWind)) return;
        _windSpent = true; Life.Hp += Number(SecondWind, "heal") * stats.MaxHp; CountUse(SecondWind); SkillStirred?.Invoke(SecondWind);
    }

    /// <summary>Back from the brink: a foe's blow left almost nothing, and the player is well again without having fallen.</summary>
    private void CatchBreath()
    {
        if (!_gasping) return;
        if (Fallen) { _gasping = false; return; }
        if (Life.Hp < Number(SecondWind, "wellAboveHp") * LifeEngine.Derive(Life).MaxHp) return;
        _gasping = false; Life.Bump(LiveCounters.Recoveries);
        if (!InFight && LifeEngine.CheckUnlocks(Life) is { Count: > 0 } earned) EarnedInPeace?.Invoke(earned);   // in a fight, skills are earned when it ends
    }

    // ---- Feint -------------------------------------------------------------------

    /// <summary>A foe's own attack found nothing. Spells aren't baited, only blades and bodies.</summary>
    private void Baited(bool melee) { if (melee) Life.Bump(LiveCounters.BlowsBaited); }
}

/// <summary>What the cards say about these skills.</summary>
public static partial class TechniqueCards
{
    [GeneratedRegex(@"\{(\w+)(%?)\}")] private static partial Regex Named();

    /// <summary>The text of a skill with its numbers filled in: {heal%} is the number "heal" as a percentage, and {price} is what the skill costs. Null if the skill has no numbers here.</summary>
    public static string? Text(ContentSet c, string skill)
    {
        if (!c.Config.Assumed.LiveTechniques.Skills.TryGetValue(skill, out var numbers) || !c.Strings.TryGetValue($"skill.{skill}.now", out var text)) return null;
        return Named().Replace(text, m =>
        {
            var value = m.Groups[1].Value == "price" ? Math.Ceiling(Formulas.WillCost(c.Config.Spec.Will, c.Skills[skill].Power ?? 0)) : numbers.TryGetValue(m.Groups[1].Value, out var n) ? n : throw new InvalidDataException($"skill {skill}: its text asks for '{m.Groups[1].Value}', which has no number");
            return (m.Groups[2].Length > 0 ? value * 100 : value).ToString("0.##", CultureInfo.InvariantCulture);
        });
    }
}
