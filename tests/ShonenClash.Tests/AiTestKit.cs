using System;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>Outils partagés des tests de l'IA : agrégation de sets, mesures de comportement.</summary>
    static class AiKit
    {
        public const float Dt = MatchModel.FixedStep;

        /// <summary>Cumul des statistiques d'un personnage sur plusieurs sets.</summary>
        public sealed class Totals
        {
            public int Sets;
            public int Rounds;
            public int Wins;
            public double Seconds;
            public int Hits, Blocked, Techniques, Projectiles, Heavies, Substitutions, PerfectGuards, Ultimates, UltimatesLanded, MaxCombo;
            public double Damage;
        }

        /// <summary>Joue <paramref name="sets"/> sets de <paramref name="who"/> contre <paramref name="vs"/> (côtés alternés) et cumule les stats de <paramref name="who"/>.</summary>
        public static Totals Play(CharacterData who, AiLevel level, CharacterData vs, AiLevel vsLevel, int sets, int seed)
        {
            var t = new Totals();
            for (int k = 0; k < sets; k++)
            {
                bool swap = (k & 1) == 1;
                int s = seed + k * 101;
                SimResult r = swap
                    ? MatchSimulator.Run(vs, vsLevel, who, level, SetRules.Versus, s, 400f)
                    : MatchSimulator.Run(who, level, vs, vsLevel, SetRules.Versus, s, 400f);
                SimSideStats me = swap ? r.B : r.A;
                t.Sets++;
                t.Rounds += r.RoundsPlayed;
                if (r.Winner == (swap ? 1 : 0)) t.Wins++;
                t.Seconds += r.Duration;
                t.Hits += me.Hits; t.Blocked += me.Blocked; t.Techniques += me.Techniques; t.Projectiles += me.Projectiles;
                t.Heavies += me.Heavies; t.Substitutions += me.Substitutions; t.PerfectGuards += me.PerfectGuards;
                t.Ultimates += me.Ultimates; t.UltimatesLanded += me.UltimatesLanded;
                t.MaxCombo = Math.Max(t.MaxCombo, me.MaxCombo);
                t.Damage += me.Damage;
            }
            return t;
        }

        /// <summary>Source d'intentions qui compte les débuts d'action offensive (coup, technique, ultime) de l'IA qu'elle enveloppe.</summary>
        public sealed class AttackCounter : IIntentSource, IMatchAware
        {
            readonly ArchetypeAi _inner;
            public int Attacks;
            public AttackCounter(ArchetypeAi inner) { _inner = inner; }
            public void Attach(MatchModel match, int slot) => _inner.Attach(match, slot);
            public FighterIntent Sample(in FighterView self, in FighterView opponent, float dt)
            {
                FighterIntent i = _inner.Sample(self, opponent, dt);
                if (i.AttackPressed || i.Technique1Pressed || i.Technique2Pressed || i.Technique3Pressed || i.UltimatePressed) Attacks++;
                return i;
            }
        }

        /// <summary>
        /// Fréquence d'attaque (actions offensives lancées par seconde de combat) d'un niveau d'IA, moyennée sur le roster
        /// jouable contre des adversaires du même niveau (<paramref name="sets"/> sets par personnage).
        /// </summary>
        public static double AttackRate(AiLevel level, int sets, int seed)
        {
            double attacks = 0, seconds = 0;
            var roster = Roster.Playable;
            for (int i = 0; i < roster.Count; i++)
                for (int k = 0; k < sets; k++)
                {
                    var a = roster[i];
                    var b = roster[(i + 1 + k) % roster.Count];
                    int s = seed + i * 977 + k * 131;
                    var ca = new AttackCounter(new ArchetypeAi(a, level, s * 2 + 1));
                    var cb = new AttackCounter(new ArchetypeAi(b, level, s * 2 + 2));
                    SimResult r = MatchSimulator.Run(a, ca, b, cb, SetRules.Versus, s, 400f);
                    attacks += ca.Attacks + cb.Attacks;
                    seconds += 2 * r.Duration;
                }
            return attacks / seconds;
        }

        /// <summary>Victoires du niveau <paramref name="hi"/> contre <paramref name="lo"/> pour un même personnage des deux côtés (côtés alternés).</summary>
        public static int Duel(CharacterData c, AiLevel hi, AiLevel lo, int sets, int seed)
        {
            int w = 0;
            for (int k = 0; k < sets; k++)
            {
                bool swap = (k & 1) == 1;
                int s = seed + k;
                SimResult r = swap ? MatchSimulator.Run(c, lo, c, hi, SetRules.Versus, s, 400f)
                                   : MatchSimulator.Run(c, hi, c, lo, SetRules.Versus, s, 400f);
                if (r.Winner == (swap ? 1 : 0)) w++;
            }
            return w;
        }

        /// <summary>Mesures instantanées d'un combat simulé à la main (une manche).</summary>
        public sealed class Trace
        {
            public int Ticks, DashTicksA, GuardTicksA;
            public double DistanceSum;
            public double AverageDistance => Ticks == 0 ? 0 : DistanceSum / Ticks;
            public double DashShareA => Ticks == 0 ? 0 : (double)DashTicksA / Ticks;
        }

        /// <summary>Une manche A (IA) contre B (IA), mesure la distance moyenne et la part de dash de A.</summary>
        public static Trace TraceRound(CharacterData a, AiLevel la, CharacterData b, AiLevel lb, int seed, float maxSeconds = 90f)
        {
            FighterModel fa = a.CreateFighter(new Planar(0f, -3f));
            FighterModel fb = b.CreateFighter(new Planar(0f, 3f));
            var m = new MatchModel(fa, fb) { IntroSeconds = 0.5f };
            var aiA = new ArchetypeAi(a, la, seed);
            var aiB = new ArchetypeAi(b, lb, seed + 1);
            aiA.Attach(m, 0);
            aiB.Attach(m, 1);
            var tr = new Trace();
            int n = (int)(maxSeconds / Dt);
            for (int i = 0; i < n && m.Phase != MatchPhase.Finished; i++)
            {
                m.Tick(aiA.Sample(fa.View, fb.View, Dt), aiB.Sample(fb.View, fa.View, Dt), Dt);
                if (!m.IsLive) continue;
                tr.Ticks++;
                tr.DistanceSum += m.Distance;
                if (fa.State == FighterState.Dash) tr.DashTicksA++;
                if (fa.State == FighterState.Guard) tr.GuardTicksA++;
            }
            return tr;
        }

        /// <summary>Intention neutre pour un adversaire passif.</summary>
        public static FighterIntent Idle => FighterIntent.None;
    }
}
