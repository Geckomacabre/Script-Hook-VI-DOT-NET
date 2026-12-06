using System;
using GTA.Math;
using GTA.Native;

namespace GTA
{
    /// <summary>
    /// A thing in the world. On this title an entity is two 64-bit slots (as natives take and return it).
    /// Only natives whose arguments are known from the game's own scripts are wrapped; anything else
    /// is a <see cref="Function.Call{T}(Hash, InputArgument[])"/> away.
    /// </summary>
    public class Entity : IEquatable<Entity>
    {
        public ulong Handle0 { get; }
        public ulong Handle1 { get; }

        public Entity(ulong handle0, ulong handle1) { Handle0 = handle0; Handle1 = handle1; }

        public bool Exists() => (Handle0 | Handle1) != 0 && Function.Call<bool>(Hash.DOES_ENTITY_EXIST, this);
        public bool IsDead => Function.Call<bool>(Hash.IS_ENTITY_DEAD, this);
        public ulong Model => Function.Call<ulong>(Hash.GET_ENTITY_MODEL, this);
        public int Health => Function.Call<int>(Hash.GET_ENTITY_HEALTH, this);
        public float Speed => Function.Call<float>(Hash.GET_ENTITY_SPEED, this);
        public Vector3 ForwardVector => Function.Call<Vector3>(Hash.GET_ENTITY_FORWARD_VECTOR, this);

        public Vector3 Position
        {
            get => Function.Call<Vector3>(Hash.GET_ENTITY_COORDS, this, false);
            // (entity, position, xAxis false, yAxis true, zAxis true, clearArea false, -1.0f) as the game's scripts call it.
            set => Function.Call(Hash.SET_ENTITY_COORDS, this, value, false, true, true, false, -1.0f);
        }

        public float Heading
        {
            get => Function.Call<float>(Hash.GET_ENTITY_HEADING, this);
            set => Function.Call(Hash.SET_ENTITY_HEADING, this, value);
        }

        public bool IsInvincible { set => Function.Call(Hash.SET_ENTITY_INVINCIBLE, this, value); }

        public bool Equals(Entity? o) => o is not null && o.Handle0 == Handle0 && o.Handle1 == Handle1;
        public override bool Equals(object? o) => Equals(o as Entity);
        public override int GetHashCode() => HashCode.Combine(Handle0, Handle1);
        public static bool operator ==(Entity? a, Entity? b) => a is null ? b is null : a.Equals(b);
        public static bool operator !=(Entity? a, Entity? b) => !(a == b);
        public override string ToString() => $"{GetType().Name}[{Handle0:X}, {Handle1:X}]";
    }

    public sealed class Ped : Entity
    {
        public Ped(ulong handle0, ulong handle1) : base(handle0, handle1) { }
        public bool IsDeadOrDying => Function.Call<bool>(Hash.IS_PED_DEAD_OR_DYING, this, true);
    }

    public sealed class Vehicle : Entity
    {
        public Vehicle(ulong handle0, ulong handle1) : base(handle0, handle1) { }
        public void Repair() => Function.Call(Hash.SET_VEHICLE_FIXED, this);
        /// <summary>(vehicle, on, instantly, disableAutoStart).</summary>
        public void SetEngineRunning(bool on, bool instantly = true) => Function.Call(Hash.SET_VEHICLE_ENGINE_ON, this, on, instantly, false);
    }

    public sealed class Prop : Entity
    {
        public Prop(ulong handle0, ulong handle1) : base(handle0, handle1) { }
    }

    /// <summary>A player (one slot).</summary>
    public sealed class Player : IEquatable<Player>
    {
        public int Handle { get; }
        public Player(int handle) { Handle = handle; }
        public Ped Character => Function.Call<Ped>(Hash.GET_PLAYER_PED, this);
        public bool Equals(Player? o) => o is not null && o.Handle == Handle;
        public override bool Equals(object? o) => Equals(o as Player);
        public override int GetHashCode() => Handle;
        public override string ToString() => $"Player[{Handle}]";
    }

    public static class Game
    {
        public static Player Player => new(Function.Call<int>(Hash.GET_PLAYER_INDEX));
        public static Ped PlayerPed => Function.Call<Ped>(Hash.PLAYER_PED_ID);
        /// <summary>Milliseconds of game time.</summary>
        public static int GameTime => Function.Call<int>(Hash.GET_GAME_TIMER);
        public static int FrameCount => Function.Call<int>(Hash.GET_FRAME_COUNT);
        public static string Build => Shvi.GameBuild;
    }

    public static class World
    {
        public static TimeSpan CurrentTimeOfDay =>
            new(Function.Call<int>(Hash.GET_CLOCK_HOURS), Function.Call<int>(Hash.GET_CLOCK_MINUTES), 0);
    }

    /// <summary>Lines in larp's log and the F4 console.</summary>
    public static class Log
    {
        public static void Write(string text) => Shvi.Log(text);
    }
}
