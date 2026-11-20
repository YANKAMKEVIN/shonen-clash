namespace ShonenClash.Core.Ux
{
    /// <summary>
    /// Disposition des contrôles tactiles (calculs purs, testés hors Unity). Droitier (défaut) : stick dans la zone gauche,
    /// grappe de boutons ancrée au coin bas droit. Gaucher (« boutons à gauche ») : l'image miroir, pour que le pouce le plus
    /// précis soit sur les attaques. Les positions des boutons sont des décalages depuis leur coin d'écran.
    /// </summary>
    public static class TouchLayout
    {
        /// <summary>Part de la largeur et de la hauteur de l'écran occupée par la zone du stick.</summary>
        public const float StickZoneWidth = 0.42f, StickZoneHeight = 0.78f;

        /// <summary>Ancre horizontale du coin de la grappe de boutons (1 = bord droit, 0 = bord gauche).</summary>
        public static float ButtonAnchorX(bool buttonsOnLeft) => buttonsOnLeft ? 0f : 1f;

        /// <summary>Décalage horizontal d'un bouton depuis son coin : la disposition de référence (droitier) est négative vers l'intérieur.</summary>
        public static float ButtonX(float referenceX, bool buttonsOnLeft) => buttonsOnLeft ? -referenceX : referenceX;

        /// <summary>Bord gauche de la zone du stick (part de la largeur).</summary>
        public static float StickZoneMinX(bool buttonsOnLeft) => buttonsOnLeft ? 1f - StickZoneWidth : 0f;

        /// <summary>Bord droit de la zone du stick (part de la largeur).</summary>
        public static float StickZoneMaxX(bool buttonsOnLeft) => buttonsOnLeft ? 1f : StickZoneWidth;

        /// <summary>Ancre horizontale de la base du stick dans sa zone (elle repose près du bord extérieur de l'écran).</summary>
        public static float StickAnchorX(bool buttonsOnLeft) => buttonsOnLeft ? 1f : 0f;

        /// <summary>Position de repos horizontale de la base du stick depuis son ancre.</summary>
        public static float StickRestX(float referenceX, bool buttonsOnLeft) => buttonsOnLeft ? -referenceX : referenceX;
    }
}
