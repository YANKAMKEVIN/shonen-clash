using ShonenClash.Core;
using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Préréglages de silhouette par identifiant de personnage du plan P1–P4 (minuscules, sans accent).
    /// Rien d'officiel : couleurs, coiffures et accessoires évocateurs seulement. Chaque appel renvoie une copie modifiable.
    /// </summary>
    public static class CharacterLook
    {
        /// <summary>Tous les identifiants connus, dans l'ordre du roster puis les boss.</summary>
        public static readonly string[] Ids =
        {
            "kevin", "goku", "vegeta", "naruto", "gaara", "ichigo", "byakuya", "luffy", "zoro", "gardien_noyau", "ombre_noyau",
        };

        /// <summary>Silhouette de l'identifiant demandé ; un identifiant inconnu donne un mannequin neutre.</summary>
        public static MannequinLook ForId(string id)
        {
            switch (id)
            {
                case "kevin": return Kevin();
                case "goku": return Goku();
                case "vegeta": return Vegeta();
                case "naruto": return Naruto();
                case "gaara": return Gaara();
                case "ichigo": return Ichigo();
                case "byakuya": return Byakuya();
                case "luffy": return Luffy();
                case "zoro": return Zoro();
                case "gardien_noyau": return GardienNoyau();
                case "ombre_noyau": return OmbreNoyau();
                default: return new MannequinLook { Id = id ?? "default" };
            }
        }

        /// <summary>Comme <see cref="ForId(string)"/>, mais un identifiant inconnu prend <paramref name="fallbackOutfit"/> comme tenue.</summary>
        public static MannequinLook ForId(string id, Color fallbackOutfit)
        {
            var look = ForId(id);
            if (System.Array.IndexOf(Ids, id) < 0)
            {
                look.Outfit = fallbackOutfit;
                look.Pants = Color.Lerp(fallbackOutfit, Color.black, 0.45f);
                look.Accent = Color.Lerp(fallbackOutfit, Color.white, 0.55f);
                look.Accessories = MannequinAccessory.Trim;
                if (Roster.TryGet(id, out CharacterData data) && data != null) look.Archetype = data.Archetype;
            }
            return look;
        }

        /// <summary>
        /// Vrai si le personnage porte la lame de la forme libérée (accessoire séparé du maillage, caché hors forme, voir
        /// <see cref="MannequinRig.EnsureReleaseBlade"/>) : le héros. Les autres l'obtiennent à la demande s'ils entrent en forme libérée.
        /// </summary>
        public static bool HasReleaseBlade(string id) => id == "kevin";

        /// <summary>
        /// Palette et réglages visuels des formes du héros (compétences de l'arbre, <c>Core/HeroSkillEffects.cs</c>) :
        /// buff d'aura de ki, forme libérée de la lame « Éclat », forme finale du Noyau. Lus par <c>FighterController</c>,
        /// le routeur d'événements et le HUD (rien d'officiel : couleurs évocatrices seulement).
        /// </summary>
        public static class HeroForms
        {
            // --- Buff d'aura (ki_aura) : aura dorée / violette, plus intense que l'aura d'énergie ---
            public static readonly Color AuraGold = new Color(1f, 0.78f, 0.25f);
            public static readonly Color AuraViolet = new Color(0.72f, 0.38f, 1f);
            /// <summary>Intensité de l'aura pendant le buff (l'aura d'énergie plafonne vers 1).</summary>
            public const float AuraLevel = 1.7f;
            public const float AuraPulse = 0.25f;
            /// <summary>Particules montantes de l'aura (par seconde) et durée du fondu de sortie.</summary>
            public const float AuraMoteRate = 16f;
            public const float AuraFadeSeconds = 0.7f;

            // --- Forme libérée (zanpakuto_liberee) : lame émissive bleue, énergie bleu spirituel, contour plus épais ---
            public static readonly Color SpiritBlue = new Color(0.32f, 0.62f, 1f);
            public static readonly Color SpiritIce = new Color(0.72f, 0.92f, 1f);
            /// <summary>Aura de fond en forme libérée.</summary>
            public const float ReleasedAuraLevel = 0.7f;
            public const float ReleasedMoteRate = 5f;
            /// <summary>Contour toon × ce facteur pendant la forme.</summary>
            public const float ReleasedOutlineScale = 1.7f;
            /// <summary>Émission de la lame (× bleu spirituel), au repos et au pic de l'allumage.</summary>
            public const float BladeGlow = 2.4f;
            public const float BladeSurge = 2.6f;

            // --- Forme finale (noyau_forme_finale) : look permanent ---
            /// <summary>Cheveux teintés de violet clair.</summary>
            public static readonly Color FinalHair = new Color(0.78f, 0.62f, 1f);
            public static readonly Color FinalAura = new Color(0.8f, 0.6f, 1f);
            /// <summary>Émission de l'accent (liseré, gants, écharpe) en forme finale (1,5 sinon pour le héros).</summary>
            public const float FinalAccentGlow = 2.8f;
            /// <summary>Aura de base toujours visible, à faible intensité.</summary>
            public const float FinalAuraLevel = 0.32f;
            public const string FinalUltimateTitle = "ÉCLAT DE NOYAU — FORME FINALE";
        }

        static Color C(float r, float g, float b) => new Color(r, g, b);

        // Héros (Polyvalent) : pointes rabattues violet sombre avec frange, tenue noire à liseré violet, pans de manteau dans le dos.
        // Gants, col, ceinture et écharpe sont émissifs (AccentGlow) : sur l'arène sombre du Noyau le contour noir se confondait avec
        // la tenue, les mains et le liseré dessinent maintenant la silhouette.
        static MannequinLook Kevin() => new MannequinLook
        {
            Id = "kevin", Height = 1.78f, Build = 1.0f, Archetype = Archetype.Polyvalent,
            Hair = HairStyle.Swept, HairScale = 1.15f, Sleeves = SleeveStyle.Short,
            Accessories = MannequinAccessory.Trim | MannequinAccessory.Scarf | MannequinAccessory.Gloves | MannequinAccessory.Boots
                          | MannequinAccessory.LongCoat,
            AccentGlow = 1.5f,
            HairColor = C(0.24f, 0.09f, 0.38f), Outfit = C(0.09f, 0.09f, 0.13f), Pants = C(0.07f, 0.07f, 0.1f),
            Accent = C(0.62f, 0.25f, 1f), Accent2 = C(0.62f, 0.25f, 1f), Shoes = C(0.06f, 0.06f, 0.09f),
            Eyes = C(0.52f, 0.26f, 0.9f), Trail = C(0.65f, 0.35f, 1f),
        };

        // Rapide : grandes pointes noires rayonnantes, tenue orange, ceinture nouée, bracelets et bottes bleus.
        static MannequinLook Goku() => new MannequinLook
        {
            Id = "goku", Height = 1.75f, Build = 1.05f, Archetype = Archetype.Rapide,
            Hair = HairStyle.Wild, HairScale = 1.2f, Sleeves = SleeveStyle.None,
            Accessories = MannequinAccessory.Trim | MannequinAccessory.Sash | MannequinAccessory.Wristbands | MannequinAccessory.Boots,
            HairColor = C(0.05f, 0.05f, 0.07f), Outfit = C(1f, 0.46f, 0.05f), Pants = C(0.95f, 0.42f, 0.05f),
            Accent = C(0.1f, 0.3f, 0.85f), Shoes = C(0.1f, 0.25f, 0.75f), Eyes = C(0.08f, 0.07f, 0.1f), Trail = C(1f, 0.85f, 0.3f),
        };

        // Lourd : plus petit et massif, flamme de pointes très hautes, combinaison bleue, plastron blanc à épaulettes dorées,
        // gants et bottes blancs.
        static MannequinLook Vegeta() => new MannequinLook
        {
            Id = "vegeta", Height = 1.68f, Build = 1.15f, Archetype = Archetype.Lourd,
            Hair = HairStyle.Flame, HairScale = 1.25f, Sleeves = SleeveStyle.Long,
            Accessories = MannequinAccessory.Gloves | MannequinAccessory.Armor | MannequinAccessory.Boots,
            HairColor = C(0.05f, 0.05f, 0.08f), Outfit = C(0.1f, 0.2f, 0.68f), Pants = C(0.1f, 0.2f, 0.68f),
            Accent = C(0.95f, 0.95f, 0.9f), Accent2 = C(0.9f, 0.74f, 0.3f), Shoes = C(0.92f, 0.92f, 0.88f),
            Eyes = C(0.06f, 0.06f, 0.09f), Trail = C(0.5f, 0.75f, 1f),
        };

        // Technique : pointes blondes et mèches de front, veste orange à empiècement sombre, bandeau, sandales, marques de joues.
        static MannequinLook Naruto() => new MannequinLook
        {
            Id = "naruto", Height = 1.7f, Build = 0.98f, Archetype = Archetype.Technique,
            Hair = HairStyle.Spiky, HairScale = 1.0f, Sleeves = SleeveStyle.Long,
            Accessories = MannequinAccessory.Headband | MannequinAccessory.Trim | MannequinAccessory.Jacket | MannequinAccessory.Sandals,
            FaceMarks = MannequinFaceMark.Whiskers,
            HairColor = C(0.98f, 0.84f, 0.2f), Outfit = C(1f, 0.5f, 0.1f), Pants = C(0.95f, 0.46f, 0.1f),
            Accent = C(0.1f, 0.15f, 0.5f), Shoes = C(0.1f, 0.15f, 0.45f), Eyes = C(0.2f, 0.55f, 0.95f), Trail = C(0.4f, 0.9f, 0.3f),
        };

        // Zoneur : cheveux roux en bataille, long manteau terre, gourde de sable dans le dos, cernes marqués.
        static MannequinLook Gaara() => new MannequinLook
        {
            Id = "gaara", Height = 1.66f, Build = 0.9f, Archetype = Archetype.Zoneur,
            Hair = HairStyle.Messy, HairScale = 1.1f, Sleeves = SleeveStyle.Long,
            Accessories = MannequinAccessory.GourdBack | MannequinAccessory.Trim | MannequinAccessory.LongCoat | MannequinAccessory.Sandals,
            FaceMarks = MannequinFaceMark.EyeRings,
            Skin = C(0.95f, 0.8f, 0.7f), HairColor = C(0.72f, 0.14f, 0.08f), Outfit = C(0.4f, 0.28f, 0.22f), Pants = C(0.3f, 0.24f, 0.2f),
            Accent = C(0.55f, 0.1f, 0.08f), Accent2 = C(0.86f, 0.72f, 0.46f), Shoes = C(0.2f, 0.16f, 0.14f), Eyes = C(0.45f, 0.78f, 0.72f),
            Trail = C(0.9f, 0.75f, 0.45f),
        };

        // Rapide : hérissé orange vif, tenue noire et pantalon large, grande lame dans le dos, sandales.
        static MannequinLook Ichigo() => new MannequinLook
        {
            Id = "ichigo", Height = 1.8f, Build = 1.0f, Archetype = Archetype.Rapide,
            Hair = HairStyle.Shaggy, HairScale = 1.1f, Sleeves = SleeveStyle.Long,
            Accessories = MannequinAccessory.BladeBack | MannequinAccessory.Trim | MannequinAccessory.WidePants | MannequinAccessory.Sandals,
            HairColor = C(1f, 0.52f, 0.12f), Outfit = C(0.07f, 0.07f, 0.09f), Pants = C(0.06f, 0.06f, 0.08f),
            Accent = C(0.92f, 0.92f, 0.96f), Shoes = C(0.05f, 0.05f, 0.07f), Eyes = C(0.48f, 0.3f, 0.14f), Trail = C(0.3f, 0.6f, 1f),
        };

        // Zoneur : longs cheveux noirs lisses à barrettes claires, tenue sombre et pans de manteau, écharpe claire, katana en main.
        static MannequinLook Byakuya() => new MannequinLook
        {
            Id = "byakuya", Height = 1.82f, Build = 0.9f, Archetype = Archetype.Zoneur,
            Hair = HairStyle.Long, HairScale = 1.0f, Sleeves = SleeveStyle.Long,
            Accessories = MannequinAccessory.BladeHand | MannequinAccessory.Scarf | MannequinAccessory.Trim | MannequinAccessory.WidePants
                          | MannequinAccessory.Sandals | MannequinAccessory.HairClips | MannequinAccessory.LongCoat,
            Skin = C(0.97f, 0.84f, 0.74f), HairColor = C(0.04f, 0.04f, 0.07f), Outfit = C(0.1f, 0.1f, 0.14f), Pants = C(0.08f, 0.08f, 0.11f),
            Accent = C(0.95f, 0.95f, 0.98f), Shoes = C(0.9f, 0.9f, 0.92f), Eyes = C(0.36f, 0.4f, 0.52f), Trail = C(1f, 0.6f, 0.8f),
        };

        // Lourd : chapeau de paille sur cheveux en bataille, gilet rouge ouvert, short bleu, sandales, bras longs, cicatrice sous l'œil.
        static MannequinLook Luffy() => new MannequinLook
        {
            Id = "luffy", Height = 1.72f, Build = 1.0f, ArmLength = 1.15f, Archetype = Archetype.Lourd,
            Hair = HairStyle.Messy, HairScale = 1.0f, Sleeves = SleeveStyle.None,
            Accessories = MannequinAccessory.StrawHat | MannequinAccessory.OpenVest | MannequinAccessory.Shorts | MannequinAccessory.Sandals,
            FaceMarks = MannequinFaceMark.Scar,
            HairColor = C(0.05f, 0.05f, 0.07f), Outfit = C(0.85f, 0.1f, 0.1f), Pants = C(0.2f, 0.3f, 0.6f),
            Accent = C(0.8f, 0.08f, 0.08f), Accent2 = C(0.96f, 0.82f, 0.38f), Shoes = C(0.55f, 0.38f, 0.22f),
            Eyes = C(0.1f, 0.07f, 0.06f), Trail = C(1f, 0.45f, 0.3f),
        };

        // Technique : cheveux verts très courts, gilet sombre ouvert, ceinture verte et trois lames à la hanche, brassard, bottes.
        static MannequinLook Zoro() => new MannequinLook
        {
            Id = "zoro", Height = 1.82f, Build = 1.12f, Archetype = Archetype.Technique,
            Hair = HairStyle.Crop, HairScale = 1.0f, Sleeves = SleeveStyle.None,
            Accessories = MannequinAccessory.TripleBlades | MannequinAccessory.OpenVest | MannequinAccessory.Boots | MannequinAccessory.Armband,
            HairColor = C(0.25f, 0.68f, 0.28f), Outfit = C(0.14f, 0.28f, 0.2f), Pants = C(0.1f, 0.1f, 0.12f),
            Accent = C(0.22f, 0.62f, 0.28f), Shoes = C(0.08f, 0.08f, 0.1f), Eyes = C(0.14f, 0.16f, 0.12f), Trail = C(0.4f, 0.9f, 0.5f),
        };

        // Boss (Lourd) : grand gabarit blanc cassé, émissif violet, plastron, cape courte, crâne nu sous un cristal flottant.
        static MannequinLook GardienNoyau() => new MannequinLook
        {
            Id = "gardien_noyau", Height = 2.0f, Build = 1.3f, ArmLength = 1.1f, Archetype = Archetype.Lourd,
            Hair = HairStyle.None, Sleeves = SleeveStyle.Long,
            Accessories = MannequinAccessory.Trim | MannequinAccessory.Gloves | MannequinAccessory.ShortCape | MannequinAccessory.Armor
                          | MannequinAccessory.Boots | MannequinAccessory.Crystal,
            Skin = C(0.82f, 0.84f, 0.92f), Outfit = C(0.86f, 0.88f, 0.96f), Pants = C(0.8f, 0.82f, 0.92f),
            Accent = C(0.6f, 0.4f, 1f), Accent2 = C(0.6f, 0.4f, 1f), Shoes = C(0.75f, 0.77f, 0.88f), Eyes = C(0.7f, 0.5f, 1f),
            Glow = 1.2f, Trail = C(0.7f, 0.5f, 1f),
        };

        // Boss (Polyvalent) : presque noir, couronne d'éclats de cristal sur le crâne nu, liserés violets très lumineux.
        static MannequinLook OmbreNoyau() => new MannequinLook
        {
            Id = "ombre_noyau", Height = 1.95f, Build = 1.2f, ArmLength = 1.08f, Archetype = Archetype.Polyvalent,
            Hair = HairStyle.None, Sleeves = SleeveStyle.Short,
            Accessories = MannequinAccessory.Trim | MannequinAccessory.ShortCape | MannequinAccessory.Wristbands | MannequinAccessory.Boots
                          | MannequinAccessory.CrystalCrown,
            Skin = C(0.12f, 0.1f, 0.18f), HairColor = C(0.07f, 0.05f, 0.12f), Outfit = C(0.06f, 0.05f, 0.1f), Pants = C(0.05f, 0.04f, 0.08f),
            Accent = C(0.75f, 0.2f, 1f), Accent2 = C(0.75f, 0.2f, 1f), Shoes = C(0.05f, 0.04f, 0.08f), Eyes = C(0.9f, 0.4f, 1f),
            Glow = 1.8f, Trail = C(0.8f, 0.3f, 1f),
        };
    }
}
