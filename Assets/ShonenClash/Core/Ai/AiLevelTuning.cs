using System.Collections.Generic;

namespace ShonenClash.Core.Ai
{
    /// <summary>
    /// Ajustement des réglages d'une IA pour un couple (niveau, archétype) : multiplicateurs (1 = inchangé) appliqués aux
    /// <see cref="AiLevelSettings"/> et à l'<see cref="AiStyle"/> de base. Ce sont des leviers de <b>comportement</b> (fréquence des
    /// techniques, des annulations, des esquives, des gardes parfaites, agressivité, usage de l'ultime, distance préférée) : aucun
    /// ne touche aux dégâts ni aux statistiques du combattant. Le temps de réaction, l'intervalle de décision et les erreurs
    /// volontaires restent ceux du niveau (<see cref="AiLevelSettings.For(AiLevel)"/>), de sorte qu'aucun archétype ne peut devenir
    /// plus rapide à réagir que son niveau ne le permet.
    /// </summary>
    public sealed class AiTweak
    {
        // --- Réglages du niveau (AiLevelSettings) ---
        public float TechniqueUse = 1f, Cancel = 1f, Dodge = 1f, PerfectGuard = 1f, GuardSkill = 1f, Aggression = 1f,
            Punish = 1f, Substitute = 1f, UltimateWait = 1f, UltimateRate = 1f, HeavyVsGuard = 1f, ChainRest = 1f, StallLimit = 1f;
        // --- Plan de jeu (AiStyle) ---
        public float MeleeEngage = 1f, TechniqueChance = 1f, HeavyChance = 1f, RestScale = 1f, DashIn = 1f,
            DashAway = 1f, Retreat = 1f, GuardResponse = 1f, DodgeResponse = 1f, CancelChance = 1f, SubstituteBias = 1f;
        /// <summary>Décalage (m) de la distance préférée d'un zoneur (RangeMin et RangeMax).</summary>
        public float RangeShift;

        /// <summary>Noms des leviers, dans l'ordre de <see cref="Values"/> (pour les outils de réglage).</summary>
        public static readonly string[] Names =
        {
            "TechniqueUse", "Cancel", "Dodge", "PerfectGuard", "GuardSkill", "Aggression", "Punish", "Substitute", "UltimateWait",
            "UltimateRate", "HeavyVsGuard", "ChainRest", "StallLimit", "MeleeEngage", "TechniqueChance", "HeavyChance", "RestScale", "DashIn",
            "DashAway", "Retreat", "GuardResponse", "DodgeResponse", "CancelChance", "SubstituteBias", "RangeShift",
        };

        /// <summary>Valeurs des leviers dans l'ordre de <see cref="Names"/>.</summary>
        public float[] Values
        {
            get => new[]
            {
                TechniqueUse, Cancel, Dodge, PerfectGuard, GuardSkill, Aggression, Punish, Substitute, UltimateWait,
                UltimateRate, HeavyVsGuard, ChainRest, StallLimit, MeleeEngage, TechniqueChance, HeavyChance, RestScale, DashIn,
                DashAway, Retreat, GuardResponse, DodgeResponse, CancelChance, SubstituteBias, RangeShift,
            };
            set
            {
                TechniqueUse = value[0]; Cancel = value[1]; Dodge = value[2]; PerfectGuard = value[3]; GuardSkill = value[4];
                Aggression = value[5]; Punish = value[6]; Substitute = value[7]; UltimateWait = value[8]; UltimateRate = value[9];
                HeavyVsGuard = value[10]; ChainRest = value[11]; StallLimit = value[12]; MeleeEngage = value[13]; TechniqueChance = value[14];
                HeavyChance = value[15]; RestScale = value[16]; DashIn = value[17]; DashAway = value[18]; Retreat = value[19];
                GuardResponse = value[20]; DodgeResponse = value[21]; CancelChance = value[22]; SubstituteBias = value[23];
                RangeShift = value[24];
            }
        }

