# Sets up a cloud machine to build and run the engine without a graphics card. Use: source engine/tools/cloud-env.sh
# Everything comes from the Nix cache, because Microsoft's and GitHub's download sites are blocked there.
# Mesa's software driver draws the pictures, so speeds measured here mean nothing.
_pkgs=https://channels.nixos.org/nixos-unstable/nixexprs.tar.zst
_get() { nix build --no-link --print-out-paths "$_pkgs#$1" | grep -v -- '-man$\|-doc$\|-dev$\|-debug$' | head -1; }

_sdk=$(_get dotnetCorePackages.sdk_10_0)
export DOTNET_ROOT="$_sdk/share/dotnet" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export PATH="$_sdk/bin:$(_get xorg.xorgserver)/bin:$PATH"
export VK_DRIVER_FILES="$(_get mesa)/share/vulkan/icd.d/lvp_icd.x86_64.json"
export VK_ADD_LAYER_PATH="$(_get vulkan-validation-layers)/share/vulkan/explicit_layer.d" # for --gpu-debug
export SDL_VULKAN_LIBRARY="$(_get vulkan-loader)/lib/libvulkan.so.1"
# The shader compiler needs zlib and the C++ library. SDL needs the X11 ones, but only to open a window.
for _lib in zlib stdenv.cc.cc.lib xorg.libX11 xorg.libXext xorg.libXrandr xorg.libXcursor xorg.libXi xorg.libXfixes xorg.libXScrnSaver libxkbcommon xorg.libxcb; do
    LD_LIBRARY_PATH="$(_get $_lib)/lib${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
done
export LD_LIBRARY_PATH
