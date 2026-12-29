using System.Security.Cryptography.X509Certificates;

namespace Soulbound.Accounts;

/// <summary>A region's connection to the gate. It says once a second who stands where, so that the chat knows who is near. If the gate is away, the region plays on and tries again.</summary>
public sealed class RegionLine : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private volatile (Guid Account, float X, float Z)[]? _places;
    public bool Heard { get; private set; }

    /// <param name="pass">What shows the gate that this is one of its regions.</param>
    public RegionLine(string host, int port, X509Certificate2? trusted, byte[] pass, string region) => _ = Run(host, port, trusted, pass, region);

    /// <summary>Where everybody stands now. Only the newest is sent.</summary>
    public void Stand((Guid Account, float X, float Z)[] places) => _places = places;

    private async Task Run(string host, int port, X509Certificate2? trusted, byte[] pass, string region)
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                await using var line = await GateLine.Open(host, port, trusted, quiet: true); await line.Trust(pass); Heard = true;
                while (!line.Lost) { if (_places is { } p) await line.Stand(region, p); await Task.Delay(1000, _stop.Token); }
            }
            catch (Exception e) when (e is RefusedException or IOException or OperationCanceledException or ObjectDisposedException) { }
            Heard = false; try { await Task.Delay(2000, _stop.Token); } catch (OperationCanceledException) { }
        }
    }

    public void Dispose() => _stop.Cancel();
}