        public void Apply(AiLevelSettings s)
        {
            s.TechniqueUse *= TechniqueUse;
            s.Cancel = Clamp01(s.Cancel * Cancel);
            s.Dodge *= Dodge;
            s.PerfectGuard = Clamp01(s.PerfectGuard * PerfectGuard);
            s.GuardSkill = Clamp01(s.GuardSkill * GuardSkill);
            s.Aggression *= Aggression;
            s.Punish = Clamp01(s.Punish * Punish);
            s.Substitute = Clamp01(s.Substitute * Substitute);
            s.UltimateWait *= UltimateWait;
            s.UltimateRate = Clamp01(s.UltimateRate * UltimateRate);
            s.HeavyVsGuard = Clamp01(s.HeavyVsGuard * HeavyVsGuard);
            s.ChainRestMin *= ChainRest;
            s.ChainRestMax *= ChainRest;
            s.StallLimit *= StallLimit;
        }

        public void Apply(AiStyle s)
        {
            s.MeleeEngage = Clamp01(s.MeleeEngage * MeleeEngage);
            s.TechniqueChance = Clamp01(s.TechniqueChance * TechniqueChance);
            s.HeavyChance = Clamp01(s.HeavyChance * HeavyChance);
            s.RestScale *= RestScale;
            s.DashIn = Clamp01(s.DashIn * DashIn);
            s.DashAwayAfterChain = Clamp01(s.DashAwayAfterChain * DashAway);
            s.RetreatAfterChain = Clamp01(s.RetreatAfterChain * Retreat);
            s.GuardResponse *= GuardResponse;
            s.DodgeResponse *= DodgeResponse;
            s.CancelChance = Clamp01(s.CancelChance * CancelChance);
            s.SubstituteBias *= SubstituteBias;
            if (s.KeepAway && RangeShift != 0f)
            {
                s.RangeMin = System.Math.Max(1.5f, s.RangeMin + RangeShift);
                s.RangeMax = System.Math.Max(s.RangeMin + 1f, s.RangeMax + RangeShift);
            }
        }

        public AiTweak Clone() => (AiTweak)MemberwiseClone();

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }

    /// <summary>
    /// Table des ajustements par (niveau, archétype), puis par (niveau, personnage) pour résorber les écarts entre deux
    /// personnages d'un même archétype. Normal est la référence (aucun ajustement). Facile et Difficile sont réglés pour que,
    /// à niveau égal, chaque personnage gagne entre 40 et 60 % de ses sets et qu'aucune paire ne dépasse 72/28 (outil
    /// <c>tests/ShonenClash.Tests/AiLevelTuner.cs</c>, test « Explicit » ; contrôle : <c>AiLevelBalanceTests</c>).
    /// </summary>
    public static class AiLevelTuning
    {
        static readonly Dictionary<int, AiTweak> Table = new Dictionary<int, AiTweak>();
        static readonly Dictionary<string, AiTweak> CharacterTable = new Dictionary<string, AiTweak>();

