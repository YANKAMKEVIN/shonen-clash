namespace ShonenClash.Core
{
    /// <summary>
    /// Réglages d'un combattant. Tout ce qui s'équilibre vit ici, pas dans le code des états.
    /// Durées en secondes, distances en mètres, vitesses en m/s. Les valeurs par défaut sont celles du Polyvalent ;
    /// <see cref="Roster"/> les ajuste par archétype.
    /// </summary>
    [System.Serializable]
    public class FighterStats
    {
        public float MaxHp = 1000f;
        public float Radius = 0.5f;

        public float MoveSpeed = 5f;
        public float GuardMoveFactor = 0.35f;

        public float DashSpeed = 14f;
        public float DashDuration = 0.22f;
        public float DashCooldown = 0.12f;
        public float DashStaminaCost = 35f;
        public float StaminaMax = 100f;
        public float StaminaRegenPerSecond = 28f;

        /// <summary>Chaîne légère : un coup par entrée. Durées en secondes.</summary>
        public AttackStep[] LightChain =
        {
            new AttackStep { Startup = 0.12f, Active = 0.08f, Recovery = 0.26f, Damage = 25f, Lunge = 2.0f, Knockback = 2.5f },
            new AttackStep { Startup = 0.12f, Active = 0.08f, Recovery = 0.26f, Damage = 25f, Lunge = 2.0f, Knockback = 2.5f },
            new AttackStep { Startup = 0.16f, Active = 0.10f, Recovery = 0.42f, Damage = 55f, Lunge = 3.0f, Knockback = 6.0f },
        };

        /// <summary>Distance centre à centre en dessous de laquelle un coup touche.</summary>
        public float AttackReach = 2.4f;
        /// <summary>Demi-angle (en cosinus) du cône d'attaque devant le combattant.</summary>
        public float AttackConeCos = 0.5f;

        public float GuardDamageFactor = 0.3f;
        public float GuardPushback = 1.5f;
        public float HitstunDuration = 0.35f;
        public float KnockbackDecay = 12f;

        /// <summary>Mémoire des appuis quand l'action n'est pas possible tout de suite.</summary>
        public float InputBufferSeconds = 0.18f;

        // --- Coup lourd (maintien d'ATK) ---

        /// <summary>Durée de maintien d'ATK qui déclenche le coup lourd.</summary>
        public float HeavyHoldSeconds = 0.25f;
        public AttackStep HeavyAttack = new AttackStep
        {
            Startup = 0.34f, Active = 0.10f, Recovery = 0.45f, Damage = 80f, Lunge = 3.5f, Knockback = 7f,
            GuardPierce = 0.3f, GuardFill = 40f, Knockdown = true,
        };

        // --- Énergie (0 à EnergyMax) ---

        public float EnergyMax = 100f;
        public float EnergyStart = 20f;
        /// <summary>Régénération lente au repos (état neutre).</summary>
        public float EnergyRegenPerSecond = 2.5f;
        public float EnergyOnHitDealt = 5f;
        public float EnergyOnHitTaken = 4f;
        public float EnergyOnBlockDealt = 2f;
        public float EnergyOnBlockTaken = 3f;
        public float EnergyOnPerfectGuard = 15f;
        /// <summary>Multiplicateur des coûts en énergie des techniques (Technique : réduit).</summary>
        public float TechniqueCostFactor = 1f;

        // --- Jauge d'ultime (0 à 3 barres) ---

        /// <summary>Barres gagnées par point de dégât infligé (hors ultime).</summary>
        public float UltimatePerDamageDealt = 0.0035f;
        /// <summary>Barres gagnées par point de dégât reçu.</summary>
        public float UltimatePerDamageTaken = 0.0025f;
        /// <summary>« Dernier souffle » : sous ce ratio de PV, les gains d'ultime sont majorés.</summary>
        public float LastStandHpRatio = 0.25f;
        public float LastStandUltimateBonus = 0.25f;

        // --- Garde ---

        public float GuardGaugeMax = 100f;
        /// <summary>Remplissage de la jauge de garde par point de dégât bloqué (Lourd : plus faible = garde solide).</summary>
        public float GuardFillPerDamage = 0.6f;
        /// <summary>Régénération de la jauge de garde, uniquement hors blocage.</summary>
        public float GuardGaugeRegenPerSecond = 20f;
        public float GuardBreakStunSeconds = 1.5f;
        /// <summary>Fenêtre de garde parfaite après le début du maintien de la garde.</summary>
        public float PerfectGuardWindow = 0.12f;
        /// <summary>Recul imposé à l'attaquant au corps à corps sur garde parfaite.</summary>
        public float PerfectGuardPushback = 6f;
        /// <summary>Étourdissement de l'attaquant au corps à corps sur garde parfaite (fenêtre de contre).</summary>
        public float PerfectGuardStagger = 0.3f;

        // --- Esquive parfaite (GDD 3.6) ---

        /// <summary>Début de dash latéral pendant lequel un coup est esquivé (0 = pas d'esquive parfaite).</summary>
        public float PerfectDodgeWindow = 0.12f;
        /// <summary>Part latérale minimale de la direction du dash (|composante sur la droite du lock|) pour compter.</summary>
        public float PerfectDodgeLateralMin = 0.7f;
        /// <summary>Déséquilibre de l'attaquant au corps à corps esquivé (fenêtre de contre-attaque gratuite).</summary>
        public float PerfectDodgeStagger = 0.45f;
        /// <summary>Énergie rendue à celui qui esquive.</summary>
        public float EnergyOnPerfectDodge = 8f;

        // --- Charge de ki volontaire (GDD 3.4) ---

        /// <summary>Énergie gagnée par seconde en charge (le repos neutre donne <see cref="EnergyRegenPerSecond"/>).</summary>
        public float ChargeEnergyPerSecond = 25f;
        /// <summary>Mise en pose avant que l'énergie monte (la charge courte ne rapporte rien).</summary>
        public float ChargeWindupSeconds = 0.2f;
        /// <summary>Dégâts reçus en charge multipliés par ce facteur (pris en flagrant délit).</summary>
        public float ChargeDamageTakenFactor = 1.2f;

        // --- Saisie (projection contre la garde, ATK + GARDE) ---

        /// <summary>Portée centre à centre de la saisie (plus courte que les coups).</summary>
        public float GrabRange = 1.7f;
        public float GrabStartup = 0.10f;
        public float GrabActive = 0.05f;
        /// <summary>Récupération d'une saisie ratée (punissable).</summary>
        public float GrabWhiffRecovery = 0.55f;
        /// <summary>Récupération après une saisie réussie (le projeté est au sol).</summary>
        public float GrabRecovery = 0.35f;
        public float GrabDamage = 90f;
        public float GrabKnockback = 6f;
        /// <summary>Recul des deux combattants quand deux saisies se cassent.</summary>
        public float GrabClashPushback = 5f;

        // --- Projection au sol ---

        public float KnockdownSeconds = 1.0f;
        public float GetUpInvulnerableSeconds = 0.2f;
        /// <summary>Remontée rapide (dash au sol) possible après ce délai, contre de l'énergie.</summary>
        public float QuickRiseMinSeconds = 0.3f;
        public float QuickRiseEnergyCost = 10f;

        // --- Substitution ---

        public float SubstituteEnergyCost = 25f;
        public float SubstituteSeconds = 0.25f;
        public float SubstituteInvulnerableSeconds = 0.4f;
        /// <summary>Distance derrière l'adversaire où l'on réapparaît.</summary>
        public float SubstituteBehindDistance = 1.4f;

        // --- Combos ---

        /// <summary>Perte de dégâts par touche au-delà de la première (dégressivité).</summary>
        public float ComboDecayPerHit = 0.07f;
        public float ComboMinScale = 0.35f;
        /// <summary>À cette touche du combo, le défenseur est projeté au sol (coupure anti-boucle).</summary>
        public int ComboCutoffHits = 10;

        // --- Boss ---

        /// <summary>1 = combattant normal, 2 = boss à deux phases.</summary>
        public int BossPhases = 1;
        /// <summary>Ratio de PV sous lequel la phase 2 commence.</summary>
        public float PhaseTwoHpRatio = 0.5f;

        // --- Substitution élargie (compétence du héros ninja_substitution, voir HeroSkillEffects) ---

        /// <summary>Mémoire de l'appui de substitution ; 0 = <see cref="InputBufferSeconds"/>.</summary>
        public float SubstituteBufferSeconds = 0f;
        /// <summary>Autorise aussi la substitution pendant une garde brisée (pas seulement en hitstun).</summary>
        public bool SubstituteFromGuardBroken = false;

        /// <summary>Copie profonde (le tableau de la chaîne légère est dupliqué).</summary>
        public FighterStats Clone()
        {
            var copy = (FighterStats)MemberwiseClone();
            copy.LightChain = (AttackStep[])LightChain.Clone();
            return copy;
        }
    }

    [System.Serializable]
    public struct AttackStep
    {
        public float Startup;
        public float Active;
        public float Recovery;
        public float Damage;
        /// <summary>Vitesse d'avancée vers la cible pendant startup + active (m/s).</summary>
        public float Lunge;
        /// <summary>Vitesse de recul imposée au défenseur touché (m/s).</summary>
        public float Knockback;
        /// <summary>Part de la réduction de garde ignorée (0 à 1).</summary>
        public float GuardPierce;
        /// <summary>Remplissage supplémentaire de la jauge de garde.</summary>
        public float GuardFill;
        /// <summary>Projette au sol au lieu d'un hitstun.</summary>
        public bool Knockdown;

        public float Total => Startup + Active + Recovery;
    }
}
