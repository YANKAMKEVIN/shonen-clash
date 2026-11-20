using System;

namespace ShonenClash.Core.Ux
{
    /// <summary>Un côté de l'affiche : nom en capitales et couleur d'énergie du combattant.</summary>
    public readonly struct PosterSide
    {
        public readonly string Name;
        public readonly RgbColor Color;
        public PosterSide(string name, RgbColor color) { Name = name; Color = color; }
    }

    /// <summary>
    /// Affiche du combat montrée pendant le chargement (données pures, testées hors Unity) : les deux noms aux couleurs
    /// d'énergie, la taille de police qui fait tenir un nom long, et les astuces de jeu qui tournent à chaque chargement.
    /// </summary>
    public static class FightPoster
    {
        /// <summary>
        /// Côté d'un combattant : <paramref name="displayName"/> s'il est donné (histoire, PvP), sinon le nom du roster.
        /// Un identifiant inconnu donne son texte brut et la couleur de l'univers original.
        /// </summary>
        public static PosterSide Side(string characterId, string displayName)
        {
            bool known = Roster.TryGet(characterId, out CharacterData data);
            string name = !string.IsNullOrEmpty(displayName) ? displayName : known ? data.DisplayName : characterId ?? string.Empty;
            RgbColor color = known ? EnergyOf(data) : Roster.UniverseColor(Universe.Original);
            return new PosterSide(name.ToUpperInvariant(), color);
        }

        /// <summary>Couleur d'énergie d'une fiche (blanc pur = non renseignée : couleur de l'univers).</summary>
        static RgbColor EnergyOf(CharacterData data)
        {
            RgbColor c = data.EnergyColor;
            bool unset = c.R >= 0.999f && c.G >= 0.999f && c.B >= 0.999f;
            return unset ? Roster.UniverseColor(data.Universe) : c;
        }

        /// <summary>Taille de police d'un nom sur l'affiche : grande pour un nom court, réduite pour qu'un nom long tienne.</summary>
        public static int NameFontSize(string name)
        {
            int n = name != null ? name.Length : 0;
            if (n <= 7) return 120;
            if (n <= 10) return 92;
            if (n <= 14) return 70;
            return 54;
        }

        static readonly string[] TipList =
        {
            "Maintiens ATK pour un coup lourd qui renverse l'adversaire.",
            "Touché ? Appuie sur DASH pour te substituer derrière lui.",
            "GARDE juste avant le coup : garde parfaite, l'attaquant chancelle.",
            "Une garde trop sollicitée se brise : alterne garde et esquive.",
            "L'ultime se lance quand ses trois crans sont pleins.",
            "Les techniques coûtent de l'énergie : surveille la barre sous tes PV.",
            "Un combo qui dure fait monter le rang : vise le S.",
            "Temps écoulé : la manche va à celui qui garde le plus de PV.",
            "Le bouton COMMANDES de la pause rappelle tous les gestes.",
        };

        public static int TipCount => TipList.Length;

        /// <summary>Astuce numéro <paramref name="index"/>, en boucle (un compteur qui avance d'un à chaque chargement ne se répète pas).</summary>
        public static string Tip(int index)
        {
            int n = TipList.Length;
            return TipList[((index % n) + n) % n];
        }
    }
}