        static AiLevelTuning()
        {
            foreach (AiLevel level in new[] { AiLevel.Easy, AiLevel.Normal, AiLevel.Hard })
                foreach (Archetype a in new[] { Archetype.Polyvalent, Archetype.Rapide, Archetype.Lourd, Archetype.Zoneur, Archetype.Technique })
                    Table[Key(level, a)] = new AiTweak();
            // Valeurs produites par l'outil de réglage (voir README, section 5 bis).
            Set(AiLevel.Easy, Archetype.Polyvalent, new AiTweak { TechniqueUse = 0.257f, Cancel = 4f, Dodge = 1.112f, Aggression = 0.924f, Punish = 0.311f, Substitute = 1.047f, UltimateRate = 1.296f, HeavyVsGuard = 0.59f, ChainRest = 0.64f, StallLimit = 0.398f, TechniqueChance = 0.648f, HeavyChance = 2.56f, DashIn = 1.375f, DashAway = 1.76f, Retreat = 1.1f, GuardResponse = 0.285f, DodgeResponse = 2.56f, CancelChance = 1.936f, SubstituteBias = 0.292f });
            Set(AiLevel.Easy, Archetype.Rapide, new AiTweak { TechniqueUse = 0.438f, Cancel = 4f, Dodge = 0.87f, GuardSkill = 1.28f, Aggression = 2.24f, Punish = 1.406f, Substitute = 1.67f, UltimateRate = 1.296f, HeavyVsGuard = 0.156f, ChainRest = 0.6f, StallLimit = 0.365f, TechniqueChance = 1.6f, HeavyChance = 0.9f, DashIn = 0.66f, DashAway = 1.6f, GuardResponse = 0.6f, CancelChance = 0.6f, SubstituteBias = 0.23f });
            Set(AiLevel.Easy, Archetype.Lourd, new AiTweak { TechniqueUse = 0.016f, Cancel = 0.25f, Dodge = 0.664f, Aggression = 1.355f, Punish = 0.42f, Substitute = 0.7f, HeavyVsGuard = 1.265f, ChainRest = 0.324f, StallLimit = 0.32f, TechniqueChance = 0.88f, HeavyChance = 1.936f, RestScale = 1.1f, DashIn = 1.664f, DashAway = 1.024f, Retreat = 1.1f, GuardResponse = 3.6f, DodgeResponse = 0.8f, CancelChance = 0.332f, SubstituteBias = 3.6f });
            Set(AiLevel.Easy, Archetype.Zoneur, new AiTweak { TechniqueUse = 0.165f, Cancel = 1.361f, Dodge = 0.6f, GuardSkill = 0.38f, Aggression = 1.4f, Punish = 1.331f, Substitute = 1.089f, UltimateRate = 1.44f, HeavyVsGuard = 0.608f, ChainRest = 0.8f, StallLimit = 0.216f, MeleeEngage = 1.953f, HeavyChance = 1.642f, GuardResponse = 1.037f, CancelChance = 2.048f, RangeShift = -0.3f });
            Set(AiLevel.Easy, Archetype.Technique, new AiTweak { TechniqueUse = 0.216f, Cancel = 2.187f, Dodge = 0.216f, Aggression = 1.54f, Punish = 1.76f, Substitute = 1.728f, UltimateRate = 1.125f, HeavyVsGuard = 0.35f, ChainRest = 0.55f, StallLimit = 0.163f, MeleeEngage = 2.5f, TechniqueChance = 0.511f, HeavyChance = 1.125f, RestScale = 0.288f, DashAway = 0.54f, Retreat = 0.9f, GuardResponse = 1.6f, CancelChance = 1.25f, SubstituteBias = 0.891f });
            Set(AiLevel.Easy, "kevin", new AiTweak { TechniqueUse = 1.21f, Punish = 1.611f, Substitute = 2.441f, StallLimit = 0.8f, HeavyChance = 1.238f, DashIn = 0.88f });
            Set(AiLevel.Easy, "goku", new AiTweak { TechniqueUse = 0.72f, Cancel = 1.547f, Dodge = 1.114f, Punish = 0.8f, Substitute = 0.9f, UltimateRate = 1.1f, StallLimit = 0.64f, TechniqueChance = 0.8f, HeavyChance = 0.72f, DashIn = 0.8f });
            Set(AiLevel.Easy, "vegeta", new AiTweak { TechniqueUse = 0.576f, Cancel = 1.563f, Aggression = 1.1f, Punish = 0.9f, Substitute = 0.466f, UltimateRate = 1.21f, StallLimit = 1.25f, TechniqueChance = 0.64f, RestScale = 0.8f, DashIn = 1.375f, Retreat = 0.88f });
            Set(AiLevel.Easy, "naruto", new AiTweak { TechniqueUse = 0.9f, Cancel = 0.88f, Aggression = 1.25f, Punish = 0.704f, Substitute = 0.583f, StallLimit = 0.72f, TechniqueChance = 1.563f, HeavyChance = 1.25f, RestScale = 0.512f });
            Set(AiLevel.Easy, "gaara", new AiTweak { TechniqueUse = 1.125f, Cancel = 0.704f, Dodge = 0.9f, Aggression = 0.88f, Punish = 0.8f, Substitute = 1.125f, StallLimit = 0.8f, MeleeEngage = 1.25f, HeavyChance = 0.774f, DashAway = 0.8f, RangeShift = 0.3f });
            Set(AiLevel.Easy, "ichigo", new AiTweak { TechniqueUse = 1.664f, Cancel = 0.583f, Dodge = 1.186f, Substitute = 0.576f, StallLimit = 1.1f, TechniqueChance = 1.125f, HeavyChance = 0.774f, DashIn = 0.8f });
            Set(AiLevel.Easy, "byakuya", new AiTweak { TechniqueUse = 1.25f, Cancel = 1.013f, Dodge = 1.25f, Punish = 1.25f, Substitute = 0.968f, HeavyChance = 0.8f });
            Set(AiLevel.Easy, "luffy", new AiTweak { TechniqueUse = 1.331f, Substitute = 1.25f, UltimateRate = 1.719f, StallLimit = 0.8f, RestScale = 1.25f, DashIn = 1.1f, DashAway = 0.8f });
            Set(AiLevel.Easy, "zoro", new AiTweak { TechniqueUse = 0.81f, Cancel = 1.375f, Dodge = 0.8f, Aggression = 0.8f, Punish = 1.125f, Substitute = 1.089f, StallLimit = 0.9f, TechniqueChance = 0.648f, HeavyChance = 0.9f });
            Set(AiLevel.Hard, Archetype.Polyvalent, new AiTweak { TechniqueUse = 0.057f, Cancel = 0.648f, Dodge = 0.432f, GuardSkill = 1.25f, Aggression = 1.32f, Punish = 1.25f, Substitute = 1.6f, UltimateWait = 1.536f, HeavyVsGuard = 0.285f, ChainRest = 1.25f, StallLimit = 0.477f, MeleeEngage = 0.88f, TechniqueChance = 0.486f, HeavyChance = 0.791f, RestScale = 0.397f, DashIn = 0.72f, DashAway = 1.375f, Retreat = 0.276f, GuardResponse = 2.9f, CancelChance = 0.81f });
            Set(AiLevel.Hard, Archetype.Rapide, new AiTweak { TechniqueUse = 0.294f, Cancel = 0.346f, Dodge = 0.634f, GuardSkill = 0.8f, Aggression = 0.576f, Substitute = 1.6f, UltimateWait = 0.384f, HeavyVsGuard = 0.864f, ChainRest = 0.642f, StallLimit = 0.6f, MeleeEngage = 0.908f, TechniqueChance = 0.99f, HeavyChance = 0.279f, RestScale = 0.745f, DashIn = 1.6f, DashAway = 1.1f, Retreat = 0.648f, GuardResponse = 1.037f, DodgeResponse = 1.1f, CancelChance = 0.9f });
            Set(AiLevel.Hard, Archetype.Lourd, new AiTweak { TechniqueUse = 0.26f, Cancel = 0.825f, Dodge = 0.502f, GuardSkill = 1.6f, Punish = 1.6f, Substitute = 0.88f, UltimateWait = 1.125f, HeavyVsGuard = 1.28f, ChainRest = 0.8f, StallLimit = 0.72f, HeavyChance = 0.88f, DashIn = 0.8f, DashAway = 1.44f, Retreat = 0.338f, GuardResponse = 1.152f, DodgeResponse = 0.6f, CancelChance = 1.44f });
            Set(AiLevel.Hard, Archetype.Zoneur, new AiTweak { TechniqueUse = 1.361f, Cancel = 0.622f, Dodge = 1.188f, GuardSkill = 1.6f, Punish = 1.25f, Substitute = 0.9f, UltimateWait = 1.21f, ChainRest = 0.88f, StallLimit = 1.024f, MeleeEngage = 0.88f, HeavyChance = 1.28f, Retreat = 0.36f, GuardResponse = 1.8f, DodgeResponse = 1.6f, CancelChance = 0.802f });
            Set(AiLevel.Hard, Archetype.Technique, new AiTweak { TechniqueUse = 1.563f, Cancel = 1.152f, Dodge = 0.513f, GuardSkill = 0.66f, Aggression = 0.72f, Substitute = 0.6f, UltimateWait = 0.9f, HeavyVsGuard = 0.563f, ChainRest = 1.25f, StallLimit = 1.013f, MeleeEngage = 1.28f, TechniqueChance = 1.382f, HeavyChance = 0.362f, RestScale = 0.6f, DashAway = 1.089f, Retreat = 0.844f, GuardResponse = 1.014f });
            Set(AiLevel.Hard, "kevin", new AiTweak { TechniqueUse = 0.994f, Cancel = 0.509f, Dodge = 1.455f, Substitute = 0.9f, StallLimit = 0.81f, TechniqueChance = 0.473f, HeavyChance = 1.114f, RestScale = 1.013f, DashIn = 1.1f });
            Set(AiLevel.Hard, "goku", new AiTweak { TechniqueUse = 0.774f, Dodge = 0.941f, Punish = 0.9f, Substitute = 0.8f, ChainRest = 0.8f, TechniqueChance = 0.9f, HeavyChance = 0.931f, RestScale = 1.563f });
            Set(AiLevel.Hard, "vegeta", new AiTweak { TechniqueUse = 0.538f, Cancel = 0.891f, Dodge = 0.608f, Aggression = 0.9f, Punish = 0.9f, ChainRest = 1.08f, MeleeEngage = 1.1f, TechniqueChance = 0.9f, HeavyChance = 1.25f, DashIn = 0.9f, Retreat = 0.471f });
            Set(AiLevel.Hard, "naruto", new AiTweak { Dodge = 1.008f, Aggression = 1.1f, Punish = 0.8f, StallLimit = 1.563f, HeavyChance = 1.21f, DashAway = 1.08f, Retreat = 1.25f });
            Set(AiLevel.Hard, "gaara", new AiTweak { TechniqueUse = 0.81f, Cancel = 0.736f, Dodge = 1.15f, Aggression = 0.8f, Punish = 0.576f, ChainRest = 0.92f, MeleeEngage = 1.563f, HeavyChance = 1.323f, RangeShift = -0.6f });
            Set(AiLevel.Hard, "ichigo", new AiTweak { TechniqueUse = 2.051f, Cancel = 1.35f, Dodge = 0.6f, Aggression = 0.92f, Punish = 0.858f, ChainRest = 1.25f, StallLimit = 1.08f, HeavyChance = 0.745f, RestScale = 1.1f, Retreat = 0.9f });
            Set(AiLevel.Hard, "byakuya", new AiTweak { TechniqueUse = 0.59f, Cancel = 0.608f, Dodge = 0.81f, Aggression = 0.894f, TechniqueChance = 1.125f, HeavyChance = 0.92f, RestScale = 0.8f, DashAway = 1.25f });
            Set(AiLevel.Hard, "luffy", new AiTweak { Dodge = 0.443f, ChainRest = 1.08f, TechniqueChance = 0.92f, HeavyChance = 0.92f, Retreat = 1.166f });
            Set(AiLevel.Hard, "zoro", new AiTweak { TechniqueUse = 1.25f, Cancel = 0.81f, Dodge = 1.634f, Aggression = 0.64f, Substitute = 0.9f, UltimateWait = 0.8f, ChainRest = 1.25f, MeleeEngage = 1.1f, TechniqueChance = 1.125f, HeavyChance = 0.8f, DashAway = 1.08f, Retreat = 0.92f });
        }

