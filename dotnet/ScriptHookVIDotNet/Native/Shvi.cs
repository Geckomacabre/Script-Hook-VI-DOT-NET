using System;
using System.Runtime.InteropServices;
using System.Text;

namespace GTA.Native
{
    /// <summary>Script Hook VI's exports (ScriptHookVI.dll is loaded before this assembly).</summary>
    internal static unsafe class Shvi
    {
        const string Dll = "ScriptHookVI.dll";

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern ulong* nativeInvoke(ulong hash, ulong* args, uint count);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void scriptRegisterTick(IntPtr module, delegate* unmanaged[Cdecl]<void> f);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void scriptUnregisterTick(IntPtr module);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern uint shviApiVersion();

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        static extern void shviLog(byte* text);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr getGameBuild();

        public static string GameBuild => Marshal.PtrToStringUTF8(getGameBuild()) ?? "";

        public static void Log(string text)
        {
            byte[] b = Encoding.UTF8.GetBytes("[.NET] " + text + "\0");
            fixed (byte* p = b) shviLog(p);
            GameConsole.Log("[.NET] " + text);
        }
    }

    internal static class User32
    {
        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vk);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    }

    internal static class Kernel32
    {
        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();
    }
}
