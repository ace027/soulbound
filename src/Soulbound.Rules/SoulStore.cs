namespace Soulbound.Rules;

/// <summary>What was found where a save should be. Lost means the game's data no longer has something the save names.</summary>
public enum SaveState { None, Good, Damaged, Newer, Lost }

/// <summary>
/// The one soul on this computer, as files in a folder: the save, the good copy before it, and a folder of souls set aside.
/// A save is written whole to a new file and only then takes the old one's place, so a crash at any moment leaves a good one. A save that can't be read is moved aside and never overwritten, and nothing here ever deletes a soul.
/// </summary>
public sealed class SoulStore : IDisposable
{
    private readonly ContentSet _c;
    private readonly string _now, _before, _next, _aside, _lock;
    private readonly object _gate = new(), _disk = new();
    private FileStream? _mine;
    private Task _writing = Task.CompletedTask;
    private byte[]? _waiting;
    private bool _busy, _setAside, _checked;

    public SoulStore(ContentSet content, string folder)
    {
        _c = content; Folder = folder; _now = Path.Combine(folder, "soul.sav"); _before = Path.Combine(folder, "soul.before.sav"); _next = Path.Combine(folder, "soul.new"); _lock = Path.Combine(folder, "soul.lock"); _aside = Path.Combine(folder, "earlier");
    }

    public string Folder { get; }
    /// <summary>The save, and what state it is in.</summary>
    public (SaveState State, SavedGame? Game) Now { get; private set; }
    /// <summary>The good copy before it.</summary>
    public (SaveState State, SavedGame? Game) Before { get; private set; }
    /// <summary>Why the last save failed, or null. Whoever plays must hear of it.</summary>
    public string? Trouble { get; private set; }
    public int Written { get; private set; }

    /// <summary>Take the folder for this game and look at what it holds. False if another game has it open; then nothing is read or written.</summary>
    public bool Open()
    {
        Directory.CreateDirectory(Folder);
        try { _mine = new FileStream(_lock, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); } catch (IOException) { return false; }
        Look();
        return true;
    }

    private void Look()
    {
        (Now, Before) = (Read(_now), Read(_before)); _checked = true;
        if (Now.State == SaveState.None && Before.State != SaveState.None) { Now = Before; Before = (SaveState.None, null); if (!File.Exists(_now)) File.Move(_before, _now); }   // stopped between the two steps of a swap
    }

    private (SaveState, SavedGame?) Read(string path)
    {
        if (!File.Exists(path)) return (SaveState.None, null);
        try { return (SaveState.Good, SavedGame.Read(_c, File.ReadAllBytes(path))); }
        catch (NewerSaveException) { return (SaveState.Newer, null); }
        catch (UnknownContentException) { return (SaveState.Lost, null); }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { return (SaveState.Damaged, null); }
    }

    /// <summary>Save in the background. If the disk is slower than the game, only the latest waits.</summary>
    public void Save(byte[] game)
    {
        lock (_gate)
        {
            _waiting = game; if (_busy) return;
            _busy = true; _writing = Task.Run(() => { while (true) { byte[] next; lock (_gate) { if (_waiting is null) { _busy = false; return; } next = _waiting; _waiting = null; } Put(next); } });
        }
    }

    /// <summary>Save, and come back only once it is on the disk. False if it couldn't be.</summary>
    public bool SaveNow(byte[] game) { Save(game); Finish(); return Trouble is null; }

    /// <summary>Wait for what is still being written.</summary>
    public void Finish() { Task last; lock (_gate) last = _writing; last.Wait(); }

    /// <summary>A new soul begins. The next save sets the soul here aside instead of replacing it; until then, nothing has changed.</summary>
    public void BeginAnew() { Finish(); _setAside = true; }

    private void Put(byte[] game)
    {
        try
        {
            lock (_disk)
            {
                if (_mine is null || !_checked) throw new InvalidOperationException("the folder isn't open");
                using (var f = new FileStream(_next, FileMode.Create, FileAccess.Write, FileShare.None)) { f.Write(game); f.Flush(flushToDisk: true); }
                // Only a good save may be the copy that is replaced. Anything else is kept.
                if (_setAside || Now.State is not (SaveState.None or SaveState.Good)) SetAside(_now);
                if (_setAside || Before.State is not (SaveState.None or SaveState.Good)) SetAside(_before);
                if (File.Exists(_now)) File.Replace(_next, _now, _before, ignoreMetadataErrors: true); else File.Move(_next, _now);
                _setAside = false; Now = (SaveState.Good, null); if (Before.State != SaveState.Good) Before = (SaveState.None, null);
                Trouble = null; Written++;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException) { Trouble = e.Message; }
    }

    private void SetAside(string path)
    {
        if (!File.Exists(path)) return;
        Directory.CreateDirectory(_aside); var name = $"soul {File.GetLastWriteTimeUtc(path):yyyy-MM-dd HH.mm.ss}{(path == _before ? " before" : "")}"; var to = Path.Combine(_aside, name + ".sav");
        for (var n = 2; File.Exists(to); n++) to = Path.Combine(_aside, $"{name} {n}.sav");
        File.Move(path, to);
    }

    public void Dispose() { Finish(); _mine?.Dispose(); _mine = null; }
}
