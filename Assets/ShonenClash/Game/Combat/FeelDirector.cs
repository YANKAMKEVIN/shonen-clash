using ShonenClash.Core;
using ShonenClash.Game.Art;
using ShonenClash.Game.Flow;
using UnityEngine;

namespace ShonenClash.Game.Combat
{
    /// <summary>
    /// Rythme « anime » du combat, côté présentation uniquement : hit-stop, ralenti de K.O., secousses et plans de caméra
    /// (intro de manche, zoom de K.O., orbite de victoire), tremblement de la charge d'ultime.
    ///
    /// <b>Choix du hit-stop</b> : on ne touche pas à <c>Time.timeScale</c>. <see cref="MatchManager"/> accumule
    /// <c>Time.deltaTime</c> pour tiquer le noyau : baisser l'échelle de temps ralentirait la simulation (et l'autotest la fixe
    /// lui-même à 3, l'ultime la module déjà). À la place, une <b>horloge visuelle</b> (<see cref="VisualScale"/> : 0 pendant
    /// le gel, 0,3 pendant le ralenti de K.O., 1 sinon) est lue par <see cref="FighterController.UpdateVisual"/> :
    /// animation des mannequins gelée ou ralentie, et position du mannequin retenue derrière le corps de gameplay puis
    /// rattrapée en douceur ; la caméra (<see cref="ArenaCamera"/>) fige son cadrage pendant le gel. La simulation continue
    /// à pas fixe : aucune désynchronisation possible, et côté client PvP (<c>SimulationEnabled</c> faux) c'est identique,
    /// puisque tout part des événements distribués par <see cref="MatchManager.DispatchEvents"/>.
    ///
    /// Les minuteries tournent en temps réel (<c>Time.unscaledDeltaTime</c>) et s'arrêtent pendant la pause
    /// (<c>Time.timeScale</c> = 0). Un seul directeur par scène (<see cref="Instance"/>), créé par <see cref="CombatEventRouter"/>.
    /// </summary>
    [DefaultExecutionOrder(-20)]   // avant MatchManager : les minuteries avancent avant les ticks et le visuel de la frame
    public sealed class FeelDirector : MonoBehaviour
    {
        public static FeelDirector Instance { get; private set; }

        /// <summary>Échelle de l'horloge visuelle des combattants : 0 = gel (hit-stop), 0,3 = ralenti de K.O., 1 = normal.</summary>
        public static float VisualScale => Instance != null ? Instance._visualScale : 1f;
        /// <summary>Vrai pendant un hit-stop.</summary>
        public static bool IsHitStopped => Instance != null && Instance._hitStop > 0f;
        /// <summary>Échelle de temps des effets d'impact (ralentis pendant le K.O., jamais gelés).</summary>
        public static float EffectScale => Instance != null && Instance._slowLeft > 0f ? Instance._visualScaleNoFreeze : 1f;

        MatchManager _match;
        float _hitStop;
        float _slowLeft;
        float _visualScale = 1f, _visualScaleNoFreeze = 1f;
        float _victoryDelay = -1f;
        int _victoryWinner = -1;

        /// <summary>Nombre de hit-stops déclenchés (autotest, réglage).</summary>
        public int HitStops { get; private set; }

        public static FeelDirector Create(MatchManager match)
        {
            FeelSettings.RefreshFromEnvironment();
            FeelDirector d = Instance;
            if (d == null)
            {
                var go = new GameObject("FeelDirector");
                d = go.AddComponent<FeelDirector>();
                Instance = d;
            }
            d.Bind(match);
            if (match != null) FeelVfx.Create(match.FallbackLit);
            return d;
        }

        void Bind(MatchManager match)
        {
            if (_match == match) return;
            if (_match != null) _match.Finished -= OnFinished;
            _match = match;
            _hitStop = _slowLeft = 0f;
            _victoryDelay = -1f;
            if (_match == null) return;
            _match.Finished += OnFinished;
            // Première manche : pas d'événement RoundStarted, on lance le plan d'intro dès la création.
            MatchModel m = _match.Model;
            if (m != null && m.Phase == MatchPhase.Intro) StartIntro(m);
        }

        void OnDestroy()
        {
            if (_match != null) _match.Finished -= OnFinished;
            if (Instance == this) Instance = null;
            FeelVfx.EffectTimeScale = 1f;
        }

        // ------------------------------------------------------------------ boucle

