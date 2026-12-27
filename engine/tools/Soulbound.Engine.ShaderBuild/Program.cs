using Soulbound.Engine.Contracts;
using Soulbound.Engine.ShaderBuild;

// Usage: ShaderBuild <output folder> <shared include folder> <file.vert.hlsl> ...
// Prints errors as "file(line,column): error CODE: text", so the build shows them where they happened.
string outDir = args[0], includes = args[1];
bool failed = false;
using var compiler = new Dxc();
foreach (string file in args[2..])
{
    string name = Path.GetFileNameWithoutExtension(file);
    string profile = Path.GetExtension(name) switch { ".vert" => "vs_6_0", ".frag" => "ps_6_0", _ => "cs_6_0" };
    var (code, messages) = compiler.Compile(file, profile, includes, Path.GetDirectoryName(file)!);
    if (code == null)
    {
        failed = true;
        // The compiler writes file:line:column, which the build would not recognise.
        Console.WriteLine(System.Text.RegularExpressions.Regex.Replace(messages, @"^(.+?):(\d+):(\d+): (fatal )?error:", "$1($2,$3): error SHADER:",
            System.Text.RegularExpressions.RegexOptions.Multiline));
        continue;
    }
    if (messages.Length > 0) Console.WriteLine(messages);
    try
    {
        ShaderLayout.Read(code); // Rejects binding numbers that would fail later on the graphics card.
        File.WriteAllBytes(Path.Combine(outDir, name + ".spv"), code);
    }
    catch (InvalidDataException e)
    {
        failed = true;
        Console.WriteLine($"{file}(1,1): error SHADER: {e.Message}");
    }
}
return failed ? 1 : 0;
