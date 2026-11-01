using System;
using ShonenClash.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShonenClash.Game
{
    /// <summary>Orchestre un round : échantillonne les intentions, fait avancer le modèle, applique les mouvements.</summary>
    public sealed class MatchManager : MonoBehaviour
    {
        public FighterController A { get; private set; }
        public FighterController B { get; private set; }
        public MatchModel Match { get; private set; }
        public bool PlayerIsA = true;
        public float FightBannerLeft { get; private set; }

        public event Action<MatchModel> Finished;
        bool _finishedRaised;
        bool _fightBannerShown;

        public void Begin(FighterController a, FighterController b, float roundSeconds)
        {
            A = a;
            B = b;
            a.Target = b;
            b.Target = a;
            Match = new MatchModel(a.Model, b.Model, roundSeconds) { AutoIntegrate = false };
            _finishedRaised = false;
        }

        void FixedUpdate()
        {
            if (Match == null) return;
            float dt = Time.fixedDeltaTime;
            FighterIntent ia = A.SampleIntent(dt);
            FighterIntent ib = B.SampleIntent(dt);
            Match.Tick(ia, ib, dt);
            A.ApplyMotion(dt);
            B.ApplyMotion(dt);

            if (Match.LastOutcomeA != HitOutcome.Miss) OnHit(A, B, Match.LastOutcomeA);
            if (Match.LastOutcomeB != HitOutcome.Miss) OnHit(B, A, Match.LastOutcomeB);

            if (Match.Phase == MatchPhase.Fighting && !_fightBannerShown)
            {
                _fightBannerShown = true;
                FightBannerLeft = 0.8f;
            }
            if (FightBannerLeft > 0f) FightBannerLeft -= dt;

            if (Match.Phase == MatchPhase.Finished && !_finishedRaised)
            {
                _finishedRaised = true;
                Debug.Log($"[ShonenClash] Fin du round : {Describe()} ; PV {A.Model.Hp:0}/{B.Model.Hp:0} ; coups {A.Model.HitsLanded}/{B.Model.HitsLanded} ; {Match.Elapsed:0.0} s");
                Finished?.Invoke(Match);
            }
        }

        void OnHit(FighterController attacker, FighterController defender, HitOutcome outcome)
        {
            defender.OnHitReceived(outcome);
            bool playerInvolved = (PlayerIsA && (defender == A || attacker == A)) || (!PlayerIsA && (defender == B || attacker == B));
#if UNITY_ANDROID || UNITY_IOS
            if (playerInvolved && outcome != HitOutcome.Blocked) Handheld.Vibrate();
#else
            _ = playerInvolved;
#endif
        }

        public string Describe()
        {
            if (Match == null || Match.Phase != MatchPhase.Finished) return string.Empty;
            if (Match.IsDraw) return "Égalité";
            var winner = Match.Winner == 0 ? A : B;
            bool ko = !(Match.Winner == 0 ? B : A).Model.IsAlive;
            return ko ? $"K.O. ! {winner.Def.DisplayName} gagne" : $"Temps écoulé : {winner.Def.DisplayName} gagne";
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
