namespace ShonenClash.Core.Ux
{
    /// <summary>Ce qui demande la pause sans passer par le bouton du HUD.</summary>
    public enum PauseTrigger
    {
        /// <summary>L'application passe en arrière-plan ou perd le focus (appel, notification, bouton Accueil).</summary>
        Background,
        /// <summary>Touche Retour d'Android (Échap au clavier).</summary>
        BackKey,
    }

    /// <summary>Réponse à donner à un <see cref="PauseTrigger"/>.</summary>
    public enum PauseAction
    {
        None,
        /// <summary>Ouvrir la pause (comme un appui sur le bouton du HUD).</summary>
        Open,
        /// <summary>Fermer la pause et reprendre le combat.</summary>
        Resume,
        /// <summary>Fermer la fenêtre de confirmation ouverte par-dessus la pause.</summary>
        CloseModal,
    }

    /// <summary>
    /// Règles de la pause automatique (calcul pur, testé hors Unity). Un combat en réseau ne se met jamais en pause
    /// (l'adversaire continue), pas plus qu'un combat sans joueur aux commandes (autotest, endurance) ou déjà terminé.
    /// </summary>
    public static class PauseRules
    {
        public static PauseAction Decide(PauseTrigger trigger, bool networked, bool humanControlled, bool finished, bool paused, bool modalOpen)
        {
            if (networked || !humanControlled || finished) return PauseAction.None;
            if (trigger == PauseTrigger.Background) return paused ? PauseAction.None : PauseAction.Open;
            if (modalOpen) return PauseAction.CloseModal;
            return paused ? PauseAction.Resume : PauseAction.Open;
        }
    }
}
