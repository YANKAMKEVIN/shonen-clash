namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Articulations du mannequin. Convention de repère (identique à Unity) : le personnage regarde +Z, son haut est +Y,
    /// sa droite est +X. Chaque articulation est un pivot Transform ; sa rotation locale est pilotée par une <see cref="Pose"/>.
    /// </summary>
    public enum MannequinJoint
    {
        /// <summary>Bassin : porte les jambes et le torse. Sa rotation couche le corps entier (K.O., projection).</summary>
        Pelvis = 0,
        Torso,
        Neck,
        Head,
        ShoulderL,
        ElbowL,
        WristL,
        ShoulderR,
        ElbowR,
        WristR,
        HipL,
        KneeL,
        AnkleL,
        HipR,
        KneeR,
        AnkleR,
    }

    public static class MannequinJoints
    {
        public const int Count = 16;

        public static readonly string[] Names =
        {
            "Pelvis", "Torso", "Neck", "Head",
            "ShoulderL", "ElbowL", "WristL",
            "ShoulderR", "ElbowR", "WristR",
            "HipL", "KneeL", "AnkleL",
            "HipR", "KneeR", "AnkleR",
        };
    }

    /// <summary>
    /// Proportions du squelette, en fraction de la taille (1 = taille totale du personnage).
    /// Partagées par le rig (géométrie) et par <see cref="Pose.GroundFit"/> / <see cref="Pose.SolveLeg"/> (cinématique).
    /// Silhouette « anime » : jambes longues (bassin à 55 % de la taille), épaules larges, hanches étroites, tête un peu grande
    /// (environ 7 têtes de haut).
    /// </summary>
    public static class MannequinProportions
    {
        public const float Ankle = 0.035f;         // hauteur de la cheville au sol
        public const float Thigh = 0.265f;
        public const float Shin = 0.25f;
        public const float HipHeight = Ankle + Thigh + Shin;   // hauteur du bassin au repos
        public const float HipHalfWidth = 0.05f;
        public const float PelvisToWaist = 0.04f;
        public const float TorsoLength = 0.23f;
        public const float NeckLength = 0.035f;
        /// <summary>Rayon de référence de la tête (la tête mesure environ 2,05 rayons du menton au sommet du crâne).</summary>
        public const float HeadRadius = 0.072f;
        public const float ShoulderDrop = 0.028f;  // épaule sous le haut du torse
        public const float ShoulderHalfWidth = 0.122f;
        public const float UpperArm = 0.17f;
        public const float Forearm = 0.15f;
        public const float HandRadius = 0.03f;
        /// <summary>Centre du poing sous le poignet (le long de l'avant-bras) : les lames tenues en main s'y accrochent.</summary>
        public const float HandCenter = 0.036f;
    }
}
