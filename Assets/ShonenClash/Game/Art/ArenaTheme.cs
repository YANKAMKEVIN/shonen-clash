using UnityEngine;

namespace ShonenClash.Game.Art
{
    /// <summary>Style des limites visibles de l'arène (les colliders invisibles existent toujours).</summary>
    public enum WallStyle
    {
        /// <summary>Aucun mur visible : seul l'anneau lumineux marque la limite.</summary>
        Invisible,
        /// <summary>Muret plein d'environ 1 m avec piliers aux coins.</summary>
        LowWall,
        /// <summary>Garde-corps (poteaux et lisses) au bord du sol, autour du pont.</summary>
        Balustrade
    }

    /// <summary>Famille de décor construite autour de l'arène.</summary>
    public enum DecorKind
    {
        /// <summary>Cristaux émissifs et pylônes (Noyau).</summary>
        Crystals,
        /// <summary>Mesas, rochers et aiguilles rocheuses (Cimes d'Ambre).</summary>
        Desert,
        /// <summary>Pins, arbres ronds et buissons (Val des Lanternes).</summary>
        Forest,
        /// <summary>Bâtiments à toits de pagode (Cité des Cloches).</summary>
        Pagodas,
        /// <summary>Mât, voiles, caisses et mer (Pont du navire).</summary>
        Ship,
        /// <summary>Noyau fissuré par les quatre mondes : fissures colorées, quarts de décor fantômes (noyau_final).</summary>
        Fractured
    }

    /// <summary>
    /// Données d'une arène thématisée. Les ids correspondent au contrat de docs/tech/plan-p1-p4.md :
    /// noyau, cimes_ambre, val_lanternes, cite_cloches, archipel_marees, noyau_final. Les champs sont publics et modifiables avant Build().
    /// </summary>
    public sealed class ArenaTheme
    {
        public const string NoyauId = "noyau";
        public const string CimesAmbreId = "cimes_ambre";
        public const string ValLanternesId = "val_lanternes";
        public const string CiteClochesId = "cite_cloches";
        public const string ArchipelMareesId = "archipel_marees";
        public const string NoyauFinalId = "noyau_final";

        /// <summary>Tous les ids d'arène connus, dans l'ordre du contrat.</summary>
        public static readonly string[] Ids = { NoyauId, CimesAmbreId, ValLanternesId, CiteClochesId, ArchipelMareesId, NoyauFinalId };

        public string Id;
        public string DisplayName;

        // Sol
        public GroundPattern Pattern;
        public Color GroundA;
        public Color GroundB;
        /// <summary>Côté en mètres d'une répétition de la texture de sol.</summary>
        public float GroundTileSize = 6f;
        /// <summary>Teinte du sol au-delà de l'arène (multiplie la même texture).</summary>
        public Color OuterGround = Color.gray;

        // Anneau et limites
        public Color Ring;
        /// <summary>Intensité de l'émissif de l'anneau (0 = mat).</summary>
        public float RingGlow = 1f;
        public WallStyle Walls = WallStyle.Invisible;
        public Color Wall = Color.white;

        // Ciel et brouillard
        public Color SkyTop;
        public Color SkyHorizon;
        public Color SkyBottom;
        public Color Fog;
        public float FogStart = 25f;
        public float FogEnd = 90f;

        // Lumière
        public Color LightColor = Color.white;
        public float LightIntensity = 1.3f;
        /// <summary>Orientation de la lumière directionnelle (X = hauteur, Y = azimut).</summary>
        public Vector3 LightEuler = new Vector3(50f, -35f, 0f);
        public Color Ambient = new Color(0.45f, 0.5f, 0.6f);

        /// <summary>Couleur d'énergie associée à l'ambiance de l'arène (aura, rayons, accents).</summary>
        public Color Energy = Color.white;

        public DecorKind Decor;
        public int Seed = 1;

        /// <summary>Renvoie le thème d'un id d'arène ; un id inconnu donne l'arène « noyau ».</summary>
        public static ArenaTheme ForId(string id)
        {
            switch (ShonenClash.Core.Progression.LegacyIds.Upgrade(id))
            {
                case CimesAmbreId: return CimesAmbre();
                case ValLanternesId: return ValLanternes();
                case CiteClochesId: return CiteCloches();
                case ArchipelMareesId: return ArchipelMarees();
                case NoyauFinalId: return NoyauFinal();
                default: return Noyau();
            }
        }

