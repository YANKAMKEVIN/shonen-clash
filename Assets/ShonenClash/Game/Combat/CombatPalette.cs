using ShonenClash.Core;
using UnityEngine;

namespace ShonenClash.Game.Combat
{
    /// <summary>Couleurs d'énergie (par univers, voir docs/tech/plan-p1-p4.md) et conversions entre le noyau et Unity.</summary>
    public static class CombatPalette
    {
        public static Color ToColor(RgbColor c) => new Color(c.R, c.G, c.B, 1f);

        public static Vector3 ToVector3(Planar p, float y = 0f) => new Vector3(p.X, y, p.Z);

        public static Planar ToPlanar(Vector3 v) => new Planar(v.x, v.z);

        /// <summary>Couleur d'énergie d'un perso : celle de sa fiche, sinon celle de son univers.</summary>
        public static Color EnergyOf(CharacterData data)
        {
            if (data == null) return ToColor(Roster.UniverseColor(Universe.Original));
            RgbColor c = data.EnergyColor;
            bool unset = c.R >= 0.999f && c.G >= 0.999f && c.B >= 0.999f;
            return ToColor(unset ? Roster.UniverseColor(data.Universe) : c);
        }

        /// <summary>Couleur secondaire (cœur des rayons, flash) : la couleur d'énergie éclaircie.</summary>
        public static Color CoreOf(Color energy) => Color.Lerp(energy, Color.white, 0.65f);

        /// <summary>Teinte d'interface lisible (évite les couleurs trop sombres sur fond noir).</summary>
        public static Color UiTint(Color energy)
        {
            Color.RGBToHSV(energy, out float h, out float s, out float v);
            return Color.HSVToRGB(h, Mathf.Min(s, 0.85f), Mathf.Max(v, 0.8f));
        }
    }
}
