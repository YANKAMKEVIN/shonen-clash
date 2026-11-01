using System;
using ShonenClash.Core;
using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Coiffures. Chacune est faite de plusieurs mèches / pointes (calotte + mèches effilées et courbées, voir
    /// <c>MannequinRig.Hair.cs</c>). Les nouvelles valeurs sont ajoutées à la fin pour ne pas décaler les anciennes.
    /// </summary>
    public enum HairStyle
    {
        None,
        /// <summary>Calotte courte et dense (quelques épis).</summary>
        Block,
        /// <summary>Pointes moyennes dans toutes les directions + mèches de front (style shonen classique).</summary>
        Spiky,
        /// <summary>Longue chevelure lisse retombant dans le dos, mèches latérales et mèche entre les yeux.</summary>
        Long,
        /// <summary>Grandes pointes rayonnantes et trois mèches de front tombantes.</summary>
        Wild,
        /// <summary>Flamme de pointes dressées vers le haut, front dégagé (pointe frontale en V).</summary>
        Flame,
        /// <summary>Pointes rabattues vers l'arrière, frange asymétrique qui tombe sur un œil.</summary>
        Swept,
        /// <summary>Hérissé mi-long, pointes inégales et mèches de front pointues.</summary>
        Shaggy,
        /// <summary>Court en bataille : petites mèches qui retombent.</summary>
        Messy,
        /// <summary>Très court, quelques épis sur le dessus.</summary>
        Crop,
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
        /// <summary>Écharpe (col + deux pans flottant dans le dos).</summary>
        Scarf = 1 << 2,
        /// <summary>Bandeau frontal avec plaque et nœud.</summary>
        Headband = 1 << 3,
        /// <summary>Chapeau de paille simplifié.</summary>
        StrawHat = 1 << 4,
        /// <summary>Gants (mains à la couleur d'accent, revers au poignet).</summary>
        Gloves = 1 << 5,
        /// <summary>Gourde (calebasse) dans le dos.</summary>
        GourdBack = 1 << 6,
        /// <summary>Trois lames rangées à la hanche (avec ceinture d'étoffe).</summary>
        TripleBlades = 1 << 7,
        /// <summary>Liseré d'accent : col et ceinture.</summary>
        Trim = 1 << 8,
        /// <summary>Gilet ouvert : torse nu visible au centre.</summary>
        OpenVest = 1 << 9,
        /// <summary>Cape courte dans le dos (silhouette de boss).</summary>
        ShortCape = 1 << 10,
        /// <summary>Bracelets d'étoffe aux poignets (couleur d'accent).</summary>
        Wristbands = 1 << 11,
        /// <summary>Sandales : semelle + lanières, orteils visibles.</summary>
        Sandals = 1 << 12,
        /// <summary>Bottes montant à mi-tibia (couleur des chaussures).</summary>
        Boots = 1 << 13,
        /// <summary>Pantalon large évasé (hakama).</summary>
        WidePants = 1 << 14,
        /// <summary>Short au genou : tibias nus.</summary>
        Shorts = 1 << 15,
        /// <summary>Pans de manteau qui tombent de la taille (côtés et dos).</summary>
        LongCoat = 1 << 16,
        /// <summary>Plastron d'armure (accent) et épaulettes (accent 2).</summary>
        Armor = 1 << 17,
        /// <summary>Veste bicolore : empiècement d'épaules à la couleur d'accent, col montant et fermeture.</summary>
        Jacket = 1 << 18,
        /// <summary>Brassard noué sur le haut du bras gauche.</summary>
        Armband = 1 << 19,
        /// <summary>Barrettes claires dans les cheveux.</summary>
        HairClips = 1 << 20,
        /// <summary>Cristal flottant au-dessus de la tête + gemme frontale (boss).</summary>
        Crystal = 1 << 21,
        /// <summary>Couronne d'éclats de cristal dressés sur le crâne (boss).</summary>
        CrystalCrown = 1 << 22,
        /// <summary>Ceinture d'étoffe nouée, deux pans qui pendent devant.</summary>
        Sash = 1 << 23,
    }

    /// <summary>Marques de visage optionnelles (traits plats dessinés sur la peau).</summary>
    [Flags]
    public enum MannequinFaceMark
    {
        None = 0,
        /// <summary>Trois traits fins sur chaque joue.</summary>
        Whiskers = 1 << 0,
        /// <summary>Cernes sombres marqués autour des yeux.</summary>
        EyeRings = 1 << 1,
        /// <summary>Petite cicatrice sous l'œil gauche.</summary>
        Scar = 1 << 2,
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
        public MannequinFaceMark FaceMarks = MannequinFaceMark.None;

        /// <summary>Archétype de combat : choisit la pose d'intro (<see cref="MannequinAction.Intro"/>) et la variante de victoire par défaut.</summary>
        public Archetype Archetype = Archetype.Polyvalent;

        public Color Skin = new Color(0.96f, 0.76f, 0.62f);
        public Color Outfit = new Color(0.2f, 0.25f, 0.4f);
        public Color Pants = new Color(0.15f, 0.17f, 0.25f);
        public Color HairColor = new Color(0.1f, 0.1f, 0.12f);
        public Color Accent = new Color(0.9f, 0.7f, 0.2f);
        /// <summary>Seconde couleur d'accessoire (paille, sable, fourreaux...).</summary>
        public Color Accent2 = new Color(0.85f, 0.7f, 0.35f);
        public Color Shoes = new Color(0.1f, 0.1f, 0.12f);
        /// <summary>Couleur de l'iris.</summary>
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
        public bool Has(MannequinFaceMark m) => (FaceMarks & m) != 0;

        /// <summary>Variante de victoire par défaut : 1 = poing levé, 2 = bras croisés (les lourds et les zoneurs croisent les bras).</summary>
        public int DefaultVictoryVariant => Archetype == Archetype.Lourd || Archetype == Archetype.Zoneur ? 2 : 1;

        public MannequinLook Clone() => (MannequinLook)MemberwiseClone();
    }
}