        public static ArenaTheme Noyau()
        {
            return new ArenaTheme
            {
                Id = NoyauId,
                DisplayName = "Le Noyau",
                Pattern = GroundPattern.Crystal,
                GroundA = new Color(0.09f, 0.07f, 0.16f),
                GroundB = new Color(0.5f, 0.3f, 0.95f),
                GroundTileSize = 6f,
                OuterGround = new Color(0.35f, 0.3f, 0.5f),
                Ring = new Color(0.7f, 0.35f, 1f),
                RingGlow = 1.6f,
                Walls = WallStyle.Invisible,
                SkyTop = new Color(0.02f, 0.0f, 0.07f),
                SkyHorizon = new Color(0.3f, 0.1f, 0.5f),
                SkyBottom = new Color(0.02f, 0.0f, 0.05f),
                Fog = new Color(0.14f, 0.05f, 0.24f),
                FogStart = 24f,
                FogEnd = 85f,
                LightColor = new Color(0.82f, 0.72f, 1f),
                LightIntensity = 1.15f,
                LightEuler = new Vector3(52f, -35f, 0f),
                Ambient = new Color(0.3f, 0.24f, 0.44f),
                Energy = new Color(0.65f, 0.3f, 1f),
                Decor = DecorKind.Crystals,
                Seed = 101
            };
        }

        /// <summary>
        /// Arène du chapitre final : le Noyau retrouvé, fissuré par les quatre mondes. Base de <see cref="Noyau"/>
        /// (dalles sombres, cristaux, pylônes) ; ciel, brouillard et ambiance violets, lumière un peu plus forte.
        /// Les fissures, les quarts fantômes, l'anneau qui change de couleur et les lueurs d'horizon sont construits
        /// par <see cref="ArenaBuilder"/> (<see cref="DecorKind.Fractured"/>).
        /// </summary>
        public static ArenaTheme NoyauFinal()
        {
            ArenaTheme t = Noyau();
            t.Id = NoyauFinalId;
            t.DisplayName = "Le Noyau fissuré";
            t.SkyTop = new Color(0.06f, 0.01f, 0.16f);
            t.SkyHorizon = new Color(0.4f, 0.16f, 0.66f);
            t.SkyBottom = new Color(0.04f, 0.0f, 0.1f);
            t.Fog = new Color(0.2f, 0.07f, 0.34f);
            t.FogStart = 28f;
            t.FogEnd = 105f;
            t.LightColor = new Color(0.9f, 0.8f, 1f);
            t.LightIntensity = 1.3f;
            t.Ambient = new Color(0.36f, 0.28f, 0.52f);
            t.Energy = new Color(0.65f, 0.3f, 1f);
            t.Decor = DecorKind.Fractured;
            t.Seed = 606;
            return t;
        }

        public static ArenaTheme CimesAmbre()
        {
            return new ArenaTheme
            {
                Id = CimesAmbreId,
                DisplayName = "Terrasse des Vents",
                Pattern = GroundPattern.Sand,
                GroundA = new Color(0.78f, 0.55f, 0.28f),
                GroundB = new Color(0.93f, 0.74f, 0.42f),
                GroundTileSize = 8f,
                OuterGround = new Color(0.9f, 0.82f, 0.7f),
                Ring = new Color(1f, 0.85f, 0.3f),
                RingGlow = 1.2f,
                Walls = WallStyle.Invisible,
                SkyTop = new Color(0.98f, 0.8f, 0.3f),
                SkyHorizon = new Color(1f, 0.93f, 0.62f),
                SkyBottom = new Color(0.75f, 0.55f, 0.3f),
                Fog = new Color(1f, 0.89f, 0.58f),
                FogStart = 30f,
                FogEnd = 100f,
                LightColor = new Color(1f, 0.95f, 0.8f),
                LightIntensity = 1.4f,
                LightEuler = new Vector3(55f, -30f, 0f),
                Ambient = new Color(0.62f, 0.52f, 0.42f),
                Energy = new Color(1f, 0.85f, 0.2f),
                Decor = DecorKind.Desert,
                Seed = 202
            };
        }

