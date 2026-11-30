namespace ShonenClash.Core
{
    /// <summary>
    /// Ce qu'un pilote (joueur tactile, IA, réseau) veut faire pendant un tick.
    /// Le combattant ne sait pas qui le pilote.
    /// Conventions : les champs « Pressed » sont des fronts montants (vrais pendant un seul tick par appui),
    /// les champs « Held » reflètent l'état maintenu du bouton à ce tick.
    /// </summary>
    public struct FighterIntent
    {
        /// <summary>Déplacement en espace « lock » : X = latéral (droite positive), Y = vers la cible (positif).</summary>
        public float MoveX;
        public float MoveY;
        /// <summary>Appui d'attaque (front montant) pendant ce tick : lance ou enchaîne la chaîne légère.</summary>
        public bool AttackPressed;
        /// <summary>
        /// Bouton d'attaque maintenu pendant ce tick. Le coup lourd est détecté DANS LE MODÈLE : quand le bouton
        /// reste maintenu au moins <see cref="FighterStats.HeavyHoldSeconds"/> (0,25 s), le modèle déclenche le coup
        /// lourd (après le coup léger parti à l'appui, comme fin de chaîne). La source n'a qu'à recopier l'état du bouton.
        /// </summary>
        public bool AttackHeld;
        /// <summary>Appui de dash (front montant) pendant ce tick. Au sol après une projection : remontée rapide.</summary>
        public bool DashPressed;
        /// <summary>Garde maintenue pendant ce tick. Le front montant (début du maintien) ouvre la fenêtre de garde parfaite.</summary>
        public bool GuardHeld;
        /// <summary>Appui des techniques des emplacements 1, 2, 3 (front montant).</summary>
        public bool Technique1Pressed;
        public bool Technique2Pressed;
        public bool Technique3Pressed;
        /// <summary>Appui d'ultime (front montant) ; ignoré si la jauge n'est pas pleine.</summary>
        public bool UltimatePressed;
        /// <summary>Appui de substitution (front montant) ; n'agit que pendant un hitstun, avec assez d'énergie.</summary>
        public bool SubstitutePressed;
        /// <summary>
        /// Charge de ki volontaire maintenue (GDD 3.4) : depuis le neutre, le combattant prend la pose, immobile et
        /// vulnérable, et remplit son énergie. Geste (décision de Kevin) : un bouton dédié, maintenu
        /// (<see cref="Ux.CommandSheet.ChargeButton"/>) ; GARDE + stick vers le bas reste une garde qui se déplace.
        /// </summary>
        public bool ChargeHeld;

        public static FighterIntent None => default;

        public float MoveMagnitude
        {
            get
            {
                float m = (float)System.Math.Sqrt(MoveX * MoveX + MoveY * MoveY);
                return m > 1f ? 1f : m;
            }
        }

        /// <summary>Front montant de la technique de l'emplacement <paramref name="slot"/> (0 à 2).</summary>
        public bool TechniquePressed(int slot) =>
            slot == 0 ? Technique1Pressed : slot == 1 ? Technique2Pressed : slot == 2 && Technique3Pressed;

        /// <summary>Renvoie une copie avec l'appui de technique de l'emplacement <paramref name="slot"/> positionné.</summary>
        public FighterIntent WithTechnique(int slot)
        {
            FighterIntent copy = this;
            if (slot == 0) copy.Technique1Pressed = true;
            else if (slot == 1) copy.Technique2Pressed = true;
            else if (slot == 2) copy.Technique3Pressed = true;
            return copy;
        }
    }

    /// <summary>Source d'intentions : échantillonnée une fois par tick de simulation.</summary>
    public interface IIntentSource
    {
        FighterIntent Sample(in FighterView self, in FighterView opponent, float dt);
    }
}
