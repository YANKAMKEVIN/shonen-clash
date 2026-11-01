using System;
using System.Collections.Generic;
using ShonenClash.Core;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Combat;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShonenClash.Game
{
    /// <summary>
    /// Orchestre un set (manches, mort subite) : échantillonne les intentions, fait avancer <see cref="SetModel"/> à pas fixe,
    /// applique les mouvements, distribue les événements du noyau (VFX, sons, HUD) et pilote chaque frame le visuel
    /// (combattants, projectiles, cinématique d'ultime).
    ///
    /// Boucle : accumulateur à pas fixe (1/60 s) dans <c>Update</c>. Le temps accumulé est le temps de jeu
    /// (<c>Time.deltaTime</c>, accéléré en autotest) ; pendant une cinématique d'ultime, c'est le temps réel, car le ralenti
    /// (<c>Time.timeScale</c> &lt; 1) n'est qu'un effet de rendu et la durée de la séquence doit rester celle du noyau.
    ///
    /// <see cref="SimulationEnabled"/> = faux : le noyau n'est pas tiqué (client PvP), le visuel suit
    /// <see cref="FighterController.ApplyExternalState"/> et les événements reçus via <see cref="DispatchEvents"/>.
    /// </summary>
    public sealed class MatchManager : MonoBehaviour
    {
        /// <summary>Ticks maximum par frame (évite la spirale après un gel ou en autotest accéléré).</summary>
        public const int MaxTicksPerFrame = 8;

        public SetModel Set { get; private set; }
        public MatchModel Model => Set != null ? Set.Match : null;
        public FighterController P1 { get; private set; }
        public FighterController P2 { get; private set; }
        public HudController Hud { get; set; }
        public ArenaCamera CameraRig { get; set; }
        public ProjectileView Projectiles { get; private set; }
        public UltimateDirector Ultimate { get; private set; }
        public CombatEventRouter Router { get; private set; }

        /// <summary>Emplacement du joueur local (0 = A, 1 = B côté client PvP) : vibrations, perspective du résultat.</summary>
        public int LocalSlot = 0;
        /// <summary>Faux : le noyau n'est pas tiqué (client PvP qui applique des états externes).</summary>
        public bool SimulationEnabled = true;
        /// <summary>Affiche l'écran de résultat du HUD à la fin du set (le mode histoire peut le désactiver et écouter <see cref="Finished"/>).</summary>
        public bool ShowResultOnFinish = true;

        public bool IsPaused { get; private set; }
        public bool IsFinished { get; private set; }
        /// <summary>Résumé du set terminé (aussi copié dans <see cref="GameSession.LastOutcome"/>).</summary>
        public MatchOutcomeSummary Outcome { get; private set; }
        /// <summary>Nombre de ticks simulés depuis <see cref="Begin"/>.</summary>
        public int TickCount { get; private set; }

        /// <summary>Fin du set (une fois).</summary>
        public event Action<MatchOutcomeSummary> Finished;
        /// <summary>Juste avant chaque tick du noyau (injection d'intentions, enregistrement).</summary>
        public event Action BeforeTick;
        /// <summary>Juste après chaque tick du noyau et la distribution de ses événements.</summary>
        public event Action AfterTick;
        /// <summary>Chaque événement du noyau (ou reçu du réseau), après les retours visuels et sonores.</summary>
        public event Action<MatchEvent> EventRaised;
        /// <summary>
        /// Chaque frame, après les ticks et avant la mise à jour du visuel : le client PvP y applique les états reçus
        /// (<see cref="FighterController.ApplyExternalState"/>, <see cref="ProjectileView.Report"/>, <see cref="UltimateDirector.SetExternalState"/>).
        /// </summary>
        public event Action BeforeVisualUpdate;

        float _accumulator;
        float _savedTimeScale = 1f;
        float _resultDelay = -1f;

        /// <summary>
        /// Démarre le set. <paramref name="cameraRig"/> sert aux plans d'ultime et au cadrage des projectiles ;
        /// <paramref name="fallbackLit"/> est le matériau URP Lit de repli des effets (GameBootstrap.BaseMaterial).
        /// </summary>
        public void Begin(FighterController p1, FighterController p2, SetModel set, ArenaCamera cameraRig = null, Material fallbackLit = null)
        {
            if (p1 == null || p2 == null || set == null) throw new ArgumentNullException(p1 == null ? nameof(p1) : p2 == null ? nameof(p2) : nameof(set));
            if (cameraRig != null) CameraRig = cameraRig;
            if (fallbackLit != null) FallbackLit = fallbackLit;
            P1 = p1;
            P2 = p2;
            Set = set;
            p1.Target = p2;
            p2.Target = p1;
            set.Match.AutoIntegrate = false;
            Router = new CombatEventRouter(this);
            Projectiles = ProjectileView.Create(p1, p2, FallbackLit);
            Ultimate = UltimateDirector.Create(this, CameraRig, FallbackLit);
            IsFinished = false;
            _accumulator = 0f;
            TickCount = 0;
        }

        /// <summary>Matériau de repli pour les effets créés ici (renseigné par GameBootstrap).</summary>
        public Material FallbackLit { get; private set; }

        public FighterController Get(int slot) => slot == 0 ? P1 : slot == 1 ? P2 : null;
        public FighterController LocalFighter => Get(LocalSlot);
        public bool IsLocalSlot(int slot) => slot == LocalSlot;

        // ------------------------------------------------------------------ boucle

        void Update()
        {
            if (Set == null || P1 == null || P2 == null) return;

            if (!IsPaused && SimulationEnabled)
            {
                MatchModel m = Set.Match;
                float frame = m.CinematicActive ? Time.unscaledDeltaTime : Time.deltaTime;
                _accumulator += Mathf.Min(frame, MatchModel.FixedStep * MaxTicksPerFrame);
                int ticks = 0;
                while (_accumulator >= MatchModel.FixedStep && ticks < MaxTicksPerFrame)
                {
                    _accumulator -= MatchModel.FixedStep;
                    ticks++;
                    StepOnce();
                }
                if (ticks >= MaxTicksPerFrame) _accumulator = 0f;
            }

            BeforeVisualUpdate?.Invoke();
            float dt = Time.deltaTime;
            P1.UpdateVisual(dt);
            P2.UpdateVisual(dt);
            if (Projectiles != null)
            {
                if (SimulationEnabled) Projectiles.SyncFromModel(Set.Match);
                Projectiles.UpdateVisual(dt);
                if (CameraRig != null) CameraRig.ProjectileFocus = Projectiles.AnyInFlight;
            }
            if (Ultimate != null) Ultimate.Tick();

            if (_resultDelay > 0f)
            {
                _resultDelay -= Time.unscaledDeltaTime;
                if (_resultDelay <= 0f && Hud != null && ShowResultOnFinish) Hud.ShowResult(Outcome);
            }
        }

        void StepOnce()
        {
            const float dt = MatchModel.FixedStep;
            BeforeTick?.Invoke();
            FighterIntent ia = P1.SampleIntent(dt);
            FighterIntent ib = P2.SampleIntent(dt);
            Set.Tick(ia, ib, dt);
            TickCount++;
            P1.ApplyMotion(dt);
            P2.ApplyMotion(dt);
            DispatchEvents(Set.Events);
            AfterTick?.Invoke();
            UpdateMusicIntensity();
        }

        /// <summary>
        /// Distribue une liste d'événements (ceux du tick, ou ceux reçus de l'hôte côté client PvP) :
        /// VFX, sons, vibrations, HUD, puis <see cref="EventRaised"/>.
        /// </summary>
        public void DispatchEvents(IReadOnlyList<MatchEvent> events)
        {
            if (events == null || Router == null) return;
            for (int i = 0; i < events.Count; i++)
            {
                MatchEvent e = events[i];
                Router.Dispatch(in e);
                EventRaised?.Invoke(e);
            }
        }

        // ------------------------------------------------------------------ pause, fin

        /// <summary>Gèle la simulation et le rendu (Time.timeScale = 0) ; le HUD continue en temps réel.</summary>
        public void Pause(bool paused)
        {
            if (paused == IsPaused) return;
            IsPaused = paused;
            if (paused)
            {
                _savedTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            else Time.timeScale = _savedTimeScale > 0f ? _savedTimeScale : 1f;
            if (P1 != null && P1.Source is PlayerIntentSource s1) s1.InputEnabled = !paused;
            if (P2 != null && P2.Source is PlayerIntentSource s2) s2.InputEnabled = !paused;
        }

        /// <summary>Appelé par le routeur à l'événement SetFinished du noyau local.</summary>
        public void OnSetFinished()
        {
            if (IsFinished) return;
            Finish(BuildOutcome());
        }

        /// <summary>Client PvP : fin du set annoncée par l'hôte (résumé du point de vue de P1 = A).</summary>
        public void FinishExternal(MatchOutcomeSummary outcome)
        {
            if (IsFinished) return;
            outcome.Valid = true;
            Finish(outcome);
        }

        void Finish(MatchOutcomeSummary outcome)
        {
            IsFinished = true;
            Outcome = outcome;
            GameSession.LastOutcome = outcome;
            int winner = WinnerOf(outcome);
            AudioDirector.Sfx(winner < 0 ? SfxId.Ko : winner == LocalSlot ? SfxId.Victory : SfxId.Defeat, 1f, 0f);
            Debug.Log($"[ShonenClash] Fin du set : {Describe()} ; manches {outcome.P1Rounds}-{outcome.P2Rounds} ; {outcome.DurationSeconds:0.0} s");
            _resultDelay = 1.6f;
            if (outcome.Draw) MusicDirector.Stop(0.5f);
            else MusicDirector.Play((outcome.P1Won ? 0 : 1) == LocalSlot ? MusicThemes.Victory : MusicThemes.Defeat, 0.3f);
            Finished?.Invoke(outcome);
        }

        /// <summary>Vainqueur d'un résumé : 0 = A, 1 = B, -1 = nul.</summary>
        public static int WinnerOf(MatchOutcomeSummary o) => o.Draw ? -1 : o.P1Won ? 0 : 1;

        /// <summary>Résumé du set du point de vue de P1 (contrat <see cref="MatchOutcomeSummary"/>).</summary>
        public MatchOutcomeSummary BuildOutcome()
        {
            var o = new MatchOutcomeSummary();
            if (Set == null) return o;
            FighterModel a = Set.Match.A;
            o.Valid = true;
            o.P1Won = Set.SetWinner == 0;
            o.Draw = Set.SetWinner < 0;
            o.P1Rounds = Set.WinsA;
            o.P2Rounds = Set.WinsB;
            o.P1HpRatioEnd = a.View.HpRatio;
            o.P1MaxCombo = a.BestComboHits;
            o.P1ComboGrade = GradeOf(a.BestComboRank);
            o.HitsLanded = a.HitsLanded;
            o.HitsTaken = a.HitsTaken;
            float total = 0f;
            for (int i = 0; i < Set.Results.Count; i++) total += Set.Results[i].Elapsed;
            o.DurationSeconds = total;
            o.Disconnected = false;
            return o;
        }

        /// <summary>Rang de combo → note 0 (D) … 4 (S).</summary>
        public static int GradeOf(ComboRank rank)
        {
            switch (rank)
            {
                case ComboRank.S: return 4;
                case ComboRank.A: return 3;
                case ComboRank.B: return 2;
                case ComboRank.C: return 1;
                default: return 0;
            }
        }

        public string Describe()
        {
            if (!IsFinished) return string.Empty;
            int winner = WinnerOf(Outcome);
            if (winner < 0) return "Égalité";
            FighterController w = Get(winner);
            return (w != null ? w.DisplayName : "?") + " gagne";
        }

        /// <summary>Rejoue le même combat (même configuration GameSession).</summary>
        public void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Retour au menu (après avoir rempli GameSession.LastOutcome). Rejoue l'arène si la scène Menu manque au build.</summary>
        public void GoToMenu()
        {
            Time.timeScale = 1f;
            if (IsFinished) GameSession.LastOutcome = Outcome;
            if (Application.CanStreamedLevelBeLoaded(GameSession.MenuScene)) SceneManager.LoadScene(GameSession.MenuScene);
            else
            {
                Debug.LogWarning("[ShonenClash] Scène Menu absente du build : on rejoue l'arène.");
                Restart();
            }
        }

        void OnDestroy()
        {
            if (IsPaused) Time.timeScale = 1f;
        }

        int _musicLevel = -1;
        /// <summary>Palier d'intensité musicale selon les PV les plus bas et la mort subite (appel seulement au changement).</summary>
        void UpdateMusicIntensity()
        {
            if (Model == null || P1 == null || P2 == null || P1.Model == null || P2.Model == null) return;
            float low = Mathf.Min(P1.Model.View.HpRatio, P2.Model.View.HpRatio);
            int level = Model.Phase == MatchPhase.SuddenDeath || low < 0.3f ? 2 : low < 0.6f ? 1 : 0;
            if (level == _musicLevel) return;
            _musicLevel = level;
            MusicDirector.SetIntensity(level == 2 ? 1f : level == 1 ? 0.5f : 0f);
        }
    }
}
