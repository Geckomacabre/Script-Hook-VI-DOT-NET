# Script Hook VI .NET

C# scripts for GTA VI running under larp, on [Script Hook VI](https://github.com/Geckomacabre/Script-Hook-VI).
Scripts are written the same way as for Script Hook V .NET: derive from `Script`, handle `Tick` and the
key events, and call natives with `Function.Call`.

This is an independent project. It is not Script Hook V .NET and is not affiliated with it.

No game files are included in this repository. The full native list is made on your machine from the
game's own scripts by `tools/gen-natives.py` and is never committed (see `.gitignore`).

**Status:** tested offline against a stand-in host that runs scripts in fibers the way larp's does,
including forced garbage collections every frame. Not yet run in game under larp.

## Install

Script Hook VI comes first: a larp build with its host, run with `LARP_SHVI=1`, and `ScriptHookVI.dll`
from the Script Hook VI repository. This needs API 2 (`nativeInvoke` and `scriptRegisterTick`). With
an older `ScriptHookVI.dll`, the log says so and nothing starts.

In larp's Script Hook VI folder (the one with `ScriptHookVI.dll`):

- `scripts\ScriptHookVIDotNet.asi`: the native host. larp only loads plugins from `scripts\`.
- `dotnet\`: the managed files (`ScriptHookVIDotNet.dll`, its `.runtimeconfig.json` and `.deps.json`,
  and the two `Microsoft.CodeAnalysis` DLLs).
- `scripts\*.cs`: scripts, compiled when they load. `scripts\*.dll`: scripts already compiled against
  `ScriptHookVIDotNet.dll`.

Needs the .NET 8 Desktop Runtime (x64). It is found through `DOTNET_ROOT`, else `%ProgramFiles%\dotnet`.

## In game

Keys are read while the game's window is in front:

- **Insert** reloads every script.
- **F4** opens the console: the .NET log, and C# lines run on a script thread.
  Its commands are `Help()`, `Reload()`, `List()`, `Abort("name")` and `Clear()`.

`dotnet/examples/HelloDotNet.cs` is a test script:

- Every 2 s it logs the player's position, heading, health and the time of day.
- F7 lifts the player 5 m, using a blocking `Wait` in a key handler.

## How it works

1. larp's Script Hook VI host loads `ScriptHookVIDotNet.asi` like any plugin.
2. On its own thread (never under the loader lock, never on the game's thread), the native host starts
   .NET 8 through `hostfxr` and calls `GTA.Host.Init`.
3. `Init` registers one tick callback (`scriptRegisterTick`). Once a frame, on the game's script thread,
   it reads the keys and hands each script the frame in turn.
4. Each script runs on its own thread. Its native calls are passed back to the tick and made there, so
   natives are only called from the game's script thread.
5. Natives go through Script Hook VI's `nativeInvoke`. On this game an entity or a vector takes two
   argument slots; `Function.Call` does the packing.

## Build

Needs Rust (edition 2024) and the .NET 8 SDK on Windows x64.

```
cargo build --release
dotnet build -c Release dotnet\ScriptHookVIDotNet\ScriptHookVIDotNet.csproj -o target\dotnet
```

Output: `target\release\ScriptHookVIDotNet.dll` (rename it to `ScriptHookVIDotNet.asi`) and `target\dotnet\`.

Optional full native list (all names in the `Hash` enum): make a natives header from the game's scripts, then

```
python tools/gen-natives.py <natives.hpp> dotnet/ScriptHookVIDotNet/Generated/Natives.g.cs
```

Without it, the built-in core list is used, and any other native is called by hash: `Function.Call(0x..., ...)`.

## License

zlib. See [LICENSE](LICENSE).
