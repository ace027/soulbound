using System.Globalization;
using System.Text;

namespace Soulbound.Accounts;

/// <summary>
/// What a soul may be called. A soul has one name for all its lives, and no two souls have names that look alike.
/// </summary>
/// <param name="reserved">Names that belong to the game, such as its people and places. Nobody may have one of these or one that looks like it.</param>
/// <param name="refused">Words that may not stand anywhere in a name. The real list is not in this repository, because the repository is public.</param>
public sealed class SoulNames(IEnumerable<string> reserved, IEnumerable<string> refused)
{
    public const int Least = 3, Most = 16;
    private readonly HashSet<string> _reserved = [.. reserved.Select(Key).Where(k => k.Length > 0)];
    private readonly string[] _refused = [.. refused.Select(Key).Where(k => k.Length > 0).Distinct()];

    /// <summary>What is wrong with a name, or null if a soul may have it. Whether another soul already has it, only the database knows.</summary>
    public Why? Check(string name)
    {
        if (Letters(name) is not { } wrong) return Bad(Key(name));
        return wrong;
    }

    private Why? Bad(string key) => _reserved.Contains(key) || Array.Exists(_refused, key.Contains) ? Why.NameRefused : null;

    /// <summary>What a game can say about a name before it asks: its length and its letters.</summary>
    public static Why? Letters(string name)
    {
        // Composed letters only, so that a name is as long as it looks and nothing hides in it.
        if (!name.IsNormalized(NormalizationForm.FormC) || !name.All(c => char.IsAsciiLetter(c) || c is >= 'À' and <= 'ž' and not ('×' or '÷'))) return Why.NameLetters;
        return name.Length is < Least or > Most ? Why.NameLength : null;
    }

    /// <summary>The same for all names that are easily taken for one another: without case and accents, and with letters that look alike made one.</summary>
    public static string Key(string name)
    {
        var plain = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || !char.IsLetter(c)) continue;
            plain.Append(char.ToLowerInvariant(c) switch { 'ø' => "o", 'ł' or 'l' or 'ı' or 'j' => "i", 'đ' or 'ð' => "d", 'ħ' => "h", 'ŧ' => "t", 'ß' => "ss", 'æ' => "ae", 'œ' => "oe", 'þ' => "p", 'ĸ' => "k", 'ŋ' => "n", var x => x.ToString() });
        }
        return plain.Replace("rn", "m").Replace("vv", "w").ToString();
    }
}
