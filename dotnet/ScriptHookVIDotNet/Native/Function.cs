using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using GTA.Math;

namespace GTA.Native
{
    /// <summary>Slot counts of the named natives (generated, local only).</summary>
    internal static partial class NativeInfo
    {
        static readonly Dictionary<ulong, (byte Args, byte Ret)> table = Build();
        static Dictionary<ulong, (byte, byte)> Build() { var t = new Dictionary<ulong, (byte, byte)>(); Fill(t); return t; }
        static partial void Fill(Dictionary<ulong, (byte Args, byte Ret)> t);
        public static bool TryGet(ulong hash, out (byte Args, byte Ret) info) => table.TryGetValue(hash, out info);
    }

    /// <summary>
    /// One argument of a native call. On this title most values take one 64-bit slot; an entity and a
    /// vector take two. A string is passed as a pointer to a NUL-terminated UTF-8 copy.
    /// </summary>
    public readonly struct InputArgument
    {
        internal readonly ulong A, B;
        internal readonly int Slots;
        internal readonly string? Text;

        InputArgument(ulong a) { A = a; B = 0; Slots = 1; Text = null; }
        InputArgument(ulong a, ulong b) { A = a; B = b; Slots = 2; Text = null; }
        InputArgument(string s) { A = 0; B = 0; Slots = 1; Text = s; }

        public static implicit operator InputArgument(bool v) => new(v ? 1UL : 0UL);
        public static implicit operator InputArgument(int v) => new((ulong)(uint)v);
        public static implicit operator InputArgument(uint v) => new(v);
        public static implicit operator InputArgument(long v) => new((ulong)v);
        public static implicit operator InputArgument(ulong v) => new(v);
        public static implicit operator InputArgument(float v) => new((uint)BitConverter.SingleToInt32Bits(v));
        public static implicit operator InputArgument(double v) => new((uint)BitConverter.SingleToInt32Bits((float)v));
        public static implicit operator InputArgument(Hash v) => new((ulong)v);
        public static implicit operator InputArgument(IntPtr v) => new((ulong)v);
        public static implicit operator InputArgument(string v) => new(v);
        public static implicit operator InputArgument(Vector3 v) => new(v.Slot0, v.Slot1);
        public static implicit operator InputArgument(Entity v) => new(v.Handle0, v.Handle1);
        public static implicit operator InputArgument(Player v) => new((ulong)(uint)v.Handle);
        public static implicit operator InputArgument(OutputArgument v) => new((ulong)v.Pointer);
    }

    /// <summary>A buffer a native writes into (pass it as an argument, then read it).</summary>
    public sealed class OutputArgument : IDisposable
    {
        internal IntPtr Pointer { get; private set; } = Marshal.AllocHGlobal(64);
        public OutputArgument() { unsafe { new Span<byte>((void*)Pointer, 64).Clear(); } }
        public unsafe T GetResult<T>() where T : unmanaged => *(T*)Pointer;
        public unsafe Vector3 GetVector3() => Vector3.FromSlots(((ulong*)Pointer)[0], ((ulong*)Pointer)[1]);
        public void Dispose() { if (Pointer != IntPtr.Zero) { Marshal.FreeHGlobal(Pointer); Pointer = IntPtr.Zero; } }
        ~OutputArgument() => Dispose();
    }

    /// <summary>Calls the title's natives. Only from a script: its constructor, its Tick/Key handlers and what they call.</summary>
    public static class Function
    {
        public static T Call<T>(Hash hash, params InputArgument[] args) => Call<T>((ulong)hash, args);
        public static void Call(Hash hash, params InputArgument[] args) => Invoke((ulong)hash, args, 0);

        public static T Call<T>(ulong hash, params InputArgument[] args)
        {
            ulong[] r = Invoke(hash, args, RetSlots(typeof(T)));
            return Convert<T>(r);
        }

        public static void Call(ulong hash, params InputArgument[] args) => Invoke(hash, args, 0);

        static int RetSlots(Type t) =>
            t == typeof(Vector3) || typeof(Entity).IsAssignableFrom(t) ? 2 : 1;

        static ulong[] Invoke(ulong hash, InputArgument[] args, int retSlots)
        {
            ScriptThread thread = ScriptThread.Current
                ?? throw new InvalidOperationException("natives can only be called from a script's own thread (its constructor, Tick or Key handlers)");
            int slots = 0;
            foreach (var a in args) slots += a.Slots;
            if (NativeInfo.TryGet(hash, out var info))
            {
                if (slots != info.Args)
                    throw new ArgumentException($"native {Name(hash)} takes {info.Args} argument slots, {slots} given (entities and vectors take two)");
                if (retSlots > info.Ret && info.Ret != 0)
                    throw new ArgumentException($"native {Name(hash)} returns {info.Ret} slot(s), the asked type needs {retSlots}");
            }
            if (slots > 32) throw new ArgumentException("more than 32 argument slots");
            var strings = new List<IntPtr>();
            try
            {
                int i = 0;
                foreach (var a in args)
                {
                    if (a.Text != null)
                    {
                        IntPtr p = Marshal.StringToCoTaskMemUTF8(a.Text);
                        strings.Add(p);
                        thread.Args[i++] = (ulong)p;
                    }
                    else
                    {
                        thread.Args[i++] = a.A;
                        if (a.Slots == 2) thread.Args[i++] = a.B;
                    }
                }
                thread.Hash = hash;
                thread.Count = slots;
                thread.CallNative();
                if (!thread.RetOk) throw new InvalidOperationException($"native {Name(hash)} was refused (not found in this game build)");
                return (ulong[])thread.Ret.Clone();
            }
            finally
            {
                foreach (var p in strings) Marshal.FreeCoTaskMem(p);
            }
        }

        static string Name(ulong hash) => Enum.IsDefined(typeof(Hash), hash) ? ((Hash)hash).ToString() : $"0x{hash:X16}";

        static T Convert<T>(ulong[] r)
        {
            Type t = typeof(T);
            object v;
            if (t == typeof(int)) v = (int)(uint)r[0];
            else if (t == typeof(uint)) v = (uint)r[0];
            else if (t == typeof(long)) v = (long)r[0];
            else if (t == typeof(ulong)) v = r[0];
            else if (t == typeof(bool)) v = (uint)r[0] != 0;
            else if (t == typeof(float)) v = BitConverter.Int32BitsToSingle((int)(uint)r[0]);
            else if (t == typeof(IntPtr)) v = (IntPtr)(long)r[0];
            else if (t == typeof(Hash)) v = (Hash)r[0];
            else if (t == typeof(string)) v = Marshal.PtrToStringUTF8((IntPtr)(long)r[0]) ?? "";
            else if (t == typeof(Vector3)) v = Vector3.FromSlots(r[0], r[1]);
            else if (t == typeof(Player)) v = new Player((int)(uint)r[0]);
            else if (t == typeof(Ped)) v = new Ped(r[0], r[1]);
            else if (t == typeof(Vehicle)) v = new Vehicle(r[0], r[1]);
            else if (t == typeof(Prop)) v = new Prop(r[0], r[1]);
            else if (t == typeof(Entity)) v = new Entity(r[0], r[1]);
            else throw new NotSupportedException($"return type {t.Name}");
            return (T)v;
        }
    }
}
