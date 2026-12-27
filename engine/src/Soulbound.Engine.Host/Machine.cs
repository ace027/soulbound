using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Soulbound.Engine.Host;

/// <summary>Describes this computer for the report.</summary>
internal static class Machine
{
    public static IEnumerable<string> Facts()
    {
        yield return $"Processor: {Processor()}, {Environment.ProcessorCount} threads";
        yield return $"Memory: {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1073741824.0:F0} GB. System: {RuntimeInformation.OSDescription}";
    }

    private static string Processor()
    {
        try
        {
            if (OperatingSystem.IsWindows())
                return Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null)?.ToString()?.Trim() ?? "unknown";
            if (File.Exists("/proc/cpuinfo"))
                return File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name"))?.Split(':')[1].Trim() ?? "unknown";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        return "unknown";
    }
}
