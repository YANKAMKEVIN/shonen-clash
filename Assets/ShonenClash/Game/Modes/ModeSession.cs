using System;
using System.Collections.Generic;
using ShonenClash.Core;
using ShonenClash.Core.Modes;
using ShonenClash.Game.Art;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShonenClash.Game.Modes
{
    /// <summary>Résultat de fin de série (Arcade ou Survie) affiché par <see cref="ModeResultsPanel"/> au retour au menu.</summary>
    public sealed class ModeResult
    {
        public GameMode Mode;
        public string CharacterId;
        public string Title;
        public Color TitleColor = UiKit.Gold;
        /// <summary>Score principal (Arcade : points ; Survie : victoires).</summary>
        public int Score;
        public string ScoreLabel;
        public float TotalSeconds;
        public bool NewRecord;
        public string RecordLine;
        /// <summary>Une ligne par combat joué.</summary>
        public readonly List<string> Lines = new List<string>();
    }

    /// <summary>
    /// État des modes Arcade, Survie et Entraînement, statique : il survit aux rechargements de la scène Arena (un combat =
    /// un chargement) et au retour au menu. Lance les combats (remplit <see cref="GameSession"/> puis charge l'arène), enregistre
    /// les records dans le profil à la fin d'une série et demande l'écran de résultats au retour au menu.
    /// Enregistre aussi les écrans du menu (<see cref="ArcadePanel"/>, <see cref="TrainingPanel"/>, <see cref="ModeResultsPanel"/>).
    /// </summary>
    public static class ModeSession
    {
        public const string ArcadePanelId = "arcade";
        public const string TrainingPanelId = "entrainement";
        public const string ResultsPanelId = "modes_resultats";

        /// <summary>Tournée Arcade en cours (null hors Arcade).</summary>
        public static ArcadeRun Arcade { get; private set; }
        /// <summary>Série de Survie en cours (null hors Survie).</summary>
        public static SurvivalRun Survival { get; private set; }
        /// <summary>Résultat à afficher au prochain retour au menu (null sinon).</summary>
        public static ModeResult PendingResult { get; private set; }
        /// <summary>Dernier résultat affiché (pour « Rejouer »).</summary>
        public static ModeResult LastResult { get; private set; }

        // Entraînement : réglages conservés d'une séance à l'autre (et au rechargement de l'arène).
        public static string TrainingCharacterId = Roster.Kevin;
        public static string TrainingDummyId = Roster.Sora;
        public static DummyBehavior TrainingBehavior = DummyBehavior.Idle;
        public static float TrainingInterval = TrainingDummyBrain.DefaultInterval;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Arcade = null;
            Survival = null;
            PendingResult = null;
            LastResult = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterPanels()
        {
            MenuShell.RegisterPanel(ArcadePanelId, ArcadePanel.Build);
            MenuShell.RegisterPanel(TrainingPanelId, TrainingPanel.Build);
            MenuShell.RegisterPanel(ResultsPanelId, ModeResultsPanel.Build);
            MenuBootstrap.SetOnShown(ArcadePanelId, ArcadePanel.Refresh);
            MenuBootstrap.SetOnShown(TrainingPanelId, TrainingPanel.Refresh);
            MenuBootstrap.SetOnShown(ResultsPanelId, ModeResultsPanel.OnShown);
        }

        /// <summary>Arènes du jeu (les 5 thèmes).</summary>
        public static IReadOnlyList<string> ArenaIds => ArenaTheme.Ids;

        static int NewSeed() => Environment.TickCount ^ (int)(DateTime.Now.Ticks & 0x7FFFFFFF);

        // ------------------------------------------------------------------ Arcade

        /// <summary>Nouvelle tournée « Tour des mondes » avec ce personnage, puis premier combat.</summary>
        public static void StartArcade(string characterId)
        {
            Survival = null;
            Arcade = ArcadeRun.Create(characterId, ArcadeLadder.PlayableIds(), ArenaIds, NewSeed(), ArenaTheme.NoyauId);
            Debug.Log("[Modes] Tournée Arcade : " + string.Join(", ", Describe(Arcade.Fights)));
            LaunchArcadeFight();
        }

        static IEnumerable<string> Describe(IReadOnlyList<ArcadeFight> fights)
        {
            foreach (ArcadeFight f in fights) yield return f.ToString();
        }

        /// <summary>Lance (ou relance après un « continue ») le combat courant de la tournée.</summary>
        public static void LaunchArcadeFight()
        {
            ArcadeFight f = Arcade != null ? Arcade.Current : null;
            if (f == null) { ReturnToMenu(); return; }
            Configure(GameMode.Arcade, Arcade.CharacterId, f.OpponentId, f.ArenaId, f.Level, ArcadeRun.RoundSeconds, Arcade.StartHpRatio, 1f, 1f);
            LoadArena();
        }

        /// <summary>Fin de tournée (terminée, perdue ou abandonnée) : record, écran de résultats, retour au menu.</summary>
        public static void FinishArcade()
        {
            ArcadeRun run = Arcade;
            if (run == null) { ReturnToMenu(); return; }
            // Continue refusé : la tournée est perdue et le score compte. En cours de tournée : abandon (sans record).
            if (run.State == ArcadeRunState.AwaitingContinue) run.DeclineContinue();
            else run.Abandon();   // sans effet si la tournée est déjà terminée ou perdue
            var r = new ModeResult
            {
                Mode = GameMode.Arcade,
                CharacterId = run.CharacterId,
                Score = run.TotalScore,
                ScoreLabel = "SCORE",
                TotalSeconds = run.TotalSeconds,
            };
            switch (run.State)
            {
                case ArcadeRunState.Cleared: r.Title = "TOUR DES MONDES TERMINÉ !"; r.TitleColor = UiKit.Gold; break;
                case ArcadeRunState.GameOver: r.Title = "FIN DE LA TOURNÉE"; r.TitleColor = UiKit.Danger; break;
                default: r.Title = "TOURNÉE ABANDONNÉE"; r.TitleColor = UiKit.TextDim; break;
            }
            int previous = MenuBootstrap.Profile.Modes.ArcadeBestFor(run.CharacterId);
            if (run.CountsForRecord)
            {
                r.NewRecord = MenuBootstrap.Profile.Modes.SubmitArcadeScore(run.CharacterId, run.TotalScore, run.State == ArcadeRunState.Cleared);
                MenuBootstrap.SaveProfile();
            }
            int best = MenuBootstrap.Profile.Modes.ArcadeBestFor(run.CharacterId);
            r.RecordLine = r.NewRecord
                ? "NOUVEAU RECORD !" + (previous > 0 ? "  (ancien : " + previous + ")" : string.Empty)
                : run.CountsForRecord ? "Record : " + best : "Score non enregistré (abandon)  -  record : " + best;
            foreach (ArcadeFightResult fr in run.Results)
            {
                string who = Name(fr.Fight.OpponentId);
                r.Lines.Add((fr.Fight.Index + 1) + ". " + who + "  -  " + (fr.Won ? "victoire  +" + fr.Score.Total : "défaite")
                            + "  (" + FormatTime(fr.Seconds) + ")");
            }
            Arcade = null;
            EndWithResult(r);
        }

        // ------------------------------------------------------------------ Survie

        public static void StartSurvival(string characterId)
        {
            Arcade = null;
            Survival = new SurvivalRun(characterId, ArcadeLadder.PlayableIds(), ArenaIds, NewSeed());
            LaunchSurvivalFight();
        }

        public static void LaunchSurvivalFight()
        {
            if (Survival == null || Survival.IsOver) { ReturnToMenu(); return; }
            SurvivalFight f = Survival.Current;
            Configure(GameMode.Survival, Survival.CharacterId, f.OpponentId, f.ArenaId, f.Level, SurvivalRun.RoundSeconds, Survival.HpRatio,
                f.HpFactor, f.DamageFactor);
            LoadArena();
        }

        public static void FinishSurvival()
        {
            SurvivalRun run = Survival;
            if (run == null) { ReturnToMenu(); return; }
            run.Stop();
            var r = new ModeResult
            {
                Mode = GameMode.Survival,
                CharacterId = run.CharacterId,
                Score = run.Wins,
                ScoreLabel = run.Wins > 1 ? "VICTOIRES" : "VICTOIRE",
                TotalSeconds = run.TotalSeconds,
                Title = run.EndedByDefeat ? "FIN DE LA SURVIE" : "SURVIE ARRÊTÉE",
                TitleColor = run.EndedByDefeat ? UiKit.Danger : UiKit.Cyan,
            };
            var modes = MenuBootstrap.Profile.Modes;
            r.NewRecord = modes.SubmitSurvival(run.CharacterId, run.Wins, run.DamageScore);
            MenuBootstrap.SaveProfile();
            r.RecordLine = (r.NewRecord ? "NOUVEAU RECORD !  " : "Record : ")
                           + modes.SurvivalBestWins + " victoire(s), " + modes.SurvivalBestDamage + " dégâts"
                           + (modes.SurvivalBestCharacter != null ? " avec " + Name(modes.SurvivalBestCharacter) : string.Empty);
            r.Lines.Add("Dégâts infligés : " + run.DamageScore);
            int reached = run.EndedByDefeat ? run.Wins + 1 : run.Wins;
            r.Lines.Add("Adversaires affrontés : " + reached);
            if (run.EndedByDefeat) r.Lines.Add("Vaincu par " + Name(run.Current.OpponentId) + " (IA " + AiLabel(run.Current.Level) + ")");
            Survival = null;
            EndWithResult(r);
        }

        // ------------------------------------------------------------------ Entraînement

        public static void StartTraining(string characterId, string dummyId)
        {
            Arcade = null;
            Survival = null;
            TrainingCharacterId = characterId;
            TrainingDummyId = dummyId;
            // Pas de chrono : manche « infinie » (le HUD masque le chrono, le pont garde les deux combattants en vie).
            Configure(GameMode.Training, characterId, dummyId, ArenaTheme.NoyauId, AiLevel.Normal, 99999f, 1f, 1f, 1f);
            LoadArena();
        }

        // ------------------------------------------------------------------ commun

        static void Configure(GameMode mode, string p1, string p2, string arena, AiLevel level, float seconds, float startHp, float hpFactor, float damageFactor)
        {
            GameSession.ResetToQuick();
            GameSession.Mode = mode;
            GameSession.P1CharacterId = p1;
            GameSession.P2CharacterId = p2;
            GameSession.ArenaId = arena;
            GameSession.AiLevel = level;
            GameSession.RoundsToWin = 1;
            GameSession.RoundSeconds = seconds;
            GameSession.OpponentHpFactor = hpFactor;
            GameSession.OpponentDamageFactor = damageFactor;
            GameSession.P1StartHpRatio = Mathf.Clamp(startHp, 0.05f, 1f);
            GameSession.LastOutcome = default;
            GameSession.IsConfigured = true;
        }

        static void LoadArena()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(GameSession.ArenaScene);
        }

        static void EndWithResult(ModeResult r)
        {
            PendingResult = r;
            LastResult = r;
            ReturnToMenu();
        }

        /// <summary>Retour au menu sans écran « Dernier combat » (l'écran de résultats du mode s'affiche s'il y en a un).</summary>
        public static void ReturnToMenu()
        {
            Time.timeScale = 1f;
            GameSession.LastOutcome = default;
            GameSession.IsConfigured = false;
            SceneManager.LoadScene(GameSession.MenuScene);
        }

        /// <summary>Quitte l'entraînement ou abandonne une série depuis la pause de l'arène.</summary>
        public static void QuitCurrent()
        {
            if (GameSession.Mode == GameMode.Arcade && Arcade != null) { FinishArcade(); return; }
            if (GameSession.Mode == GameMode.Survival && Survival != null) { FinishSurvival(); return; }
            ReturnToMenu();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != GameSession.MenuScene || PendingResult == null) return;
            // MenuBootstrap a construit la coquille dans son Awake (avant cet appel) : l'accueil est affiché, on empile les résultats.
            PendingResult = null;
            MenuShell.ShowPanel(ResultsPanelId);
        }

        // ------------------------------------------------------------------ textes

        public static string Name(string characterId) =>
            Roster.TryGet(characterId, out CharacterData c) ? c.DisplayName : characterId ?? "?";

        public static string AiLabel(AiLevel level) =>
            level == AiLevel.Easy ? "Facile" : level == AiLevel.Hard ? "Difficile" : "Normal";

        public static string ArenaName(string arenaId) => ArenaTheme.ForId(arenaId).DisplayName;

        public static string FormatTime(float seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }
    }
}
