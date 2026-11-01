using System;

namespace ShonenClash.Core
{
    public enum MatchPhase { Intro, Fighting, Finished }

    /// <summary>Un round : deux combattants, un timer, des conditions de victoire.</summary>
    public sealed class MatchModel
    {
        public const float FixedStep = 1f / 60f;

        public FighterModel A { get; }
        public FighterModel B { get; }
        public float RoundSeconds { get; }
        public float IntroSeconds { get; set; } = 1.2f;
        public float TimeLeft { get; private set; }
        public float Elapsed { get; private set; }
        public MatchPhase Phase { get; private set; } = MatchPhase.Intro;
        /// <summary>0 = A, 1 = B, -1 = pas encore / égalité.</summary>
        public int Winner { get; private set; } = -1;
        public bool IsDraw { get; private set; }
        /// <summary>Quand vrai, le modèle intègre lui-même les positions et sépare les capsules (tests, autotest).</summary>
        public bool AutoIntegrate { get; set; } = true;

        public HitOutcome LastOutcomeA { get; private set; }
        public HitOutcome LastOutcomeB { get; private set; }

        public MatchModel(FighterModel a, FighterModel b, float roundSeconds = 90f)
        {
            A = a ?? throw new ArgumentNullException(nameof(a));
            B = b ?? throw new ArgumentNullException(nameof(b));
            RoundSeconds = roundSeconds;
            TimeLeft = roundSeconds;
        }

        public Planar DirectionAToB
        {
            get
            {
                Planar d = B.Position - A.Position;
                return d.Magnitude > 1e-4f ? d.Normalized : A.Facing;
            }
        }

        public void Tick(in FighterIntent intentA, in FighterIntent intentB, float dt)
        {
            Elapsed += dt;
            Planar dirAB = DirectionAToB;

            FighterIntent ia = intentA, ib = intentB;
            if (Phase != MatchPhase.Fighting) { ia = FighterIntent.None; ib = FighterIntent.None; }

            A.Tick(ia, dirAB, dt);
            B.Tick(ib, -dirAB, dt);

            LastOutcomeA = CombatResolver.TryHit(A, B);
            LastOutcomeB = CombatResolver.TryHit(B, A);

            if (AutoIntegrate)
            {
                A.Integrate(dt);
                B.Integrate(dt);
                Separate();
            }

            switch (Phase)
            {
                case MatchPhase.Intro:
                    if (Elapsed >= IntroSeconds) Phase = MatchPhase.Fighting;
                    break;
                case MatchPhase.Fighting:
                    TimeLeft = Math.Max(0f, TimeLeft - dt);
                    Resolve();
                    break;
            }
        }

        void Resolve()
        {
            bool aDead = !A.IsAlive, bDead = !B.IsAlive;
            if (aDead && bDead) Finish(-1, true);
            else if (bDead) Finish(0, false);
            else if (aDead) Finish(1, false);
            else if (TimeLeft <= 0f)
            {
                float ra = A.View.HpRatio, rb = B.View.HpRatio;
                if (Math.Abs(ra - rb) < 1e-4f) Finish(-1, true);
                else Finish(ra > rb ? 0 : 1, false);
            }
        }

        void Finish(int winner, bool draw)
        {
            Phase = MatchPhase.Finished;
            Winner = winner;
            IsDraw = draw;
        }

        void Separate()
        {
            Planar d = B.Position - A.Position;
            float minDist = A.Stats.Radius + B.Stats.Radius;
            float dist = d.Magnitude;
            if (dist >= minDist) return;
            Planar push = (dist < 1e-4f ? new Planar(0f, 1f) : d.Normalized) * ((minDist - dist) * 0.5f);
            A.SetPosition(A.Position - push);
            B.SetPosition(B.Position + push);
        }
    }
}
