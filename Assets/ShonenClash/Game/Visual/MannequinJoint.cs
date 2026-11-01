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
    /// Partagées par le rig (géométrie) et par <see cref="Pose.GroundFit"/> (calcul de la hauteur du bassin).
    /// </summary>
    public static class MannequinProportions
    {
        public const float Ankle = 0.035f;         // hauteur de la cheville au sol
        public const float Thigh = 0.25f;
        public const float Shin = 0.23f;
        public const float HipHeight = Ankle + Thigh + Shin;   // hauteur du bassin au repos
        public const float HipHalfWidth = 0.055f;
        public const float PelvisToWaist = 0.045f;
        public const float TorsoLength = 0.26f;
        public const float NeckLength = 0.03f;
        public const float HeadRadius = 0.065f;
        public const float ShoulderDrop = 0.025f;  // épaule sous le haut du torse
        public const float ShoulderHalfWidth = 0.115f;
        public const float UpperArm = 0.165f;
        public const float Forearm = 0.15f;
        public const float HandRadius = 0.03f;
    }
}
