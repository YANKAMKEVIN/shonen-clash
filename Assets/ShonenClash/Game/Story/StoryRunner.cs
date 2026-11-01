using System;
using System.Collections;
using ShonenClash.Core;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Story;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShonenClash.Game.Story
{
    /// <summary>
    /// Directeur du mode histoire (objet <c>DontDestroyOnLoad</c> créé à la demande par <see cref="Ensure"/>).
    /// Tient le profil et la <see cref="StorySession"/>, joue le nœud courant et enchaîne :
    /// <list type="bullet">
    /// <item>Dialogue → <see cref="DialogueBox"/> puis nœud suivant ;</item>
    /// <item>Récompense → XP, compétence, technique, écran de récompense ;</item>
    /// <item>Combat / tutoriel → remplit <see cref="GameSession"/> (mode Story) et charge l'arène ;</item>
    /// <item>retour au menu (scène rechargée) → lit <see cref="GameSession.LastOutcome"/> : victoire = XP, écran de
    /// résultat, nœud suivant ; défaite = « Réessayer » / « Quitter » ; tutoriel réussi = nœud suivant ;</item>
    /// <item>Fin de chapitre → chapitre suivant (plafond de niveau libéré), écran de fin.</item>
    /// </list>
    /// Sauvegarde après chaque nœud via <see cref="ProfileRepository"/> sur le <see cref="ISaveStore"/> donné par
    /// <see cref="SaveStoreFactory"/>. Les écrans s'affichent dans une surimpression propre au directeur (ordre 100).
    /// </summary>
    public sealed class StoryRunner : MonoBehaviour
    {
        /// <summary>
        /// Vrai (défaut) : l'histoire lit et écrit le profil du menu (<see cref="MenuBootstrap.Profile"/>,
        /// <see cref="MenuBootstrap.SaveProfile"/>). Une seule instance : ni les options ni l'avancement ne s'écrasent
        /// l'un l'autre. Faux : profil propre au directeur, sur <see cref="SaveStoreFactory"/> (tests, outils).
        /// </summary>
        public static bool UseMenuProfile = true;

        /// <summary>Stockage du profil propre au directeur (seulement si <see cref="UseMenuProfile"/> est faux).</summary>
        public static Func<ISaveStore> SaveStoreFactory = () => new InMemorySaveStore();

        /// <summary>
        /// Stockage imposé (autotest d'histoire) : prioritaire sur <see cref="SaveStoreFactory"/>, que le menu remplace
        /// à chaque chargement. Avec <see cref="UseMenuProfile"/> = faux, la vraie sauvegarde n'est jamais touchée.
        /// </summary>
        public static ISaveStore StoreOverride;

        public const int OverlaySortingOrder = 100;

        static StoryRunner _instance;

        /// <summary>Le directeur s'il existe déjà (sinon null) ; voir <see cref="Ensure"/>.</summary>
        public static StoryRunner Instance => _instance;

        ProfileRepository _repository;
        PlayerProfile _ownProfile;
        StorySession _session;
        RectTransform _overlay;
        Canvas _overlayCanvas;

        /// <summary>Profil, session ou progression modifiés : les écrans se rafraîchissent.</summary>
        public event Action Changed;

        /// <summary>Profil courant : celui du menu (rechargé à chaque retour au menu), ou le profil propre.</summary>
        public PlayerProfile Profile
        {
            get
            {
                if (UseMenuProfile) return MenuBootstrap.Profile;
                if (_ownProfile == null) LoadProfile();
                return _ownProfile;
            }
        }

        /// <summary>Session d'histoire sur le profil courant (recréée si le profil a été remplacé).</summary>
        public StorySession Session
        {
            get
            {
                PlayerProfile p = Profile;
                if (_session == null || _session.Profile != p) _session = new StorySession(p);
                return _session;
            }
        }
        /// <summary>Dépôt du profil propre (null tant qu'il n'est pas chargé ou si le profil du menu est utilisé).</summary>
        public ProfileRepository OwnRepository => _repository;

        /// <summary>Racine de la surimpression (écrans du directeur), null avant le premier écran.</summary>
        public RectTransform OverlayRoot => _overlay;

        /// <summary>
        /// Clique (par code) sur le premier bouton actif de la surimpression dont le nom figure dans la liste
        /// (autotest). Renvoie le nom du bouton cliqué, ou null.
        /// </summary>
        public string ClickOverlayButton(params string[] names)
        {
            if (_overlay == null) return null;
            foreach (string name in names)
                foreach (UnityEngine.UI.Button b in _overlay.GetComponentsInChildren<UnityEngine.UI.Button>(false))
                    if (b.name == name && b.interactable)
                    {
                        b.onClick.Invoke();
                        return name;
                    }
            return null;
        }

        /// <summary>Un écran du directeur (dialogue, récompense, résultat) est affiché.</summary>
        public bool IsShowingOverlay
        {
            get
            {
                if (_overlay == null) return false;
                // Les écrans fermés sont désactivés avant leur destruction (différée à la fin de la frame).
                for (int i = 0; i < _overlay.childCount; i++)
                    if (_overlay.GetChild(i).gameObject.activeSelf) return true;
                return false;
            }
        }

        /// <summary>Crée le directeur au besoin (profil chargé depuis la sauvegarde) et le renvoie.</summary>
        public static StoryRunner Ensure()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("StoryRunner");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<StoryRunner>();
            return _instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            AudioDirector.Warmup();
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void LoadProfile()
        {
            ISaveStore store = StoreOverride;
            if (store == null)
                try { store = SaveStoreFactory?.Invoke(); }
            catch (Exception e) { Debug.LogWarning("[Histoire] Stockage indisponible, sauvegarde en mémoire : " + e.Message); }
            _repository = new ProfileRepository(store ?? new InMemorySaveStore());
            ProfileLoadResult loaded = _repository.Load();
            _ownProfile = loaded.Profile;
            if (loaded.Status == ProfileLoadStatus.RecoveredFromCorruption)
                Debug.LogWarning("[Histoire] Sauvegarde illisible, copie dans " + loaded.BackupKey + " ; nouveau profil.");
        }

        /// <summary>Sauvegarde le profil (après chaque nœud, chaque achat de compétence, chaque équipement).</summary>
        public void Save()
        {
            try
            {
                if (UseMenuProfile) MenuBootstrap.SaveProfile();
                else if (_repository != null) _repository.Save(_ownProfile);
            }
            catch (Exception e) { Debug.LogError("[Histoire] Échec de la sauvegarde : " + e.Message); }
        }

        /// <summary>Sauvegarde et prévient les écrans (après une modification faite hors du directeur).</summary>
        public void SaveAndNotify()
        {
            Save();
            Changed?.Invoke();
        }

        /// <summary>Recommence l'histoire depuis zéro (profil neuf sauvegardé).</summary>
        public void ResetProgress()
        {
            if (UseMenuProfile) MenuBootstrap.ResetProfile();
            else
            {
                if (_repository == null) LoadProfile();
                _ownProfile = _repository.Reset();
            }
            _session = null;
            Changed?.Invoke();
        }

        // ---------- Déroulement ----------

        /// <summary>Joue le nœud courant (bouton « Continuer »). Sans effet si un écran est déjà affiché.</summary>
        public void Continue()
        {
            if (IsShowingOverlay) return;
            Replay = null;
            StoryNode node = Session.CurrentNode;
            if (node == null)
            {
                Changed?.Invoke();
                return;
            }

            // Entrée dans un chapitre : carte-titre de 2 s, puis le premier nœud.
            Chapter chapter = Session.CurrentChapter;
            if (Session.CurrentNodeIndex == 0 && chapter != null && _titleShownFor != chapter.Id)
            {
                _titleShownFor = chapter.Id;
                StoryScreens.ShowChapterTitle(Overlay(), chapter, Continue);
                return;
            }

            switch (node.Kind)
            {
                case StoryNodeKind.Dialogue:
                    DialogueBox.Show(Overlay(), ((DialogueNode)node).Lines, OnDialogueFinished);
                    break;
                case StoryNodeKind.Reward:
                    string rewardChapter = Session.CurrentChapterId;
                    RewardOutcome reward = Session.ClaimReward();
                    SaveAndNotify();
                    RaiseNodeCompleted(rewardChapter, node);
                    if (reward.LevelUp.LeveledUp) AudioDirector.Sfx(SfxId.LevelUp, 1f, 0f);
                    StoryScreens.ShowReward(Overlay(), reward, Continue);
                    break;
                case StoryNodeKind.Battle:
                case StoryNodeKind.Tutorial:
                    LaunchBattle();
                    break;
                case StoryNodeKind.ChapterEnd:
                    string endChapter = Session.CurrentChapterId;
                    ChapterEndOutcome end = Session.CompleteChapter();
                    SaveAndNotify();
                    RaiseNodeCompleted(endChapter, node);
                    if (end.StoryFinished)
                        StoryScreens.ShowStoryEnd(Overlay(), end, Profile, () =>
                        {
                            Changed?.Invoke();
                            MenuShell.ShowPanel(MenuShell.Home);
                        });
                    else
                        StoryScreens.ShowChapterEnd(Overlay(), end, Continue, () => Changed?.Invoke());
                    break;
            }
        }

        string _titleShownFor;

        // ---------- Rejouer un chapitre ----------

        /// <summary>Rejeu en cours (combats d'un chapitre terminé, sans XP), null sinon. Voir <see cref="StoryReplay"/>.</summary>
        public StoryReplay Replay { get; private set; }

        /// <summary>Un chapitre peut être rejoué une fois terminé (et s'il contient des combats).</summary>
        public bool CanReplay(string chapterId)
        {
            Chapter c = StoryCatalog.GetChapter(chapterId);
            return c != null && Session.GetStatus(c).State == ChapterState.Completed && StoryCatalog.CountBattles(chapterId) > 0;
        }

        /// <summary>Lance le rejeu d'un chapitre terminé : premier combat tout de suite.</summary>
        public void StartReplay(string chapterId)
        {
            if (IsShowingOverlay || !CanReplay(chapterId)) return;
            Replay = StoryReplay.For(chapterId);
            if (Replay != null) LaunchReplayBattle();
        }

        void LaunchReplayBattle()
        {
            StoryBattleSetup setup = Replay?.Prepare(Profile);
            if (setup == null)
            {
                Replay = null;
                Changed?.Invoke();
                return;
            }
            ApplyToGameSession(setup);
            AudioDirector.Sfx(SfxId.UiConfirm, 1f, 0f);
            HideOverlay();
            SceneManager.LoadScene(GameSession.ArenaScene);
        }

        void HandleReplayOutcome(MatchOutcomeSummary outcome)
        {
            StoryReplay replay = Replay;
            bool won = outcome.P1Won && !outcome.Draw && !outcome.Disconnected;
            string opponent = replay.Current.OpponentName;
            int total = replay.Battles.Count;
            if (won) replay.Advance();
            int done = won ? replay.Index : replay.Index + 1;
            bool finished = replay.Finished;
            Action quit = () => { Replay = null; Changed?.Invoke(); };
            StoryScreens.ShowReplayResult(Overlay(), won, opponent, done, total, finished,
                onNext: LaunchReplayBattle, onRetry: LaunchReplayBattle, onQuit: quit);
        }

        void OnDialogueFinished()
        {
            string chapter = Session.CurrentChapterId;
            StoryNode node = Session.CurrentNode;
            if (Session.CompleteDialogue())
            {
                SaveAndNotify();
                RaiseNodeCompleted(chapter, node);
            }
            Continue();
        }

        /// <summary>
        /// Un nœud vient d'être validé et sauvegardé (dialogue lu, récompense prise, tutoriel réussi, combat gagné,
        /// fin de chapitre) : chapitre du nœud, nœud. Sert à l'autotest d'histoire.
        /// </summary>
        public event Action<string, StoryNode> NodeCompleted;

        void RaiseNodeCompleted(string chapterId, StoryNode node)
        {
            try { NodeCompleted?.Invoke(chapterId, node); }
            catch (Exception e) { Debug.LogException(e); }
        }

        void LaunchBattle()
        {
            StoryBattleSetup setup = Session.PrepareBattle();
            if (setup == null) return;
            ApplyToGameSession(setup);
            Save();
            AudioDirector.Sfx(SfxId.UiConfirm, 1f, 0f);
            HideOverlay();
            SceneManager.LoadScene(GameSession.ArenaScene);
        }

        /// <summary>Recopie une configuration de combat d'histoire dans le contrat <see cref="GameSession"/>.</summary>
        public static void ApplyToGameSession(StoryBattleSetup s)
        {
            GameSession.ResetToQuick();
            GameSession.Mode = GameMode.Story;
            GameSession.IsConfigured = true;
            GameSession.P1CharacterId = s.HeroId;
            GameSession.P2CharacterId = s.OpponentId;
            GameSession.P1DisplayName = null;
            GameSession.P2DisplayName = s.OpponentName;
            GameSession.HeroEquippedTechniqueIds = (string[])s.HeroTechniqueIds.Clone();
            GameSession.AiLevel = s.AiLevel;
            GameSession.ArenaId = s.ArenaId;
            GameSession.RoundsToWin = s.RoundsToWin;
            GameSession.RoundSeconds = s.RoundSeconds;
            // Difficulté choisie dans les options (Facile ×0,8 PV / ×0,7 dégâts, Difficile ×1,15 / ×1,2).
            float hpFactor = s.OpponentHpFactor, damageFactor = s.OpponentDamageFactor;
            ShonenClash.Core.Modes.StoryDifficultyRules.Apply(CurrentDifficulty(), ref hpFactor, ref damageFactor);
            GameSession.OpponentHpFactor = hpFactor;
            GameSession.OpponentDamageFactor = damageFactor;
            GameSession.HeroHpCapped = s.HeroHpCapped;
            GameSession.StoryChapterId = s.ChapterId;
            GameSession.StoryNodeId = s.NodeId;
            GameSession.LastOutcome = default;
        }

        /// <summary>Difficulté d'histoire du profil courant (Normal si aucun profil n'est disponible).</summary>
        static StoryDifficulty CurrentDifficulty()
        {
            PlayerProfile p = _instance != null ? _instance.Profile : UseMenuProfile ? MenuBootstrap.Profile : null;
            return p != null ? p.Options.StoryDifficulty : StoryDifficulty.Normal;
        }

        // ---------- Retour de l'arène ----------

        /// <summary>Vrai quand l'arène vient de rendre le résultat d'un combat d'histoire pas encore traité.</summary>
        public static bool HasPendingOutcome =>
            GameSession.Mode == GameMode.Story && GameSession.LastOutcome.Valid && !string.IsNullOrEmpty(GameSession.StoryNodeId);

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != GameSession.MenuScene || !HasPendingOutcome) return;
            StoryRunner runner = Ensure();
            runner.StartCoroutine(runner.HandleReturn());
        }

        IEnumerator HandleReturn()
        {
            // Laisser la coquille du menu se construire (Awake/Start de la scène) avant d'ouvrir l'écran d'histoire.
            yield return null;
            // MenuBootstrap.CurrentPanel est statique et survit au rechargement de la scène : s'il vaut déjà « histoire »,
            // ShowPanel(Story) ne fait rien et l'écran n'est jamais construit dans la nouvelle scène. On passe alors
            // par l'accueil (pile de retour correcte) pour forcer l'affichage.
            if (!StoryPanel.IsShown) MenuShell.ShowPanel(MenuShell.Home);
            MenuShell.ShowPanel(MenuShell.Story);
            ProcessPendingOutcome();
        }

        /// <summary>Traite <see cref="GameSession.LastOutcome"/> s'il concerne le nœud courant (une seule fois).</summary>
        public void ProcessPendingOutcome()
        {
            if (!HasPendingOutcome) return;
            MatchOutcomeSummary outcome = GameSession.LastOutcome;
            string nodeId = GameSession.StoryNodeId;
            GameSession.LastOutcome.Valid = false;

            if (Replay != null && Replay.Current != null && Replay.Current.Id == nodeId && Replay.Chapter.Id == GameSession.StoryChapterId)
            {
                HandleReplayOutcome(outcome);
                return;
            }

            StoryNode node = Session.CurrentNode;
            if (node == null || node.Id != nodeId)
            {
                Debug.LogWarning($"[Histoire] Résultat ignoré : nœud {nodeId}, nœud courant {node?.Id ?? "aucun"}.");
                Changed?.Invoke();
                return;
            }

            if (node.Kind == StoryNodeKind.Tutorial)
            {
                // Le pont d'arène renvoie P1Won = vrai quand toutes les étapes sont réussies (ou passées).
                if (outcome.P1Won)
                {
                    string tutorialChapter = Session.CurrentChapterId;
                    Session.CompleteTutorial();
                    SaveAndNotify();
                    RaiseNodeCompleted(tutorialChapter, node);
                    // Dialogue ou récompense : on enchaîne ; un combat attend le bouton « Continuer » du panneau.
                    StoryNodeKind? next = Session.CurrentNode?.Kind;
                    if (next != StoryNodeKind.Battle && next != StoryNodeKind.Tutorial) Continue();
                }
                else Changed?.Invoke();
                return;
            }

            if (node.Kind != StoryNodeKind.Battle) return;
            var battle = (BattleNode)node;
            string battleChapter = Session.CurrentChapterId;
            BattleOutcome result = Session.ResolveBattle(ToBattleResult(outcome, battle.AiLevel));
            SaveAndNotify();
            if (result.Won) RaiseNodeCompleted(battleChapter, node);
            StoryScreens.ShowBattleResult(Overlay(), result, onContinue: Continue, onRetry: Continue, onQuit: () => Changed?.Invoke());
        }

        /// <summary>Résumé de l'arène → résultat de progression (nul = défaite : l'histoire rejoue le combat).</summary>
        public static BattleResult ToBattleResult(MatchOutcomeSummary o, AiLevel level)
        {
            bool won = o.P1Won && !o.Draw && !o.Disconnected;
            var grade = (ComboGrade)Mathf.Clamp(o.P1ComboGrade, (int)ComboGrade.D, (int)ComboGrade.S);
            return new BattleResult(won, grade, Mathf.Clamp01(o.P1HpRatioEnd), level, Mathf.Max(0, o.P1MaxCombo));
        }

        // ---------- Surimpression ----------

        RectTransform Overlay()
        {
            if (_overlay == null)
            {
                _overlayCanvas = StoryUi.OverlayCanvas(transform, "HistoireSurimpression", OverlaySortingOrder);
                _overlay = StoryUi.Stretch((RectTransform)_overlayCanvas.transform);
            }
            StoryUi.EnsureEventSystem();
            _overlayCanvas.gameObject.SetActive(true);
            return _overlay;
        }

        /// <summary>Ferme tout écran du directeur (avant de charger l'arène).</summary>
        public void HideOverlay()
        {
            if (_overlay == null) return;
            StoryUi.Clear(_overlay);
            _overlayCanvas.gameObject.SetActive(false);
        }
    }
}
