using System.Numerics;

namespace Soulbound.Rules;

// How settlements are written down and read back. Everything that the rules know is kept, so nothing has to be added here once several players share one.

public sealed partial class SettlementBook
{
    internal void Keep(Keeper k) { _last = k.It(_last); k.All(All, s => Keep(k, s)); }

    private static Vector2 At(Keeper k, Vector2 v) => new(k.It(v.X), k.It(v.Y));
    private static double? Maybe(Keeper k, double? v) => k.It(v is not null) ? k.It(v ?? 0) : null;

    private static Settlement Keep(Keeper k, Settlement? was)
    {
        var s = new Settlement { Number = k.It(was?.Number ?? 0), Region = k.Text(was?.Region!), Founded = k.It(was?.Founded ?? 0), Stone = At(k, was?.Stone ?? default), Founder = k.Text(was?.Founder!), Leyline = k.It(was?.Leyline ?? false) }; if (was is not null) s = was;
        s.Name = k.It(s.Name); s.Tier = k.Text(s.Tier); s.Highest = k.Text(s.Highest); s.Charter = k.It(s.Charter); s.Steward = k.Text(s.Steward); k.All(s.Council); k.All(s.Residents, r => Keep(k, r)); k.All(s.EmptyPlots, p => At(k, p)); k.All(s.Buildings, b => Keep(k, b)); k.All(s.Sites, x => Keep(k, x));
        s.Coin = k.It(s.Coin); s.Laws.AskFirst = k.It(s.Laws.AskFirst); s.Laws.Tax = k.It(s.Laws.Tax); k.All(s.Laws.Unwelcome); s.Laws.OutsidersGather = k.It(s.Laws.OutsidersGather); s.SwornTo = k.It(s.SwornTo); s.Recognized = k.It(s.Recognized);
        s.PaidUntil = k.It(s.PaidUntil); s.BelowSince = Maybe(k, s.BelowSince); s.EmptySince = Maybe(k, s.EmptySince); s.Changing = k.It(s.Changing is not null) ? (k.Text(s.Changing?.To!), k.It(s.Changing?.At ?? 0)) : null; s.CharterChanges = k.It(s.CharterChanges); s.Ruin = k.It(s.Ruin); return s;
    }

    private static Resident Keep(Keeper k, Resident? was)
    {
        var r = new Resident { Soul = k.Text(was?.Soul!), Since = k.It(was?.Since ?? 0) }; if (was is not null) r = was;
        r.Seen = k.It(r.Seen); r.Died = Maybe(k, r.Died); r.Plot = k.It(r.Plot is not null) ? At(k, r.Plot ?? default) : null; r.Household = k.It(r.Household); r.Heir = k.It(r.Heir); k.All(r.Masters); return r;
    }

    private static Building Keep(Keeper k, Building? was)
    {
        var b = new Building { Id = Known(k, was?.Id), At = At(k, was?.At ?? default), Turn = k.It(was?.Turn ?? 0), Craft = k.It(was?.Craft) }; if (was is not null) b = was;
        b.Owner = k.It(b.Owner); k.All(b.Guests); k.All(b.Chest.Goods, k.Text!, k.It); k.All(b.Chest.Gear, k.It); k.All(b.Beds, x => new Bed(k.Text(x?.Plant!), k.It(x?.Since ?? 0))); b.MadeUntil = Maybe(k, b.MadeUntil); b.Till = k.It(b.Till);
        k.All(b.Offers, o => { var material = k.It(o?.Material); return new StallOffer { Material = material, Count = k.It(o?.Count ?? 1), Gear = k.It(o?.Gear is not null) ? k.It(o?.Gear!) : null, Price = k.It(o?.Price ?? 0) }; }); return b;
    }

    private static BuildingSite Keep(Keeper k, BuildingSite? was)
    {
        var x = new BuildingSite { Id = Known(k, was?.Id), At = At(k, was?.At ?? default), Craft = k.It(was?.Craft) }; if (was is not null) x = was; x.Turn = k.It(x.Turn); x.Owner = k.It(x.Owner); k.All(x.Brought, k.Text!, k.It); x.Done = k.It(x.Done); return x;
    }
    private static string Known(Keeper k, string? id) => k.Text(id!) is var it && k.Content.Settlements.BuildingById.ContainsKey(it) ? it : throw new UnknownContentException(it);
}
