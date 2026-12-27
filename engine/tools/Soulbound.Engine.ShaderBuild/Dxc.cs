using System.Runtime.InteropServices;
using System.Text;

namespace Soulbound.Engine.ShaderBuild;

/// <summary>
/// Microsoft's HLSL compiler, called directly. The ready-made C# wrapper passes 2-byte text
/// on Linux, where the compiler expects 4-byte text, so it can't be used in the cloud.
/// </summary>
public sealed unsafe class Dxc : IDisposable
{
    private static readonly Guid CompilerClass = new("73e22d93-e6ce-47f3-b5bf-f0664f39c1b0");
    private static readonly Guid UtilsClass = new("6245d6af-66e0-48fd-80b4-4d271796748c");
    private static readonly Guid ICompiler3 = new("228B4687-5A6A-4730-900C-9702B2203F54");
    private static readonly Guid IUtils = new("4605C4CB-2019-492A-ADA4-65F20BB7D67F");
    private static readonly Guid IResult = new("58346CDA-DDE7-4497-9461-6F87AF5E0659");

    [StructLayout(LayoutKind.Sequential)]
    private struct Source { public void* Data; public nuint Size; public uint Encoding; }

    [DllImport("dxcompiler")]
    private static extern int DxcCreateInstance(Guid* type, Guid* face, void** made);

    private readonly void* _compiler, _utils, _include;

    public Dxc()
    {
        _compiler = Create(CompilerClass, ICompiler3);
        _utils = Create(UtilsClass, IUtils);
        void* include;
        Check(((delegate* unmanaged[Stdcall]<void*, void**, int>)Method(_utils, 9))(_utils, &include));
        _include = include;
    }

    /// <summary>Returns the SPIR-V code, or null and the errors.</summary>
    public (byte[]? Code, string Messages) Compile(string file, string profile, params string[] includes)
    {
        var options = new List<string> { file, "-T", profile, "-E", "main", "-spirv", "-fspv-target-env=vulkan1.0", "-fspv-preserve-bindings", "-O3", "-WX" };
        foreach (string dir in includes) { options.Add("-I"); options.Add(dir); }

        byte[] text = File.ReadAllBytes(file);
        var wide = options.ConvertAll(Wide);
        try
        {
            void* result;
            fixed (byte* data = text)
            fixed (nint* list = wide.ToArray())
            {
                var source = new Source { Data = data, Size = (nuint)text.Length, Encoding = 65001 };
                Guid want = IResult;
                Check(((delegate* unmanaged[Stdcall]<void*, Source*, nint*, uint, void*, Guid*, void**, int>)Method(_compiler, 3))(
                    _compiler, &source, list, (uint)wide.Count, _include, &want, &result));
            }
            int status;
            Check(((delegate* unmanaged[Stdcall]<void*, int*, int>)Method(result, 3))(result, &status));
            string messages = Encoding.UTF8.GetString(Blob(result, 5)).TrimEnd('\0', '\n', '\r');
            byte[]? code = status >= 0 ? Blob(result, 4) : null;
            Release(result);
            return (code, messages);
        }
        finally { wide.ForEach(Marshal.FreeHGlobal); }
    }

    public void Dispose()
    {
        Release(_include);
        Release(_utils);
        Release(_compiler);
    }

    private static byte[] Blob(void* result, int method)
    {
        void* blob;
        Check(((delegate* unmanaged[Stdcall]<void*, void**, int>)Method(result, method))(result, &blob));
        if (blob == null) return [];
        void* data = ((delegate* unmanaged[Stdcall]<void*, void*>)Method(blob, 3))(blob);
        nuint size = ((delegate* unmanaged[Stdcall]<void*, nuint>)Method(blob, 4))(blob);
        byte[] bytes = new ReadOnlySpan<byte>(data, (int)size).ToArray();
        Release(blob);
        return bytes;
    }

    /// <summary>Text in the system's own wide characters: 2 bytes on Windows, 4 elsewhere.</summary>
    private static nint Wide(string s)
    {
        byte[] bytes = (OperatingSystem.IsWindows() ? Encoding.Unicode : Encoding.UTF32).GetBytes(s + "\0");
        nint copy = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, copy, bytes.Length);
        return copy;
    }

    private static void* Create(Guid type, Guid face)
    {
        void* made;
        Check(DxcCreateInstance(&type, &face, &made));
        return made;
    }

    private static void* Method(void* self, int index) => (*(void***)self)[index];
    private static void Release(void* self) => ((delegate* unmanaged[Stdcall]<void*, uint>)Method(self, 2))(self);
    private static void Check(int code) { if (code < 0) throw new InvalidOperationException($"The shader compiler failed with code 0x{code:X8}."); }
}
