using System.Buffers.Binary;

namespace Soulbound.Accounts;

/// <summary>What a game asks of the gate.</summary>
public enum Ask : byte { Join = 1, SignIn, Name, Enter, Ping }

/// <summary>What the gate answers. Taken comes by itself, when somebody else has signed in to the same account.</summary>
public enum Answer : byte { In = 1, Entry, Pong, No, Taken }

/// <summary>Why the gate says no. The game has words for each.</summary>
public enum Why : byte { Trouble = 1, OtherVersion, SignInLetters, SignInTaken, PasswordShort, PasswordLong, PasswordCommon, WrongPair, Wait, NameLetters, NameLength, NameRefused, NameTaken, HasName, NoName, NotSignedIn, Unreachable }

/// <summary>The right to enter a region with this account's soul. The key is known to this game and to the servers only, and every message between the game and the region is encrypted with it.</summary>
/// <param name="Region">Where the region listens, as address and port.</param>
public sealed record Entry(ulong Id, byte[] Key, string Region, string Name);

/// <summary>
/// Messages over an encrypted connection: their length, their kind, and what belongs to it. They come from strangers, so anything too long or cut short ends the connection.
/// </summary>
public static class Talk
{
    /// <summary>A gate and a game of different versions don't talk to each other.</summary>
    public const byte Format = 1;
    public const int MostBytes = 2048;

    public static byte[] Frame(byte kind, Action<BinaryWriter>? what = null)
    {
        var room = new MemoryStream(); using var w = new BinaryWriter(room); w.Write(0); w.Write(kind); what?.Invoke(w); w.Flush();
        var bytes = room.ToArray(); if (bytes.Length - 4 > MostBytes) throw new ArgumentException("the message is too long");
        BinaryPrimitives.WriteInt32LittleEndian(bytes, bytes.Length - 4); return bytes;
    }

    /// <summary>The next message, or null if the other side has hung up between two of them.</summary>
    public static async Task<(byte Kind, BinaryReader What)?> Read(Stream from, CancellationToken stop)
    {
        var head = new byte[4]; var got = await from.ReadAtLeastAsync(head, 4, throwOnEndOfStream: false, stop); if (got == 0) return null; if (got < 4) throw new EndOfStreamException();
        var length = BinaryPrimitives.ReadInt32LittleEndian(head); if (length is < 1 or > MostBytes) throw new InvalidDataException("no message is this long");
        var body = new byte[length]; await from.ReadExactlyAsync(body, stop);
        return (body[0], new BinaryReader(new MemoryStream(body, 1, length - 1)));
    }
}
