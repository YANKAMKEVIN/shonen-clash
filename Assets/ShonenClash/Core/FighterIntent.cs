namespace ShonenClash.Core
{
    /// <summary>
    /// Ce qu'un pilote (joueur tactile, IA, réseau plus tard) veut faire pendant un tick.
    /// Le combattant ne sait pas qui le pilote.
    /// </summary>
    public struct FighterIntent
    {
        /// <summary>Déplacement en espace « lock » : X = latéral (droite positive), Y = vers la cible (positif).</summary>
        public float MoveX;
        public float MoveY;
        /// <summary>Appui d'attaque (front montant) pendant ce tick.</summary>
        public bool AttackPressed;
        /// <summary>Appui de dash (front montant) pendant ce tick.</summary>
        public bool DashPressed;
        /// <summary>Garde maintenue pendant ce tick.</summary>
        public bool GuardHeld;

        public static FighterIntent None => default;

        public float MoveMagnitude
        {
            get
            {
                float m = (float)System.Math.Sqrt(MoveX * MoveX + MoveY * MoveY);
                return m > 1f ? 1f : m;
            }
        }
    }

    /// <summary>Source d'intentions : échantillonnée une fois par tick de simulation.</summary>
    public interface IIntentSource
    {
        FighterIntent Sample(in FighterView self, in FighterView opponent, float dt);
    }
}
