using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ShonenClash.Core;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Story;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShonenClash.Game.Story
{
    /// <summary>
    /// Autotest du mode histoire, sans humain (critère P3 : chapitre terminable de bout en bout, sauvegarde fiable).
    /// <code>
    /// ShonenClash.app/Contents/MacOS/ShonenClash -shonen-story-autotest &lt;dossier&gt; [-shonen-story-chapter prologue|arc1_dragonball|all] -logFile &lt;dossier&gt;.log
    /// </code>
    /// Profil neuf en mémoire (<see cref="StoryRunner.StoreOverride"/>, la sauvegarde PlayerPrefs n'est pas touchée),
    /// écran Histoire, puis tout s'enchaîne : répliques toutes les 0,4 s, tutoriel joué par <see cref="TutorialAutoPilot"/>
    /// (étape passée de force après 20 s simulées), combats avec le héros piloté par <see cref="GameBootstrap.AiFactory"/>
    /// en Hard à <c>Time.timeScale = 3</c>, 3 relances au plus par combat perdu, écrans validés automatiquement.
    /// À chaque nœud validé : aller-retour de sérialisation du profil et comparaison (aucune perte de progression).
    /// Sorties : captures, <c>story-results.json</c>, code de sortie 0 (ok) ou 1. Sans l'argument, rien n'est créé.
    /// </summary>
    public sealed class StoryAutotest : MonoBehaviour
    {
        public const string Arg = "-shonen-story-autotest";
        public const string ChapterArg = "-shonen-story-chapter";
        const float DialogueLineSeconds = 0.4f;
        const float TutorialStepLimit = 20f;
        const int MaxRetries = 3;
        const float BattleTimeoutSeconds = 300f;
        const float GlobalTimeoutSeconds = 3600f;
        const float TimeScale = 3f;

        sealed class ChapterStats
        {
            public string Id;
            public int NodesVisited, BattlesWon, BattlesLost, BattleRetries, TutorialStepsSkipped;
            public float Started = -1f, Finished = -1f;
            public bool Completed;
        }

        string _dir;
        readonly List<string> _targets = new List<string>();
        readonly Dictionary<string, ChapterStats> _stats = new Dictionary<string, ChapterStats>();
        readonly List<string> _errors = new List<string>();
        readonly List<string> _warnings = new List<string>();
        readonly Dictionary<string, int> _retries = new Dictionary<string, int>();
        readonly HashSet<string> _captured = new HashSet<string>();
        int _saveRoundTrips, _saveFailures;
        bool _fatal;
        float _sceneLoadedAt;
        MatchManager _match;

        // Dernier état validé (détection de perte de progression).
        string _lastChapter = "";
        int _lastNode = -1;
        int _lastXp, _lastCleared, _lastSkills;
        /// <summary>Chapitre dont on vient de jouer le nœud de fin (le profil est déjà passé au suivant).</summary>
        string _endingChapter = "";

        public static StoryAutotest Instance { get; private set; }

        // ---------- Démarrage ----------

        /// <summary>Lit les options ; vrai si l'autotest d'histoire est demandé.</summary>
        public static bool TryGetArgs(out string dir, out string chapter)
        {
            dir = null;
            chapter = ChapterIds.Prologue;
            string[] args = Environment.GetCommandLineArgs();
            bool found = false;
            for (int i = 0; i < args.Length; i++)
            {
                bool hasValue = i + 1 < args.Length && !args[i + 1].StartsWith("-");
                if (args[i] == Arg)
                {
                    found = true;
                    dir = hasValue ? args[i + 1] : Path.Combine(Application.persistentDataPath, "story-autotest");
                }
                else if (args[i] == ChapterArg && hasValue) chapter = args[i + 1];
            }
            return found;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Instance = null;
            if (!TryGetArgs(out string dir, out string chapter)) return;

            // Profil neuf en mémoire : la vraie sauvegarde (PlayerPrefs, profil du menu) n'est jamais lue ni écrite.
            StoryRunner.UseMenuProfile = false;
            StoryRunner.StoreOverride = new InMemorySaveStore();

            var go = new GameObject("StoryAutotest");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<StoryAutotest>();
            Instance.Configure(dir, chapter);
            GameBootstrap.OnMatchCreated -= OnMatchCreatedStatic;
            GameBootstrap.OnMatchCreated += OnMatchCreatedStatic;
        }

        void Configure(string dir, string chapter)
        {
            _dir = dir;
            if (chapter == "all")
                foreach (Chapter c in StoryCatalog.Chapters) _targets.Add(c.Id);
            else if (StoryCatalog.GetChapter(chapter) != null) _targets.Add(chapter);
            else Fatal("chapitre inconnu : " + chapter);
            foreach (string id in _targets) _stats[id] = new ChapterStats { Id = id };
        }

        void Awake()
        {
            Application.runInBackground = true;
            Application.logMessageReceived += OnLog;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void Start()
        {
            Directory.CreateDirectory(_dir);
            Log("démarrage : chapitres " + string.Join(", ", _targets) + ", sortie " + _dir);
            StartCoroutine(Run());
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            GameBootstrap.OnMatchCreated -= OnMatchCreatedStatic;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) { _sceneLoadedAt = Time.realtimeSinceStartup; }

        void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (_errors.Count < 50) _errors.Add(type + " : " + condition);
        }

        static void Log(string message) => Debug.Log("[ShonenClash][Story] " + message);

        void Warn(string message)
        {
            _warnings.Add(message);
            Debug.LogWarning("[ShonenClash][Story] " + message);
        }

        void Fatal(string message)
        {
            _fatal = true;
            _errors.Add("autotest : " + message);
            Debug.LogWarning("[ShonenClash][Story] ÉCHEC : " + message);
        }

        ChapterStats Stats(string chapterId)
        {
            if (chapterId != null && _stats.TryGetValue(chapterId, out ChapterStats s)) return s;
            return null;
        }

        // ---------- Boucle principale (scène Menu) ----------

        IEnumerator Run()
        {
            float start = Time.realtimeSinceStartup;
            while (!IsMenuReady()) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);

            StoryRunner runner = StoryRunner.Ensure();
            PlayerProfile profile = runner.Profile;
            if (_targets.Count > 0)
            {
                for (int guard = 0; guard < 10 && profile.Story.CurrentChapter != _targets[0]; guard++)
                {
                    if (ChapterIds.Next(profile.Story.CurrentChapter) == null) break;
                    SkipChapter(profile, profile.Story.CurrentChapter);
                }
                if (profile.Story.CurrentChapter != _targets[0]) Fatal("impossible d'atteindre le chapitre " + _targets[0]);
                else if (_targets[0] != StoryCatalog.FirstChapterId)
                    Log($"saut au chapitre {_targets[0]} : niveau {profile.Level}, compétences {string.Join(", ", profile.UnlockedSkills)}");
                runner.Save();
            }
            MenuShell.ShowPanel(MenuShell.Story);
            yield return new WaitForSecondsRealtime(0.5f);
            ValidateNode("départ");
            runner.NodeCompleted -= OnNodeCompleted;
            runner.NodeCompleted += OnNodeCompleted;

            bool done = _fatal;
            int lastLoggedLine = -1;
            DialogueBox lastBox = null;
            while (!done && !_fatal)
            {
                if (Time.realtimeSinceStartup - start > GlobalTimeoutSeconds) { Fatal("délai global dépassé"); break; }
                if (SceneManager.GetActiveScene().name != GameSession.MenuScene || !IsMenuReady()
                    || Time.realtimeSinceStartup - _sceneLoadedAt < 0.6f || StoryRunner.HasPendingOutcome)
                {
                    yield return null;
                    continue;
                }

                runner = StoryRunner.Ensure();

                DialogueBox box = DialogueBox.Current;
                if (box != null && !box.IsFinished)
                {
                    if (box != lastBox) { lastBox = box; lastLoggedLine = -1; }
                    if (box.LineIndex != lastLoggedLine && box.CurrentLine != null)
                    {
                        lastLoggedLine = box.LineIndex;
                        DialogueLine l = box.CurrentLine;
                        Log($"réplique {runner.Session.CurrentNode?.Id} #{box.LineIndex + 1}/{box.LineCount} : {l.SpeakerId} ({l.Text.Length} car.)");
                        if (!_captured.Contains("dialogue"))
                        {
                            yield return new WaitForSecondsRealtime(0.5f);   // laisser la machine à écrire avancer
                            yield return Capture("dialogue", "01-dialogue.png");
                        }
                    }
                    yield return new WaitForSecondsRealtime(DialogueLineSeconds);
                    box.AdvanceLine();
                    yield return null;
                    continue;
                }

                if (runner.IsShowingOverlay)
                {
                    yield return HandleScreen(runner, result => done = result);
                    continue;
                }

                StoryNode node = runner.Session.CurrentNode;
                if (node == null)
                {
                    done = true;
                    break;
                }
                if (Stats(runner.Session.CurrentChapterId) == null)
                {
                    done = true;   // chapitre hors de la cible (ne devrait pas arriver : on ferme à la fin de chapitre)
                    break;
                }
                ChapterStats cs = Stats(runner.Session.CurrentChapterId);
                if (cs.Started < 0f) cs.Started = Time.realtimeSinceStartup;
                Log("nœud " + node.Id + " (" + node.Kind + ")");
                runner.Continue();
                yield return new WaitForSecondsRealtime(0.3f);
            }

            // Écran Histoire final.
            if (SceneManager.GetActiveScene().name == GameSession.MenuScene)
            {
                if (!StoryPanel.IsShown) Warn("écran Histoire absent à la fin : affichage forcé");
                if (!StoryPanel.IsShown) MenuShell.ShowPanel(MenuShell.Home);
                MenuShell.ShowPanel(MenuShell.Story);
                StoryRunner.Instance?.SaveAndNotify();
                yield return new WaitForSecondsRealtime(1f);
                yield return Capture("final", "06-histoire-final.png");
            }
            WriteResults();
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(LastOk ? 0 : 1);
        }

        /// <summary>
        /// Saute un chapitre comme s'il avait été joué (option <c>-shonen-story-chapter &lt;id&gt;</c>) : XP jusqu'au plafond
        /// du chapitre, compétences et techniques offertes par ses récompenses, combats marqués gagnés (rang C), puis
        /// passage au chapitre suivant.
        /// </summary>
        static void SkipChapter(PlayerProfile profile, string chapterId)
        {
            int capXp = XpCurve.TotalXpForLevel(LevelCaps.ForChapter(chapterId));
            if (profile.TotalXp < capXp) profile.GrantXp(capXp - profile.TotalXp);
            Chapter chapter = StoryCatalog.GetChapter(chapterId);
            if (chapter != null)
            {
                foreach (StoryNode node in chapter.Nodes)
                {
                    if (node is BattleNode b) profile.Story.RecordVictory(b.Id, ComboGrade.C);
                    if (!(node is RewardNode r)) continue;
                    if (r.Xp > 0) profile.GrantXp(r.Xp);
                    if (r.HasSkill) StoryRewards.GrantSkill(profile, r.UnlockedSkillId);
                    SkillNode skill = r.HasSkill ? SkillTree.Get(r.UnlockedSkillId) : null;
                    if (r.HasTechnique) StoryRewards.EnsureEquipped(profile, r.GrantedTechniqueId, forceSlot: true);
                    else if (skill != null && skill.IsTechnique) StoryRewards.EnsureEquipped(profile, skill.Id, forceSlot: false);
                }
            }
            profile.AdvanceChapter();
        }

        static bool IsMenuReady() =>
            SceneManager.GetActiveScene().name == GameSession.MenuScene && MenuShell.ShowPanelHandler != null;

        /// <summary>Nom de l'écran actif dans la surimpression du directeur (racine de l'écran), ou null.</summary>
        static string OverlayScreen(StoryRunner runner)
        {
            RectTransform overlay = runner.OverlayRoot;
            if (overlay == null) return null;
            for (int i = 0; i < overlay.childCount; i++)
            {
                Transform c = overlay.GetChild(i);
                if (c.gameObject.activeSelf) return c.name;
            }
            return null;
        }

        IEnumerator HandleScreen(StoryRunner runner, Action<bool> setDone)
        {
            string screen = OverlayScreen(runner);
            if (screen == "CarteTitre")
            {
                // Carte-titre de chapitre : elle se ferme seule après 2 s et lance le premier nœud.
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Capture("titleCard", "07-carte-titre.png");
                float waitStart = Time.realtimeSinceStartup;
                while (runner.IsShowingOverlay && OverlayScreen(runner) == "CarteTitre" && Time.realtimeSinceStartup - waitStart < 4f)
                    yield return null;
                yield break;
            }

            yield return new WaitForSecondsRealtime(1.0f);   // animation de la barre de niveau

            switch (screen)
            {
                case "Recompense":
                    yield return Capture("reward", "04-recompense.png");
                    Log("récompense validée");
                    runner.ClickOverlayButton("Continuer");
                    break;

                case "Resultat":
                    if (runner.ClickOverlayButton("Continuer") != null)
                    {
                        Log("résultat : victoire validée");
                        break;
                    }
                    string nodeId = runner.Session.CurrentNode?.Id ?? "?";
                    _retries.TryGetValue(nodeId, out int n);
                    if (n >= MaxRetries)
                    {
                        Fatal($"combat {nodeId} perdu {n + 1} fois");
                        runner.ClickOverlayButton("Quitter");
                        setDone(true);
                        break;
                    }
                    _retries[nodeId] = n + 1;
                    if (n + 1 >= 2) Warn($"équilibrage : combat {nodeId} perdu {n + 1} fois");
                    ChapterStats cs = Stats(runner.Session.CurrentChapterId);
                    if (cs != null) cs.BattleRetries++;
                    Warn($"combat {nodeId} perdu : relance {n + 1}/{MaxRetries}");
                    runner.ClickOverlayButton("Reessayer");
                    break;

                case "FinHistoire":
                    yield return Capture("storyEnd", "08-fin-histoire.png");
                    Log("écran de fin de l'histoire");
                    yield return new WaitForSecondsRealtime(1.0f);
                    runner.ClickOverlayButton("RetourMenu");
                    setDone(true);
                    break;

                case "FinChapitre":
                    yield return Capture("chapterEnd", "05-fin-chapitre.png");
                    // Le chapitre est marqué terminé par NodeCompleted (ChapterEndNode validé).
                    Log("écran de fin de chapitre : " + ChapterTitle(_endingChapter));
                    bool more = Stats(runner.Session.CurrentChapterId) != null && runner.Session.CurrentChapter != null;
                    if (more && runner.ClickOverlayButton("Suivant") != null) break;
                    runner.ClickOverlayButton("Fermer", "Suivant");
                    setDone(true);
                    break;

                default:
                    Warn("écran inconnu dans la surimpression : " + screen);
                    runner.HideOverlay();
                    break;
            }
            yield return new WaitForSecondsRealtime(0.3f);
        }

        static string ChapterTitle(string chapterId)
        {
            Chapter c = StoryCatalog.GetChapter(chapterId);
            return c != null ? c.Title + " (" + c.Id + ")" : (chapterId ?? "?");
        }

        // ---------- Sauvegarde ----------

        /// <summary>
        /// Chaque nœud validé par le directeur (y compris ceux enchaînés sans passer par la boucle : récompense →
        /// fin de chapitre, tutoriel → dialogue) : compte, contrôle de sauvegarde, fin de chapitre.
        /// </summary>
        void OnNodeCompleted(string chapterId, StoryNode node)
        {
            ChapterStats s = Stats(chapterId);
            if (s != null)
            {
                s.NodesVisited++;
                if (s.Started < 0f) s.Started = Time.realtimeSinceStartup;
            }
            if (node is ChapterEndNode)
            {
                _endingChapter = chapterId;
                if (s != null)
                {
                    s.Completed = true;
                    s.Finished = Time.realtimeSinceStartup;
                }
                Log("fin de chapitre : " + ChapterTitle(chapterId));
            }
            ValidateNode(chapterId + "/" + node.Id);
        }

        /// <summary>Aller-retour du profil (sérialisation, relecture, sauvegarde du directeur) et contrôle de non-régression.</summary>
        void ValidateNode(string label)
        {
            StoryRunner runner = StoryRunner.Ensure();
            PlayerProfile p = runner.Profile;
            bool ok = true;
            string why = "";

            string json = ProfileSerializer.Serialize(p);
            if (!ProfileSerializer.TryDeserialize(json, out PlayerProfile back) || back == null)
            {
                ok = false; why = "relecture impossible";
            }
            else if (ProfileSerializer.Serialize(back) != json)
            {
                ok = false; why = "le profil relu diffère";
            }

            ProfileRepository repo = runner.OwnRepository;
            if (ok && repo != null)
            {
                PlayerProfile stored = repo.Load().Profile;
                if (ProfileSerializer.Serialize(stored) != json) { ok = false; why = "la sauvegarde n'est pas à jour"; }
            }

            int chapterIndex = ChapterIds.IndexOf(p.Story.CurrentChapter);
            int lastIndex = ChapterIds.IndexOf(_lastChapter);
            if (ok && _lastNode >= 0)
            {
                if (chapterIndex < lastIndex || (chapterIndex == lastIndex && p.Story.NextNodeIndex < _lastNode))
                { ok = false; why = "retour en arrière dans l'histoire"; }
                else if (p.TotalXp < _lastXp) { ok = false; why = "XP perdue"; }
                else if (p.Story.ClearedBattleCount < _lastCleared) { ok = false; why = "combats gagnés perdus"; }
                else if (p.UnlockedSkills.Count < _lastSkills) { ok = false; why = "compétences perdues"; }
            }

            _saveRoundTrips++;
            if (!ok)
            {
                _saveFailures++;
                Fatal("sauvegarde (" + label + ") : " + why);
            }
            Log($"nœud validé {label} : niveau {p.Level}, XP {p.TotalXp}, combats gagnés {p.Story.ClearedBattleCount}, " +
                $"compétences {p.UnlockedSkills.Count}, aller-retour {(ok ? "ok" : "ÉCHEC")}");

            _lastChapter = p.Story.CurrentChapter;
            _lastNode = p.Story.NextNodeIndex;
            _lastXp = p.TotalXp;
            _lastCleared = p.Story.ClearedBattleCount;
            _lastSkills = p.UnlockedSkills.Count;
        }

        // ---------- Arène ----------

        static void OnMatchCreatedStatic(MatchManager match)
        {
            if (Instance != null && GameSession.Mode == GameMode.Story) Instance.OnMatchCreated(match);
        }

        void OnMatchCreated(MatchManager match)
        {
            _match = match;
            StoryBattleBridge bridge = StoryBattleBridge.Current;
            if (bridge != null && bridge.Tutorial != null)
            {
                match.P1.Source = new TutorialAutoPilot(match.P1.Model, match.P2.Model, () => bridge != null ? bridge.Tutorial : null);
            }
            else
            {
                IIntentSource ai = null;
                try { ai = GameBootstrap.AiFactory?.Invoke(match.P1.Data, AiLevel.Hard, 4242 + _saveRoundTrips); }
                catch (Exception e) { Debug.LogException(e); }
                match.P1.Source = ai ?? new SimpleAi(AiLevel.Hard, 4242);
            }
            StartCoroutine(WatchMatch(match, bridge));
        }

        IEnumerator WatchMatch(MatchManager match, StoryBattleBridge bridge)
        {
            string chapter = GameSession.StoryChapterId;
            string nodeId = GameSession.StoryNodeId;
            ChapterStats cs = Stats(chapter);
            Log("arène : " + nodeId + (bridge != null && bridge.Tutorial != null ? " (tutoriel)" : " (combat)"));

            while (match != null && match.Model != null && match.Model.Phase == MatchPhase.Intro) yield return null;
            if (match == null) yield break;
            Time.timeScale = TimeScale;

            float start = Time.realtimeSinceStartup;
            int stepIndex = -1;
            float stepTime = 0f;
            float fightTime = 0f;
            while (match != null && !match.IsFinished)
            {
                if (Time.realtimeSinceStartup - start > BattleTimeoutSeconds)
                {
                    Fatal("combat " + nodeId + " trop long");
                    MatchOutcomeSummary lost = match.BuildOutcome();
                    lost.P1Won = false;
                    match.FinishExternal(lost);
                    break;
                }

                fightTime += Time.deltaTime;
                TutorialEvaluator eval = bridge != null ? bridge.Tutorial : null;
                if (eval != null)
                {
                    if (!_captured.Contains("tutorial") && fightTime > 1.5f) yield return Capture("tutorial", "02-tutoriel.png");
                    if (eval.StepIndex != stepIndex)
                    {
                        stepIndex = eval.StepIndex;
                        stepTime = 0f;
                        if (eval.CurrentStep != null) Log($"tutoriel : étape {stepIndex + 1}/{eval.StepCount} « {eval.CurrentStep.Instruction} »");
                    }
                    else if (!eval.IsPraising && !eval.Completed)
                    {
                        stepTime += Time.deltaTime;
                        if (stepTime > TutorialStepLimit)
                        {
                            Warn($"tutoriel {nodeId} : étape {stepIndex + 1} « {eval.CurrentStep?.Instruction} » non réussie par l'IA en {TutorialStepLimit:0} s, passée de force");
                            if (cs != null) cs.TutorialStepsSkipped++;
                            eval.SkipStep();
                            stepTime = 0f;
                        }
                    }
                }
                else if (bridge != null && bridge.PhaseTwoAnnounced && !_captured.Contains("phase2"))
                {
                    yield return new WaitForSecondsRealtime(0.15f);
                    yield return Capture("phase2", "03-phase2.png");
                }
                yield return null;
            }

            if (match != null && bridge != null && bridge.Tutorial == null && cs != null)
            {
                if (match.Outcome.P1Won) cs.BattlesWon++; else cs.BattlesLost++;
                Log($"combat {nodeId} : {(match.Outcome.P1Won ? "victoire" : "défaite")}, PV restants {match.Outcome.P1HpRatioEnd:0.00}");
            }
            else if (bridge != null && bridge.Tutorial != null)
            {
                Log($"tutoriel {nodeId} : {(bridge.Tutorial.Completed ? "terminé" : "non terminé")}");
            }
        }

        // ---------- Sorties ----------

        IEnumerator Capture(string key, string file)
        {
            if (!_captured.Add(key)) yield break;
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, file));
            Log("capture " + file);
            yield return new WaitForEndOfFrame();
            yield return null;
        }

        bool LastOk { get; set; }

        void WriteResults()
        {
            bool allCompleted = _targets.Count > 0;
            foreach (string id in _targets) allCompleted &= _stats[id].Completed;
            bool ok = !_fatal && allCompleted && _errors.Count == 0 && _saveFailures == 0;
            LastOk = ok;

            PlayerProfile p = StoryRunner.Instance != null ? StoryRunner.Instance.Profile : null;
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append($"  \"ok\": {B(ok)},\n");
            sb.Append("  \"chapters\": [\n");
            for (int i = 0; i < _targets.Count; i++)
            {
                ChapterStats s = _stats[_targets[i]];
                float duration = s.Started < 0f ? 0f : (s.Finished > 0f ? s.Finished : Time.realtimeSinceStartup) - s.Started;
                sb.Append("    { ");
                sb.Append($"\"id\": \"{s.Id}\", \"completed\": {B(s.Completed)}, \"nodesVisited\": {s.NodesVisited}, ");
                sb.Append($"\"nodeCount\": {StoryCatalog.GetChapter(s.Id)?.Nodes.Count ?? 0}, ");
                sb.Append($"\"battlesWon\": {s.BattlesWon}, \"battlesLost\": {s.BattlesLost}, \"battleRetries\": {s.BattleRetries}, ");
                sb.Append($"\"tutorialStepsSkipped\": {s.TutorialStepsSkipped}, \"durationSeconds\": {duration.ToString("0.0", inv)} }}");
                sb.Append(i + 1 < _targets.Count ? ",\n" : "\n");
            }
            sb.Append("  ],\n");
            sb.Append($"  \"profileLevel\": {(p != null ? p.Level : 0)},\n");
            sb.Append($"  \"profileXp\": {(p != null ? p.TotalXp : 0)},\n");
            sb.Append("  \"skillsUnlocked\": [");
            if (p != null)
                for (int i = 0; i < p.UnlockedSkills.Count; i++)
                    sb.Append(i > 0 ? ", " : "").Append('"').Append(Escape(p.UnlockedSkills[i])).Append('"');
            sb.Append("],\n");
            sb.Append($"  \"currentChapter\": \"{Escape(p != null ? p.Story.CurrentChapter : "")}\",\n");
            sb.Append($"  \"saveRoundTrips\": {_saveRoundTrips},\n");
            sb.Append($"  \"saveRoundTripsOk\": {B(_saveFailures == 0 && _saveRoundTrips > 0)},\n");
            sb.Append("  \"captures\": [");
            int k = 0;
            foreach (string c in _captured) sb.Append(k++ > 0 ? ", " : "").Append('"').Append(c).Append('"');
            sb.Append("],\n");
            AppendList(sb, "warnings", _warnings, true);
            AppendList(sb, "errors", _errors, false);
            sb.Append("}\n");

            string json = sb.ToString();
            File.WriteAllText(Path.Combine(_dir, "story-results.json"), json);
            Log($"autotest {(ok ? "OK" : "ÉCHEC")} : {json.Replace("\n", " ")}");
        }

        static void AppendList(StringBuilder sb, string name, List<string> items, bool comma)
        {
            sb.Append("  \"").Append(name).Append("\": [");
            for (int i = 0; i < items.Count; i++)
                sb.Append(i > 0 ? ", " : "").Append('"').Append(Escape(items[i])).Append('"');
            sb.Append(comma ? "],\n" : "]\n");
        }

        static string B(bool v) => v ? "true" : "false";

        static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 8);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    case '\t': sb.Append(' '); break;
                    default:
                        if (c < 0x20) sb.Append(' ');
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Pilote du héros pendant un tutoriel (autotest) : lit l'étape courante de l'évaluateur et joue l'action attendue
    /// (se déplacer, garder, garde parfaite juste avant l'impact du mannequin, esquive parfaite, dasher, combo, technique).
    /// </summary>
    public sealed class TutorialAutoPilot : IIntentSource
    {
        readonly FighterModel _hero;
        readonly FighterModel _dummy;
        readonly Func<TutorialEvaluator> _evaluator;
        int _ticks;
        bool _guardHeldForAttack;
        bool _dashedForAttack;
        int _dodgeSide = 1;

        public TutorialAutoPilot(FighterModel hero, FighterModel dummy, Func<TutorialEvaluator> evaluator)
        {
            _hero = hero;
            _dummy = dummy;
            _evaluator = evaluator;
        }

        public FighterIntent Sample(in FighterView self, in FighterView opponent, float dt)
        {
            _ticks++;
            var intent = new FighterIntent();
            TutorialEvaluator eval = _evaluator?.Invoke();
            TutorialStep step = eval?.CurrentStep;
            if (step == null || eval.IsPraising || eval.Completed) return intent;

            float distance = Planar.Distance(self.Position, opponent.Position);
            switch (step.Condition.Kind)
            {
                case TutorialConditionKind.MoveFor:
                    intent.MoveX = (_ticks / 90) % 2 == 0 ? 1f : -1f;
                    break;

                case TutorialConditionKind.DashTimes:
                    intent.MoveX = (_ticks / 120) % 2 == 0 ? 1f : -1f;
                    intent.DashPressed = _ticks % 30 == 0;
                    break;

                case TutorialConditionKind.GuardHits:
                    intent.GuardHeld = true;
                    break;

                case TutorialConditionKind.PerfectGuard:
                    intent.GuardHeld = PerfectGuardTiming();
                    break;

                case TutorialConditionKind.PerfectDodge:
                    // Dash latéral (un côté puis l'autre) juste avant l'impact ; sinon revenir au contact du mannequin.
                    if (PerfectDodgeTiming(out bool dummyAttacking))
                    {
                        _dodgeSide = -_dodgeSide;
                        intent.MoveX = _dodgeSide;
                        intent.DashPressed = true;
                    }
                    else if (!dummyAttacking && distance > 2.5f) intent.MoveY = 1f;
                    break;

                case TutorialConditionKind.LandCombo:
                    if (distance > self.AttackReach * 0.85f) intent.MoveY = 1f;
                    else intent.AttackPressed = _ticks % 9 == 0;
                    break;

                case TutorialConditionKind.SubstituteTimes:
                    // Se laisser toucher par le mannequin, puis substituer pendant le hitstun.
                    if (distance > 1.6f) intent.MoveY = 1f;
                    intent.SubstitutePressed = self.State == FighterState.Hitstun || self.State == FighterState.GuardBroken;
                    break;

                case TutorialConditionKind.UseTechnique:
                    int slot = SlotOf(step.Condition.TechniqueId);
                    if (distance > 7f) intent.MoveY = 1f;
                    if (slot >= 0 && _ticks % 30 == 0) intent = intent.WithTechnique(slot);
                    break;
            }
            return intent;
        }

        /// <summary>Garde enfoncée ~0,05 s avant la fenêtre active du coup du mannequin, relâchée entre deux coups.</summary>
        bool PerfectGuardTiming()
        {
            if (_dummy == null) return false;
            bool attacking = _dummy.State == FighterState.Attack || _dummy.State == FighterState.HeavyAttack;
            if (!attacking || _dummy.Phase == AttackPhase.Recovery)
            {
                _guardHeldForAttack = false;
                return false;
            }
            if (_guardHeldForAttack) return true;
            if (_dummy.Phase != AttackPhase.Startup) return false;
            float startup = _dummy.State == FighterState.HeavyAttack ? _dummy.Stats.HeavyAttack.Startup : _dummy.CurrentStep.Startup;
            float timeToActive = startup - _dummy.StateTime;
            if (timeToActive <= 0.06f)
            {
                _guardHeldForAttack = true;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Vrai sur le tick où dasher de côté : le coup du mannequin devient actif dans moins de 0,05 s (une fois par coup).
        /// Même règle que le test StoryTutorialTests.Arc3_perfect_dodge_step_is_completed_against_the_real_dummy_in_a_match.
        /// </summary>
        bool PerfectDodgeTiming(out bool dummyAttacking)
        {
            dummyAttacking = false;
            if (_dummy == null) return false;
            dummyAttacking = _dummy.State == FighterState.Attack || _dummy.State == FighterState.HeavyAttack;
            if (!dummyAttacking || _dummy.Phase == AttackPhase.Recovery)
            {
                _dashedForAttack = false;
                return false;
            }
            if (_dashedForAttack || _dummy.Phase != AttackPhase.Startup) return false;
            float startup = _dummy.State == FighterState.HeavyAttack ? _dummy.Stats.HeavyAttack.Startup : _dummy.CurrentStep.Startup;
            if (startup - _dummy.StateTime > 0.05f) return false;
            _dashedForAttack = true;
            return true;
        }

        int SlotOf(string techniqueId)
        {
            if (_hero == null) return -1;
            for (int s = 0; s < FighterModel.TechniqueSlots; s++)
            {
                TechniqueDef t = _hero.Equipped[s];
                if (t != null && (string.IsNullOrEmpty(techniqueId) || t.Id == techniqueId)) return s;
            }
            return -1;
        }
    }
}
