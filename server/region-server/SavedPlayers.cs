using System.Text.Json;
using Soulbound.Regions;
using Soulbound.Regions.Saving;
using Soulbound.Rules;

namespace Soulbound.RegionServer;

/// <summary>Saved players in a form that server/run-test.py can compare with what the bots were shown.</summary>
public static class SavedPlayers
{
    public static void Write(ContentSet content, IEnumerable<SavedPlayer> players, string path)
    {
        var records = new PlayerRecord();
        File.WriteAllText(path, JsonSerializer.Serialize(players.Select(s =>
        {
            var p = new Player { Id = s.Player, Side = 0, Radius = 0, Life = null! }; records.Read(content, s.Record, p, 0);
            return new { id = s.Player, region = s.To, savedAt = s.At, played = s.Played, bytes = s.Record.Length, level = p.Life.LifeLevel, stage = p.Life.Stage, form = p.Life.FormId, deaths = p.Deaths, skills = p.Life.Skills.Keys, crossings = p.Crossings, hp = p.Hp, will = p.Will };
        })));
    }
}
