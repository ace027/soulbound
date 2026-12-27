using Godot;

namespace Soulbound.StressTest;

/// <summary>What the test needs from a crowd, so the original and tuned versions can take turns.</summary>
public interface ICrowd
{
    int FullBodies { get; }
    int StandIns { get; }
    string MeshSummary { get; }

    void ShowOutlines(bool on);
    void Reset(Battle battle, bool allFull);
    void Advance(float time, float blend, float delta, Camera3D camera);
}

public interface IEffects
{
    int Active { get; }

    void Launch(SpellCast cast, float time);
    void Advance(float time);
    void Clear();
}
