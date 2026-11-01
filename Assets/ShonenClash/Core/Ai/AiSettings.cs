using System;

namespace ShonenClash.Core.Ai
{
    /// <summary>
    /// Implémentée par les sources d'intentions qui veulent observer le match (projectiles en vol, taille de l'arène,
    /// fiche de l'adversaire). Optionnelle : sans <see cref="Attach"/>, <see cref="ArchetypeAi"/> infère les tirs à partir
    /// de la technique en cours de l'adversaire. À appeler une fois après la création du <see cref="MatchModel"/>
    /// (<see cref="SetModel.Match"/>), avec l'indice du combattant piloté (0 = A, 1 = B).
    /// </summary>
    public interface IMatchAware
    {
        void Attach(MatchModel match, int slot);
    }

    /// <summary>
    /// Réglages d'un niveau de difficulté (GDD 7.1). Toute la difficulté vient du temps de réaction et des choix :
    /// l'IA ne triche pas (pas d'entrées instantanées, pas de lecture des entrées du joueur, pas de statistiques cachées).
    /// Les champs sont publics pour pouvoir ajuster le ressenti sans toucher au code de décision.
    /// </summary>
    public sealed class AiLevelSettings
    {
        /// <summary>Temps de réaction (s) : l'IA voit l'état de l'adversaire avec ce retard. Retiré dans [min, max] toutes les 2 à 4 s.</summary>
        public float ReactionMin = 0.2f, ReactionMax = 0.3f;
        /// <summary>Intervalle (s) entre deux décisions offensives.</summary>
        public float DecisionMin = 0.15f, DecisionMax = 0.30f;
        /// <summary>Probabilité d'erreur volontaire à chaque décision ou réaction (hésitation, garde oubliée).</summary>
        public float Mistake = 0.06f;
        /// <summary>Probabilité de réagir à une menace par une garde ou une esquive (sinon la menace est subie).</summary>
        public float GuardSkill = 0.65f;
        /// <summary>Probabilité qu'une garde soit calée pour être parfaite (appui dans les 0,12 s avant l'impact).</summary>
        public float PerfectGuard = 0.25f;
        /// <summary>Probabilité de punir une récupération ou une garde brisée de l'adversaire.</summary>
        public float Punish = 0.55f;
        /// <summary>Multiplicateur de la fréquence d'emploi des techniques.</summary>
        public float TechniqueUse = 0.7f;
        /// <summary>Difficile : secondes d'attente d'une bonne fenêtre avant de lancer l'ultime n'importe quand.</summary>
        public float UltimateWait = 4f;
        /// <summary>Probabilité de base de substitution en hitstun (multipliée par le style).</summary>
        public float Substitute = 0.25f;
        /// <summary>Pause (s) après un enchaînement : laisse respirer l'adversaire.</summary>
        public float ChainRestMin = 0.2f, ChainRestMax = 0.5f;
        /// <summary>Probabilité de remontée rapide après une projection.</summary>
        public float QuickRise = 0.4f;
        /// <summary>Probabilité (multipliée par le style) d'annuler un enchaînement en technique.</summary>
        public float Cancel = 0.3f;
        /// <summary>Multiplicateur de la propension à esquiver (dash) plutôt que garder.</summary>
        public float Dodge = 0.6f;
        /// <summary>Multiplicateur de l'agressivité (probabilité d'engager au contact).</summary>
        public float Aggression = 0.95f;
        /// <summary>Probabilité de passer au coup lourd contre une garde.</summary>
        public float HeavyVsGuard = 0.5f;
        /// <summary>Probabilité de renoncer à une technique lente lancée au nez d'un adversaire qui peut l'interrompre.</summary>
        public float Safety = 0.7f;
        /// <summary>Secondes sans aucun dégât (donné ni reçu) avant de passer en mode « pression » (évite les parties qui s'éternisent).</summary>
        public float StallLimit = 4f;
        /// <summary>Vrai : évite de faire briser sa garde (esquive ou recul quand la jauge est haute).</summary>
        public bool AvoidGuardBreak;
        /// <summary>Facile : probabilité de lancer l'ultime à chaque décision quand il est prêt et à portée.</summary>
        public float UltimateRate = 0.25f;

        /// <summary>
        /// Handicap de dégâts de l'IA (1 = aucun). <b>Non branché</b> : réservé aux modes histoire / arcade, qui pourront
        /// l'appliquer aux dégâts infligés par l'IA (par exemple 0,7 pour un adversaire plus indulgent). Les niveaux Facile,
        /// Normal et Difficile le laissent à 1 : leur difficulté vient uniquement des choix et du temps de réaction.
        /// </summary>
        public float HandicapDamageScale = 1f;

        /// <summary>Réglages d'un niveau, communs à tous les archétypes (valeurs de base, avant <see cref="AiLevelTuning"/>).</summary>
        public static AiLevelSettings For(AiLevel level) => ForBase(level);

