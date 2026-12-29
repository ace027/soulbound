using System.Globalization;
using System.Text;

namespace Soulbound.Gates;

/// <summary>What the filter makes of a line.</summary>
/// <param name="Text">With stars over every word on the list.</param>
/// <param name="Refused">It has a word that is never sent at all.</param>
public readonly record struct Filtered(string Text, bool Starred, bool Refused);

/// <summary>
/// The word list for chat. The real one is a private file, because this repository is public. One entry in each line:
/// "turnip" is that word alone, "turnip*" also words that begin with it, "*turnip*" any word that has it inside, and "!" in front means that a line with it is never sent.
/// It also finds a word that is written with spaces or signs between its letters, with a letter repeated, or with digits, signs and foreign letters that look like its own.
/// </summary>
public sealed class Filter
{
    private readonly record struct Entry(string Letters, bool Before, bool After, bool Never);
    /// <summary>A letter of the line as it could be read, where it stands, and whether a word begins or ends there.</summary>
    private record struct Sign(char One, char Other, int At, bool First, bool Last) { public readonly bool Is(char letter) => One == letter || Other == letter; }

    /// <summary>By their first letter.</summary>
    private readonly Dictionary<char, Entry[]> _words;

    public Filter(IEnumerable<string> list) => _words = list.Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#').Select(l => { var never = l[0] == '!'; if (never) l = l[1..]; return new Entry(Letters(l), l.StartsWith('*'), l.EndsWith('*'), never); }).Where(e => e.Letters.Length > 1).GroupBy(e => e.Letters[0]).ToDictionary(g => g.Key, g => g.ToArray());

    private static string Letters(string word) => string.Concat(word.Normalize(NormalizationForm.FormD).Where(char.IsLetter).Select(char.ToLowerInvariant));

    /// <summary>What a sign could stand for. Nothing for one that only separates.</summary>
    private static string Could(char c) => c switch
    {
        'I' or '1' or '|' => "il", '!' => "il", '0' => "o", '3' or '€' => "e", '4' or '@' => "a", '5' or '$' => "s", '7' or '+' => "t", '8' => "b", '9' or '6' => "g", '2' => "z", '(' => "c", 'ß' => "s", 'ø' or 'Ø' => "o", 'ł' or 'Ł' => "l", 'ı' => "i",
        // Cyrillic and Greek letters that look like Latin ones.
        'а' or 'А' or 'α' or 'Α' => "a", 'в' or 'В' or 'Β' or 'β' => "b", 'с' or 'С' => "c", 'е' or 'Е' or 'Ε' or 'ε' => "e", 'н' or 'Н' or 'Η' => "h", 'і' or 'І' or 'ι' or 'Ι' => "il", 'ј' => "j", 'к' or 'К' or 'κ' or 'Κ' => "k", 'м' or 'М' or 'Μ' => "m", 'Ν' => "n", 'о' or 'О' or 'ο' or 'Ο' => "o",
        'р' or 'Р' or 'ρ' or 'Ρ' => "p", 'ѕ' or 'Ѕ' => "s", 'т' or 'Т' or 'τ' or 'Τ' => "t", 'υ' or 'μ' => "u", 'ν' => "v", 'х' or 'Х' or 'χ' or 'Χ' => "x", 'у' or 'У' or 'Υ' => "y", 'Ζ' => "z",
        _ => char.IsLetter(c) ? char.ToLowerInvariant(c).ToString() : "",
    };

    public Filtered Read(string line)
    {
        var signs = new List<Sign>(); var hits = new List<(int From, int To, bool Never)>();
        for (var i = 0; i < line.Length;)
        {
            if (char.IsWhiteSpace(line[i])) { i++; continue; } var end = i; while (end < line.Length && !char.IsWhiteSpace(line[end])) end++;
            // Signs at the end of a word are mostly just signs, as in "Hello!".
            var last = end; while (last > i && !char.IsLetterOrDigit(line[last - 1])) last--; var begin = signs.Count;
            for (var k = i; k < last; k++) foreach (var c in line[k].ToString().Normalize(NormalizationForm.FormKD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && Could(c) is { Length: > 0 } could) signs.Add(new(could[0], could[^1], k, false, false));
            if (signs.Count > begin) { signs[begin] = signs[begin] with { First = true }; signs[^1] = signs[^1] with { Last = true }; } i = end;
        }
        var all = signs.ToArray(); var room = new bool[all.Length]; var next = new bool[all.Length];
        for (var from = 0; from < all.Length; from++) foreach (var letter in all[from].One == all[from].Other ? [all[from].One] : new[] { all[from].One, all[from].Other }) if (_words.TryGetValue(letter, out var words)) foreach (var w in words) if ((all[from].First || w.Before) && Ends(all, from, w, room, next) is { } to)
        {
            // Of a word that only has it inside, everything goes, or the rest would still say what it was.
            var a = from; var b = to; while (w.Before && !all[a].First) a--; while (w.After && !all[b].Last) b++; hits.Add((all[a].At, all[b].At, w.Never));
        }
        if (hits.Count == 0) return new(line, false, false);
        var shown = line.ToCharArray(); foreach (var (a, b, _) in hits) for (var i = a; i <= b; i++) if (!char.IsWhiteSpace(shown[i])) shown[i] = '*'; return new(new string(shown), true, hits.Exists(h => h.Never));
    }

    /// <summary>Where a word that begins here ends, or null if it isn't there. Each of its letters may stand several times.</summary>
    private static int? Ends(Sign[] signs, int from, Entry w, bool[] room, bool[] next)
    {
        if (w.Letters.Length > signs.Length - from) return null;
        // Every place where the word so far could have ended, between low and high.
        var low = from; var high = from; room[from] = true; while (high + 1 < signs.Length && signs[high + 1].Is(w.Letters[0])) room[++high] = true;
        foreach (var letter in w.Letters.AsSpan(1))
        {
            var least = -1; var most = -1; var on = false;
            for (var k = low + 1; k < signs.Length && (k <= high + 1 || on); k++) { on = signs[k].Is(letter) && (on || k - 1 <= high && room[k - 1]); next[k] = on; if (on) { if (least < 0) least = k; most = k; } }
            if (least < 0) return null; (room, next) = (next, room); low = least; high = most;
        }
        // Across several words it only counts from the beginning of one to the end of another, or "grass hopper" would hide what nobody wrote.
        for (var to = high; to >= low; to--) { if (!room[to]) continue; var apart = false; for (var k = from + 1; k <= to; k++) apart |= signs[k].First; if (apart ? signs[from].First && signs[to].Last : signs[to].Last || w.After) return to; }
        return null;
    }

    /// <summary>A line as it may be passed on: nothing invisible, nothing that turns the text around, no towers of accents. Null if nothing is left.</summary>
    public static string? Clean(string text)
    {
        var clean = new StringBuilder(); var marks = 0;
        foreach (var rune in text.Normalize(NormalizationForm.FormC).EnumerateRunes())
        {
            var kind = Rune.GetUnicodeCategory(rune); if (kind is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark) { if (++marks > 2) continue; } else marks = 0;
            if (Rune.IsWhiteSpace(rune)) { if (clean.Length > 0 && clean[^1] != ' ') clean.Append(' '); }
            else if (kind is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.PrivateUse or UnicodeCategory.Surrogate or UnicodeCategory.OtherNotAssigned)) clean.Append(rune);
        }
        return clean.ToString().Trim() is { Length: > 0 } left ? left : null;
    }
}
