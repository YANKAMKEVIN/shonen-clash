namespace ShonenClash.Core
{
    /// <summary>
    /// États de la machine à états d'un combattant. Les valeurs P0 gardent leur numéro (codec réseau) ;
    /// les états P1 sont ajoutés à la suite.
    /// </summary>
    public enum FighterState
    {
        Neutral,
        Dash,
        /// <summary>Chaîne légère (voir <see cref="FighterModel.ComboIndex"/>).</summary>
        Attack,
        Guard,
        Hitstun,
        Dead,
        /// <summary>Coup lourd (maintien d'ATK) : startup long, brise-garde partiel, projette au sol.</summary>
        HeavyAttack,
        /// <summary>Technique en cours (voir <see cref="FighterModel.ActiveTechnique"/>).</summary>
        Technique,
        /// <summary>Ultime : startup (punissable), puis phase cinématique si elle touche.</summary>
        Ultimate,
        /// <summary>Au sol après une projection, invulnérable, puis relevée.</summary>
        Knockdown,
        /// <summary>Garde brisée : étourdi et vulnérable (1,5 s).</summary>
        GuardBroken,
        /// <summary>Substitution : vient de se téléporter derrière l'adversaire, brève invulnérabilité.</summary>
        Substitute,
        /// <summary>Saisie (ATK pendant GARDE) : courte portée, passe la garde, projette au sol ; ratée = longue récupération.</summary>
        Grab,
        /// <summary>Charge de ki volontaire : immobile, sans garde, l'énergie monte vite (GDD 3.4).</summary>
        Charge,
    }

    public enum AttackPhase
    {
        None,
        Startup,
        Active,
        Recovery,
    }

    /// <summary>Résultat d'un coup. Valeurs P0 conservées, ajouts P1 à la suite.</summary>
    public enum HitOutcome
    {
        Miss,
        Blocked,
        Hit,
        Killed,
        /// <summary>Garde parfaite : aucun dégât, le défenseur gagne de l'énergie, l'attaquant est repoussé.</summary>
        PerfectGuard,
        /// <summary>Coup bloqué qui a rempli la jauge de garde : le défenseur passe en <see cref="FighterState.GuardBroken"/>.</summary>
        GuardBroken,
        /// <summary>Esquive parfaite (dash latéral au bon moment) : aucun dégât, l'attaquant au corps à corps est déséquilibré.</summary>
        PerfectDodge,
    }

    /// <summary>Rang de combo affiché (HUD) et utilisé pour le bonus d'XP en histoire.</summary>
    public enum ComboRank { None, D, C, B, A, S }

    public static class ComboRanks
    {
        /// <summary>
        /// Score = nombre de touches + dégâts du combo / 100. Seuils : D ≥ 2, C ≥ 4, B ≥ 7, A ≥ 9, S ≥ 11.
        /// Ex. chaîne légère de 3 coups (~100 dégâts) = C ; chaîne + lourd + technique ≈ B ; avec ultime ≈ S.
        /// </summary>
        public static ComboRank Evaluate(int hits, float damage)
        {
            if (hits < 2) return ComboRank.None;
            float score = hits + damage / 100f;
            if (score >= 11f) return ComboRank.S;
            if (score >= 9f) return ComboRank.A;
            if (score >= 7f) return ComboRank.B;
            if (score >= 4f) return ComboRank.C;
            return ComboRank.D;
        }
    }

    /// <summary>Description d'un coup porté, indépendante de sa source (coup léger, lourd, technique, projectile).</summary>
    public struct HitInfo
    {
        public float Damage;
        /// <summary>Vitesse de recul imposée au défenseur touché (m/s).</summary>
        public float Knockback;
        /// <summary>Part (0 à 1) de la réduction de garde ignorée : 0 = garde normale, 1 = garde inutile.</summary>
        public float GuardPierce;
        /// <summary>Remplissage supplémentaire de la jauge de garde (en « points de dégâts »).</summary>
        public float GuardFill;
        /// <summary>Projette au sol (knockdown) au lieu d'un hitstun.</summary>
        public bool Knockdown;
        /// <summary>Ignore la garde (projections, ultime).</summary>
        public bool Unblockable;
        /// <summary>Ignore la dégressivité des combos.</summary>
        public bool Unscaled;

        public static HitInfo FromStep(in AttackStep step) => new HitInfo
        {
            Damage = step.Damage,
            Knockback = step.Knockback,
            GuardPierce = step.GuardPierce,
            GuardFill = step.GuardFill,
            Knockdown = step.Knockdown,
        };

        public static HitInfo FromTechnique(TechniqueDef def) => new HitInfo
        {
            Damage = def.Damage,
            Knockback = def.Knockback,
            GuardPierce = def.GuardPierce,
            GuardFill = def.GuardFill,
            Knockdown = def.Knockdown,
        };
    }

    /// <summary>
    /// Photo en lecture seule d'un combattant, pour les pilotes (IA, HUD, réseau) et la résolution des coups.
    /// Seule lecture de l'état d'un combattant par le monde extérieur.
    /// </summary>
    public readonly struct FighterView
    {
        public readonly Planar Position;
        public readonly Planar Facing;
        public readonly FighterState State;
        public readonly AttackPhase Phase;
        public readonly float Hp;
        public readonly float MaxHp;
        public readonly float Stamina;
        public readonly float StaminaMax;
        public readonly float Radius;
        public readonly float AttackReach;

        // --- Ajouts P1 ---
        public readonly float Energy;
        public readonly float EnergyMax;
        /// <summary>Jauge d'ultime en barres (0 à <see cref="FighterModel.UltimateBarsMax"/>, fractionnaire).</summary>
        public readonly float UltimateGauge;
        /// <summary>Jauge pleine ET un ultime équipé.</summary>
        public readonly bool UltimateReady;
        public readonly float GuardGauge;
        public readonly float GuardGaugeMax;
        /// <summary>Touches du combo en cours que CE combattant inflige.</summary>
        public readonly int ComboCount;
        public readonly bool Invulnerable;
        public readonly float StateTime;
        /// <summary>Bits 0 à 2 : technique de l'emplacement équipée et payable maintenant.</summary>
        public readonly int TechniqueReadyMask;
        /// <summary>Id de la technique (ou de l'ultime) en cours, sinon null.</summary>
        public readonly string ActiveTechniqueId;
        public readonly bool PhaseTwoReached;

        // --- Compétences du héros (HeroSkillEffects) ---
        /// <summary>Buff d'aura de ki actif (dégâts et régénération d'énergie majorés, aura visible).</summary>
        public readonly bool AuraActive;
        public readonly float AuraTimeLeft;
        /// <summary>Forme libérée (lame libérée) active.</summary>
        public readonly bool IsReleased;
        public readonly float ReleasedTimeLeft;
        /// <summary>Forme finale du Noyau acquise (passif + ultime étendu).</summary>
        public readonly bool HasFinalForm;

        public FighterView(Planar position, Planar facing, FighterState state, AttackPhase phase,
            float hp, float maxHp, float stamina, float staminaMax, float radius, float attackReach)
            : this(position, facing, state, phase, hp, maxHp, stamina, staminaMax, radius, attackReach,
                0f, 100f, 0f, false, 0f, 100f, 0, false, 0f, 0, null, false)
        {
        }

        /// <summary>Constructeur P1 (champs des compétences du héros à zéro).</summary>
        public FighterView(Planar position, Planar facing, FighterState state, AttackPhase phase,
            float hp, float maxHp, float stamina, float staminaMax, float radius, float attackReach,
            float energy, float energyMax, float ultimateGauge, bool ultimateReady,
            float guardGauge, float guardGaugeMax, int comboCount, bool invulnerable, float stateTime,
            int techniqueReadyMask, string activeTechniqueId, bool phaseTwoReached)
            : this(position, facing, state, phase, hp, maxHp, stamina, staminaMax, radius, attackReach,
                energy, energyMax, ultimateGauge, ultimateReady, guardGauge, guardGaugeMax, comboCount, invulnerable,
                stateTime, techniqueReadyMask, activeTechniqueId, phaseTwoReached, false, 0f, false, 0f, false)
        {
        }

        /// <summary>Constructeur complet (P1 + compétences du héros).</summary>
        public FighterView(Planar position, Planar facing, FighterState state, AttackPhase phase,
            float hp, float maxHp, float stamina, float staminaMax, float radius, float attackReach,
            float energy, float energyMax, float ultimateGauge, bool ultimateReady,
            float guardGauge, float guardGaugeMax, int comboCount, bool invulnerable, float stateTime,
            int techniqueReadyMask, string activeTechniqueId, bool phaseTwoReached,
            bool auraActive, float auraTimeLeft, bool isReleased, float releasedTimeLeft, bool hasFinalForm)
        {
            AuraActive = auraActive; AuraTimeLeft = auraTimeLeft;
            IsReleased = isReleased; ReleasedTimeLeft = releasedTimeLeft;
            HasFinalForm = hasFinalForm;
            Position = position; Facing = facing; State = state; Phase = phase;
            Hp = hp; MaxHp = maxHp; Stamina = stamina; StaminaMax = staminaMax;
            Radius = radius; AttackReach = attackReach;
            Energy = energy; EnergyMax = energyMax; UltimateGauge = ultimateGauge; UltimateReady = ultimateReady;
            GuardGauge = guardGauge; GuardGaugeMax = guardGaugeMax; ComboCount = comboCount;
            Invulnerable = invulnerable; StateTime = stateTime; TechniqueReadyMask = techniqueReadyMask;
            ActiveTechniqueId = activeTechniqueId; PhaseTwoReached = phaseTwoReached;
        }

        public bool IsAlive => State != FighterState.Dead;
        public bool IsAttacking => State == FighterState.Attack || State == FighterState.HeavyAttack;
        public bool IsGuarding => State == FighterState.Guard;
        /// <summary>Vrai si le combattant arme un coup, une technique ou un ultime (fenêtre de réaction).</summary>
        public bool IsWindingUp => Phase == AttackPhase.Startup &&
            (State == FighterState.Attack || State == FighterState.HeavyAttack ||
             State == FighterState.Technique || State == FighterState.Ultimate);
        public float HpRatio => MaxHp <= 0f ? 0f : Hp / MaxHp;
        public float EnergyRatio => EnergyMax <= 0f ? 0f : Energy / EnergyMax;
        public float GuardRatio => GuardGaugeMax <= 0f ? 0f : GuardGauge / GuardGaugeMax;
        public bool TechniqueReady(int slot) => (TechniqueReadyMask & (1 << slot)) != 0;
    }
}
