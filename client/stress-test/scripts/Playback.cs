using System;

namespace Soulbound.StressTest;

/// <summary>
/// Which clips one character is playing, and how strongly. Follows the rules of Godot's
/// AnimationTree (players) and AnimationPlayer (soldiers), so the tuned version moves
/// exactly like the original. Only the bookkeeping happens here; Poser does the work.
/// </summary>
public sealed class Playback
{
    private const float FadeIn = 0.1f, FadeOut = 0.2f, CrossFade = 0.15f;

    /// <summary>A skill layered over the upper body, as AnimationNodeOneShot plays it.</summary>
    private struct Shot
    {
        public bool Active, Entering;
        public float At, FadeInLeft, FadeOutLeft;

        public void Fire()
        {
            if (!Entering) FadeInLeft = FadeIn;
            Active = Entering = true;
            FadeOutLeft = 0;
            At = -1;
        }

        /// <summary>Moves the skill on and returns its weight for this frame.</summary>
        public float Step(Clip clip, float delta)
        {
            if (!Active) return 0;
            bool started = At < 0, leaving = !Entering;
            At = started ? 0 : MathF.Min(At + delta, Rig.Length(clip));
            float weight = leaving ? FadeOutLeft / FadeOut : FadeInLeft > 0 ? (FadeIn - FadeInLeft) / FadeIn : 1;
            float left = Rig.Length(clip) - At;
            if (FadeInLeft <= 0 && !started && !leaving && left <= FadeOut)
            {
                leaving = true;
                FadeOutLeft = left + delta;
                Entering = false;
            }
            if (left <= 0 || (leaving && FadeOutLeft <= 0)) Active = Entering = false;
            if (!started) FadeInLeft = MathF.Max(0, FadeInLeft - delta);
            FadeOutLeft = MathF.Max(0, FadeOutLeft - delta);
            return weight;
        }
    }

    private struct Fading
    {
        public Clip Clip;
        public float At, Left;
    }

    /// <summary>When the action now showing began, or -1 to start afresh.</summary>
    public float PlayedAt = -1;
    public Clip Playing;

    private float _run, _idleAt, _runAt, _at;
    private Shot _attack, _cast;
    private readonly Fading[] _fading = new Fading[3];
    private int _fadingCount;
    private bool _begun, _ended, _waking;

    public void Fire(Clip skill)
    {
        if (skill == Clip.Attack) _attack.Fire();
        else _cast.Fire();
    }

    /// <summary>Idle and run blended by speed, with skills over the upper body.</summary>
    public void StepPlayer(Poser poser, bool moving, float delta, ref PoseInput to)
    {
        _run = moving ? MathF.Min(1, _run + delta * 6) : MathF.Max(0, _run - delta * 6);
        // A clip that has no weight waits where it is. The very first frame shows both at their start.
        float walked = _begun ? delta : 0;
        _begun = true;
        if (_run < 1) _idleAt = (_idleAt + walked) % Rig.Length(Clip.Idle);
        if (_run > 0) _runAt = (_runAt + walked) % Rig.Length(Clip.Run);
        float cast = _cast.Step(Clip.Cast, delta), attack = _attack.Step(Clip.Attack, delta);
        float walk = (1 - cast) * (1 - attack);
        to.A = poser.Sample(Clip.Idle, _idleAt, 1 - _run, (1 - _run) * walk);
        to.B = poser.Sample(Clip.Run, _runAt, _run, _run * walk);
        to.C = poser.Sample(Clip.Attack, MathF.Max(0, _attack.At), 0, attack * (1 - cast));
        to.D = poser.Sample(Clip.Cast, MathF.Max(0, _cast.At), 0, cast);
    }

    /// <summary>Changes a soldier's clip, fading from whatever was playing.</summary>
    public void Play(Clip clip, float at, bool fade)
    {
        if (!fade) _fadingCount = 0;
        else
        {
            var old = new Fading { Clip = Playing, At = _at, Left = CurrentWeight() };
            if (_fadingCount == _fading.Length)
            {
                // More than three fades at once doesn't happen in this battle. Drop the oldest.
                Array.Copy(_fading, 1, _fading, 0, _fading.Length - 1);
                _fadingCount--;
            }
            _fading[_fadingCount++] = old;
        }
        Playing = clip;
        _at = at;
        // A body whose animation had stopped takes one frame to start moving again.
        _waking = fade && _ended;
        _ended = false;
    }

    private float CurrentWeight()
    {
        float w = 1;
        for (int i = 0; i < _fadingCount; i++) w -= _fading[i].Left;
        return MathF.Max(0, w);
    }

    private static float Move(Clip clip, float at, float delta) =>
        Rig.Loops(clip) ? (at + delta) % Rig.Length(clip) : Math.Clamp(at + delta, 0, Rig.Length(clip));

    public void StepSoldier(Poser poser, float delta, ref PoseInput to)
    {
        if (_waking) delta = 0;
        float weight = CurrentWeight();
        if (!_ended && !_waking) _at = Move(Playing, _at, delta);
        _waking = false;
        if (!Rig.Loops(Playing) && _at >= Rig.Length(Playing))
        {
            _ended = true;
            _fadingCount = 0;
            weight = 1;
        }
        Span<Layer> old = stackalloc Layer[3];
        old.Clear();
        float total = weight;
        int kept = 0;
        for (int i = 0; i < _fadingCount; i++)
        {
            var f = _fading[i];
            f.Left -= delta / CrossFade;
            if (f.Left <= 0) continue;
            f.At = Move(f.Clip, f.At, delta);
            total += f.Left;
            old[kept] = poser.Sample(f.Clip, f.At, f.Left, f.Left);
            _fading[kept++] = f;
        }
        _fadingCount = kept;
        for (int i = 0; i < kept; i++) { old[i].Legs /= total; old[i].Upper /= total; }
        weight /= total;
        to.A = poser.Sample(Playing, _at, weight, weight);
        to.B = old[0]; to.C = old[1]; to.D = old[2];
    }
}
