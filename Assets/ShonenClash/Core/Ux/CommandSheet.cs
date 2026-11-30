using System;

namespace ShonenClash.Core.Ux
{
    /// <summary>Une ligne de l'aide-mémoire : le geste (« ATK maintenu ») et ce qu'il fait.</summary>
    public readonly struct CommandEntry
    {
        public readonly string Input;
        public readonly string Effect;
        public CommandEntry(string input, string effect) { Input = input; Effect = effect; }
    }

    /// <summary>
    /// Aide-mémoire des commandes affiché dans la pause (textes purs, testés hors Unity) : les gestes que seul le tutoriel
    /// du prologue expliquait (coup lourd, substitution, garde parfaite), la charge de ki et les techniques équipées avec
    /// leur coût.
    /// </summary>
    public static class CommandSheet
    {
        /// <summary>Longueur maximale d'un geste et d'un effet (la mise en page du HUD compte dessus).</summary>
        public const int MaxInputLength = 26, MaxEffectLength = 52;

        /// <summary>
        /// Libellé du bouton dédié à la charge de ki (décision de Kevin : un bouton à part, pas GARDE + stick bas). Même
        /// texte dans l'aide-mémoire, l'historique d'entrées de l'entraînement et, côté Unity, sur le bouton tactile.
        /// </summary>
        public const string ChargeButton = "KI";

        /// <summary>Gestes communs à tous les combattants ; <paramref name="substituteCost"/> = coût en énergie de la substitution.</summary>
        public static CommandEntry[] Gestures(float substituteCost)
        {
            return new[]
            {
                new CommandEntry("ATK", "Combo de coups légers, en rythme"),
                new CommandEntry("ATK maintenu", "Coup lourd : renverse et entame la garde"),
                new CommandEntry("DASH", "Propulsion rapide pour esquiver"),
                new CommandEntry("DASH quand tu es touché", "Substitution derrière l'adversaire (" + Round(substituteCost) + " d'énergie)"),
                new CommandEntry("GARDE maintenue", "Bloque les coups tant que la jauge tient"),
                new CommandEntry("GARDE juste avant le coup", "Garde parfaite : l'attaquant chancelle"),
                new CommandEntry("ULTI", "Ultime, quand les 3 crans sont pleins"),
                new CommandEntry(ChargeButton + " maintenu", "Charge l'énergie, immobile et vulnérable"),
            };
        }

        /// <summary>Ligne d'un emplacement de technique (0 à 2) : nom, type et coût réel pour ce combattant.</summary>
        public static CommandEntry Technique(int slot, TechniqueDef def, float cost)
        {
            string input = "T" + (slot + 1);
            if (def == null) return new CommandEntry(input, "Emplacement vide");
            string name = string.IsNullOrEmpty(def.DisplayName) ? def.Id : def.DisplayName;
            return new CommandEntry(input, name + "  ·  " + KindLabel(def.Kind) + "  ·  " + Round(cost) + " d'énergie");
        }

        public static string KindLabel(TechniqueKind kind)
        {
            switch (kind)
            {
                case TechniqueKind.Projectile: return "projectile";
                case TechniqueKind.Zone: return "zone";
                case TechniqueKind.Rush: return "ruée";
                default: return "technique";
            }
        }

        static int Round(float v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
    }
}
