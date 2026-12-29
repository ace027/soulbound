using System.Text.Json;
using Soulbound.Accounts;

namespace Soulbound.Gates;

/// <summary>
/// The lists a gate reads at its start. The words nobody may have in a name, the words the chat hides and the most common passwords are private files beside the game's secrets, one entry in each line, which git ignores. Without them the gate still works, and says so.
/// </summary>
public static class Lists
{
    public const string Words = "private/words.txt", Common = "private/passwords.txt", Chat = "private/chat-words.txt";
    /// <summary>Who could be taken for somebody who has a say.</summary>
    private static readonly string[] Staff = ["Admin", "Administrator", "Moderator", "GameMaster", "Developer", "Support", "System", "Server", "Soulbound", "Everyone", "Nobody", "Unknown"];
    /// <summary>The strings that name somebody or something in the world a player could be taken for.</summary>
    private static readonly string[] Named = ["person", "faction", "race", "creature", "region", "area", "outpost", "title"];

    public static SoulNames Names(string data)
    {
        using var strings = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "strings.en.json")));
        var world = strings.RootElement.GetProperty("strings").EnumerateObject().Where(s => s.Name.EndsWith(".name") && Named.Contains(s.Name.Split('.')[0])).Select(s => s.Value.GetString()!);
        return new([.. Staff, .. world], Lines(data, Words));
    }

    public static Filter Filter(string data) => new(Lines(data, Chat));
    public static Passwords Passwords(string data) => new(Lines(data, Common));

    /// <summary>What is missing, for whoever starts the gate.</summary>
    public static IEnumerable<string> Missing(string data) => new[] { Words, Common, Chat }.Where(f => !File.Exists(Path.Combine(data, f)));

    private static string[] Lines(string data, string file) { var path = Path.Combine(data, file); return File.Exists(path) ? [.. File.ReadAllLines(path).Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#')] : []; }
}
