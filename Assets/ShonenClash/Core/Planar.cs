using System;

namespace ShonenClash.Core
{
    /// <summary>Vecteur 2D sur le plan de l'arène (X, Z). Sans dépendance à UnityEngine.</summary>
    public readonly struct Planar
    {
        public readonly float X;
        public readonly float Z;

        public Planar(float x, float z) { X = x; Z = z; }

        public static readonly Planar Zero = new Planar(0f, 0f);

        public float Magnitude => (float)Math.Sqrt(X * X + Z * Z);

        public Planar Normalized
        {
            get
            {
                float m = Magnitude;
                return m < 1e-5f ? Zero : new Planar(X / m, Z / m);
            }
        }

        /// <summary>Vecteur « droite » (perpendiculaire horaire vu de dessus).</summary>
        public Planar Right => new Planar(Z, -X);

        public static Planar operator +(Planar a, Planar b) => new Planar(a.X + b.X, a.Z + b.Z);
        public static Planar operator -(Planar a, Planar b) => new Planar(a.X - b.X, a.Z - b.Z);
        public static Planar operator *(Planar a, float k) => new Planar(a.X * k, a.Z * k);
        public static Planar operator -(Planar a) => new Planar(-a.X, -a.Z);

        public static float Dot(Planar a, Planar b) => a.X * b.X + a.Z * b.Z;

        public static float Distance(Planar a, Planar b) => (a - b).Magnitude;

        public override string ToString() => $"({X:0.00}, {Z:0.00})";
    }
}
