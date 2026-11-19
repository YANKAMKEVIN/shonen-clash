namespace ShonenClash.Core.Ux
{
    /// <summary>Action destructrice proposée dans la pause.</summary>
    public enum QuitAction
    {
        /// <summary>Rejouer le combat depuis le début.</summary>
        Restart,
        /// <summary>Abandonner le combat et revenir au menu.</summary>
        Menu,
    }

    /// <summary>Texte d'une confirmation : titre, corps (une ou deux lignes) et libellé du bouton qui confirme.</summary>
    public readonly struct ConfirmText
    {
        public readonly string Title;
        public readonly string Body;
        public readonly string ConfirmLabel;
        public ConfirmText(string title, string body, string confirmLabel) { Title = title; Body = body; ConfirmLabel = confirmLabel; }
    }

    /// <summary>
    /// Confirmations de la pause (textes purs, testés hors Unity) : elles nomment ce que le joueur perd pour qu'un pouce
    /// qui glisse sur REJOUER ou MENU ne coûte pas un combat ou une série.
    /// </summary>
    public static class QuitConfirm
    {
        /// <summary>Combat simple (rapide, versus, histoire) : <paramref name="roundsWon"/> et <paramref name="roundsLost"/> sont les manches du joueur.</summary>
        public static ConfirmText ForFight(QuitAction action, int roundsWon, int roundsLost)
        {
            string score = roundsWon + roundsLost > 0 ? "\nLe score de " + roundsWon + " - " + roundsLost + " sera perdu." : string.Empty;
            return action == QuitAction.Restart
                ? new ConfirmText("RECOMMENCER LE COMBAT ?", "Le combat reprend à zéro." + score, "RECOMMENCER")
                : new ConfirmText("QUITTER LE COMBAT ?", "Le combat en cours sera abandonné." + score, "QUITTER");
        }

        /// <summary>Tournée Arcade abandonnée : rappelle les combats gagnés et le score qui ne seront pas enregistrés.</summary>
        public static string ArcadeBody(int fightsWon, int score)
        {
            if (fightsWon <= 0) return "La tournée sera abandonnée\net le score ne sera pas enregistré.";
            string fights = fightsWon == 1 ? "1 combat gagné" : fightsWon + " combats gagnés";
            return "La tournée sera abandonnée : " + fights + "\net " + Points(score) + " ne seront pas enregistrés.";
        }

        static string Points(int score) => score == 1 ? "1 point" : (score < 0 ? 0 : score) + " points";
    }
}
