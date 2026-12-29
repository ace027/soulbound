using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Soulbound.Accounts;

namespace Soulbound.Gates;

/// <summary>
/// Which passwords are good enough, and the slow hash that is kept of them: PBKDF2 with HMAC-SHA256 and 600,000 rounds, as OWASP recommends when Argon2id isn't at hand. .NET has it built in.
/// </summary>
/// <param name="common">Passwords that are known to be tried first. A real list can be put beside the secrets; without it, only the patterns below are refused.</param>
public sealed class Passwords(IEnumerable<string> common, int rounds = Passwords.Rounds)
{
    public const int Least = 12, Most = 128, Rounds = 600_000;
    private const int Salt = 16, Hash = 32;
    /// <summary>Everything in a password beyond what a guesser tries first must be at least this long.</summary>
    private const int LeastOfItsOwn = 6;
    private static readonly string[] Easy = ["password", "passwort", "soulbound", "letmein", "welcome", "iloveyou", "admin", "dragon", "monkey", "football", "baseball"];
    private static readonly string[] Rows = ["qwertyuiop", "asdfghjkl", "zxcvbnm", "1234567890"];
    private readonly HashSet<string> _common = [.. common.Select(p => Plain(p).ToLowerInvariant())];
    private readonly byte[] _nobody = Make("nobody has this password", rounds);

    /// <summary>The same password can be typed in more than one way, for example an accent as a letter of its own.</summary>
    private static string Plain(string password) => password.Normalize(NormalizationForm.FormKC);

    public Why? Check(string password, string signIn)
    {
        if (!Sound(password)) return Why.PasswordCommon;
        var p = Plain(password); if (p.Length < Least) return Why.PasswordShort; if (p.Length > Most) return Why.PasswordLong;
        p = p.ToLowerInvariant(); if (_common.Contains(p)) return Why.PasswordCommon;
        var own = p.Replace(signIn.ToLowerInvariant(), ""); foreach (var word in Easy) own = own.Replace(word, "");
        var count = 0; for (var i = 0; i < own.Length; i++) if (i == 0 || !Follows(own[i - 1], own[i])) count++;
        return count < LeastOfItsOwn || own.Distinct().Count() < 5 ? Why.PasswordCommon : null;
    }

    /// <summary>Half a character can't be normalized.</summary>
    private static bool Sound(string s) { for (var i = 0; i < s.Length; i++) if (char.IsSurrogate(s[i]) && !(char.IsSurrogatePair(s, i) && ++i > 0)) return false; return true; }

    /// <summary>The same key again, or the next one in the alphabet, in counting or on the keyboard.</summary>
    private static bool Follows(char a, char b) => a == b || Math.Abs(a - b) == 1 && char.IsLetterOrDigit(a) && char.IsLetterOrDigit(b) || Array.Exists(Rows, r => r.IndexOf(a) is >= 0 and var i && r.IndexOf(b) is >= 0 and var j && Math.Abs(i - j) == 1);

    public byte[] Make(string password) => Make(password, rounds);

    // rounds 4 | salt 16 | hash 32, so that the number of rounds can go up later.
    private static byte[] Make(string password, int rounds)
    {
        var kept = new byte[4 + Salt + Hash]; BinaryPrimitives.WriteInt32LittleEndian(kept, rounds); RandomNumberGenerator.Fill(kept.AsSpan(4, Salt));
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(Plain(password)), kept.AsSpan(4, Salt), kept.AsSpan(4 + Salt), rounds, HashAlgorithmName.SHA256); return kept;
    }

    /// <summary>Is this the password? Takes as long for an account that doesn't exist, so that nobody can find out which ones do.</summary>
    /// <param name="kept">What was kept of it, or null if there is no such account.</param>
    public bool Fits(string password, byte[]? kept)
    {
        var against = kept ?? _nobody; var sound = Sound(password) && password.Length <= Most * 4; var got = new byte[Hash];
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(sound ? Plain(password) : ""), against.AsSpan(4, Salt), got, BinaryPrimitives.ReadInt32LittleEndian(against), HashAlgorithmName.SHA256);
        return CryptographicOperations.FixedTimeEquals(got, against.AsSpan(4 + Salt)) & kept is not null & sound;
    }
}
