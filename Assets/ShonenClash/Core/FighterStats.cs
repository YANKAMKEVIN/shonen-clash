namespace ShonenClash.Core
{
    /// <summary>Réglages d'un combattant. Tout ce qui s'équilibre vit ici, pas dans le code des états.</summary>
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

        public float Total => Startup + Active + Recovery;
    }
}
