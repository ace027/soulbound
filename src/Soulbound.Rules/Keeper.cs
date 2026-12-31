namespace Soulbound.Rules;

/// <summary>
/// Writes something down, or reads it back, with the same lines of code: <c>Time = k.It(Time)</c> saves the time when saving and sets it when loading.
/// So the two can't fall out of step. Raise a part's version when its layout changes, and guard what was added with <see cref="Since"/>.
/// </summary>
public sealed class Keeper
{
    private readonly BinaryWriter? _w;
    private readonly BinaryReader? _r;
    private readonly List<Foe> _foes = [];
    private readonly int _version;

    private Keeper(ContentSet content, BinaryWriter? w, BinaryReader? r, int version) { Content = content; _w = w; _r = r; _version = version; }

    public ContentSet Content { get; }
    public bool Loading => _r is not null;
    /// <summary>Set by a part that knows the rest of what it reads is of no use.</summary>
    public bool Enough { get; set; }
    /// <summary>Whether what is being read was written by at least this version of the part. Always true when saving.</summary>
    public bool Since(int version) => _version >= version;

    /// <summary>Save one part as bytes, its version first.</summary>
    public static byte[] Save(ContentSet content, byte version, Action<Keeper> part)
    {
        using var room = new MemoryStream(); using var w = new BinaryWriter(room);
        w.Write(version); part(new Keeper(content, w, null, version)); w.Flush();
        return room.ToArray();
    }

    /// <summary>Read a part back. <paramref name="newest"/> is the latest version this program knows.</summary>
    public static void Load(ContentSet content, byte[] saved, byte newest, Action<Keeper> part)
    {
        using var room = new MemoryStream(saved); using var r = new BinaryReader(room);
        var version = r.ReadByte(); if (version > newest) throw new NewerSaveException(); if (version == 0) throw new InvalidDataException("a saved part has version 0");
        var k = new Keeper(content, null, r, version); part(k);
        if (!k.Enough && room.Position != room.Length) throw new InvalidDataException($"{room.Length - room.Position} bytes of a saved part were left over");
    }

    public bool It(bool v) { if (_r is not null) return _r.ReadBoolean(); _w!.Write(v); return v; }
    public int It(int v) { if (_r is not null) return _r.ReadInt32(); _w!.Write(v); return v; }
    public long It(long v) { if (_r is not null) return _r.ReadInt64(); _w!.Write(v); return v; }
    public ulong It(ulong v) { if (_r is not null) return _r.ReadUInt64(); _w!.Write(v); return v; }
    public float It(float v) { if (_r is not null) return _r.ReadSingle(); _w!.Write(v); return v; }
    public double It(double v) { if (_r is not null) return _r.ReadDouble(); _w!.Write(v); return v; }
    /// <summary>A text, or null.</summary>
    public string? It(string? v)
    {
        if (_r is not null) return _r.ReadBoolean() ? _r.ReadString() : null;
        _w!.Write(v is not null); if (v is not null) _w.Write(v);
        return v;
    }
    public string Text(string v) => It(v) ?? throw new InvalidDataException("a text is missing");
    public T Pick<T>(T v) where T : struct, Enum
    {
        var value = (T)Enum.ToObject(typeof(T), It(Convert.ToInt32(v)));
        return Enum.IsDefined(value) ? value : throw new InvalidDataException($"{value} is no {typeof(T).Name}");
    }

    /// <summary>A piece of gear. Only for parts whose version is that of the life.</summary>
    public Gear It(Gear g) { if (_r is not null) return SavedLife.ReadGear(_r, (byte)_version); SavedLife.Write(_w!, g); return g; }

    /// <summary>A list, set or map, each item in turn and in its order.</summary>
    public void All<T>(ICollection<T> items, Func<T, T> each)
    {
        if (!Loading && items.Any(i => Passing(i))) items = [.. items.Where(i => !Passing(i))];
        var n = It(items.Count); if (n < 0) throw new InvalidDataException("a list has less than nothing in it");
        if (!Loading) { foreach (var i in items) each(i); return; }
        items.Clear(); for (; n > 0; n--) items.Add(each(default!));
    }
    public void All(ICollection<string> items) => All(items, Text!);
    /// <summary>A map. What was kept about somebody who had left by then has nobody to belong to, so it is let go when loading.</summary>
    public void All<TKey, T>(IDictionary<TKey, T> map, Func<TKey, TKey> key, Func<T, T> value) where TKey : notnull
    {
        if (Loading)
        {
            var n = It(0); if (n < 0) throw new InvalidDataException("a map has less than nothing in it");
            map.Clear(); for (; n > 0; n--) { var k = key(default!); var v = value(default!); if (k is not null) map.Add(k, v); }
            return;
        }
        All(map.Keys.Any(i => Passing(i)) ? [.. map.Where(i => !Passing(i.Key))] : (ICollection<KeyValuePair<TKey, T>>)map, i => { var k = key(i.Key); return new(k, value(i.Value)); });
    }

