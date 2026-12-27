using System.Text.Json;
using Soulbound.Regions;
using Soulbound.Regions.Ground;
using Soulbound.Regions.Saving;
using Soulbound.Rules;

namespace Soulbound.RegionServer;

/// <summary>Saved players and places in a form that server/run-test.py can compare with what the bots were shown.</summary>
public static class SavedPlayers
{
    public static void Write(ContentSet content, IEnumerable<SavedPlayer> players, IEnumerable<SavedPlace> places, string path)
    {
        var records = new PlayerRecord();
        File.WriteAllText(path, JsonSerializer.Serialize(new { players = players.Select(s =>
        {
            var p = new Player { Id = s.Player, Side = 0, Radius = 0, Life = null! }; records.Read(content, s.Record, p, 0);
            return new { id = s.Player, region = s.To, savedAt = s.At, played = s.Played, bytes = s.Record.Length, level = p.Life.LifeLevel, stage = p.Life.Stage, form = p.Life.FormId, deaths = p.Deaths, skills = p.Life.Skills.Keys, crossings = p.Crossings, hp = p.Hp, will = p.Will };
        }), places = places.Select(p => { var (first, trails) = p.Trails(); return new { place = p.Place, first, trails }; }) }));
    }
}
