namespace Soulbound.Rules;

/// <summary>What a player can do with what they carry, or at a stall, or on the Skills page.</summary>
public enum ChoreKind : byte { Wear = 1, Second, TakeOff, Drop, Salvage, Kit, Buy, Sell, Mend, Fill, Enchant, Carve, Practice, Look, Bar, Seen, Name }

/// <summary>
/// One such wish, in words that can travel to a server. It names what it is about, because the page it was made on may be older than the bag.
/// </summary>
/// <param name="Id">The skills that were looked at, with a bar between. Otherwise a material, or a piece of gear as <see cref="Like"/> writes it.</param>
/// <param name="Place">Which of <see cref="Belongings.All"/> it is, for a piece the player has, or which bar, from 0. Of two that are alike one can be worn out.</param>
public sealed record Chore(ChoreKind What, string Id, int Count = 1, int Place = -1)
{
    /// <summary>A piece in one word: its kind, material, quality and aspect.</summary>
    public static string Like(Gear g) => string.Join('/', g.Kind, g.Material, g.Quality, g.Aspect);
    /// <summary>Something done with a piece from a stall.</summary>
    public static Chore Buy(Gear g) => new(ChoreKind.Buy, Like(g));
    /// <summary>A close look at a thing, the player's own or one at a stall. It changes nothing, but it teaches what things are worth.</summary>
    public static Chore Look(string id, bool stall) => new(ChoreKind.Look, id, Place: stall ? AtStall : -1);
    public const int AtStall = -2;
    /// <summary>Whether it needs a merchant beside the player.</summary>
    public bool Trades => What is ChoreKind.Buy or ChoreKind.Sell or ChoreKind.Mend || What == ChoreKind.Look && Place == AtStall;
    /// <summary>Something done with a piece this life has.</summary>
    public static Chore With(ChoreKind what, LifeState life, Gear g) => new(what, Like(g), Place: life.Belongings?.All.ToList().IndexOf(g) ?? -1);
    /// <summary>Begin to set a spell into a piece this life has.</summary>
    public static Chore Enchant(LifeState life, Gear g, string spell, string crystal) => With(ChoreKind.Enchant, life, g) is var c ? c with { Id = string.Join('|', c.Id, spell, crystal) } : c;
    /// <summary>Begin to carve a rune into a piece this life has.</summary>
    public static Chore Carve(LifeState life, Gear g, string rune, string? instead) => With(ChoreKind.Carve, life, g) is var c ? c with { Id = string.Join('|', c.Id, rune, instead) } : c;
    /// <summary>Give a piece that a Living Workshop has made grow its name.</summary>
    public static Chore Call(LifeState life, Gear g, string name) => With(ChoreKind.Name, life, g) is var c ? c with { Id = $"{c.Id}|{GiftPowers.Clean(name)}" } : c;
    /// <summary>These skills were looked at.</summary>
    public static Chore Seen(IEnumerable<string> skills) => new(ChoreKind.Seen, string.Join('|', skills));
    /// <summary>Whether it belongs to the Skills page.</summary>
    public bool OnBar => What is ChoreKind.Bar or ChoreKind.Seen;
    /// <summary>The piece it names, and what comes after it.</summary>
    internal string[] Named => Id.Split('|');
}

public sealed partial class LiveCombat
{
    /// <summary>Do it, if it can be done. The caller knows whether a merchant stands here, and where to lay down what is dropped.</summary>
    /// <param name="laid">What now lies on the ground.</param>
    public ItemUse Do(Chore h, out Find? laid)
    {
        laid = null; if (DoOnBar(h) is { } bar) return bar; if (Life.Belongings is not { } own || h.Count < 1) return ItemUse.NotHere;
        if (h.What == ChoreKind.Look)
        {
            var there = h.Place == Chore.AtStall ? Merchant.Materials(_c).Any(x => x.Id == h.Id) || Merchant.Gear(_c).Any(g => Chore.Like(g) == h.Id) : own.Goods.GetValueOrDefault(h.Id) > 0 || own.All.Any(g => g is not null && Chore.Like(g) == h.Id);
            return there && Inspects(h.Id) ? ItemUse.Done : ItemUse.NotHere;
        }
        if (_c.Materials.TryGetValue(h.Id, out var m)) switch (h.What)
            {
                case ChoreKind.Buy: return Buy(m);
                case ChoreKind.Sell: return Sell(m.Id, h.Count);
                case ChoreKind.Practice: return Came(StartPractice(m.Id));
                case ChoreKind.Drop: laid = LayDown(m.Id, h.Count); return laid is not null ? ItemUse.Done : AtPeace ? ItemUse.NotHere : ItemUse.NotNow;
                default: return ItemUse.NotHere;
            }
        if (h.What == ChoreKind.Buy) return Merchant.Gear(_c).Find(g => Chore.Like(g) == h.Id) is { } like ? Buy(like) : ItemUse.NotForSale;
        if (h.Place < 0 || own.All.ElementAtOrDefault(h.Place) is not { } piece || Chore.Like(piece) != h.Named[0]) return ItemUse.NotHere;
        switch (h.What)
        {
            case ChoreKind.Wear: return Wear(piece);
            case ChoreKind.Second: return Wear(piece, second: true);
            case ChoreKind.TakeOff: return TakeOff(piece);
            case ChoreKind.Salvage: return Salvage(piece);
            case ChoreKind.Kit: return RepairWithKit(piece);
            case ChoreKind.Sell: return Sell(piece);
            case ChoreKind.Mend: return Repair(piece);
            case ChoreKind.Fill: return Came(RefillCharge(piece));
            case ChoreKind.Enchant: return h.Named is [_, var spell, var crystal] && _c.Materials.ContainsKey(crystal) && _c.Skills.ContainsKey(spell) ? Came(StartEnchanting(piece, spell, crystal)) : ItemUse.NotHere;
            case ChoreKind.Carve: return h.Named is [_, var rune, var instead] ? Came(StartCarving(piece, rune, instead == "" ? null : instead)) : ItemUse.NotHere;
            case ChoreKind.Name: return h.Named is [_, var name] ? Names(piece, name) : ItemUse.NotHere;
            case ChoreKind.Drop: laid = LayDown(piece); return laid is not null ? ItemUse.Done : AtPeace ? ItemUse.NotHere : ItemUse.NotNow;
            default: return ItemUse.NotHere;
        }
        static ItemUse Came(ImbueUse use) => use switch { ImbueUse.Ready => ItemUse.Done, ImbueUse.Lacking => ItemUse.TooPoor, _ => ItemUse.NotNow };
    }

    /// <summary>The station a chore belongs to, or null if it can be done anywhere.</summary>
    public string? StationFor(Chore h) => h.What is ChoreKind.Enchant or ChoreKind.Carve && PieceOf(h) is { } piece ? EnchantsAt(piece) : h.What == ChoreKind.Practice && _c.Materials.TryGetValue(h.Id, out var m) && CanPractice(h.Id) is ImbueUse.Ready ? Crafting.For(m.Kind).Station : null;
    /// <summary>The piece a chore is about, if this life has it.</summary>
    public Gear? PieceOf(Chore h) => h.Place >= 0 && Life.Belongings?.All.ElementAtOrDefault(h.Place) is { } piece && Chore.Like(piece) == h.Named[0] ? piece : null;
}
