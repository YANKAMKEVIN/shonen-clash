namespace ShonenClash.Core
{
    /// <summary>Licence d'origine d'un personnage (contrat partagé, voir docs/tech/plan-p1-p4.md).</summary>
    public enum Universe { Original, DragonBall, Naruto, Bleach, OnePiece }

    /// <summary>Archétype de gameplay : porte les différences par des données, pas par des systèmes séparés.</summary>
    public enum Archetype { Polyvalent, Rapide, Lourd, Zoneur, Technique }

    /// <summary>Couleur RGB linéaire (0 à 1), sans dépendance à UnityEngine.</summary>
    [System.Serializable]
    public struct RgbColor
    {
        public float R;
        public float G;
        public float B;

        public RgbColor(float r, float g, float b) { R = r; G = g; B = b; }

        public override string ToString() => $"({R:0.00}, {G:0.00}, {B:0.00})";
    }
}
