# Script Hook VI .NET

C# scripts for GTA VI, running on [Script Hook VI](https://github.com/Geckomacabre/Script-Hook-VI) under Darner,
the Xbox Series compatibility layer for Windows. Scripts are written the same way as for Script Hook V .NET:
derive from `Script`, handle `Tick` and the key events, and call natives with `Function.Call`.

This is an independent project. It is not Script Hook V .NET and is not affiliated with it.

No game files are included in this repository. The full native list is made on your machine from the
game's own scripts by `tools/gen-natives.py` and is never committed (see `.gitignore`).

## Install

Next to `ScriptHookVI.dll` (Script Hook VI installed first):

- `ScriptHookVIDotNet.asi`: the native host. It may also go in `scripts\`.
- `dotnet\`: the managed files (`ScriptHookVIDotNet.dll`, its `.runtimeconfig.json`, `.deps.json` and the two
  `Microsoft.CodeAnalysis` DLLs).
- `scripts\*.cs`: scripts, compiled when they load. `scripts\*.dll`: scripts already compiled against
  `ScriptHookVIDotNet.dll`.

Needs the .NET 8 Desktop Runtime (x64). It is found through `DOTNET_ROOT`, else `%ProgramFiles%\dotnet`.

## In game

- **Insert** reloads every script.
- **F4** opens the console: the live `ScriptHookVI.log`, and C# lines run on a script thread.
  Its commands are `Help()`, `Reload()`, `List()`, `Abort("name")` and `Clear()`.

`dotnet/examples/HelloDotNet.cs` is a test script:
- Every 2 s it logs the player's position, heading, health and the time of day.
- F7 lifts the player 5 m, using a blocking `Wait` in a key handler.

## How it works

1. Script Hook VI loads `ScriptHookVIDotNet.asi` like any plugin.
2. On its own thread (never under the loader lock, never on the game's thread), the host starts .NET 8 through `hostfxr` and calls `GTA.Host.Init`.
3. Each script runs on its own thread. The game's script tick (Script Hook VI's `scriptRegisterTick`) hands each one the frame in turn, so natives are only called from the game's script thread.
4. Natives go through Script Hook VI's `nativeInvoke`. On this game an entity or a vector takes two argument slots; `Function.Call` does the packing.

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
