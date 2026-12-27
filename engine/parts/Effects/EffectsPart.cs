using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Effects;

/// <summary>Everything that glows or is written: spells, auras, nameplates and the HUD line. Dust too.</summary>
[EnginePart(PartSlot.Effects)]
public sealed class EffectsPart : IRenderFeature
{
    private Spells _spells = null!;
    private Auras _auras = null!;
    private Texts _texts = null!;
    private Dust _dust = null!;

    public void Load(ILoadContext load)
    {
        _spells = new Spells(load);
        _auras = new Auras(load);
        _texts = new Texts(load);
        _dust = new Dust(load);
    }

    public void Update(IUpdateContext update)
    {
        _spells.Update(update);
        _auras.Update(update);
        _texts.Update(update);
        _dust.Update(update);
    }

    public void Compute(IComputeContext compute) { }

    public void Draw(IDrawContext d)
    {
        switch (d.Step)
        {
            case DrawStep.Solid:
                _spells.DrawBolts(d);
                break;
            case DrawStep.SeeThrough:
                // From the ground up. Glows only add light, so their own order doesn't matter.
                _spells.DrawWarnings(d);
                _dust.Draw(d);
                _texts.DrawPlateOutlines(d);
                _spells.DrawSparks(d);
                _auras.Draw(d);
                _texts.DrawPlateLetters(d);
                break;
            case DrawStep.Overlay:
                _texts.DrawHud(d);
                break;
        }
    }

    public void Dispose() { }
}
