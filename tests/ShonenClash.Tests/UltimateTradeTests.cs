using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using static ShonenClash.Tests.TestKit;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Échange d'ultimes (décision de Kevin, 23 nov.) : deux ultimes qui touchent sur le même tick passent tous les deux,
    /// l'un après l'autre (A montré en premier), et le K.O. éventuel n'est jugé qu'après les deux cinématiques.
    /// </summary>
    public class UltimateTradeTests
    {
        static readonly FighterIntent Ult = new FighterIntent { UltimatePressed = true };

        static MatchModel Trade(out FighterModel a, out FighterModel b, float hpA = -1f, float hpB = -1f, float round = 90f)
        {
            a = Fighter(0f, 0f);
            b = Fighter(0f, 2f);
            a.Ultimate = UltimateRush();
            b.Ultimate = UltimateRush();
            a.SetUltimateGauge(FighterModel.UltimateBarsMax);
            b.SetUltimateGauge(FighterModel.UltimateBarsMax);
            var m = Fighting(a, b, round);
            if (hpA >= 0f) a.SetHp(hpA);
            if (hpB >= 0f) b.SetHp(hpB);
            return m;
        }

        /// <summary>Appui simultané, puis 10 s de jeu ; rend tous les événements.</summary>
        static List<MatchEvent> Play(MatchModel m, List<int> ownersSeen = null)
        {
            var events = new List<MatchEvent>();
            m.Tick(Ult, Ult, Dt);
            events.AddRange(m.Events);
            for (int i = 0; i < Ticks(10f); i++)
            {
                if (ownersSeen != null && m.CinematicActive && (ownersSeen.Count == 0 || ownersSeen[ownersSeen.Count - 1] != m.CinematicOwner))
                    ownersSeen.Add(m.CinematicOwner);
                m.Tick(FighterIntent.None, FighterIntent.None, Dt);
                events.AddRange(m.Events);
            }
            return events;
        }

        [Test]
        public void Both_ultimates_pass_one_after_the_other_and_the_timer_stays_frozen()
        {
            var m = Trade(out var a, out var b, hpA: 900f, hpB: 900f);
            var owners = new List<int>();
            var events = new List<MatchEvent>();
            m.Tick(Ult, Ult, Dt);
            events.AddRange(m.Events);
            int guard = 0;
            while (!m.CinematicActive && guard++ < Ticks(2f)) { m.Tick(FighterIntent.None, FighterIntent.None, Dt); events.AddRange(m.Events); }
            Assert.That(m.CinematicActive, Is.True, "scénario : les ultimes touchent");
            Assert.That(m.CinematicOwner, Is.EqualTo(0), "A est montré en premier");
            Assert.That(m.UltimateTradePending, Is.True, "le second attend son tour");
            Assert.That(Count(events, MatchEventType.CinematicStarted), Is.EqualTo(1));
            Assert.That(Count(events, MatchEventType.UltimateMissed), Is.EqualTo(0), "aucun ultime perdu dans le choc");
            float timeLeft = m.TimeLeft;

            for (int i = 0; i < Ticks(9f); i++)
            {
                if (m.CinematicActive && (owners.Count == 0 || owners[owners.Count - 1] != m.CinematicOwner)) owners.Add(m.CinematicOwner);
                if (m.CinematicActive) Assert.That(m.TimeLeft, Is.EqualTo(timeLeft), "chrono gelé pendant les deux cinématiques");
                m.Tick(FighterIntent.None, FighterIntent.None, Dt);
                events.AddRange(m.Events);
            }

            Assert.That(owners, Is.EqualTo(new[] { 0, 1 }), "A puis B");
            Assert.That(Count(events, MatchEventType.CinematicStarted), Is.EqualTo(2));
            Assert.That(Count(events, MatchEventType.CinematicEnded), Is.EqualTo(2));
            Assert.That(Count(events, MatchEventType.Knockdown), Is.EqualTo(2), "un renversement chacun, pas de double compte");
            Assert.That(a.Hp, Is.EqualTo(600f).Within(1e-3f));
            Assert.That(b.Hp, Is.EqualTo(600f).Within(1e-3f));
            Assert.That(a.UltimatesLanded, Is.EqualTo(1));
            Assert.That(b.UltimatesLanded, Is.EqualTo(1));
            Assert.That(a.UltimateGauge, Is.LessThan(FighterModel.UltimateBarsMax), "jauges consommées");
            Assert.That(m.UltimateTradePending, Is.False);
            Assert.That(m.CinematicActive, Is.False);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Fighting));
            Assert.That(a.InCinematic || b.InCinematic, Is.False);
        }

        [Test]
        public void Both_fighters_are_knocked_down_once_the_trade_is_over()
        {
            var m = Trade(out var a, out var b, hpA: 900f, hpB: 900f);
            m.Tick(Ult, Ult, Dt);
            int ended = 0;
            for (int i = 0; i < Ticks(9f) && ended < 2; i++)
            {
                m.Tick(FighterIntent.None, FighterIntent.None, Dt);
                foreach (var e in m.Events) if (e.Type == MatchEventType.CinematicEnded) ended++;
            }
            Assert.That(ended, Is.EqualTo(2));
            Assert.That(a.State, Is.EqualTo(FighterState.Knockdown));
            Assert.That(b.State, Is.EqualTo(FighterState.Knockdown), "le lanceur du second reprend la chute du premier");
            Planar before = b.Position;
            m.Tick(FighterIntent.None, FighterIntent.None, Dt);
            Assert.That(Planar.Distance(before, b.Position), Is.GreaterThan(1e-4f), "avec son recul");
        }

        [Test]
        public void Two_lethal_ultimates_end_in_a_double_ko_only_after_both_cinematics()
        {
            var m = Trade(out var a, out var b, hpA: 200f, hpB: 200f);
            m.Tick(Ult, Ult, Dt);
            int finishedDuringFirstOrSecond = 0, ended = 0, roundFinished = 0;
            for (int i = 0; i < Ticks(10f); i++)
            {
                m.Tick(FighterIntent.None, FighterIntent.None, Dt);
                foreach (var e in m.Events)
                {
                    if (e.Type == MatchEventType.CinematicEnded) ended++;
                    if (e.Type == MatchEventType.RoundFinished) { roundFinished++; if (ended < 2) finishedDuringFirstOrSecond++; }
                }
                if (ended == 1 && m.CinematicActive)
                {
                    Assert.That(m.CinematicOwner, Is.EqualTo(1));
                    Assert.That(b.IsAlive, Is.False, "B est K.O. mais son ultime passe quand même");
                    Assert.That(b.Hp, Is.EqualTo(0f));
                    Assert.That(m.Phase, Is.EqualTo(MatchPhase.Fighting), "le K.O. attend la fin de l'échange");
                }
            }
            Assert.That(ended, Is.EqualTo(2));
            Assert.That(roundFinished, Is.EqualTo(1));
            Assert.That(finishedDuringFirstOrSecond, Is.EqualTo(0));
            Assert.That(a.IsAlive || b.IsAlive, Is.False);
            Assert.That(m.IsDraw, Is.True, "double K.O. : nul");
            Assert.That(m.Winner, Is.EqualTo(-1));
            Assert.That(b.State, Is.EqualTo(FighterState.Dead), "le lanceur K.O. reste à terre");
        }

        [TestCase(200f, 900f, 0)]   // B tombe sous le premier ultime, le sien touche quand même : A gagne
        [TestCase(900f, 200f, 1)]   // miroir : A survit au premier, tombe sous le second
        public void The_order_of_display_does_not_decide_the_winner(float hpB, float hpA, int expectedWinner)
        {
            var m = Trade(out var a, out var b, hpA: hpA, hpB: hpB);
            Play(m);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(m.Winner, Is.EqualTo(expectedWinner));
            Assert.That(m.WonByKo, Is.True);
            FighterModel winner = m.Get(expectedWinner);
            Assert.That(winner.Hp, Is.EqualTo(600f).Within(1e-3f), "le vainqueur a bien encaissé l'ultime adverse");
        }

        [Test]
        public void A_trade_on_the_time_up_tick_cancels_both_ultimates()
        {
            // Nombre de ticks jusqu'au démarrage de la cinématique, mesuré à blanc.
            var dry = Trade(out _, out _);
            dry.Tick(Ult, Ult, Dt);
            int k = 1;
            while (!dry.CinematicActive && k < Ticks(3f)) { dry.Tick(FighterIntent.None, FighterIntent.None, Dt); k++; }

            var m = Trade(out var a, out var b, hpA: 500f, hpB: 900f, round: (k - 0.5f) * Dt);
            var events = Play(m);
            Assert.That(Count(events, MatchEventType.CinematicStarted), Is.EqualTo(1), "le second ne démarre pas après le gong");
            Assert.That(a.Hp, Is.EqualTo(500f));
            Assert.That(b.Hp, Is.EqualTo(900f));
            Assert.That(m.Winner, Is.EqualTo(1), "résultat au temps inchangé");
            Assert.That(m.UltimateTradePending, Is.False);
            Assert.That(a.InCinematic || b.InCinematic || m.CinematicActive, Is.False);
            Assert.That(a.State, Is.Not.EqualTo(FighterState.Ultimate));
            Assert.That(b.State, Is.Not.EqualTo(FighterState.Ultimate));
        }

        [Test]
        public void An_ultimate_projectile_landing_on_the_tick_a_rush_ultimate_connects_also_passes()
        {
            // A : ruée ultime ; B : tir ultime lancé avec un décalage. On cherche le décalage où les deux touchent ensemble.
            bool found = false;
            for (int offset = -60; offset <= 60 && !found; offset++)
            {
                var a = Fighter(0f, 0f);
                var b = Fighter(0f, 5f);
                a.Ultimate = UltimateRush(range: 8f);
                b.Ultimate = UltimateProjectile();
                a.SetUltimateGauge(FighterModel.UltimateBarsMax);
                b.SetUltimateGauge(FighterModel.UltimateBarsMax);
                a.SetHp(900f);
                b.SetHp(900f);
                var m = Fighting(a, b);
                int startA = offset < 0 ? -offset : 0, startB = offset < 0 ? 0 : offset;
                var events = new List<MatchEvent>();
                bool tradeSeen = false;
                for (int t = 0; t < Ticks(12f); t++)
                {
                    m.Tick(t == startA ? Ult : FighterIntent.None, t == startB ? Ult : FighterIntent.None, Dt);
                    events.AddRange(m.Events);
                    if (m.UltimateTradePending) tradeSeen = true;
                }
                if (!tradeSeen) continue;
                found = true;
                Assert.That(Count(events, MatchEventType.CinematicStarted), Is.EqualTo(2), $"décalage {offset}");
                Assert.That(a.UltimatesLanded + b.UltimatesLanded, Is.EqualTo(2));
                Assert.That(a.Hp, Is.LessThan(900f));
                Assert.That(b.Hp, Is.LessThan(900f));
            }
            Assert.That(found, Is.True, "aucun décalage ne fait toucher la ruée et le tir sur le même tick");
        }
    }
}
