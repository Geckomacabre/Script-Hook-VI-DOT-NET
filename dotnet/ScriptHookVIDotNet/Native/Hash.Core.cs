// The natives the built-in wrappers use. Used only when Generated/Natives.g.cs (the full list, made
// locally by tools/gen-natives.py) is absent; then other natives are called by hash: Function.Call(0x..., ...).
namespace GTA.Native
{
    public enum Hash : ulong
    {
        DOES_ENTITY_EXIST = 0xD1F0E9882BD42914,
        GET_CLOCK_HOURS = 0x3D4E6E6637D30DF7,
        GET_CLOCK_MINUTES = 0x47DC2440B1E9DDCE,
        GET_ENTITY_COORDS = 0x6C660BB25792A0F9,
        GET_ENTITY_FORWARD_VECTOR = 0xA44F6468DBED263F,
        GET_ENTITY_HEADING = 0x91D0AAF83DCF226A,
        GET_ENTITY_HEALTH = 0x158C3F087DC97878,
        GET_ENTITY_MODEL = 0x6DEF2C9A2589560C,
        GET_ENTITY_SPEED = 0x5ACC207E04945AEF,
        GET_FRAME_COUNT = 0x030EFF3E882056A7,
        GET_GAME_TIMER = 0x582C0998B0981713,
        GET_PLAYER_INDEX = 0x26A8372BB81C7A4F,
        GET_PLAYER_PED = 0x2DFE46C8D8A0DAA1,
        IS_ENTITY_DEAD = 0x18AFB44582A4E077,
        IS_PED_DEAD_OR_DYING = 0x7736AFC7CCE82124,
        PLAYER_PED_ID = 0x6471F11FF69D8A77,
        SET_ENTITY_COORDS = 0xF9F5FD94F97BC258,
        SET_ENTITY_HEADING = 0xBA3B9AE430D463F9,
        SET_ENTITY_INVINCIBLE = 0x3BD903475A3C78C9,
        SET_VEHICLE_ENGINE_ON = 0x3465D18749B305EB,
        SET_VEHICLE_FIXED = 0x562E51A9867EED7D,
    }

    internal static partial class NativeInfo
    {
        static partial void Fill(System.Collections.Generic.Dictionary<ulong, (byte Args, byte Ret)> t)
        {
            t[0xD1F0E9882BD42914] = (2, 1);
            t[0x3D4E6E6637D30DF7] = (0, 1);
            t[0x47DC2440B1E9DDCE] = (0, 1);
            t[0x6C660BB25792A0F9] = (3, 2);
            t[0xA44F6468DBED263F] = (2, 2);
            t[0x91D0AAF83DCF226A] = (2, 1);
            t[0x158C3F087DC97878] = (2, 1);
            t[0x6DEF2C9A2589560C] = (2, 1);
            t[0x5ACC207E04945AEF] = (2, 1);
            t[0x030EFF3E882056A7] = (0, 1);
            t[0x582C0998B0981713] = (0, 1);
            t[0x26A8372BB81C7A4F] = (0, 1);
            t[0x2DFE46C8D8A0DAA1] = (1, 2);
            t[0x18AFB44582A4E077] = (2, 1);
            t[0x7736AFC7CCE82124] = (3, 1);
            t[0x6471F11FF69D8A77] = (0, 2);
            t[0xF9F5FD94F97BC258] = (9, 0);
            t[0xBA3B9AE430D463F9] = (3, 0);
            t[0x3BD903475A3C78C9] = (3, 0);
            t[0x3465D18749B305EB] = (5, 0);
            t[0x562E51A9867EED7D] = (2, 0);
        }
    }
}
