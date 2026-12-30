namespace Soulbound.Rules;

/// <summary>
/// A roll the player is about to be shown, saved before they see it, so that closing the game never rolls again.
/// It holds what was chosen and where the luck stood; the same choices with the same luck give the same race and the same birthrights.
/// </summary>
public static class SavedDraw
{
    public const byte Format = 2;   // 2 added the body chosen with Wanderer's Soul

    /// <summary>A rebirth in the Drift: the imprints chosen, and the luck just before the draw.</summary>
    public static byte[] Rebirth(ContentSet c, SoulInTheDrift drift, SavedLuck luck) => Keeper.Save(c, Format, k => { k.It(luck.State); k.All(drift.Chosen.ToList(), i => Keep(k, i)); k.Text(""); });
    /// <summary>The same draw, once one of the <see cref="SoulInTheDrift.Bodies"/> was chosen. The luck stays the one from before all of it.</summary>
    public static byte[] Chosen(ContentSet c, byte[] rebirth, string body) { var (luck, chosen, _) = Read(c, rebirth); return Keeper.Save(c, Format, k => { k.It(luck); k.All(chosen, i => Keep(k, i)); k.Text(body); }); }
    private static (ulong Luck, List<Imprint> Chosen, string Body) Read(ContentSet c, byte[] saved) { List<Imprint> chosen = []; ulong luck = 0; var body = ""; Keeper.Load(c, saved, Format, k => { luck = k.It(luck); k.All(chosen, i => Keep(k, i)); if (k.Since(2)) body = k.Text(body); }); return (luck, chosen, body); }

    /// <summary>Draw again what was drawn. <paramref name="luck"/> is set to where it stood, so it also goes on from the same place. Null while a body still has to be chosen: see <see cref="SoulInTheDrift.Draw"/>.</summary>
    public static LifeState? Again(ContentSet c, byte[] saved, SoulInTheDrift drift, SavedLuck luck, double clockMinutes)
    {
        var (stood, chosen, body) = Read(c, saved); luck.State = stood;
        foreach (var imprint in chosen) if (!drift.Toggle(imprint)) throw new InvalidDataException($"the imprint {imprint} can't be chosen again");
        return drift.Draw(luck, clockMinutes) ?? (body == "" ? null : drift.Draw(luck, clockMinutes, body));
    }

    /// <summary>The first birth: the answers, the race chosen, and the luck just before the birthrights are dealt.</summary>
    public static byte[] First(ContentSet c, FirstBirth birth, string race, SavedLuck luck) =>
        Keeper.Save(c, Format, k => { k.It(luck.State); k.All(birth.Answers.ToDictionary(), k.Text, k.Text); k.Text(race); });

    public static BirthrightDeal Again(ContentSet c, byte[] saved, FirstBirth birth, SavedLuck luck)
    {
        Dictionary<string, string> answers = []; var race = ""; Keeper.Load(c, saved, Format, k => { luck.State = k.It(luck.State); k.All(answers, k.Text, k.Text); race = k.Text(race); });
        foreach (var (question, answer) in answers) birth.Answer(question, answer);
        return birth.ChooseRace(race, luck);
    }

    private static Imprint Keep(Keeper k, Imprint i) => new(k.Pick(i.Kind), k.Text(i.Id));
}
