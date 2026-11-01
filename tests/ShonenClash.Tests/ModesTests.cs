using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Modes;
using ShonenClash.Core.Progression;

namespace ShonenClash.Tests
{
    /// <summary>Modes Arcade, Survie, Entraînement et difficulté d'histoire (logique pure de Core/Modes).</summary>
    public class ModesTests
    {
        static readonly string[] Arenas = { "noyau", "dojo", "village", "seireitei", "port" };

        static List<string> Playable() => ArcadeLadder.PlayableIds();

        // ------------------------------------------------------------------ tirage de la tournée

        [Test]
        public void Ladder_HasEightFights_SevenDistinctOpponents_AndBossLast()
        {
            List<ArcadeFight> fights = ArcadeLadder.Build(Roster.Kevin, Playable(), Arenas, 42);
            Assert.That(fights.Count, Is.EqualTo(ArcadeLadder.FightCount));
            var seen = new HashSet<string>();
            for (int i = 0; i < 7; i++)
            {
                Assert.That(fights[i].IsBoss, Is.False);
                Assert.That(fights[i].OpponentId, Is.Not.EqualTo(Roster.Kevin), "le joueur ne s'affronte pas lui-même");
                Assert.That(fights[i].OpponentId, Is.Not.EqualTo(Roster.GardienNoyau));
                Assert.That(seen.Add(fights[i].OpponentId), Is.True, "adversaire en double : " + fights[i].OpponentId);
                Assert.That(Roster.TryGet(fights[i].OpponentId, out _), Is.True);
            }
            Assert.That(fights[7].IsBoss, Is.True);
            Assert.That(fights[7].OpponentId, Is.EqualTo(Roster.GardienNoyau));
            Assert.That(fights[7].ArenaId, Is.EqualTo("noyau"));
            for (int i = 0; i < fights.Count; i++) Assert.That(fights[i].Index, Is.EqualTo(i));
        }

        [Test]
        public void Ladder_IsDeterministicForASeed_AndVariesWithTheSeed()
        {
            List<ArcadeFight> a = ArcadeLadder.Build(Roster.Goku, Playable(), Arenas, 7);
            List<ArcadeFight> b = ArcadeLadder.Build(Roster.Goku, Playable(), Arenas, 7);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.That(b[i].OpponentId, Is.EqualTo(a[i].OpponentId));
                Assert.That(b[i].ArenaId, Is.EqualTo(a[i].ArenaId));
            }
            bool anyDifferent = false;
            for (int seed = 100; seed < 110 && !anyDifferent; seed++)
            {
                List<ArcadeFight> c = ArcadeLadder.Build(Roster.Goku, Playable(), Arenas, seed);
                for (int i = 0; i < 7; i++) if (c[i].OpponentId != a[i].OpponentId) anyDifferent = true;
            }
            Assert.That(anyDifferent, Is.True, "la graine doit changer l'ordre des adversaires");
        }