        /// <summary>Réglages d'un niveau pour un personnage : la base du niveau ajustée par <see cref="AiLevelTuning"/> (archétype, puis personnage).</summary>
        public static AiLevelSettings For(AiLevel level, CharacterData character)
        {
            AiLevelSettings s = ForBase(level);
            AiLevelTuning.Apply(level, character, s);
            return s;
        }

        static AiLevelSettings ForBase(AiLevel level)
        {
            switch (level)
            {
                case AiLevel.Easy:
                    return new AiLevelSettings
                    {
                        ReactionMin = 0.35f, ReactionMax = 0.50f, DecisionMin = 0.30f, DecisionMax = 0.50f, Mistake = 0.22f,
                        GuardSkill = 0.35f, PerfectGuard = 0f, Punish = 0.10f, TechniqueUse = 0.45f, UltimateWait = 0f,
                        Substitute = 0.10f, ChainRestMin = 1.0f, ChainRestMax = 1.8f, QuickRise = 0.10f, Cancel = 0.10f, Dodge = 0.30f,
                        Aggression = 0.60f, HeavyVsGuard = 0.10f, AvoidGuardBreak = false, Safety = 0f, StallLimit = 9f,
                    };
                case AiLevel.Hard:
                    return new AiLevelSettings
                    {
                        ReactionMin = 0.09f, ReactionMax = 0.14f, DecisionMin = 0.08f, DecisionMax = 0.16f, Mistake = 0.02f,
                        GuardSkill = 0.90f, PerfectGuard = 0.60f, Punish = 0.90f, TechniqueUse = 1.0f, UltimateWait = 4f,
                        Substitute = 0.80f, ChainRestMin = 0.15f, ChainRestMax = 0.40f, QuickRise = 0.80f, Cancel = 0.70f, Dodge = 0.90f,
                        Aggression = 1.0f, HeavyVsGuard = 0.85f, AvoidGuardBreak = true, Safety = 0.95f, StallLimit = 4f,
                    };
                default:
                    return new AiLevelSettings();
            }
        }
    }

    /// <summary>
    /// Plan de jeu d'un archétype (GDD 7.2 et 3.9) : distance voulue, goût pour les enchaînements, les coups lourds,
    /// les techniques, la garde, l'esquive. Les poids de réaction (garde / esquive) sont relatifs entre eux.
    /// </summary>
    public sealed class AiStyle
    {
        /// <summary>Distance (m) de combat voulue quand aucune action n'est en cours. 0 = pas de minimum (corps à corps).</summary>
        public float RangeMin;
        /// <summary>Distance maximale voulue ; 0 = portée de coup. Au-delà, l'IA s'approche.</summary>
        public float RangeMax;
        /// <summary>Zoneur : recule quand l'adversaire entre dans <see cref="RangeMin"/>.</summary>
        public bool KeepAway;
        /// <summary>Probabilité d'engager un coup quand l'adversaire est à portée.</summary>
        public float MeleeEngage = 0.65f;
        /// <summary>Nombre maximal de coups légers d'un enchaînement.</summary>
        public int ChainMax = 3;
        public float HeavyChance = 0.2f;
        public float TechniqueChance = 0.5f;
        /// <summary>Probabilité de dash d'approche quand l'adversaire est à moyenne distance.</summary>
        public float DashIn = 0.3f;
        /// <summary>Après un enchaînement : probabilité de dash de repli, puis de simple recul (le reste = pause).</summary>
        public float DashAwayAfterChain = 0.2f, RetreatAfterChain = 0.2f;
        public float Feint = 0.1f;
        /// <summary>Probabilité de lever la garde en posture d'attente quand l'adversaire est proche.</summary>
        public float GuardStance = 0f;
        public float GuardResponse = 0.55f, DodgeResponse = 0.45f;
        public float SubstituteBias = 0.5f;
        public float PerfectBias = 1f;
        public float CancelChance = 0.4f;
        /// <summary>Multiplicateur de la pause après un enchaînement (rythme de l'archétype).</summary>
        public float RestScale = 1f;

        /// <summary>
        /// Plan de jeu d'un personnage : le style de son archétype, ajusté par <see cref="AiCharacterTuning"/> (compensation
        /// des écarts de données du roster mesurée par simulation).
        /// </summary>
        public static AiStyle For(CharacterData character)
        {
            AiStyle style = For(character.Archetype);
            AiCharacterTuning.Apply(character.Id, style);
            return style;
        }

        /// <summary>Plan de jeu d'un personnage à un niveau : le plan de base ajusté par <see cref="AiLevelTuning"/> (archétype, puis personnage).</summary>
        public static AiStyle For(CharacterData character, AiLevel level)
        {
            AiStyle style = For(character);
            AiLevelTuning.Apply(level, character, style);
            return style;
        }

