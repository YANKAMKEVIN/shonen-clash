using System;
using ShonenClash.Core;

namespace ShonenClash.Game.Flow
{
    /// <summary>Mode du match. Valeurs ajoutées à la suite uniquement (Arcade, Survie, Entraînement : Game/Modes).</summary>
    public enum GameMode { Quick, Versus, Story, LocalPvpHost, LocalPvpClient, Arcade, Survival, Training }

    /// <summary>
    /// Contrat partagé entre les écrans (menu, sélection, histoire, réseau) et l'arène.
    /// Les écrans remplissent cette configuration puis chargent la scène <see cref="ArenaScene"/> ;
    /// GameBootstrap la lit pour construire le match. L'arène renseigne <see cref="LastOutcome"/>
    /// avant de revenir au menu (<see cref="MenuScene"/>). Aucun MonoBehaviour ici : état statique pur.
    /// </summary>
    public static class GameSession
    {
        public const string MenuScene = "Menu";
        public const string ArenaScene = "Arena";

        public static GameMode Mode = GameMode.Quick;
        public static bool IsConfigured;

        // Combattants (ids du roster, voir docs/tech/plan-p1-p4.md).
        public static string P1CharacterId = "kevin";
        public static string P2CharacterId = "goku";
        public static string P1DisplayName;          // null = nom du roster
        public static string P2DisplayName;
        public static string[] HeroEquippedTechniqueIds; // null = techniques par défaut du roster

        // Règles.
        public static AiLevel AiLevel = AiLevel.Normal;
        public static string ArenaId = "noyau";
        public static int RoundsToWin = 2;
        public static float RoundSeconds = 90f;
        public static float OpponentHpFactor = 1f;
        public static float OpponentDamageFactor = 1f;
        public static bool HeroHpCapped = true;

        // Histoire : nœud de combat en cours (null hors mode histoire).
        public static string StoryChapterId;
        public static string StoryNodeId;

        // Modes Arcade / Survie : PV de départ de P1 (part des PV max), appliqués par le pont du mode (Game/Modes).
        public static float P1StartHpRatio = 1f;

        // Réseau : HostSession ou ClientSession (ShonenClash.Core.Net), null hors PvP local.
        public static object NetSession;
        public static string LocalPlayerName = "Joueur";

        // Résultat du dernier match, lu par l'écran de résultat / l'histoire.
        public static MatchOutcomeSummary LastOutcome;

        // Options du joueur : source de vérité côté Unity (écrites par le menu Options au lancement et à chaque
        // changement, lues par le HUD et le contrôleur ; sauvegardées dans PlayerProfile.Options par le menu).
        /// <summary>Taille des boutons tactiles, de 0,8 à 1,3 (1 = taille de référence).</summary>
        public static float ButtonScale = 1f;
        /// <summary>Disposition pour gaucher : boutons de combat à gauche, stick à droite.</summary>
        public static bool ButtonsOnLeft;
        /// <summary>Vibration sur coup touché, garde brisée, ultime.</summary>
        public static bool Vibration = true;
        /// <summary>Afficher le compteur de fps dans le HUD.</summary>
        public static bool ShowFps;

        public static void ResetToQuick()
        {
            Mode = GameMode.Quick; IsConfigured = false;
            P1CharacterId = "kevin"; P2CharacterId = "goku"; P1DisplayName = null; P2DisplayName = null;
            HeroEquippedTechniqueIds = null; AiLevel = AiLevel.Normal; ArenaId = "noyau";
            RoundsToWin = 2; RoundSeconds = 90f; OpponentHpFactor = 1f; OpponentDamageFactor = 1f; HeroHpCapped = true;
            StoryChapterId = null; StoryNodeId = null; NetSession = null; P1StartHpRatio = 1f;
        }
    }

    /// <summary>Résumé d'un match terminé (manches comprises), rempli par l'arène.</summary>
    [Serializable]
    public struct MatchOutcomeSummary
    {
        public bool Valid;
        public bool P1Won;
        public bool Draw;
        public int P1Rounds, P2Rounds;
        public float P1HpRatioEnd;
        public int P1MaxCombo;
        public int P1ComboGrade;      // 0=D … 4=S (voir ComboRank du noyau)
        public int HitsLanded, HitsTaken;
        public float DurationSeconds;
        public bool Disconnected;     // PvP local : l'adversaire a quitté
    }
}