        public static ArenaTheme ValLanternes()
        {
            return new ArenaTheme
            {
                Id = ValLanternesId,
                DisplayName = "Pont des Lanternes",
                Pattern = GroundPattern.Grass,
                GroundA = new Color(0.13f, 0.32f, 0.12f),
                GroundB = new Color(0.32f, 0.52f, 0.2f),
                GroundTileSize = 7f,
                OuterGround = new Color(0.8f, 0.9f, 0.8f),
                Ring = new Color(0.4f, 0.95f, 0.45f),
                RingGlow = 1.2f,
                Walls = WallStyle.Invisible,
                SkyTop = new Color(0.4f, 0.62f, 0.55f),
                SkyHorizon = new Color(0.8f, 0.9f, 0.82f),
                SkyBottom = new Color(0.3f, 0.4f, 0.32f),
                Fog = new Color(0.72f, 0.83f, 0.76f),
                FogStart = 12f,
                FogEnd = 58f,
                LightColor = new Color(1f, 0.97f, 0.85f),
                LightIntensity = 1.2f,
                LightEuler = new Vector3(55f, -25f, 0f),
                Ambient = new Color(0.42f, 0.52f, 0.46f),
                Energy = new Color(0.3f, 0.9f, 0.4f),
                Decor = DecorKind.Forest,
                Seed = 303
            };
        }

        public static ArenaTheme CiteCloches()
        {
            return new ArenaTheme
            {
                Id = CiteClochesId,
                DisplayName = "Beffroi de Cristal",
                Pattern = GroundPattern.Tiles,
                GroundA = new Color(0.88f, 0.9f, 0.95f),
                GroundB = new Color(0.68f, 0.76f, 0.9f),
                GroundTileSize = 8f,
                OuterGround = new Color(0.78f, 0.84f, 0.92f),
                Ring = new Color(0.35f, 0.65f, 1f),
                RingGlow = 1.3f,
                Walls = WallStyle.LowWall,
                Wall = new Color(0.92f, 0.93f, 0.97f),
                SkyTop = new Color(0.4f, 0.62f, 0.95f),
                SkyHorizon = new Color(0.86f, 0.94f, 1f),
                SkyBottom = new Color(0.6f, 0.7f, 0.85f),
                Fog = new Color(0.86f, 0.93f, 1f),
                FogStart = 30f,
                FogEnd = 110f,
                LightColor = new Color(1f, 1f, 1f),
                LightIntensity = 1.3f,
                LightEuler = new Vector3(50f, -40f, 0f),
                Ambient = new Color(0.52f, 0.57f, 0.68f),
                Energy = new Color(0.3f, 0.6f, 1f),
                Decor = DecorKind.Pagodas,
                Seed = 404
            };
        }

        public static ArenaTheme ArchipelMarees()
        {
            return new ArenaTheme
            {
                Id = ArchipelMareesId,
                DisplayName = "Pont du Vent-Libre",
                Pattern = GroundPattern.Planks,
                GroundA = new Color(0.45f, 0.28f, 0.14f),
                GroundB = new Color(0.66f, 0.45f, 0.24f),
                GroundTileSize = 6f,
                OuterGround = new Color(0.1f, 0.4f, 0.65f), // couleur de la mer
                Ring = new Color(1f, 0.5f, 0.15f),
                RingGlow = 1.2f,
                Walls = WallStyle.Balustrade,
                Wall = new Color(0.4f, 0.25f, 0.12f),
                SkyTop = new Color(0.28f, 0.58f, 0.95f),
                SkyHorizon = new Color(0.82f, 0.93f, 1f),
                SkyBottom = new Color(0.2f, 0.4f, 0.6f),
                Fog = new Color(0.72f, 0.86f, 0.96f),
                FogStart = 30f,
                FogEnd = 110f,
                LightColor = new Color(1f, 0.95f, 0.85f),
                LightIntensity = 1.4f,
                LightEuler = new Vector3(55f, -30f, 0f),
                Ambient = new Color(0.52f, 0.57f, 0.68f),
                Energy = new Color(1f, 0.45f, 0.15f),
                Decor = DecorKind.Ship,
                Seed = 505
            };
        }
    }
}
