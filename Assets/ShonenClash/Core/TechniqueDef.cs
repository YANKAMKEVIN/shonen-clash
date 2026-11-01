using System;

namespace ShonenClash.Core
{
    /// <summary>Manière dont une technique (ou un ultime) atteint sa cible.</summary>
    public enum TechniqueKind
    {
        /// <summary>Tir qui se déplace en ligne droite (<see cref="ProjectileModel"/>), détruit au contact, en fin de portée ou au bord de l'arène.</summary>
        Projectile,
        /// <summary>Dégâts autour de soi (rayon <see cref="TechniqueDef.Range"/>) à la fin du startup (délai).</summary>
        Zone,
        /// <summary>Ruée (ou téléportation) vers la cible pendant le startup, puis coup à l'ouverture de la fenêtre active.</summary>
        Rush,
    }

    /// <summary>
    /// Définition data-driven d'une technique ou d'un ultime. Aucune logique : le moteur de combat est unique,
    /// les différences passent par ces valeurs. Durées en secondes, distances en mètres.
    /// </summary>
    [Serializable]
    public sealed class TechniqueDef
    {
        /// <summary>Identifiant stable (minuscules, sans accent), ex. <c>goku_t1</c>, <c>noyau_tir</c>.</summary>
        public string Id = "";
        /// <summary>Nom affiché en français.</summary>
        public string DisplayName = "";
        public TechniqueKind Kind = TechniqueKind.Projectile;
        /// <summary>Coût en énergie (avant <see cref="FighterStats.TechniqueCostFactor"/>). Ignoré pour un ultime (3 barres).</summary>
        public float EnergyCost = 30f;
        public float Startup = 0.3f;
        public float Active = 0.1f;
        public float Recovery = 0.4f;
        public float Damage = 80f;
        /// <summary>Projectile : distance maximale. Zone : rayon. Rush : distance maximale de ruée.</summary>
        public float Range = 12f;
        /// <summary>Projectile : vitesse du tir. Rush : vitesse de ruée.</summary>
        public float Speed = 16f;
        /// <summary>Projectile : rayon de collision du tir.</summary>
        public float Radius = 0.4f;
        public float Knockback = 4f;
        /// <summary>Part de la réduction de garde ignorée (0 à 1). 0 = bloquée normalement.</summary>
        public float GuardPierce = 0f;
        /// <summary>Remplissage supplémentaire de la jauge de garde.</summary>
        public float GuardFill = 0f;
        /// <summary>Projette au sol.</summary>
        public bool Knockdown = false;
        /// <summary>Rush uniquement : téléportation devant la cible au lieu d'une ruée (si elle est à portée).</summary>
        public bool Teleport = false;
        /// <summary>Vrai pour un ultime : jauge pleine, imblocable, déclenche la cinématique s'il touche.</summary>
        public bool IsUltimate = false;
        /// <summary>Ultime : durée de la phase cinématique (Timeline côté Unity).</summary>
        public float CinematicSeconds = 3.5f;

        public float Total => Startup + Active + Recovery;

        /// <summary>Vérifie la cohérence des valeurs ; renvoie null si tout va bien, sinon la première erreur.</summary>
        public string Validate()
        {
            if (string.IsNullOrEmpty(Id)) return "id vide";
            if (string.IsNullOrEmpty(DisplayName)) return $"{Id} : nom vide";
            if (!IsUltimate && EnergyCost <= 0f) return $"{Id} : coût d'énergie non positif";
            if (Startup <= 0f || Active <= 0f || Recovery < 0f) return $"{Id} : frames invalides";
            if (Damage <= 0f) return $"{Id} : dégâts non positifs";
            if (Range <= 0f) return $"{Id} : portée non positive";
            if ((Kind == TechniqueKind.Projectile || Kind == TechniqueKind.Rush) && Speed <= 0f) return $"{Id} : vitesse non positive";
            if (Kind == TechniqueKind.Projectile && Radius <= 0f) return $"{Id} : rayon de tir non positif";
            if (GuardPierce < 0f || GuardPierce > 1f) return $"{Id} : GuardPierce hors de [0, 1]";
            if (IsUltimate && CinematicSeconds <= 0f) return $"{Id} : durée de cinématique non positive";
            return null;
        }
    }
}
