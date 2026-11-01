using System;
using UnityEngine;

namespace ShonenClash.Game.Visual
{
    public enum HairStyle
    {
        None,
        /// <summary>Calotte courte et dense.</summary>
        Block,
        /// <summary>Pointes dressées (style shonen).</summary>
        Spiky,
        /// <summary>Longue chevelure retombant dans le dos.</summary>
        Long,
    }

    public enum SleeveStyle
    {
        /// <summary>Bras nus (peau).</summary>
        None,
        /// <summary>Haut du bras vêtu.</summary>
        Short,
        /// <summary>Bras entièrement vêtus.</summary>
        Long,
    }

    /// <summary>Accessoires optionnels, cumulables. Chacun est fait de primitives fondues dans le Renderer du segment qui les porte.</summary>
    [Flags]
    public enum MannequinAccessory
    {
        None = 0,
        /// <summary>Lame en travers du dos.</summary>
        BladeBack = 1 << 0,
        /// <summary>Lame tenue dans la main droite.</summary>
        BladeHand = 1 << 1,
        /// <summary>Écharpe (col + pan dans le dos).</summary>
        Scarf = 1 << 2,
        /// <summary>Bandeau frontal avec plaque.</summary>
        Headband = 1 << 3,
        /// <summary>Chapeau de paille simplifié.</summary>
        StrawHat = 1 << 4,
        /// <summary>Gants (mains à la couleur d'accent).</summary>
        Gloves = 1 << 5,
        /// <summary>Gourde (calebasse) dans le dos.</summary>
        GourdBack = 1 << 6,
        /// <summary>Trois lames rangées à la hanche.</summary>
        TripleBlades = 1 << 7,
        /// <summary>Liseré d'accent : col et ceinture.</summary>
        Trim = 1 << 8,
        /// <summary>Gilet ouvert : torse nu visible au centre.</summary>
        OpenVest = 1 << 9,
        /// <summary>Cape courte dans le dos (silhouette de boss).</summary>
        ShortCape = 1 << 10,
    }

    /// <summary>
    /// Paramètres de silhouette d'un mannequin. Classe simple (champs publics) : copiable, modifiable avant <see cref="MannequinRig.Create"/>.
    /// Rien d'officiel : couleurs et formes évocatrices seulement.
    /// </summary>
    [Serializable]
    public sealed class MannequinLook
    {
        public string Id = "default";

        [Range(1.6f, 2.0f)] public float Height = 1.78f;
        /// <summary>Carrure : multiplie la largeur des épaules, du torse et l'épaisseur des membres (0.8 frêle – 1.35 massif).</summary>
        [Range(0.8f, 1.4f)] public float Build = 1f;
        /// <summary>Longueur des bras (0.85 – 1.25).</summary>
        [Range(0.85f, 1.25f)] public float ArmLength = 1f;

        public HairStyle Hair = HairStyle.Block;
        /// <summary>Volume / hauteur des cheveux (1 = normal ; 1.8 = pointes très hautes).</summary>
        [Range(0.6f, 2f)] public float HairScale = 1f;
        public SleeveStyle Sleeves = SleeveStyle.None;
        public MannequinAccessory Accessories = MannequinAccessory.None;

        public Color Skin = new Color(0.96f, 0.76f, 0.62f);
        public Color Outfit = new Color(0.2f, 0.25f, 0.4f);
        public Color Pants = new Color(0.15f, 0.17f, 0.25f);
        public Color HairColor = new Color(0.1f, 0.1f, 0.12f);
        public Color Accent = new Color(0.9f, 0.7f, 0.2f);
        /// <summary>Seconde couleur d'accessoire (paille, sable, fourreaux...).</summary>
        public Color Accent2 = new Color(0.85f, 0.7f, 0.35f);
        public Color Shoes = new Color(0.1f, 0.1f, 0.12f);
        public Color Eyes = new Color(0.05f, 0.05f, 0.08f);
        /// <summary>Couleur de la traînée de dash.</summary>
        public Color Trail = new Color(0.8f, 0.9f, 1f);

        /// <summary>Émissivité des accents et des yeux (0 = aucune). Les boss monochromes l'utilisent.</summary>
        [Range(0f, 3f)] public float Glow = 0f;

        /// <summary>
        /// Émissivité de la seule couleur d'accent (liseré, gants, écharpe), le reste du corps restant mat. Garde un héros à tenue noire
        /// lisible sur une arène sombre, où son contour sombre se confond avec l'étoffe. 0 = aucune ; sans effet si <see cref="Glow"/> est plus fort.
        /// </summary>
        [Range(0f, 3f)] public float AccentGlow = 0f;

        public bool Has(MannequinAccessory a) => (Accessories & a) != 0;

        public MannequinLook Clone() => (MannequinLook)MemberwiseClone();
    }
}
