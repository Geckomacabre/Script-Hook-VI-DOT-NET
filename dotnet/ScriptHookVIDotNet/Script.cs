using System;
using System.Windows.Forms;

namespace GTA
{
    /// <summary>
    /// The base of a script, as in Script Hook V .NET. Derive from it with a public parameterless
    /// constructor; hook <see cref="Tick"/> (every <see cref="Interval"/> ms) and the key events. Each
    /// script runs on its own thread in lock step with the game: <see cref="Wait"/> gives the frame
    /// back and continues later, so a loop with Wait(0) is fine.
    /// </summary>
    public abstract class Script
    {
        readonly ScriptThread thread;

        protected Script()
        {
            thread = ScriptThread.Current ?? throw new InvalidOperationException("scripts are created by Script Hook VI .NET, not with new");
            Name = GetType().FullName ?? GetType().Name;
            Filename = ScriptDomain.SourceOf(GetType().Assembly);
        }

        /// <summary>Every <see cref="Interval"/> ms, on the script's thread.</summary>
        public event EventHandler? Tick;
        public event KeyEventHandler? KeyDown;
        public event KeyEventHandler? KeyUp;
        /// <summary>When the script stops (reload, an error, or the game closing). No natives here.</summary>
        public event EventHandler? Aborted;

        /// <summary>Milliseconds between ticks (0: every frame).</summary>
        public int Interval { get; set; }
        public string Name { get; }
        /// <summary>The file the script came from (.cs or .dll).</summary>
        public string Filename { get; }

        /// <summary>Gives the frame back to the game; continues after <paramref name="ms"/> ms (0: next frame).</summary>
        public static void Wait(int ms) =>
            (ScriptThread.Current ?? throw new InvalidOperationException("Wait is only for a script's own thread")).Yield(ms);

        /// <summary>Wait(0).</summary>
        public static void Yield() => Wait(0);

        /// <summary>Stops this script.</summary>
        public void Abort()
        {
            thread.Aborting = true;
            if (ScriptThread.Current == thread) throw new ScriptAbortedException();
        }

        internal void RaiseTick() => Tick?.Invoke(this, EventArgs.Empty);
        internal void RaiseKey(KeyEventArgs e, bool down) => (down ? KeyDown : KeyUp)?.Invoke(this, e);
        internal void RaiseAborted() => Aborted?.Invoke(this, EventArgs.Empty);

        public override string ToString() => Name;
    }
}
