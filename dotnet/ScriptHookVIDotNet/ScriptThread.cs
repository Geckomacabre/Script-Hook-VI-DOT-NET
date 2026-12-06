using System;
using System.Collections.Concurrent;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using GTA.Native;

namespace GTA
{
    /// <summary>Thrown inside a script that is being stopped; let it pass.</summary>
    public sealed class ScriptAbortedException : Exception
    {
        public ScriptAbortedException() : base("the script was stopped") { }
    }

    /// <summary>
    /// One script on its own managed thread, run in lock step with the title's script thread: the
    /// title's thread resumes it and waits; the script runs until it waits (Wait / the end of a tick),
    /// and every native it calls is carried out on the title's thread meanwhile (the title's natives
    /// need their own thread). Nothing of a script ever runs while the title's thread runs on.
    /// </summary>
    internal sealed unsafe class ScriptThread
    {
        enum Msg { None, Native, Yield, Done }

        [ThreadStatic] internal static ScriptThread? Current;

        /// <summary>How long one resume may run before the script is given up on.</summary>
        const int ResumeLimitMs = 5000;

        readonly Type type;
        readonly Thread thread;
        readonly SemaphoreSlim toScript = new(0), toGame = new(0);
        readonly ConcurrentQueue<(KeyEventArgs Args, bool Down)> keys = new();
        volatile Msg msg;
        internal Script? Script;

        internal ulong Hash;
        internal readonly ulong[] Args = new ulong[32];
        internal int Count;
        internal readonly ulong[] Ret = new ulong[16];
        internal bool RetOk;

        internal long ResumeAt;
        internal volatile bool Dead;
        internal volatile bool Aborting;
        internal string Name => type.FullName ?? type.Name;
        internal Assembly Assembly => type.Assembly;

        internal ScriptThread(Type type)
        {
            this.type = type;
            thread = new Thread(Run) { IsBackground = true, Name = "script " + Name };
            thread.Start();
        }

        internal void QueueKey(KeyEventArgs e, bool down) => keys.Enqueue((e, down));

        // ---- the title's script thread ------------------------------------------------------

        /// <summary>Runs the script until it yields, carrying out its native calls.</summary>
        internal void Resume()
        {
            msg = Msg.None;
            toScript.Release();
            long deadline = Environment.TickCount64 + ResumeLimitMs;
            while (true)
            {
                int left = (int)System.Math.Max(0, deadline - Environment.TickCount64);
                if (!toGame.Wait(left))
                {
                    Shvi.Log($"{Name} ran {ResumeLimitMs} ms without waiting: stopped (call Wait or return from Tick)");
                    Aborting = true;
                    Dead = true;
                    return;
                }
                switch (msg)
                {
                    case Msg.Native:
                        fixed (ulong* a = Args)
                        {
                            ulong* r = Shvi.nativeInvoke(Hash, a, (uint)Count);
                            RetOk = r != null;
                            for (int i = 0; i < Ret.Length; i++) Ret[i] = r != null ? r[i] : 0;
                        }
                        msg = Msg.None;
                        toScript.Release();
                        continue;
                    case Msg.Yield:
                        return;
                    case Msg.Done:
                        Dead = true;
                        return;
                }
            }
        }

        /// <summary>Stops the script: it wakes into a ScriptAbortedException and unwinds.</summary>
        internal void Abort()
        {
            if (Dead) return;
            Aborting = true;
            msg = Msg.None;
            toScript.Release();
            for (int i = 0; i < 4 && toGame.Wait(1000); i++)
            {
                if (msg == Msg.Done) break;
                if (msg == Msg.Native) { RetOk = false; Array.Clear(Ret); }
                msg = Msg.None;
                toScript.Release();
            }
            Dead = true;
        }

        // ---- the script's own thread --------------------------------------------------------

        void Run()
        {
            Current = this;
            toScript.Wait();
            try
            {
                if (Aborting) throw new ScriptAbortedException();
                try
                {
                    Script = (Script)Activator.CreateInstance(type)!;
                }
                catch (TargetInvocationException e) when (e.InnerException != null)
                {
                    throw e.InnerException;
                }
                Shvi.Log($"started {Name}");
                while (true)
                {
                    while (keys.TryDequeue(out var k)) Script.RaiseKey(k.Args, k.Down);
                    Script.RaiseTick();
                    Yield(Script.Interval);
                }
            }
            catch (ScriptAbortedException) { }
            catch (Exception e)
            {
                Shvi.Log($"{Name} failed and was stopped: {e}");
            }
            finally
            {
                try { Script?.RaiseAborted(); } catch (Exception) { }
                Shvi.Log($"stopped {Name}");
                msg = Msg.Done;
                toGame.Release();
            }
        }

        void CheckThread()
        {
            if (Current != this) throw new InvalidOperationException("called from another thread than the script's own");
        }

        internal void Yield(int ms)
        {
            CheckThread();
            if (Aborting) throw new ScriptAbortedException();
            ResumeAt = Environment.TickCount64 + System.Math.Max(0, ms);
            msg = Msg.Yield;
            toGame.Release();
            toScript.Wait();
            if (Aborting) throw new ScriptAbortedException();
            while (keys.TryDequeue(out var k)) Script?.RaiseKey(k.Args, k.Down);
        }

        internal void CallNative()
        {
            CheckThread();
            if (Aborting) throw new ScriptAbortedException();
            msg = Msg.Native;
            toGame.Release();
            toScript.Wait();
            if (Aborting) throw new ScriptAbortedException();
        }
    }
}
