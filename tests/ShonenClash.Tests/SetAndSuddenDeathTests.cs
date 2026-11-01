using NUnit.Framework;
using ShonenClash.Core;
using static ShonenClash.Tests.TestKit;

namespace ShonenClash.Tests
{
    public class SetAndSuddenDeathTests
    {
        static SetModel NewSet(SetRules rules) =>
            new SetModel(Fighter(0f, -3f), Fighter(0f, 3f), rules);

        /// <summary>Tue B (ou A) et avance jusqu'à la fin de la manche.</summary>
        static void KillAndFinishRound(SetModel s, int loser)
        {
            s.Match.Get(loser).SetHp(0f);
            for (int i = 0; i < Ticks(5f) && s.Phase == SetPhase.Round; i++) s.Tick(FighterIntent.None, FighterIntent.None, Dt);
        }

        static void WaitNextRound(SetModel s)
        {
            for (int i = 0; i < Ticks(5f) && s.Phase == SetPhase.RoundOver; i++) s.Tick(FighterIntent.None, FighterIntent.None, Dt);
        }

        [Test]
        public void Versus_set_is_won_with_two_rounds()
        {
            var s = NewSet(SetRules.Versus);
            Assert.That(s.Rules.RoundsToWin, Is.EqualTo(2));
            Assert.That(s.Match.RoundSeconds, Is.EqualTo(90f));
            KillAndFinishRound(s, 1);
            Assert.That(s.Phase, Is.EqualTo(SetPhase.RoundOver));
            Assert.That(s.WinsA, Is.EqualTo(1));
            Assert.That(s.Results[0].ByKo, Is.True);

            WaitNextRound(s);
            Assert.That(s.Phase, Is.EqualTo(SetPhase.Round));
            Assert.That(s.Round, Is.EqualTo(2));
            Assert.That(s.Match.Phase, Is.EqualTo(MatchPhase.Intro));
            Assert.That(s.Match.B.IsAlive, Is.True);
            Assert.That(s.Match.B.Hp, Is.EqualTo(s.Match.B.Stats.MaxHp));
            Assert.That(s.Match.A.Position.Z, Is.EqualTo(-3f).Within(1e-3f), "retour aux positions de départ");

            KillAndFinishRound(s, 0);
            Assert.That(s.WinsB, Is.EqualTo(1));
            WaitNextRound(s);
            KillAndFinishRound(s, 1);
            Assert.That(s.IsFinished, Is.True);
            Assert.That(s.SetWinner, Is.EqualTo(0));
            Assert.That(s.WinsA, Is.EqualTo(2));
            Assert.That(s.Results.Count, Is.EqualTo(3));
        }

        [Test]
        public void Story_set_is_a_single_round()
        {
            var s = NewSet(SetRules.Story);
            KillAndFinishRound(s, 0);
            Assert.That(s.IsFinished, Is.True);
            Assert.That(s.SetWinner, Is.EqualTo(1));
            Assert.That(s.Round, Is.EqualTo(1));
        }

        [Test]
        public void Set_finished_event_is_emitted_once()
        {
            var s = NewSet(SetRules.Story);
            s.Match.B.SetHp(0f);
            int count = 0;
            for (int i = 0; i < Ticks(4f); i++)
            {
                s.Tick(FighterIntent.None, FighterIntent.None, Dt);
                foreach (var e in s.Events) if (e.Type == MatchEventType.SetFinished) { count++; Assert.That(e.Fighter, Is.EqualTo(0)); }
            }
            Assert.That(count, Is.EqualTo(1));
        }

        [Test]
        public void Draw_rounds_do_not_score_and_the_set_is_drawn_after_max_rounds()
        {
            var rules = new SetRules { RoundSeconds = 1f, SuddenDeathSeconds = 0f, RoundOverSeconds = 0.5f, MaxRounds = 3 };
            var s = NewSet(rules);
            for (int i = 0; i < Ticks(20f) && !s.IsFinished; i++) s.Tick(FighterIntent.None, FighterIntent.None, Dt);
            Assert.That(s.IsFinished, Is.True);
            Assert.That(s.Results.Count, Is.EqualTo(3));
            Assert.That(s.Results[0].IsDraw, Is.True);
            Assert.That(s.WinsA + s.WinsB, Is.EqualTo(0));
            Assert.That(s.IsSetDraw, Is.True);
            Assert.That(s.SetWinner, Is.EqualTo(-1));
        }

        [Test]
        public void Ultimate_gauge_is_carried_between_rounds_unless_disabled()
        {
            var s = NewSet(SetRules.Versus);
            s.Match.A.SetUltimateGauge(2f);
            KillAndFinishRound(s, 1);
            WaitNextRound(s);
            Assert.That(s.Match.A.UltimateGauge, Is.EqualTo(2f).Within(1e-3f));
            Assert.That(s.Match.A.Energy, Is.EqualTo(s.Match.A.Stats.EnergyStart).Within(0.1f));

            var s2 = NewSet(new SetRules { CarryUltimate = false });
            s2.Match.A.SetUltimateGauge(2f);
            KillAndFinishRound(s2, 1);
            WaitNextRound(s2);
            Assert.That(s2.Match.A.UltimateGauge, Is.EqualTo(0f));
        }

        [Test]
        public void Equal_hp_at_time_up_starts_sudden_death_and_first_damage_wins()
        {
            var m = new MatchModel(Fighter(0f, -3f), Fighter(0f, 3f), 2f) { IntroSeconds = 0f };
            var events = Run(m, FighterIntent.None, FighterIntent.None, 2.2f);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.SuddenDeath));
            Assert.That(m.IsLive, Is.True);
            Assert.That(Count(events, MatchEventType.SuddenDeathStarted), Is.EqualTo(1));
            Assert.That(m.TimeLeft, Is.GreaterThan(14f).And.LessThanOrEqualTo(15f));

            m.B.ReceiveHit(10f, new Planar(0f, 1f), 0f);
            m.Tick(FighterIntent.None, FighterIntent.None, Dt);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(m.Winner, Is.EqualTo(0));
            Assert.That(m.WentToSuddenDeath, Is.True);
            Assert.That(m.WonByKo, Is.False);
        }

        [Test]
        public void Sudden_death_without_damage_ends_in_a_draw()
        {
            var m = new MatchModel(Fighter(0f, -3f), Fighter(0f, 3f), 1f) { IntroSeconds = 0f, SuddenDeathSeconds = 2f };
            Run(m, FighterIntent.None, FighterIntent.None, 1.5f);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.SuddenDeath));
            Run(m, FighterIntent.None, FighterIntent.None, 2f);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Finished));
            Assert.That(m.IsDraw, Is.True);
            Assert.That(m.Winner, Is.EqualTo(-1));
        }
    }
}
