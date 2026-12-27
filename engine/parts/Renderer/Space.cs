namespace Soulbound.Engine.Renderer;

/// <summary>Hands out stretches of one large buffer and takes them back. Neighbouring free stretches grow together again.</summary>
internal sealed class Space
{
    /// <summary>Free stretches in order: where each starts, and how long it is.</summary>
    private readonly List<(int Start, int Length)> _free;
    private readonly string _name;
    private readonly int _step;

    /// <param name="step">Lengths are rounded up to this, so stretches fit again after a small change.</param>
    public Space(string name, int size, int step)
    {
        (_name, _step) = (name, step);
        _free = [(0, size / step * step)];
    }

    public int Free => _free.Sum(f => f.Length);

    public int Take(int length)
    {
        length = Rounded(length);
        for (int i = 0; i < _free.Count; i++)
        {
            var (start, room) = _free[i];
            if (room < length) continue;
            if (room == length) _free.RemoveAt(i);
            else _free[i] = (start + length, room - length);
            return start;
        }
        throw new InvalidOperationException($"No room for {length} more {_name}. {Free} are free, but in smaller stretches.");
    }

    public void Give(int start, int length)
    {
        length = Rounded(length);
        int at = _free.FindIndex(f => f.Start > start);
        if (at < 0) at = _free.Count;
        if (at < _free.Count && start + length == _free[at].Start)
        {
            length += _free[at].Length;
            _free.RemoveAt(at);
        }
        if (at > 0 && _free[at - 1].Start + _free[at - 1].Length == start) _free[at - 1] = (_free[at - 1].Start, _free[at - 1].Length + length);
        else _free.Insert(at, (start, length));
    }

    private int Rounded(int length) => (length + _step - 1) / _step * _step;
}