        static int Key(AiLevel level, Archetype archetype) => (int)level * 16 + (int)archetype;

        /// <summary>Ajustement d'un couple (niveau, archétype) ; neutre s'il n'y en a pas.</summary>
        public static AiTweak For(AiLevel level, Archetype archetype) => Table[Key(level, archetype)];

        /// <summary>Ajustement d'un personnage à un niveau (appliqué après celui de son archétype) ; neutre s'il n'y en a pas.</summary>
        public static AiTweak For(AiLevel level, string characterId)
        {
            string key = (int)level + ":" + characterId;
            if (!CharacterTable.TryGetValue(key, out AiTweak t)) { t = new AiTweak(); CharacterTable[key] = t; }
            return t;
        }

        /// <summary>Remplace l'ajustement d'un couple (niveau, archétype) (table initiale et outils de réglage).</summary>
        public static void Set(AiLevel level, Archetype archetype, AiTweak tweak) => Table[Key(level, archetype)] = tweak;

        /// <summary>Remplace l'ajustement d'un personnage à un niveau (table initiale et outils de réglage).</summary>
        public static void Set(AiLevel level, string characterId, AiTweak tweak) => CharacterTable[(int)level + ":" + characterId] = tweak;

        /// <summary>Réglages d'un niveau pour un personnage : base du niveau, ajustements d'archétype puis de personnage.</summary>
        public static void Apply(AiLevel level, CharacterData character, AiLevelSettings s)
        {
            For(level, character.Archetype).Apply(s);
            if (CharacterTable.TryGetValue((int)level + ":" + character.Id, out AiTweak t)) t.Apply(s);
        }

        /// <summary>Plan de jeu d'un personnage à un niveau : ajustements d'archétype puis de personnage.</summary>
        public static void Apply(AiLevel level, CharacterData character, AiStyle s)
        {
            For(level, character.Archetype).Apply(s);
            if (CharacterTable.TryGetValue((int)level + ":" + character.Id, out AiTweak t)) t.Apply(s);
        }
    }
}
