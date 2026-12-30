using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.World.Tests;

/// <summary>A flat world without walls, where a test says what everybody does.</summary>
internal sealed class Meadow : Around
{
    private static readonly ContentSet Rules = ContentSet.Load(Data);
    private static string Data { get { for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!) if (File.Exists(Path.Combine(d.FullName, "data", "config.json"))) return Path.Combine(d.FullName, "data"); } }

    public const float Dt = 1 / 60f;
    public List<Somebody> People { get; } = [];
    public List<(Mind Mind, Paper Body)> Creatures { get; } = [];
    /// <summary>Wild creatures don't come nearer to here than this.</summary>
    public float SafeRadius { get; set; }
    public int Steps { get; private set; }

    public override ContentSet Content => Rules;
    public override double Time => Steps * (double)Dt;
    public override IReadOnlyList<IRival> Rivals => People;
    public override double DayMinutes => 60;
    public override float Height(float x, float z) => 0;
    public override Vector3 Clear(Vector3 at, float radius) => at;
    public override bool Safe(Vector3 at) => Space.Length(at) < SafeRadius;
    public override bool InTown(Vector3 at) => false;

    public Somebody Join(float x, float z)
    {
        var life = LifeEngine.Create(Content, Content.Races["human"], 0); life.CurrentRegion = "sunfields"; Outfit.Begin(life, null);
        var one = new Somebody(new LiveCombat(Content, life, Content.Regions["sunfields"], new SavedLuck(3 + (ulong)People.Count), new SavedLuck(5))) { At = new(x, 0, z) }; People.Add(one); return one;
    }

    public (Mind Mind, Paper Body) Put(string kind, float x, float z, ulong seed = 1) => Put(Kind.Of(kind)!, x, z, seed);
    public (Mind Mind, Paper Body) Put(Kind kind, float x, float z, ulong seed = 1)
    {
        var body = new Paper(); var mind = new Mind(kind, this, body, new(x, 0, z), 0, seed); mind.Reset(); Creatures.Add((mind, body)); foreach (var (m, _) in Creatures) m.Others = [.. Creatures.Select(c => c.Mind)]; return (mind, body);
    }

    public void Pass(double seconds, Func<bool>? until = null)
    {
        for (var i = 0; i < seconds / Dt && until?.Invoke() != true; i++) { Steps++; foreach (var p in People) p.Fight.Advance(Dt); foreach (var (m, _) in Creatures) m.Step(Dt); }
    }
}

internal sealed class Somebody(LiveCombat fight) : IRival
{
    public LiveCombat Fight => fight;
    public Vector3 At { get; set; }
    public bool Down { get; set; }
    public bool Still { get; set; }
    public bool Attacking => false;
    public float Lift { get; set; }
    bool IRival.Fights(Foe foe) => fight.Foes.Contains(foe);
}

/// <summary>A body that only writes down what it is asked to show.</summary>
internal sealed class Paper : IBody
{
    public Vector3 At { get; set; }
    public float Yaw { get; set; }
    public bool Shown { get; set; }
    public bool Armed { get; private set; }
    public List<Blow> Blows { get; } = [];
    public int Warnings { get; private set; }
    void IBody.Arm(bool armed) => Armed = armed;
    void IBody.Attacks(Blow blow) => Blows.Add(blow);
    void IBody.Warns() => Warnings++;
    public int Sprung { get; private set; }
    void IBody.Springs(IRival at) => Sprung++;
}