        void Update()
        {
            bool paused = Time.timeScale <= 0f || (_match != null && _match.IsPaused);
            float dt = paused ? 0f : Time.unscaledDeltaTime;

            if (_hitStop > 0f) _hitStop -= dt;
            if (_slowLeft > 0f) _slowLeft -= dt;

            float slow = 1f;
            if (_slowLeft > 0f)
            {
                float recover = FeelSettings.KoSlowRecover;
                slow = _slowLeft > recover ? FeelSettings.KoSlowScale
                    : Mathf.Lerp(1f, FeelSettings.KoSlowScale, recover > 0f ? _slowLeft / recover : 0f);
            }
            _visualScaleNoFreeze = slow;
            _visualScale = _hitStop > 0f ? 0f : slow;
            FeelVfx.EffectTimeScale = slow;

            if (_victoryDelay > 0f)
            {
                _victoryDelay -= dt;
                if (_victoryDelay <= 0f) BeginVictoryShot();
            }

            UpdateUltimateCharge(dt);
        }

        /// <summary>Le sol tremble pendant la charge d'un ultime (startup, puis plan rapproché de la cinématique).</summary>
        void UpdateUltimateCharge(float dt)
        {
            if (_match == null || dt <= 0f || !FeelSettings.MotionAllowed) return;
            ArenaCamera cam = _match.CameraRig;
            if (cam == null) return;
            if (IsCharging(_match.P1) || IsCharging(_match.P2)) cam.AddShake(FeelSettings.ShakeUltimateCharge * dt, 0.3f);
        }

        static bool IsCharging(FighterController f) => f != null && f.IsChargingUltimate;

        // ------------------------------------------------------------------ API

        /// <summary>Gèle le rendu des combattants et de la caméra pendant <paramref name="seconds"/> (cumul : le plus long gagne).</summary>
        public void HitStop(float seconds)
        {
            if (!FeelSettings.Active || seconds <= 0f) return;
            if (seconds > _hitStop) _hitStop = seconds;
            HitStops++;
        }

        /// <summary>Secousse de caméra (trauma 0..1).</summary>
        public void Shake(float trauma)
        {
            if (!FeelSettings.MotionAllowed || _match == null || _match.CameraRig == null) return;
            _match.CameraRig.AddShake(trauma);
        }

        // ------------------------------------------------------------------ événements (appelé par le routeur après les VFX)

        public void OnEvent(in MatchEvent e, bool heavy)
        {
            if (!FeelSettings.Active) return;
            ArenaCamera cam = _match != null ? _match.CameraRig : null;
            switch (e.Type)
            {
                case MatchEventType.Hit:
                    HitStop(FeelSettings.HitStopFor(e.Amount, heavy));
                    Shake(FeelSettings.ShakeFor(e.Amount, heavy));
                    break;

                case MatchEventType.Killed:
                    HitStop(FeelSettings.HitStopMax);
                    Shake(Mathf.Max(FeelSettings.ShakeFor(e.Amount, true), 0.5f));
                    if (FeelSettings.MotionAllowed)
                    {
                        _slowLeft = FeelSettings.KoSlowSeconds + FeelSettings.KoSlowRecover;
                        if (cam != null) cam.KoZoom();
                    }
                    break;

                case MatchEventType.Blocked:
                    HitStop(FeelSettings.HitStopBlocked);
                    Shake(FeelSettings.ShakeBlocked);
                    break;

                case MatchEventType.PerfectGuard:
                    HitStop(FeelSettings.HitStopPerfectGuard);
                    Shake(FeelSettings.ShakePerfectGuard);
                    break;

                case MatchEventType.GuardBroken:
                    HitStop(FeelSettings.HitStopGuardBreak);
                    Shake(FeelSettings.ShakeGuardBreak);
                    break;

                case MatchEventType.ZoneTriggered:
                    Shake(FeelSettings.ShakeZone);
                    break;

                case MatchEventType.CinematicEnded:
                    HitStop(FeelSettings.HitStopMax);
                    Shake(FeelSettings.ShakeUltimateImpact);
                    break;

                case MatchEventType.RoundStarted:
                    if (cam != null) cam.StopShots();
                    _victoryDelay = -1f;
                    if (_match != null && _match.Model != null) StartIntro(_match.Model);
                    break;

                case MatchEventType.FightStarted:
                    if (cam != null) cam.EndIntro();
                    break;
            }
        }

        void StartIntro(MatchModel m)
        {
            if (!FeelSettings.MotionAllowed || _match == null || _match.CameraRig == null) return;
            float seconds = Mathf.Max(0.4f, m.IntroSeconds - m.PhaseTime);
            _match.CameraRig.PlayIntro(seconds);
        }

        void OnFinished(MatchOutcomeSummary outcome)
        {
            _victoryWinner = MatchManager.WinnerOf(outcome);
            if (_victoryWinner < 0 || !FeelSettings.MotionAllowed) return;
            _victoryDelay = Mathf.Max(0.01f, FeelSettings.VictoryDelay);
        }

        void BeginVictoryShot()
        {
            if (_match == null || _match.CameraRig == null) return;
            FighterController w = _match.Get(_victoryWinner);
            if (w != null) _match.CameraRig.PlayVictory(w.transform, w.Height);
        }
    }
}