        [Test]
        public void Ladder_UsesAllFiveArenas_WithoutConsecutiveRepeat()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                List<ArcadeFight> fights = ArcadeLadder.Build(Roster.Luffy, Playable(), Arenas, seed);
                var used = new HashSet<string>();
                for (int i = 0; i < 5; i++) used.Add(fights[i].ArenaId);
                Assert.That(used.Count, Is.EqualTo(5), "les 5 premiers combats passent par les 5 arènes");
                for (int i = 1; i < fights.Count - 1; i++)
                    Assert.That(fights[i].ArenaId, Is.Not.EqualTo(fights[i - 1].ArenaId), $"graine {seed}, combat {i}");
            }
        }

        [Test]
        public void Ladder_AiClimbsFromEasyToHard()
        {
            List<ArcadeFight> fights = ArcadeLadder.Build(Roster.Kevin, Playable(), Arenas, 3);
            Assert.That(fights[0].Level, Is.EqualTo(AiLevel.Easy));
            Assert.That(fights[1].Level, Is.EqualTo(AiLevel.Easy));
            Assert.That(fights[2].Level, Is.EqualTo(AiLevel.Normal));
            Assert.That(fights[4].Level, Is.EqualTo(AiLevel.Normal));
            Assert.That(fights[5].Level, Is.EqualTo(AiLevel.Hard));
            Assert.That(fights[7].Level, Is.EqualTo(AiLevel.Hard));
            for (int i = 1; i < fights.Count; i++) Assert.That((int)fights[i].Level, Is.GreaterThanOrEqualTo((int)fights[i - 1].Level));
        }

        [Test]
        public void Ladder_TinyRoster_RepeatsInsteadOfFailing()
        {
            List<ArcadeFight> fights = ArcadeLadder.Build(Roster.Kevin, new[] { Roster.Kevin, Roster.Goku, Roster.Naruto }, new[] { "noyau" }, 1);
            Assert.That(fights.Count, Is.EqualTo(8));
            for (int i = 0; i < 7; i++) Assert.That(fights[i].OpponentId, Is.AnyOf(Roster.Goku, Roster.Naruto));
        }

        // ------------------------------------------------------------------ score

        [Test]
        public void Score_HpTimesLevelMultiplier_PlusTimeAndRankBonuses()
        {
            ArcadeFightScore s = ArcadeScore.Compute(0.5f, AiLevel.Normal, 40.4f, 60f, 3);
            Assert.That(s.HpPoints, Is.EqualTo(3750));          // 0,5 × 5000 × 1,5
            Assert.That(s.TimeBonus, Is.EqualTo(19 * 50));       // 19 s entières restantes
            Assert.That(s.RankBonus, Is.EqualTo(1000));          // rang A
            Assert.That(s.Total, Is.EqualTo(3750 + 950 + 1000));
        }

        [Test]
        public void Score_HardIsWorthDoubleEasy_AndValuesAreClamped()
        {
            Assert.That(ArcadeScore.Compute(1f, AiLevel.Hard, 60f, 60f, 0).HpPoints,
                Is.EqualTo(2 * ArcadeScore.Compute(1f, AiLevel.Easy, 60f, 60f, 0).HpPoints));
            ArcadeFightScore over = ArcadeScore.Compute(1.7f, AiLevel.Easy, 75f, 60f, 9);
            Assert.That(over.HpPoints, Is.EqualTo(ArcadeScore.HpPointsAtFull));
            Assert.That(over.TimeBonus, Is.EqualTo(0), "mort subite : plus de temps restant");
            Assert.That(over.RankBonus, Is.EqualTo(2000), "note au-delà de S ramenée à S");
            Assert.That(ArcadeScore.Compute(-1f, AiLevel.Easy, 10f, 60f, -2).HpPoints, Is.EqualTo(0));
            Assert.That(ArcadeScore.RankBonus(-2), Is.EqualTo(0));
        }

        // ------------------------------------------------------------------ déroulé de la tournée

        static ArcadeRun NewRun(int seed = 11) => ArcadeRun.Create(Roster.Kevin, Playable(), Arenas, seed);

        [Test]
        public void Run_VictoryHealsThirtyPercent_AndAccumulatesScoreAndTime()
        {
            ArcadeRun run = NewRun();
            Assert.That(run.StartHpRatio, Is.EqualTo(1f));
            ArcadeFightScore s1 = run.RecordVictory(0.4f, 30f, 2);
            Assert.That(run.CurrentIndex, Is.EqualTo(1));
            Assert.That(run.StartHpRatio, Is.EqualTo(0.7f).Within(1e-5f));
            Assert.That(run.TotalScore, Is.EqualTo(s1.Total));
            run.RecordVictory(0.9f, 20f, 0);
            Assert.That(run.StartHpRatio, Is.EqualTo(1f), "le soin ne dépasse pas les PV max");
            Assert.That(run.TotalSeconds, Is.EqualTo(50f).Within(1e-4f));
            Assert.That(run.Wins, Is.EqualTo(2));
            Assert.That(run.Results.Count, Is.EqualTo(2));
        }

        [Test]
        public void Run_EightVictories_ClearTheTour()
        {
            ArcadeRun run = NewRun();
            for (int i = 0; i < 8; i++)
            {
                Assert.That(run.Current, Is.Not.Null);
                Assert.That(run.Current.IsBoss, Is.EqualTo(i == 7));
                run.RecordVictory(0.5f, 30f, 1);
            }
            Assert.That(run.State, Is.EqualTo(ArcadeRunState.Cleared));
            Assert.That(run.Current, Is.Null);
            Assert.That(run.CountsForRecord, Is.True);
            Assert.Throws<System.InvalidOperationException>(() => run.RecordVictory(1f, 1f, 0));
        }

        [Test]
        public void Run_OneContinue_RestartsTheSameFightWithTheSameHp()
        {
            ArcadeRun run = NewRun();
            run.RecordVictory(0.2f, 30f, 0);                 // départ du combat 2 : 0,5
            ArcadeFight second = run.Current;
            Assert.That(run.RecordDefeat(25f), Is.True, "un continue est disponible");
            Assert.That(run.State, Is.EqualTo(ArcadeRunState.AwaitingContinue));
            Assert.That(run.UseContinue(), Is.True);
            Assert.That(run.State, Is.EqualTo(ArcadeRunState.InProgress));
            Assert.That(run.Current, Is.SameAs(second));
            Assert.That(run.StartHpRatio, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(run.ContinuesLeft, Is.EqualTo(0));
            Assert.That(run.TotalSeconds, Is.EqualTo(55f).Within(1e-4f), "le temps des tentatives perdues compte");

            Assert.That(run.RecordDefeat(10f), Is.False, "plus de continue");
            Assert.That(run.State, Is.EqualTo(ArcadeRunState.GameOver));
            Assert.That(run.UseContinue(), Is.False);
            Assert.That(run.CountsForRecord, Is.True);
        }

        [Test]
        public void Run_DeclineOrAbandon_EndTheTour()
        {
            ArcadeRun declined = NewRun();
            declined.RecordDefeat(5f);
            declined.DeclineContinue();
            Assert.That(declined.State, Is.EqualTo(ArcadeRunState.GameOver));

            ArcadeRun quit = NewRun();
            quit.RecordVictory(1f, 10f, 4);
            quit.Abandon();
            Assert.That(quit.State, Is.EqualTo(ArcadeRunState.Abandoned));
            Assert.That(quit.IsOver, Is.True);
            Assert.That(quit.CountsForRecord, Is.False, "un abandon n'entre pas au tableau des records");
        }

        // ------------------------------------------------------------------ survie

        [Test]
        public void Survival_SingleHpBar_HealsFifteenPercent_AndCountsDamage()
        {
            var run = new SurvivalRun(Roster.Kevin, Playable(), Arenas, 5);
            run.RecordVictory(0.5f, 800.4f, 30f);
            Assert.That(run.HpRatio, Is.EqualTo(0.65f).Within(1e-5f));
            run.RecordVictory(0.95f, 600f, 30f);
            Assert.That(run.HpRatio, Is.EqualTo(1f));
            run.RecordDefeat(250f, 12f);
            Assert.That(run.IsOver, Is.True);
            Assert.That(run.EndedByDefeat, Is.True);
            Assert.That(run.Wins, Is.EqualTo(2));
            Assert.That(run.DamageScore, Is.EqualTo(1650));
            Assert.Throws<System.InvalidOperationException>(() => run.RecordVictory(1f, 1f));
        }

        [Test]
        public void Survival_OpponentsLoopForever_WithoutBackToBackRepeats()
        {
            var run = new SurvivalRun(Roster.Kevin, Playable(), Arenas, 9);
            int n = Playable().Count - 1;   // 8 adversaires (le joueur exclu)
            var firstCycle = new HashSet<string>();
            string previous = null;
            for (int wave = 0; wave < 60; wave++)
            {
                SurvivalFight f = run.FightFor(wave);
                Assert.That(f.OpponentId, Is.Not.EqualTo(Roster.Kevin));
                Assert.That(f.OpponentId, Is.Not.EqualTo(previous), "vague " + wave);
                if (wave < n) firstCycle.Add(f.OpponentId);
                previous = f.OpponentId;
                Assert.That(run.FightFor(wave).OpponentId, Is.EqualTo(f.OpponentId), "tirage stable");
            }
            Assert.That(firstCycle.Count, Is.EqualTo(n), "un tour complet passe par tout le roster");
        }

        [Test]
        public void Survival_AiClimbs_ThenOpponentsGetTougher()
        {
            Assert.That(SurvivalRun.LevelFor(0), Is.EqualTo(AiLevel.Easy));
            Assert.That(SurvivalRun.LevelFor(3), Is.EqualTo(AiLevel.Normal));
            Assert.That(SurvivalRun.LevelFor(7), Is.EqualTo(AiLevel.Hard));
            Assert.That(SurvivalRun.HpFactorFor(7), Is.EqualTo(1f));
            Assert.That(SurvivalRun.HpFactorFor(10), Is.GreaterThan(1f));
            Assert.That(SurvivalRun.DamageFactorFor(12), Is.GreaterThan(SurvivalRun.DamageFactorFor(9)));
            Assert.That(SurvivalRun.HpFactorFor(500), Is.EqualTo(SurvivalRun.MaxHpFactor));
            Assert.That(SurvivalRun.DamageFactorFor(500), Is.EqualTo(SurvivalRun.MaxDamageFactor));
        }

        [Test]
        public void Survival_RecordOrder_WinsThenDamage()
        {
            Assert.That(SurvivalRun.IsBetter(5, 100, 4, 9999), Is.True);
            Assert.That(SurvivalRun.IsBetter(4, 3000, 4, 2000), Is.True);
            Assert.That(SurvivalRun.IsBetter(4, 2000, 4, 2000), Is.False);
            var stopped = new SurvivalRun(Roster.Goku, Playable(), Arenas, 1);
            stopped.RecordVictory(0.8f, 500f);
            stopped.Stop(120f);
            Assert.That(stopped.IsOver, Is.True);
            Assert.That(stopped.EndedByDefeat, Is.False);
            Assert.That(stopped.DamageScore, Is.EqualTo(620));
        }

        // ------------------------------------------------------------------ entraînement

        [Test]
        public void Dummy_IdleGuardAndAiFlags()
        {
            FighterModel a = TestKit.Fighter(0f, 0f), b = TestKit.Fighter(0f, 1.2f);
            var brain = new TrainingDummyBrain(DummyBehavior.Idle);
            FighterIntent idle = brain.Sample(b.View, a.View, TestKit.Dt);
            Assert.That(idle.GuardHeld || idle.AttackPressed || idle.MoveMagnitude > 0f, Is.False);
            brain.Behavior = DummyBehavior.Guard;
            Assert.That(brain.Sample(b.View, a.View, TestKit.Dt).GuardHeld, Is.True);
            brain.Behavior = DummyBehavior.AiHard;
            Assert.That(brain.IsAi, Is.True);
            Assert.That(TrainingDummyBrain.AiLevelOf(DummyBehavior.AiEasy), Is.EqualTo(AiLevel.Easy));
            Assert.That(TrainingDummyBrain.IsAiBehavior(DummyBehavior.AttackEvery), Is.False);
        }

        [Test]
        public void Dummy_AttackEveryNSeconds_LandsPeriodicHits()
        {
            FighterModel player = TestKit.Fighter(0f, 0f), dummy = TestKit.Fighter(0f, 1.2f);
            MatchModel m = TestKit.Fighting(player, dummy);
            var brain = new TrainingDummyBrain(DummyBehavior.AttackEvery, 1f);
            int hits = 0;
            for (int i = 0; i < TestKit.Ticks(4.5f); i++)
            {
                m.Tick(FighterIntent.None, brain.Sample(dummy.View, player.View, TestKit.Dt), TestKit.Dt);
                foreach (MatchEvent e in m.Events) if (e.Type == MatchEventType.Hit && e.Fighter == 1) hits++;
                if (player.Hp < player.Stats.MaxHp * 0.5f) player.SetHp(player.Stats.MaxHp);
            }
            Assert.That(hits, Is.InRange(3, 5), "environ un coup par seconde après le premier délai");
        }

        [Test]
        public void Dummy_PerfectGuard_ParriesLightAttacks()
        {
            FighterModel player = TestKit.Fighter(0f, 0f), dummy = TestKit.Fighter(0f, 1.2f);
            MatchModel m = TestKit.Fighting(player, dummy);
            var brain = new TrainingDummyBrain(DummyBehavior.PerfectGuard);
            brain.SetOpponentStats(player.Stats);
            int perfect = 0, clean = 0;
            for (int i = 0; i < TestKit.Ticks(6f); i++)
            {
                var attack = new FighterIntent { AttackPressed = i % TestKit.Ticks(1f) == 30 };
                m.Tick(attack, brain.Sample(dummy.View, player.View, TestKit.Dt), TestKit.Dt);
                foreach (MatchEvent e in m.Events)
                {
                    if (e.Type == MatchEventType.PerfectGuard && e.Target == 1) perfect++;
                    if (e.Type == MatchEventType.Hit && e.Target == 1) clean++;
                }
            }
            Assert.That(clean, Is.EqualTo(0), "aucun coup ne passe");
            Assert.That(perfect, Is.GreaterThanOrEqualTo(4), "chaque attaque est parée parfaitement");
        }

        // ------------------------------------------------------------------ difficulté d'histoire

        [Test]
        public void StoryDifficulty_ScalesOpponentFactors()
        {
            float hp = 1.1f, dmg = 1f;
            StoryDifficultyRules.Apply(StoryDifficulty.Easy, ref hp, ref dmg);
            Assert.That(hp, Is.EqualTo(0.88f).Within(1e-5f));
            Assert.That(dmg, Is.EqualTo(0.7f).Within(1e-5f));
            hp = 1f; dmg = 1f;
            StoryDifficultyRules.Apply(StoryDifficulty.Normal, ref hp, ref dmg);
            Assert.That(hp, Is.EqualTo(1f));
            Assert.That(dmg, Is.EqualTo(1f));
            StoryDifficultyRules.Apply(StoryDifficulty.Hard, ref hp, ref dmg);
            Assert.That(hp, Is.EqualTo(1.15f).Within(1e-5f));
            Assert.That(dmg, Is.EqualTo(1.2f).Within(1e-5f));
            Assert.That(new PlayerOptions().StoryDifficulty, Is.EqualTo(StoryDifficulty.Normal));
        }
    }
}
