using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using GTA.Native;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace GTA
{
    /// <summary>Script files in their own (unloadable) load context; the API is shared with the host.</summary>
    internal sealed class ScriptLoadContext : AssemblyLoadContext
    {
        readonly string dir;
        public ScriptLoadContext(string dir) : base("scripts", isCollectible: true) { this.dir = dir; }

        protected override Assembly? Load(AssemblyName name)
        {
            // The one API assembly every script binds to (else Script would be another type).
            if (name.Name == typeof(Script).Assembly.GetName().Name) return typeof(Script).Assembly;
            string local = Path.Combine(dir, name.Name + ".dll");
            return File.Exists(local) ? LoadFromAssemblyPath(local) : null;
        }
    }

    internal static class ScriptDomain
    {
        static readonly List<ScriptThread> scripts = new();
        static readonly ConcurrentQueue<Type> pending = new();
        static readonly ConcurrentDictionary<Assembly, string> sources = new();
        static ScriptLoadContext? context;
        static volatile bool loading;
        static volatile bool reload;
        static readonly ConcurrentQueue<string> aborts = new();

        internal static void RequestReload() => reload = true;
        internal static IEnumerable<string> Names() => scripts.ToArray().Where(s => !s.Dead).Select(s => s.Name).ToArray();
        internal static bool RequestAbort(string name)
        {
            bool any = scripts.ToArray().Any(s => s.Name == name || s.Name.EndsWith("." + name));
            if (any) aborts.Enqueue(name);
            return any;
        }

        internal static string Root = "";
        internal static string ScriptsDir => Path.Combine(Root, "scripts");
        /// <summary>The reload key (Insert, as in Script Hook V .NET).</summary>
        internal static Keys ReloadKey = Keys.Insert;

        internal static string SourceOf(Assembly a) => sources.TryGetValue(a, out var s) ? s : a.Location;

        internal static void Start()
        {
            if (loading) return;
            loading = true;
            new Thread(LoadAll) { IsBackground = true, Name = "shvi.net loader" }.Start();
        }

        // ---- the title's script thread (tick callback) --------------------------------------

        internal static void Tick()
        {
            if (reload && !loading)
            {
                reload = false;
                Shvi.Log("reloading scripts");
                foreach (var s in scripts) s.Abort();
                scripts.Clear();
                var old = context;
                context = null;
                sources.Clear();
                old?.Unload();
                Start();
            }
            while (aborts.TryDequeue(out var name))
                foreach (var s in scripts.Where(s => s.Name == name || s.Name.EndsWith("." + name)).ToArray()) s.Abort();
            while (pending.TryDequeue(out var t)) scripts.Add(new ScriptThread(t));
            long now = Environment.TickCount64;
            foreach (var s in scripts.ToArray())
            {
                if (!s.Dead && s.ResumeAt <= now) s.Resume();
            }
            scripts.RemoveAll(s => s.Dead);
        }

        internal static void Key(uint vk, bool alt, bool down)
        {
            Keys k = (Keys)vk;
            if (User32.GetAsyncKeyState(0x10) < 0) k |= Keys.Shift;
            if (User32.GetAsyncKeyState(0x11) < 0) k |= Keys.Control;
            if (alt) k |= Keys.Alt;
            if (down && (Keys)vk == ReloadKey) { reload = true; return; }
            if (down && (Keys)vk == GameConsole.ToggleKey) { GameConsole.Toggle(); return; }
            foreach (var s in scripts) s.QueueKey(new KeyEventArgs(k), down);
        }

        // ---- the loader thread ----------------------------------------------------------------

        static void LoadAll()
        {
            try
            {
                Directory.CreateDirectory(ScriptsDir);
                var ctx = new ScriptLoadContext(ScriptsDir);
                var found = new List<Type>();
                foreach (var file in Directory.GetFiles(ScriptsDir, "*.cs").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    var a = Compile(ctx, file);
                    if (a != null) found.AddRange(ScriptTypes(a, file));
                }
                foreach (var file in Directory.GetFiles(ScriptsDir, "*.dll").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    try
                    {
                        AssemblyName.GetAssemblyName(file); // not .NET: BadImageFormatException
                        var a = ctx.LoadFromAssemblyPath(file);
                        if (a.GetReferencedAssemblies().Any(r => r.Name == typeof(Script).Assembly.GetName().Name))
                            found.AddRange(ScriptTypes(a, file));
                    }
                    catch (BadImageFormatException) { }
                    catch (Exception e) { Shvi.Log($"{Path.GetFileName(file)} not loaded: {e.Message}"); }
                }
                context = ctx;
                Shvi.Log($"{found.Count} script(s) from {ScriptsDir}");
                pending.Enqueue(typeof(ConsoleScript));
                foreach (var t in found) pending.Enqueue(t);
            }
            catch (Exception e)
            {
                Shvi.Log("loading scripts failed: " + e);
            }
            finally
            {
                loading = false;
            }
        }

        static IEnumerable<Type> ScriptTypes(Assembly a, string file)
        {
            sources[a] = file;
            Type[] types;
            try { types = a.GetTypes(); }
            catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray()!; }
            return types.Where(t => t.IsClass && !t.IsAbstract && typeof(Script).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null);
        }

        static List<MetadataReference>? references;

        internal static List<MetadataReference> References()
        {
            lock (aborts)
            {
                if (references != null) return references;
                references = new List<MetadataReference>();
                var tpa = (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? "").Split(Path.PathSeparator);
                foreach (var p in tpa.Where(p => p.Length > 0 && File.Exists(p)))
                {
                    try { references.Add(MetadataReference.CreateFromFile(p)); } catch (Exception) { }
                }
                references.Add(MetadataReference.CreateFromFile(typeof(Script).Assembly.Location));
                return references;
            }
        }

        static Assembly? Compile(ScriptLoadContext ctx, string file)
        {
            var refs = new List<MetadataReference>(References());
            foreach (var dll in Directory.GetFiles(ScriptsDir, "*.dll"))
            {
                try { AssemblyName.GetAssemblyName(dll); refs.Add(MetadataReference.CreateFromFile(dll)); } catch (Exception) { }
            }
            var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.Latest), file, Encoding.UTF8);
            var compilation = CSharpCompilation.Create(
                Path.GetFileNameWithoutExtension(file) + "_" + Guid.NewGuid().ToString("N"),
                new[] { tree },
                refs,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release, allowUnsafe: true));
            using var ms = new MemoryStream();
            var result = compilation.Emit(ms);
            if (!result.Success)
            {
                foreach (var d in result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Take(10))
                    Shvi.Log($"{Path.GetFileName(file)}: {d}");
                return null;
            }
            ms.Position = 0;
            return ctx.LoadFromStream(ms);
        }
    }

    /// <summary>The native side's way in (ScriptHookVIDotNet.asi calls Init on its own thread).</summary>
    public static unsafe class Host
    {
        static readonly IntPtr Module = (IntPtr)0x5348564E; // an id for Script Hook VI's tick list

        [UnmanagedCallersOnly]
        public static int Init(IntPtr root)
        {
            try
            {
                ScriptDomain.Root = Marshal.PtrToStringUni(root) ?? "";
                uint api = 0;
                try { api = Shvi.shviApiVersion(); } catch (EntryPointNotFoundException) { }
                if (api < 2)
                {
                    Shvi.Log("ScriptHookVI.dll is too old (needs API 2: nativeInvoke and scriptRegisterTick): not started");
                    return 1;
                }
                Shvi.Log($"Script Hook VI .NET {typeof(Host).Assembly.GetName().Version} on .NET {Environment.Version}, game build {Shvi.GameBuild}; console {GameConsole.ToggleKey}, reload {ScriptDomain.ReloadKey}");
                ScriptDomain.Start();
                // Keys are read in the tick, so all of this assembly's work on the game's thread runs
                // in the one tick script (never on that thread's own stack as well).
                Shvi.scriptRegisterTick(Module, &OnTick);
                return 0;
            }
            catch (Exception e)
            {
                try { Shvi.Log("init failed: " + e); } catch (Exception) { }
                return 1;
            }
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })]
        static void OnTick()
        {
            try { PollKeys(); }
            catch (Exception e) { try { Shvi.Log("keys: " + e); } catch (Exception) { } }
            try { ScriptDomain.Tick(); }
            catch (Exception e) { try { Shvi.Log("tick: " + e); } catch (Exception) { } }
        }

        static readonly bool[] keyDown = new bool[256];

        /// <summary>Key changes since the last tick, while one of the game's windows is in front (not the console).</summary>
        static void PollKeys()
        {
            IntPtr front = User32.GetForegroundWindow();
            uint thread = User32.GetWindowThreadProcessId(front, out uint pid);
            if (pid != (uint)Environment.ProcessId || thread == GameConsole.UiThreadId) return;
            bool alt = User32.GetAsyncKeyState(0x12) < 0;
            for (int vk = 1; vk < 255; vk++)
            {
                bool down = User32.GetAsyncKeyState(vk) < 0;
                if (down == keyDown[vk]) continue;
                keyDown[vk] = down;
                ScriptDomain.Key((uint)vk, alt, down);
            }
        }
    }
}
