using System;
using System.Globalization;

namespace GTA.Math
{
    /// <summary>A position or direction in the world (metres).</summary>
    public struct Vector3 : IEquatable<Vector3>
    {
        public float X, Y, Z;

        public Vector3(float x, float y, float z) { X = x; Y = y; Z = z; }

        public static Vector3 Zero => default;
        public static Vector3 WorldUp => new(0, 0, 1);

        public readonly float Length() => MathF.Sqrt(X * X + Y * Y + Z * Z);
        public readonly float LengthSquared() => X * X + Y * Y + Z * Z;
        public readonly Vector3 Normalized { get { float l = Length(); return l > 0 ? this / l : Zero; } }
        public readonly float DistanceTo(Vector3 o) => (this - o).Length();
        public readonly float DistanceTo2D(Vector3 o) => MathF.Sqrt((X - o.X) * (X - o.X) + (Y - o.Y) * (Y - o.Y));
        public static float Distance(Vector3 a, Vector3 b) => (a - b).Length();
        public static float Dot(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * t;

        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vector3 operator -(Vector3 a) => new(-a.X, -a.Y, -a.Z);
        public static Vector3 operator *(Vector3 a, float s) => new(a.X * s, a.Y * s, a.Z * s);
        public static Vector3 operator *(float s, Vector3 a) => a * s;
        public static Vector3 operator /(Vector3 a, float s) => new(a.X / s, a.Y / s, a.Z / s);
        public static bool operator ==(Vector3 a, Vector3 b) => a.Equals(b);
        public static bool operator !=(Vector3 a, Vector3 b) => !a.Equals(b);

        public readonly bool Equals(Vector3 o) => X == o.X && Y == o.Y && Z == o.Z;
        public override readonly bool Equals(object? o) => o is Vector3 v && Equals(v);
        public override readonly int GetHashCode() => HashCode.Combine(X, Y, Z);
        public override readonly string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "X:{0:0.00} Y:{1:0.00} Z:{2:0.00}", X, Y, Z);

        // This title passes a vector as two 64-bit slots: (x | y << 32), (z).
        internal readonly ulong Slot0 => (uint)BitConverter.SingleToInt32Bits(X) | (ulong)(uint)BitConverter.SingleToInt32Bits(Y) << 32;
        internal readonly ulong Slot1 => (uint)BitConverter.SingleToInt32Bits(Z);
        internal static Vector3 FromSlots(ulong a, ulong b) =>
            new(BitConverter.Int32BitsToSingle((int)(uint)a), BitConverter.Int32BitsToSingle((int)(uint)(a >> 32)), BitConverter.Int32BitsToSingle((int)(uint)b));
    }
}
