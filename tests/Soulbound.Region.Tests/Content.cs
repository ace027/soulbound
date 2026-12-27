using Soulbound.Rules;
using Soulbound.Server;

namespace Soulbound.Region.Tests;

internal static class Content
{
    private static readonly Lazy<ContentSet> Lazy = new(() => { Directory.SetCurrentDirectory(AppContext.BaseDirectory); return SkillCopies.Fill(ContentSet.Load(Machine.DataDir()), 300); });
    public static ContentSet Set => Lazy.Value;
}
