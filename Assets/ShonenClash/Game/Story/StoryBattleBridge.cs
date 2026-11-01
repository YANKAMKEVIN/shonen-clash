using System.Collections.Generic;
using ShonenClash.Core;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Story;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Combat;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Story
{
    /// <summary>
    /// Pont entre le mode histoire et l'arène. Créé par <see cref="GameBootstrap.OnMatchCreated"/> quand
    /// <c>GameSession.Mode == GameMode.Story</c> (avant le premier tick), il retrouve le nœud
    /// (<c>GameSession.StoryChapterId</c> / <c>StoryNodeId</c>) et :
    /// <list type="bullet">
    /// <item><b>Héros</b> : techniques exactes du profil (<see cref="HeroTechniques"/> ; <c>FighterSetup</c> ne connaît que
    /// celles du roster), bonus de l'arbre (<see cref="StatModifiers"/> : PV, énergie, dégâts), plafond de PV du combat.</item>
    /// <item><b>Combat</b> : indices du <see cref="BattleNode"/> en rotation (<c>Hud.ShowHint</c>) ; boss : bannière
    /// « PHASE 2 » puis nom de l'attaque signature, indices de phase 2, annonce de la signature à chaque lancer.</item>
    /// <item><b>Tutoriel</b> : mannequin (<see cref="TrainingDummyIntent"/>) à la place de l'IA, <see cref="TutorialEvaluator"/>
    /// après chaque tick, superposition (consigne, progression, éloge, « Passer l'étape », « Quitter »), combattants
    /// gardés en vie, énergie pleine pour les étapes de technique ; réussite → <c>FinishExternal</c> avec <c>P1Won</c>.</item>
    /// <item><b>Fin</b> : pas d'écran de résultat de l'arène (<c>ShowResultOnFinish = false</c>) ; retour au menu après un
    /// court délai, où <see cref="StoryRunner"/> affiche son écran de résultat d'histoire.</item>
    /// </list>
    /// </summary>
    public sealed class StoryBattleBridge : MonoBehaviour
    {
        const float FirstHintDelay = 1.2f;
        const float HintSeconds = 6f;
        const float HintGap = 3f;
        const int HintCycles = 2;
        const float ReturnDelay = 2.8f;
        const float TutorialEndDelay = 1.6f;
        /// <summary>Tutoriel : sous cette part de PV, le combattant est soigné (pas de K.O. possible).</summary>
        const float KeepAliveRatio = 0.5f;
        const int OverlaySortingOrder = 20;

        MatchManager _match;
        StoryNode _node;
        BattleNode _battle;
        TutorialNode _tutorial;
        TutorialEvaluator _eval;
        TrainingDummyIntent _dummy;

        // Indices
        readonly List<string> _hints = new List<string>();
        int _hintIndex;
        int _hintCyclesLeft = HintCycles;
        float _hintTimer = FirstHintDelay;
        bool _hintShown;

        // Boss
        bool _phaseTwo;
        float _signatureBannerDelay = -1f;

        // Fin
        float _tutorialDoneTimer = -1f;
        float _returnTimer = -1f;
        bool _left;

        // Superposition du tutoriel
        Canvas _overlay;
        Text _tutTitle, _tutInstruction, _tutProgress;
        Image _tutBar;
        Button _skipButton;
        string _shownTitle, _shownInstruction, _shownProgress;

        /// <summary>Pont du match en cours (null hors histoire).</summary>
        public static StoryBattleBridge Current { get; private set; }

        public TutorialEvaluator Tutorial => _eval;
        public BattleNode Battle => _battle;
        public bool PhaseTwoAnnounced => _phaseTwo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            Current = null;
            GameBootstrap.OnMatchCreated -= OnMatchCreated;
            GameBootstrap.OnMatchCreated += OnMatchCreated;
        }

        static void OnMatchCreated(MatchManager match)
        {
            if (match == null || GameSession.Mode != GameMode.Story || string.IsNullOrEmpty(GameSession.StoryNodeId)) return;
            int index = StoryCatalog.IndexOfNode(GameSession.StoryChapterId, GameSession.StoryNodeId);
            StoryNode node = StoryCatalog.GetNode(GameSession.StoryChapterId, index);
            if (node == null || (node.Kind != StoryNodeKind.Battle && node.Kind != StoryNodeKind.Tutorial))
            {
                Debug.LogWarning($"[Histoire] Nœud de combat introuvable : {GameSession.StoryChapterId}/{GameSession.StoryNodeId}");
                return;
            }
            var bridge = match.gameObject.AddComponent<StoryBattleBridge>();
            bridge.Init(match, node);
        }

        void Init(MatchManager match, StoryNode node)
        {
            Current = this;
            _match = match;
            _node = node;
            _battle = node as BattleNode;
            _tutorial = node as TutorialNode;
            match.ShowResultOnFinish = false;

            SetupHero();
            SetupBoss();
            if (_tutorial != null) SetupTutorial();
            else if (_battle != null)
            {
                _hints.AddRange(_battle.Hints);
            }

            match.AfterTick += OnAfterTick;
            match.EventRaised += OnEvent;
            match.Finished += OnFinished;
            Debug.Log($"[Histoire] Pont actif : {node.Id} ({node.Kind})");
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_match == null) return;
            _match.AfterTick -= OnAfterTick;
            _match.EventRaised -= OnEvent;
            _match.Finished -= OnFinished;
        }

        // ---------- Préparation ----------

        /// <summary>Tout boss de chapitre a deux phases (le roster ne le marque que pour le Gardien et l'Ombre).</summary>
        void SetupBoss()
        {
            if (_battle == null || !_battle.IsBoss || _match == null || _match.P2 == null || _match.P2.Model == null) return;
            FighterModel boss = _match.P2.Model;
            boss.Stats.BossPhases = 2;
            if (boss.Stats.PhaseTwoHpRatio <= 0f || boss.Stats.PhaseTwoHpRatio >= 1f) boss.Stats.PhaseTwoHpRatio = 0.5f;
            if (_match.P2.Source is ShonenClash.Core.Ai.ArchetypeAi ai) ai.BossMode = true;
        }

        void SetupHero()
        {
            FighterModel hero = _match.P1 != null ? _match.P1.Model : null;
            if (hero == null) return;

            HeroTechniques.Equip(hero, GameSession.HeroEquippedTechniqueIds);

            // Stats de l'arbre + effets réels des compétences (HeroSkillEffects), puis plafond de PV du chapitre.
            StoryRunner runner = StoryRunner.Ensure();
            HeroSkillEffects.Apply(hero, runner.Profile);
            if (_battle != null && _battle.Rules.IsHeroHpCapped && GameSession.HeroHpCapped)
            {
                hero.Stats.MaxHp = Mathf.Min(hero.Stats.MaxHp, _battle.Rules.HeroHpCap);
                hero.SetHp(hero.Stats.MaxHp);
            }
        }

        void SetupTutorial()
        {
            _eval = new TutorialEvaluator(_tutorial, heroIndex: 0);
            _dummy = new TrainingDummyIntent();
            if (_match.P2 != null) _match.P2.Source = _dummy;
            BuildTutorialOverlay();
        }

        // ---------- Boucle ----------

        void OnAfterTick()
        {
            SetModel set = _match.Set;
            if (set == null || _match.IsFinished) return;

            if (_eval != null) TickTutorial(set);

            if (_battle != null && _battle.IsBoss && !_phaseTwo && _match.P2 != null && _match.P2.Model != null
                && _match.P2.Model.PhaseTwoReached)
                EnterPhaseTwo();
        }

        void TickTutorial(SetModel set)
        {
            FighterModel hero = _match.P1.Model;
            FighterModel dummy = _match.P2.Model;
            _eval.Tick(set.Events, hero.View, MatchModel.FixedStep);

            _dummy.Attacking = _eval.DummyShouldAttack;
            _dummy.UseHeavy = _eval.DummyShouldUseHeavy;

            KeepAlive(hero);
            KeepAlive(dummy);
            TutorialStep step = _eval.CurrentStep;
            if (step != null && (step.Condition.Kind == TutorialConditionKind.UseTechnique || step.Condition.Kind == TutorialConditionKind.SubstituteTimes) && hero.Energy < hero.Stats.EnergyMax)
                hero.SetEnergy(hero.Stats.EnergyMax);

            if (_eval.StepJustCompleted) AudioDirector.Sfx(SfxId.UiConfirm, 1f, 0f);
            if (_eval.Completed && _tutorialDoneTimer < 0f)
            {
                _tutorialDoneTimer = TutorialEndDelay;
                _dummy.Attacking = false;
                if (_match.Hud != null) _match.Hud.ShowBanner("TUTORIEL RÉUSSI !", TutorialEndDelay);
                AudioDirector.Sfx(SfxId.LevelUp, 1f, 0f);
            }
        }

        static void KeepAlive(FighterModel f)
        {
            if (f != null && f.IsAlive && f.Hp < f.Stats.MaxHp * KeepAliveRatio) f.SetHp(f.Stats.MaxHp);
        }

        void OnEvent(MatchEvent e)
        {
            // Tutoriel de garde parfaite : chaque coup lourd du mannequin est annoncé au moment où il s'arme.
            if (_eval != null && _match.Hud != null && e.Type == MatchEventType.HeavyStarted && e.Fighter == 1
                && _eval.DummyShouldUseHeavy)
            {
                _match.Hud.ShowCallout(1, "COUP LOURD !");
                return;
            }
            if (_battle == null || !_phaseTwo || _match.Hud == null) return;
            if (e.Type == MatchEventType.TechniqueStarted && e.Fighter == 1 && e.Slot == _battle.Phase2SignatureSlot
                && !string.IsNullOrEmpty(_battle.Phase2SignatureName))
                _match.Hud.ShowCallout(1, _battle.Phase2SignatureName.ToUpperInvariant() + " !");
        }

        void EnterPhaseTwo()
        {
            _phaseTwo = true;
            HudController hud = _match.Hud;
            if (hud != null)
            {
                hud.ShowBanner("PHASE 2", 1.6f);
                hud.Flash(new Color(0.65f, 0.3f, 1f, 0.45f), 0.45f);
            }
            AudioDirector.Sfx(SfxId.EnergyCharge, 0.9f, 0f);
            _signatureBannerDelay = 1.7f;

            _hints.Clear();
            if (!string.IsNullOrEmpty(_battle.Phase2Banner)) _hints.Add(_battle.Phase2Banner);
            _hints.AddRange(_battle.Phase2Hints);
            _hintIndex = 0;
            _hintCyclesLeft = HintCycles;
            _hintShown = false;
            _hintTimer = 0.4f;
        }

        void Update()
        {
            float unscaled = Time.unscaledDeltaTime;

            if (_signatureBannerDelay > 0f)
            {
                _signatureBannerDelay -= unscaled;
                if (_signatureBannerDelay <= 0f && _match.Hud != null && !string.IsNullOrEmpty(_battle.Phase2SignatureName))
                    _match.Hud.ShowBanner(_battle.Phase2SignatureName.ToUpperInvariant(), 2f);
            }

            if (_tutorialDoneTimer > 0f && !_match.IsFinished)
            {
                _tutorialDoneTimer -= unscaled;
                if (_tutorialDoneTimer <= 0f) FinishTutorial(true);
            }

            if (_returnTimer > 0f)
            {
                _returnTimer -= unscaled;
                if (_returnTimer <= 0f) LeaveToMenu();
            }

            UpdateHints(Time.deltaTime);
            RefreshTutorialOverlay();
        }

        void UpdateHints(float dt)
        {
            if (_hints.Count == 0 || _match.Hud == null || _match.IsFinished) return;
            MatchModel m = _match.Model;
            if (m == null || !m.IsLive) return;

            _hintTimer -= dt;
            if (_hintTimer > 0f) return;
            if (_hintShown)
            {
                _match.Hud.HideHint();
                _hintShown = false;
                _hintTimer = HintGap;
                return;
            }
            if (_hintIndex >= _hints.Count)
            {
                if (--_hintCyclesLeft <= 0) { _hints.Clear(); return; }
                _hintIndex = 0;
            }
            _match.Hud.ShowHint(_hints[_hintIndex++]);
            _hintShown = true;
            _hintTimer = HintSeconds;
        }

        // ---------- Fin ----------

        void FinishTutorial(bool success)
        {
            if (_match.IsFinished) return;
            MatchOutcomeSummary o = _match.BuildOutcome();
            o.P1Won = success;
            o.Draw = false;
            _match.FinishExternal(o);
        }

        void OnFinished(MatchOutcomeSummary outcome)
        {
            if (_tutorial != null)
            {
                // Une fin de set pendant un tutoriel (chrono, K.O.) ne compte comme réussite que si tout est fait.
                MatchOutcomeSummary o = GameSession.LastOutcome;
                o.Valid = true;
                o.P1Won = _eval != null && _eval.Completed;
                o.Draw = false;
                GameSession.LastOutcome = o;
                if (_dummy != null) _dummy.Attacking = false;
                _match.SimulationEnabled = false;
            }
            if (_match.Hud != null) _match.Hud.HideHint();
            _hints.Clear();
            if (_overlay != null) _overlay.gameObject.SetActive(false);
            _returnTimer = _tutorial != null ? 0.3f : ReturnDelay;
        }

        void LeaveToMenu()
        {
            if (_left) return;
            _left = true;
            // GoToMenu recopie Outcome dans LastOutcome : on réapplique la correction du tutoriel ensuite
            // (le chargement de scène n'a lieu qu'à la frame suivante).
            MatchOutcomeSummary corrected = GameSession.LastOutcome;
            _match.GoToMenu();
            if (_tutorial != null) GameSession.LastOutcome = corrected;
        }

        /// <summary>Bouton « Quitter » du tutoriel : le nœud n'est pas validé (l'histoire propose de recommencer).</summary>
        void QuitTutorial()
        {
            if (_left) return;
            MatchOutcomeSummary o = _match.BuildOutcome();
            o.Valid = true;
            o.P1Won = false;
            o.Draw = false;
            GameSession.LastOutcome = o;
            AudioDirector.Sfx(SfxId.UiBack, 0.9f, 0f);
            _left = true;
            _match.GoToMenu();
        }

        // ---------- Superposition du tutoriel ----------

        void BuildTutorialOverlay()
        {
            _overlay = StoryUi.OverlayCanvas(transform, "TutorielSurimpression", OverlaySortingOrder);
            StoryUi.EnsureEventSystem();
            var root = (RectTransform)_overlay.transform;

            Image panel = StoryUi.Image(root, "Panneau", new Color(0f, 0f, 0f, 0.62f), new Vector2(0.5f, 1f), new Vector2(0f, -215f),
                new Vector2(1200f, 200f));
            panel.raycastTarget = false;
            Transform p = panel.transform;

            _tutTitle = StoryUi.Text(p, "Titre", "", 26, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(24f, -14f), new Vector2(880f, 34f));
            _tutTitle.color = StoryUi.Gold;
            _tutInstruction = StoryUi.Text(p, "Consigne", "", 40, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(24f, -54f),
                new Vector2(880f, 90f), wrap: true);
            _tutInstruction.fontStyle = FontStyle.Bold;
            _tutBar = StoryUi.Bar(p, "Progression", new Vector2(0f, 0f), new Vector2(24f, 22f), new Vector2(640f, 26f), StoryUi.Accent, 0f);
            _tutProgress = StoryUi.Text(p, "ProgressionTexte", "", 30, TextAnchor.LowerLeft, new Vector2(0f, 0f), new Vector2(684f, 16f),
                new Vector2(220f, 40f));

            _skipButton = StoryUi.Button(p, "Passer", "PASSER L'ÉTAPE", 26, new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(260f, 72f),
                new Color(0.25f, 0.2f, 0.4f, 0.95f), () => { if (_eval != null) _eval.SkipStep(); });
            StoryUi.Button(p, "Quitter", "QUITTER", 26, new Vector2(1f, 0f), new Vector2(-20f, 20f), new Vector2(260f, 72f),
                new Color(0.3f, 0.3f, 0.34f, 0.95f), QuitTutorial);
        }

        void RefreshTutorialOverlay()
        {
            if (_overlay == null || _eval == null || !_overlay.gameObject.activeSelf) return;

            int stepNumber = Mathf.Min(_eval.StepIndex + 1, _eval.StepCount);
            string title = _tutorial.Title + "  ·  étape " + stepNumber + "/" + _eval.StepCount;
            string instruction;
            string progress;
            float ratio;
            Color instructionColor;
            if (_eval.Completed)
            {
                instruction = "Tutoriel réussi !";
                progress = "";
                ratio = 1f;
                instructionColor = StoryUi.Success;
            }
            else if (_eval.IsPraising)
            {
                instruction = _eval.PraiseText;
                progress = _eval.ProgressLabel;
                ratio = 1f;
                instructionColor = StoryUi.Gold;
            }
            else
            {
                instruction = _eval.CurrentStep != null ? _eval.CurrentStep.Instruction : "";
                progress = _eval.ProgressLabel;
                ratio = _eval.ProgressRatio;
                instructionColor = Color.white;
            }

            if (title != _shownTitle) { _shownTitle = title; _tutTitle.text = title; }
            if (instruction != _shownInstruction) { _shownInstruction = instruction; _tutInstruction.text = instruction; }
            if (progress != _shownProgress) { _shownProgress = progress; _tutProgress.text = progress; }
            _tutInstruction.color = instructionColor;
            _tutBar.fillAmount = ratio;
            _skipButton.interactable = !_eval.Completed;
        }
    }
}
