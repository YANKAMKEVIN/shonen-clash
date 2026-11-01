using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Actions visuelles d'un combattant. Indépendantes des états du noyau : <see cref="MannequinActionMapper"/> fait la traduction.
    /// </summary>
    public enum MannequinAction
    {
        /// <summary>Neutre : l'animateur choisit lui-même idle / marche / course / strafe d'après la vitesse locale.</summary>
        Idle = 0,
        /// <summary>Forçage de la marche (en pratique, laisser <see cref="Idle"/> et renseigner la vitesse).</summary>
        Walk,
        /// <summary>Forçage de la course.</summary>
        Run,
        Dash,
        Guard,
        GuardBroken,
        Light1,
        Light2,
        Light3,
        Heavy,
        Hit,
        /// <summary>Projection au sol (knockdown) : chute puis allongé.</summary>
        Knockdown,
        GetUp,
        TechProjectile,
        TechZone,
        TechRush,
        UltimateCharge,
        UltimateRelease,
        KO,
        /// <summary>Victoire : deux variantes (poing levé / bras croisés), voir <see cref="AnimatorInput.Variant"/>.</summary>
        Victory,
        /// <summary>
        /// Pose d'entrée en scène, choisie par l'archétype du look (<see cref="MannequinLook.Archetype"/>) : Rapide = garde basse mobile,
        /// Lourd = bras croisés, Zoneur = main tendue, Technique = sceau des mains, Polyvalent = poing dans la paume. Pas d'état noyau : le contrôleur la force.
        /// </summary>
        Intro,
        /// <summary>Provocation (facultative) : appel de la main, menton levé, sourire en coin.</summary>
        Taunt,
    }

    /// <summary>
    /// Entrée de l'animateur, remplie chaque frame par le contrôleur. Struct pur : aucune allocation, copiable.
    /// </summary>
    public struct AnimatorInput
    {
        /// <summary>Action courante.</summary>
        public MannequinAction Action;
        /// <summary>
        /// Progression normalisée 0–1 de l'action (coups : startup → recovery, voir <see cref="MannequinActionMapper.AttackProgress"/>).
        /// Valeur négative = inconnue : l'animateur utilise alors sa propre horloge (réaction au coup, relevée, victoire...).
        /// </summary>
        public float ActionProgress;
        /// <summary>Index du coup dans le combo (0, 1, 2...), -1 hors attaque.</summary>
        public int ComboIndex;
        /// <summary>Vitesse locale vers l'avant du personnage (m/s, négative = recul).</summary>
        public float LocalForward;
        /// <summary>Vitesse locale vers la droite du personnage (m/s, négative = vers la gauche).</summary>
        public float LocalRight;
        /// <summary>Faux si le personnage n'a plus les pieds au sol (réservé ; replie les jambes).</summary>
        public bool Grounded;
        /// <summary>Vrai si la garde est levée (affiche la réaction « coup bloqué » plutôt que la grimace).</summary>
        public bool Blocking;
        /// <summary>Impulsion de coup reçu, 0–1, à mettre &gt; 0 pendant UNE frame quand un coup touche (déclenche secousse + flash).</summary>
        public float HitImpulse;
        /// <summary>Le coup reçu a été bloqué (flash cyan, secousse réduite).</summary>
        public bool HitWasBlocked;
        /// <summary>
        /// Variante de l'action, 0 = automatique (d'après le look). Victoire : 1 = poing levé, 2 = bras croisés.
        /// Intro : 1 + <see cref="ShonenClash.Core.Archetype"/> force l'archétype (1 Polyvalent, 2 Rapide, 3 Lourd, 4 Zoneur, 5 Technique).
        /// </summary>
        public int Variant;

        /// <summary>Entrée neutre : debout, immobile, au sol, progression inconnue.</summary>
        public static AnimatorInput Neutral => new AnimatorInput
        {
            Action = MannequinAction.Idle,
            ActionProgress = -1f,
            ComboIndex = -1,
            Grounded = true,
        };

        /// <summary>Projette une vitesse monde (plan XZ) sur les axes avant/droite de <paramref name="body"/>.</summary>
        public void SetWorldVelocity(Vector3 worldVelocity, Transform body)
        {
            LocalForward = Vector3.Dot(worldVelocity, body.forward);
            LocalRight = Vector3.Dot(worldVelocity, body.right);
        }
    }

    /// <summary>
    /// Contrat entre le gameplay et le visuel. Une seule méthode : un vrai rig (Mixamo + Animator) l'implémentera plus tard
    /// sans que le gameplay change. Appelée chaque frame (Update) avec le delta temps réel.
    /// </summary>
    public interface IFighterAnimator
    {
        void Apply(in AnimatorInput input, float dt);
    }
}
