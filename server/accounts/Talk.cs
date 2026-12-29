using System.Buffers.Binary;

namespace Soulbound.Accounts;

/// <summary>What a game asks of the gate.</summary>
public enum Ask : byte { Join = 1, SignIn, Name, Enter, Ping, Say, Set, Block, Report, Region, Stand }

/// <summary>What the gate answers. Three come by themselves: Taken, when somebody else has signed in to the same account; Out, when a moderator has ended it; and Line, when somebody has written.</summary>
public enum Answer : byte { In = 1, Entry, Pong, No, Taken, Done, Line, Out }

/// <summary>Why the gate says no. The game has words for each.</summary>
public enum Why : byte { Trouble = 1, OtherVersion, SignInLetters, SignInTaken, PasswordShort, PasswordLong, PasswordCommon, WrongPair, Wait, NameLetters, NameLength, NameRefused, NameTaken, HasName, NoName, NotSignedIn, Unreachable,
    ChatEmpty, ChatLong, ChatFast, ChatQuiet, ChatWord, ChatNobody, ChatNowhere, ChatOff, Muted, WorldBan, AccountBan, ReportOld, ReportMany, BlockNobody, BlockMany }

/// <summary>Whom a line reaches: players within 30 m, everybody in the region, everybody in the world, or one soul. Party and covenant come later.</summary>
public enum Channel : byte { Say = 1, Region, World, Whisper }

/// <summary>Whose whispers somebody takes.</summary>
public enum Whispers : byte { All, Known, None }

/// <summary>How a player wants to be written to.</summary>
/// <param name="Strict">Lines with a filtered word aren't shown at all, instead of with stars.</param>
/// <param name="Off">No chat at all.</param>
public readonly record struct ChatWishes(Whispers Whispers = Whispers.All, bool Strict = false, bool Off = false);

/// <summary>A line of chat as a player sees it.</summary>
/// <param name="Id">For reporting it.</param>
/// <param name="To">Whom a whisper was for, in the copy its writer gets. Empty otherwise.</param>
public sealed record ChatLine(long Id, Channel Channel, string From, string To, string Text);

public enum Reason : byte { Insult = 1, Hate, Sexual, Threat, Personal, Spam, Cheating, Name, Other }

public static class ChatRules { public const int MostLetters = 200, Meters = 30, MostBlocked = 200; }


/// <summary>The right to enter a region with this account's soul. The key is known to this game and to the servers only, and every message between the game and the region is encrypted with it.</summary>
/// <param name="Region">Where the region listens, as address and port.</param>
public sealed record Entry(ulong Id, byte[] Key, string Region, string Name);

/// <summary>
/// Messages over an encrypted connection: their length, their kind, and what belongs to it. They come from strangers, so anything too long or cut short ends the connection. Only a region that has shown its pass may send more at once.
/// </summary>
public static class Talk
{
    /// <summary>A gate and a game of different versions don't talk to each other.</summary>
    public const byte Format = 2;
    public const int MostBytes = 8192;

    public const int MostRegionBytes = 65536;

    public static byte[] Frame(byte kind, Action<BinaryWriter>? what = null, int most = MostBytes)
    {
        var room = new MemoryStream(); using var w = new BinaryWriter(room); w.Write(0); w.Write(kind); what?.Invoke(w); w.Flush();
        var bytes = room.ToArray(); if (bytes.Length - 4 > most) throw new ArgumentException("the message is too long");
        BinaryPrimitives.WriteInt32LittleEndian(bytes, bytes.Length - 4); return bytes;
    }

    /// <summary>The next message, or null if the other side has hung up between two of them.</summary>
    public static async Task<(byte Kind, BinaryReader What)?> Read(Stream from, CancellationToken stop, int most = MostBytes)
    {
        var head = new byte[4]; var got = await from.ReadAtLeastAsync(head, 4, throwOnEndOfStream: false, stop); if (got == 0) return null; if (got < 4) throw new EndOfStreamException();
        var length = BinaryPrimitives.ReadInt32LittleEndian(head); if (length < 1 || length > most) throw new InvalidDataException("no message is this long");
        var body = new byte[length]; await from.ReadExactlyAsync(body, stop);
        return (body[0], new BinaryReader(new MemoryStream(body, 1, length - 1)));
    }
}
