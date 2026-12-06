using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using GTA.Native;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace GTA
{
    /// <summary>
    /// The console (F4, as in Script Hook V .NET): a window over the game with the live ScriptHookVI.log
    /// and a C# line. A line is an expression (its value is printed) or statements; it runs on a script
    /// thread, so natives work. Commands: Help(), Reload(), List(), Abort("name"), Clear().
    /// The window is ours (not a Windows console: closing one of those would close the game); closing
    /// it only hides it.
    /// </summary>
    internal static class GameConsole
    {
        internal static Keys ToggleKey = Keys.F4;
        static ConsoleForm? form;
        static Thread? ui;
        static readonly ConcurrentQueue<Func<object?>> pending = new();

        /// <summary>From the game's key handler (game window in front) or the window itself.</summary>
        internal static void Toggle()
        {
            if (ui == null)
            {
                ui = new Thread(() =>
                {
                    Application.EnableVisualStyles();
                    form = new ConsoleForm();
                    Application.Run(form);
                }) { IsBackground = true, Name = "shvi.net console" };
                ui.SetApartmentState(ApartmentState.STA);
                ui.Start();
                return;
            }
            form?.BeginInvoke(new Action(() => form.Flip()));
        }

        /// <summary>Takes the next compiled line (on the console script's thread).</summary>
        internal static bool TryTake(out Func<object?> run) => pending.TryDequeue(out run!);

        internal static void Print(string text) => form?.Append(text);

        internal static void Submit(string line)
        {
            Print("> " + line);
            if (string.IsNullOrWhiteSpace(line)) return;
            try
            {
                var run = Compile(line, out string? error);
                if (run == null) { Print(error ?? "error"); return; }
                pending.Enqueue(run);
            }
            catch (Exception e) { Print("error: " + e.Message); }
        }

        static int counter;

        static Func<object?>? Compile(string line, out string? error)
        {
            string head = "using System; using System.Linq; using System.Collections.Generic; using GTA; using GTA.Math; using GTA.Native; using static GTA.ConsoleCommands;\n";
            string[] bodies =
            {
                "public static class __Line { public static object __Run() { return (" + line + "\n); } }",
                "public static class __Line { public static object __Run() { " + line + "\n; return null; } }",
            };
            error = null;
            foreach (var body in bodies)
            {
                var tree = CSharpSyntaxTree.ParseText(head + body, new CSharpParseOptions(LanguageVersion.Latest));
                var c = CSharpCompilation.Create("console_" + Interlocked.Increment(ref counter), new[] { tree }, ScriptDomain.References(),
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
                using var ms = new MemoryStream();
                var r = c.Emit(ms);
                if (!r.Success)
                {
                    error ??= string.Join(Environment.NewLine, r.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Take(3).Select(d => d.GetMessage()));
                    continue;
                }
                // The default context: console lines are small and few; they stay loaded.
                var a = Assembly.Load(ms.ToArray());
                var m = a.GetType("__Line")!.GetMethod("__Run")!;
                return () => m.Invoke(null, null);
            }
            return null;
        }

        sealed class ConsoleForm : Form
        {
            readonly TextBox log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, WordWrap = true };
            readonly TextBox input = new() { Dock = DockStyle.Bottom };
            readonly List<string> history = new();
            int at;
            readonly System.Windows.Forms.Timer tail = new() { Interval = 250 };
            long logPos;

            public ConsoleForm()
            {
                Text = "Script Hook VI .NET Console (F4)";
                Width = 1000; Height = 420;
                StartPosition = FormStartPosition.Manual;
                Location = new Point(40, 40);
                TopMost = true;
                KeyPreview = true;
                ShowInTaskbar = true;
                var mono = new Font("Consolas", 10f);
                foreach (var t in new[] { log, input })
                {
                    t.Font = mono; t.BackColor = Color.FromArgb(18, 18, 24); t.ForeColor = Color.FromArgb(220, 220, 220); t.BorderStyle = BorderStyle.None;
                }
                input.BackColor = Color.FromArgb(32, 32, 44);
                BackColor = Color.FromArgb(18, 18, 24);
                Controls.Add(log);
                Controls.Add(input);
                input.KeyDown += OnInputKey;
                KeyDown += (_, e) => { if (e.KeyCode == ToggleKey || e.KeyCode == Keys.Escape) { Hide(); e.Handled = true; } };
                FormClosing += (_, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
                Shown += (_, _) => input.Focus();
                tail.Tick += (_, _) => Tail();
                tail.Start();
                string path = Path.Combine(ScriptDomain.Root, "ScriptHookVI.log");
                // Start with the last part of the log.
                try { logPos = System.Math.Max(0, new FileInfo(path).Length - 16384); } catch (Exception) { }
                Append("Script Hook VI .NET console. Type C# (an expression prints its value) or Help().");
            }

            internal void Flip()
            {
                if (Visible) Hide();
                else { Show(); Activate(); input.Focus(); }
            }

            internal void Append(string text)
            {
                if (!IsHandleCreated) return;
                BeginInvoke(new Action(() =>
                {
                    if (log.TextLength > 200_000) log.Text = log.Text[^100_000..];
                    log.AppendText(text.Replace("\n", Environment.NewLine) + Environment.NewLine);
                }));
            }

            void Tail()
            {
                string path = Path.Combine(ScriptDomain.Root, "ScriptHookVI.log");
                try
                {
                    using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    if (f.Length < logPos) logPos = 0;
                    if (f.Length == logPos) return;
                    f.Position = logPos;
                    var buf = new byte[f.Length - logPos];
                    int n = f.Read(buf, 0, buf.Length);
                    logPos += n;
                    log.AppendText(Encoding.UTF8.GetString(buf, 0, n).Replace("\r\n", "\n").Replace("\n", Environment.NewLine));
                }
                catch (Exception) { }
            }

            void OnInputKey(object? sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    string line = input.Text;
                    input.Clear();
                    if (line.Length > 0) { history.Add(line); at = history.Count; }
                    e.SuppressKeyPress = true;
                    ThreadPool.QueueUserWorkItem(_ => Submit(line)); // compiling takes a moment: off the window's thread
                }
                else if (e.KeyCode == Keys.Up && history.Count > 0) { at = System.Math.Max(0, at - 1); input.Text = history[at]; input.SelectionStart = input.TextLength; e.Handled = true; }
                else if (e.KeyCode == Keys.Down && history.Count > 0) { at = System.Math.Min(history.Count, at + 1); input.Text = at < history.Count ? history[at] : ""; input.SelectionStart = input.TextLength; e.Handled = true; }
            }
        }
    }

    /// <summary>The console's own script: runs typed lines on a script thread (natives allowed).</summary>
    internal sealed class ConsoleScript : Script
    {
        public ConsoleScript()
        {
            Tick += (_, _) =>
            {
                while (GameConsole.TryTake(out var run))
                {
                    try
                    {
                        object? r = run();
                        GameConsole.Print(r == null ? "ok" : Describe(r));
                    }
                    catch (TargetInvocationException e) when (e.InnerException is not ScriptAbortedException)
                    {
                        GameConsole.Print("error: " + (e.InnerException?.Message ?? e.Message));
                    }
                }
            };
        }

        static string Describe(object r) => r is System.Collections.IEnumerable list && r is not string
            ? string.Join(Environment.NewLine, list.Cast<object?>().Select(o => o?.ToString() ?? "null"))
            : r.ToString() ?? "";
    }

    /// <summary>Commands for the console (also callable from scripts).</summary>
    public static class ConsoleCommands
    {
        public static string Help() => string.Join(Environment.NewLine,
            "Type C#: an expression prints its value, e.g.  Game.PlayerPed.Position",
            "  statements too, e.g.  Game.PlayerPed.Position += new Vector3(0, 0, 10)",
            "  natives: Function.Call<int>(Hash.GET_GAME_TIMER)",
            "Commands: Help()  Reload()  List()  Abort(\"name\")  Clear()",
            $"Keys: {GameConsole.ToggleKey} console, {ScriptDomain.ReloadKey} reload scripts");

        public static string Reload() { ScriptDomain.RequestReload(); return "reloading scripts"; }
        public static IEnumerable<string> List() => ScriptDomain.Names();
        public static string Abort(string name) => ScriptDomain.RequestAbort(name) ? $"stopping {name}" : $"no script {name}";
        public static string Clear() { GameConsole.Print(new string('\n', 40)); return ""; }
    }
}