    /// <summary>What a boss called or made belongs to its fight only, and comes anew when that is picked up again. So no save has it, wherever it is spoken of.</summary>
    private static bool Passing(object? it) => it is Foe { CalledBy: not null };

    /// <summary>Something that may not be there. <paramref name="part"/> gets it, or a null to fill in when loading.</summary>
    public T? Maybe<T>(T? v, Func<T?, T> part) where T : class => It(v is not null) ? part(v) : null;

    /// <summary>A creature. Everything that points to the same one still does after loading.</summary>
    public Foe? It(Foe? foe)
    {
        if (!Loading && Passing(foe)) { It(-1); return foe; }   // the running play keeps it
        var at = It(foe is null ? -1 : _foes.IndexOf(foe) is >= 0 and var known ? known : _foes.Count);
        if (at < 0) return null;
        if (at < _foes.Count) return _foes[at];
        if (at > _foes.Count) throw new InvalidDataException("a creature is missing");
        var def = Text(foe?.Def.Id!); var level = It(foe?.Level ?? 0); var lf = It(foe?.Lf ?? 0); var maxHp = It(foe?.MaxHp ?? 0); var armor = It(foe?.Armor ?? 0);
        foe ??= new Foe { Def = Content.Creatures.GetValueOrDefault(def) ?? throw new UnknownContentException(def), Level = level, Lf = lf, MaxHp = maxHp, Armor = armor }; _foes.Add(foe);
        foe.Hp = It(foe.Hp); foe.NextAttack = It(foe.NextAttack); foe.Manifestation = It(foe.Manifestation); if (Since(8)) { foe.GaveUp = It(foe.GaveUp); foe.Spared = It(foe.Spared); } if (Since(27)) foe.Withstood = It(foe.Withstood);
        if (Since(11)) { foe.ForQuest = It(foe.ForQuest); foe.Raids = It(foe.Raids); foe.Empty = It(foe.Empty); }
        if (Since(12)) foe.Who = It(foe.Who);
        if (Since(13)) { foe.Person = It(foe.Person); foe.Side = It(foe.Side); foe.Patrol = It(foe.Patrol); }
        if (Since(15)) foe.Robbed = It(foe.Robbed);
        if (Since(35)) { foe.Corroded = It(foe.Corroded); foe.Dulled = It(foe.Dulled); foe.WornUntil = It(foe.WornUntil); }
        return foe;
    }
    /// <summary>A creature that must be there.</summary>
    public Foe Who(Foe? foe) => It(foe) ?? throw new InvalidDataException("a creature is missing");
}

/// <summary>A save made by a newer version of the game. It is fine, but this version can't read it.</summary>
public sealed class NewerSaveException() : Exception("saved by a newer version of the game");

/// <summary>A save names something the game's data no longer has. It is fine as well, so it is left alone.</summary>
public sealed class UnknownContentException(string what) : Exception($"the game no longer has '{what}'");

/// <summary>Luck whose place can be saved, so that loading never rolls the same dice again. The numbers come from SplitMix64.</summary>
public sealed class SavedLuck(ulong state) : Random
{
    public ulong State { get; set; } = state;

    private ulong Roll()
    {
        var z = State += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    protected override double Sample() => NextDouble();
    public override double NextDouble() => (Roll() >> 11) / (double)(1UL << 53);
    public override float NextSingle() => (Roll() >> 40) / (float)(1U << 24);
    public override int Next() => Next(int.MaxValue);
    public override int Next(int maxValue) => Next(0, maxValue);
    public override int Next(int minValue, int maxValue) => (int)NextInt64(minValue, maxValue);
    public override long NextInt64() => NextInt64(long.MaxValue);
    public override long NextInt64(long maxValue) => NextInt64(0, maxValue);
    public override long NextInt64(long minValue, long maxValue)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minValue, maxValue);
        return minValue + (long)Math.BigMul(Roll(), (ulong)(maxValue - minValue), out _);
    }
    public override void NextBytes(byte[] buffer) => NextBytes(buffer.AsSpan());
    public override void NextBytes(Span<byte> buffer) { for (var i = 0; i < buffer.Length; i++) buffer[i] = (byte)(Roll() >> 56); }
}
