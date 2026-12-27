using SDL;
using static SDL.SDL3;

namespace Soulbound.Engine.Host;

public sealed class SdlException(string what) : Exception($"{what}: {SDL_GetError()}");

internal static unsafe class Sdl
{
    public static void Check(SDLBool ok, string what) { if (!ok) throw new SdlException(what); }

    public static T* Check<T>(T* made, string what) where T : unmanaged => made != null ? made : throw new SdlException(what);
}