        public static AiStyle For(Archetype archetype)
        {
            switch (archetype)
            {
                case Archetype.Rapide:
                    // Pression : dash d'approche, longs enchaînements, tape et recule, esquive plus qu'il ne garde.
                    return new AiStyle
                    {
                        MeleeEngage = 0.57f, ChainMax = 4, HeavyChance = 0.07f, TechniqueChance = 0.34f, DashIn = 0.97f,
                        DashAwayAfterChain = 0.69f, RetreatAfterChain = 0.27f, Feint = 0.05f,
                        GuardResponse = 0.4f, DodgeResponse = 0.6f, SubstituteBias = 0.4f, PerfectBias = 0.8f, CancelChance = 0.7f, RestScale = 1.88f,
                    };
                case Archetype.Lourd:
                    // Patience : avance, garde pour encaisser, coup lourd contre la garde, punit les approches.
                    return new AiStyle
                    {
                        MeleeEngage = 0.75f, ChainMax = 3, HeavyChance = 0.56f, TechniqueChance = 0.06f, DashIn = 0.15f,
                        DashAwayAfterChain = 0.05f, RetreatAfterChain = 0.14f, Feint = 0f, GuardStance = 0.5f,
                        GuardResponse = 0.9f, DodgeResponse = 0.1f, SubstituteBias = 0.2f, PerfectBias = 1.0f, CancelChance = 0.2f, RestScale = 0.97f,
                    };
                case Archetype.Zoneur:
                    // Distance : projectiles, zone quand on approche, recul, esquive latérale.
                    return new AiStyle
                    {
                        RangeMin = 4.6f, RangeMax = 8.5f, KeepAway = true, MeleeEngage = 0.35f, ChainMax = 2, HeavyChance = 0.02f,
                        TechniqueChance = 1f, DashIn = 0f, DashAwayAfterChain = 0.7f, RetreatAfterChain = 0.39f, Feint = 0f,
                        GuardResponse = 0.4f, DodgeResponse = 0.6f, SubstituteBias = 0.7f, PerfectBias = 0.8f, CancelChance = 0.59f, RestScale = 1.3f,
                    };
                case Archetype.Technique:
                    // Ruse : feintes, substitution dès que possible, techniques en cancel, punit les attaques ratées.
                    return new AiStyle
                    {
                        MeleeEngage = 0.29f, ChainMax = 3, HeavyChance = 0.21f, TechniqueChance = 1.0f, DashIn = 0.56f,
                        DashAwayAfterChain = 0.13f, RetreatAfterChain = 0.21f, Feint = 0.25f,
                        GuardResponse = 0.5f, DodgeResponse = 0.3f, SubstituteBias = 1.2f, PerfectBias = 1.2f, CancelChance = 0.9f, RestScale = 2.74f,
                    };
                default:
                    // Polyvalent : mélange selon la distance.
                    return new AiStyle
                    {
                        MeleeEngage = 1.0f, ChainMax = 3, HeavyChance = 0.04f, TechniqueChance = 0.48f, DashIn = 0.4f,
                        DashAwayAfterChain = 0.55f, RetreatAfterChain = 0.27f, Feint = 0.03f,
                        GuardResponse = 0.55f, DodgeResponse = 0.45f, SubstituteBias = 0.5f, PerfectBias = 1f, CancelChance = 0.7f, RestScale = 0.48f,
                    };
            }
        }
    }

    /// <summary>
    /// Multiplicateurs de style propres à un personnage : [MeleeEngage, TechniqueChance, HeavyChance, RestScale, DashIn].
    /// <para>
    /// Ils compensent côté IA les écarts de données du roster (statistiques et techniques inégales) pour que les taux de
    /// victoire IA contre IA en Normal restent proches de 50 %. Table produite par l'outil de réglage
    /// <c>tests/ShonenClash.Tests/AiCharacterTuner.cs</c> (test « Explicit »). <b>Vide par défaut</b> : un essai a montré que la
    /// descente de coordonnées sur-ajuste le bruit des simulations (60 sets par paire ne suffisent pas à départager des écarts
    /// de quelques points) sans réduire l'écart global ; mieux vaut corriger les fiches du roster.
    /// </para>
    /// </summary>
    public static class AiCharacterTuning
    {
        static readonly System.Collections.Generic.Dictionary<string, float[]> Table =
            new System.Collections.Generic.Dictionary<string, float[]>
            {
            };

        /// <summary>Applique les multiplicateurs du personnage (sans effet s'il n'en a pas).</summary>
        public static void Apply(string characterId, AiStyle style)
        {
            if (characterId == null || !Table.TryGetValue(characterId, out float[] m)) return;
            style.MeleeEngage = Clamp01(style.MeleeEngage * m[0]);
            style.TechniqueChance = Clamp01(style.TechniqueChance * m[1]);
            style.HeavyChance = Clamp01(style.HeavyChance * m[2]);
            style.RestScale = style.RestScale * m[3];
            style.DashIn = Clamp01(style.DashIn * m[4]);
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
