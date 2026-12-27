using System.Reflection;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Host;

/// <summary>Finds the class for each slot in the program's folder. A real part wins over its stand-in.</summary>
public sealed class PartFinder
{
    private readonly Dictionary<PartSlot, Type> _parts = [];

    /// <param name="forceStandIns">Slots that must use the stand-in, by name.</param>
    public PartFinder(IEnumerable<Assembly> assemblies, Assembly standIns, IReadOnlySet<string> forceStandIns)
    {
        foreach (string name in forceStandIns)
            if (!Enum.TryParse<PartSlot>(name, true, out _)) throw new ArgumentException($"There is no slot called {name}. The slots are {string.Join(", ", Enum.GetNames<PartSlot>())}.");
        var found = assemblies.Append(standIns).Distinct().SelectMany(a => a.GetTypes())
            .Select(t => (Type: t, Slot: t.GetCustomAttribute<EnginePartAttribute>()?.Slot)).Where(p => p.Slot != null).ToList();
        foreach (var slot in Enum.GetValues<PartSlot>())
        {
            var choices = found.Where(p => p.Slot == slot).Select(p => p.Type).ToList();
            var real = choices.Where(t => t.Assembly != standIns).ToList();
            if (real.Count > 1) throw new InvalidOperationException($"Two parts fill the {slot} slot: {string.Join(" and ", real.Select(t => t.FullName))}.");
            bool forced = forceStandIns.Contains(slot.ToString(), StringComparer.OrdinalIgnoreCase);
            _parts[slot] = (forced ? null : real.FirstOrDefault()) ?? choices.FirstOrDefault(t => t.Assembly == standIns)
                ?? throw new InvalidOperationException($"Nothing fills the {slot} slot.");
        }
    }

    /// <summary>Every engine assembly beside the program.</summary>
    public static IEnumerable<Assembly> InProgramFolder() =>
        Directory.EnumerateFiles(AppContext.BaseDirectory, "Soulbound.Engine.*.dll")
            .Select(f => Assembly.Load(new AssemblyName(Path.GetFileNameWithoutExtension(f))));

    public Type TypeOf(PartSlot slot) => _parts[slot];

    public T Create<T>(PartSlot slot) where T : class =>
        Activator.CreateInstance(_parts[slot]) as T ?? throw new InvalidOperationException($"{_parts[slot].FullName} fills the {slot} slot, so it must implement {typeof(T).Name}.");
}
