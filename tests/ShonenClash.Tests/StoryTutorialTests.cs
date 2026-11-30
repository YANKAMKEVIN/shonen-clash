using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Story;
using static ShonenClash.Tests.TestKit;

namespace ShonenClash.Tests
{
    public class StoryTutorialTests
    {
        static readonly List<MatchEvent> NoEvents = new List<MatchEvent>();

        static FighterView View(FighterState state, float x = 0f, float z = 0f, int combo = 0) =>
            new FighterView(new Planar(x, z), new Planar(0f, 1f), state, AttackPhase.None, 1000f, 1000f, 100f, 100f, 0.5f, 2.4f,
                20f, 100f, 0f, false, 0f, 100f, combo, false, 0f, 0, null, false);

        static MatchEvent Ev(MatchEventType type, int fighter, int target, string technique = null, int hits = 0) =>
            new MatchEvent { Type = type, Fighter = fighter, Target = target, TechniqueId = technique, Hits = hits, Slot = -1 };

        static TutorialStep Step(TutorialCondition c, bool dummy = false) => new TutorialStep("Fais-le.", c, "Bravo !", dummy);

        static TutorialNode PrologueTutorial() => (TutorialNode)StoryCatalog.GetNode("prologue", StoryCatalog.IndexOfNode("prologue", "prologue_t1"));

        [Test]
        public void MoveFor_counts_time_while_the_hero_really_moves_in_a_match()
        {
            var hero = Roster.Get(Roster.Kevin).CreateFighter(new Planar(-4f, 0f));
            var foe = Roster.Get(Roster.Kevin).CreateFighter(new Planar(4f, 8f));
            var m = Fighting(hero, foe);
            var eval = new TutorialEvaluator(new[] { Step(TutorialCondition.MoveFor(3f)) }, praiseSeconds: 0f);

            for (int i = 0; i < Ticks(1f); i++) { m.Tick(FighterIntent.None, FighterIntent.None, Dt); eval.Tick(m.Events, hero.View, Dt); }
            Assert.That(eval.Progress, Is.EqualTo(0f), "immobile : rien ne compte");

            var move = new FighterIntent { MoveX = 1f };
            for (int i = 0; i < Ticks(1.5f); i++) { m.Tick(move, FighterIntent.None, Dt); eval.Tick(m.Events, hero.View, Dt); }
            Assert.That(eval.Progress, Is.InRange(1.3f, 1.6f));
            Assert.That(eval.ProgressLabel, Does.EndWith("/3 s"));
            Assert.That(eval.Completed, Is.False);

            for (int i = 0; i < Ticks(1.8f) && !eval.Completed; i++) { m.Tick(move, FighterIntent.None, Dt); eval.Tick(m.Events, hero.View, Dt); }
            Assert.That(eval.Completed, Is.True);
        }

        [Test]
        public void DashTimes_counts_entries_into_the_dash_state()
        {
            var eval = new TutorialEvaluator(new[] { Step(TutorialCondition.DashTimes(2)) }, praiseSeconds: 0f);
            eval.Tick(NoEvents, View(FighterState.Neutral), Dt);
            eval.Tick(NoEvents, View(FighterState.Dash, 0.3f), Dt);
            eval.Tick(NoEvents, View(FighterState.Dash, 0.6f), Dt);
            Assert.That(eval.Progress, Is.EqualTo(1f), "un dash maintenu ne compte qu'une fois");
            Assert.That(eval.ProgressLabel, Is.EqualTo("1/2"));
            eval.Tick(NoEvents, View(FighterState.Neutral, 0.7f), Dt);
            eval.Tick(NoEvents, View(FighterState.Dash, 1f), Dt);
            Assert.That(eval.Completed, Is.True);
        }

        [Test]
        public void GuardHits_PerfectGuard_LandCombo_and_UseTechnique_read_match_events_of_the_hero_only()
        {
            var steps = new[]
            {
                Step(TutorialCondition.GuardHits(2), dummy: true),
                Step(TutorialCondition.PerfectGuard(1), dummy: true),
                Step(TutorialCondition.LandCombo(3)),
                Step(TutorialCondition.UseTechnique("noyau_tir")),
            };
            var eval = new TutorialEvaluator(steps, praiseSeconds: 0f);
            FighterView idle = View(FighterState.Neutral);

            eval.Tick(new List<MatchEvent> { Ev(MatchEventType.Blocked, 0, 1) }, idle, Dt);
            Assert.That(eval.Progress, Is.EqualTo(0f), "le mannequin qui bloque ne compte pas");
            Assert.That(eval.DummyShouldAttack, Is.True);
            eval.Tick(new List<MatchEvent> { Ev(MatchEventType.Blocked, 1, 0), Ev(MatchEventType.PerfectGuard, 1, 0) }, idle, Dt);
            Assert.That(eval.StepIndex, Is.EqualTo(1), "garde + garde parfaite = 2 coups bloqués");
            Assert.That(eval.StepJustCompleted, Is.True);
            Assert.That(eval.DummyShouldUseHeavy, Is.True, "coups lourds pour la garde parfaite");

            eval.Tick(new List<MatchEvent> { Ev(MatchEventType.Blocked, 1, 0) }, idle, Dt);
            Assert.That(eval.StepIndex, Is.EqualTo(1));
            eval.Tick(new List<MatchEvent> { Ev(MatchEventType.PerfectGuard, 1, 0) }, idle, Dt);
            Assert.That(eval.StepIndex, Is.EqualTo(2));
            Assert.That(eval.DummyShouldAttack, Is.False);

            eval.Tick(new List<MatchEvent> { Ev(MatchEventType.Hit, 0, 1, hits: 1), Ev(MatchEventType.Hit, 0, 1, hits: 2) }, idle, Dt);
            Assert.That(eval.ProgressLabel, Is.EqualTo("2/3"));
            eval.Tick(new List<MatchEvent> { Ev(MatchEventType.Hit, 1, 0, hits: 5) }, idle, Dt);
            Assert.That(eval.StepIndex, Is.EqualTo(2), "le combo de l'adversaire ne compte pas");
            eval.Tick(NoEvents, View(FighterState.Attack, combo: 3), Dt);
            Assert.That(eval.StepIndex, Is.EqualTo(3), "le compteur de combo de la vue suffit aussi");

            eval.Tick(new List<MatchEvent> { Ev(MatchEventType.TechniqueStarted, 0, -1, "souffle_aura") }, idle, Dt);
            Assert.That(eval.Completed, Is.False, "mauvaise technique");
            eval.Tick(new List<MatchEvent> { Ev(MatchEventType.TechniqueStarted, 1, -1, "noyau_tir") }, idle, Dt);
            Assert.That(eval.Completed, Is.False, "technique de l'adversaire");
            eval.Tick(new List<MatchEvent> { Ev(MatchEventType.TechniqueStarted, 0, -1, "noyau_tir") }, idle, Dt);
            Assert.That(eval.Completed, Is.True);
            Assert.That(eval.CurrentStep, Is.Null);
            Assert.That(eval.StepIndex, Is.EqualTo(4));
        }

        [Test]
        public void Praise_pauses_counting_then_starts_the_next_step()
        {
            var eval = new TutorialEvaluator(new[] { Step(TutorialCondition.DashTimes(1)), Step(TutorialCondition.DashTimes(1), dummy: true) },
                praiseSeconds: 0.5f);
            eval.Tick(NoEvents, View(FighterState.Neutral), Dt);
            Assert.That(eval.StepJustStarted, Is.True);
            eval.Tick(NoEvents, View(FighterState.Dash, 0.3f), Dt);
            Assert.That(eval.IsPraising, Is.True);
            Assert.That(eval.PraiseText, Is.EqualTo("Bravo !"));
            Assert.That(eval.StepIndex, Is.EqualTo(0));

            eval.Tick(NoEvents, View(FighterState.Neutral, 0.4f), Dt);
            eval.Tick(NoEvents, View(FighterState.Dash, 0.6f), Dt);
            Assert.That(eval.StepIndex, Is.EqualTo(0), "rien ne compte pendant l'éloge");
            Assert.That(eval.DummyShouldAttack, Is.False);

            bool started = false;
            for (int i = 0; i < Ticks(0.6f); i++)
            {
                eval.Tick(NoEvents, View(FighterState.Neutral, 0.6f), Dt);
                started |= eval.StepJustStarted;
            }
            Assert.That(started, Is.True);
            Assert.That(eval.StepIndex, Is.EqualTo(1));
            Assert.That(eval.IsPraising, Is.False);
            Assert.That(eval.DummyShouldAttack, Is.True);
            Assert.That(eval.Progress, Is.EqualTo(0f));
        }

        [Test]
        public void Skip_and_empty_tutorials_complete()
        {
            Assert.That(new TutorialEvaluator(new TutorialStep[0]).Completed, Is.True);
            var eval = new TutorialEvaluator(PrologueTutorial());
            Assert.That(eval.StepCount, Is.EqualTo(5));
            eval.SkipStep();
            Assert.That(eval.StepIndex, Is.EqualTo(1));
            eval.SkipAll();
            Assert.That(eval.Completed, Is.True);
        }

        [Test]
        public void Progress_labels_use_french_decimals()
        {
            Assert.That(TutorialEvaluator.FormatProgress(TutorialCondition.MoveFor(3f), 1.55f), Is.EqualTo("1,5/3 s"));
            Assert.That(TutorialEvaluator.FormatProgress(TutorialCondition.MoveFor(3f), 5f), Is.EqualTo("3/3 s"));
            Assert.That(TutorialEvaluator.FormatProgress(TutorialCondition.GuardHits(2), 1f), Is.EqualTo("1/2"));
            Assert.That(TutorialEvaluator.FormatProgress(null, 1f), Is.EqualTo(""));
        }

        [Test]
        public void Passive_dummy_does_nothing_and_attacking_dummy_approaches_then_strikes_at_intervals()
        {
            var dummy = new TrainingDummyIntent(attackInterval: 1f, firstAttackDelay: 0.2f);
            FighterView self = View(FighterState.Neutral, 0f, 5f);
            FighterView far = View(FighterState.Neutral, 0f, 0f);
            Assert.That(dummy.Sample(self, far, Dt).Equals(FighterIntent.None), Is.True);

            dummy.Attacking = true;
            FighterIntent approach = dummy.Sample(self, far, Dt);
            Assert.That(approach.MoveY, Is.EqualTo(1f));
            Assert.That(approach.AttackPressed, Is.False);

            FighterView close = View(FighterState.Neutral, 0f, 4f);
            int attacks = 0;
            for (int i = 0; i < Ticks(2.25f); i++) if (dummy.Sample(self, close, Dt).AttackPressed) attacks++;
            Assert.That(attacks, Is.EqualTo(3), "à 0,2 s, 1,2 s et 2,2 s");

            dummy.ConfigureFor(new TutorialStep("x", TutorialCondition.PerfectGuard(1), "y", dummyAttacks: true));
            Assert.That(dummy.UseHeavy, Is.True);
            int held = 0;
            bool pressed = false;
            for (int i = 0; i < Ticks(1.5f); i++)
            {
                FighterIntent intent = dummy.Sample(self, close, Dt);
                pressed |= intent.AttackPressed;
                if (intent.AttackHeld) held++;
            }
            Assert.That(pressed, Is.True);
            Assert.That(held * Dt, Is.GreaterThan(0.25f), "maintien assez long pour un coup lourd");

            dummy.ConfigureFor(null);
            Assert.That(dummy.Attacking, Is.False);
        }

        [Test]
        public void Prologue_guard_step_is_completed_against_the_real_dummy_in_a_match()
        {
            TutorialNode tutorial = PrologueTutorial();
            TutorialStep guardStep = tutorial.Steps[1];
            Assert.That(guardStep.Condition.Kind, Is.EqualTo(TutorialConditionKind.GuardHits));

            var hero = Roster.Get(Roster.Kevin).CreateFighter(new Planar(0f, -2f));
            var dummyFighter = Roster.Get(StoryBattleSetup.TutorialDummyCharacterId).CreateFighter(new Planar(0f, 3f));
            var m = Fighting(hero, dummyFighter, 999f);
            var eval = new TutorialEvaluator(new[] { guardStep }, praiseSeconds: 0f);
            var dummy = new TrainingDummyIntent(attackInterval: 1.2f, firstAttackDelay: 0.5f);

            var guard = new FighterIntent { GuardHeld = true };
            for (int i = 0; i < Ticks(10f) && !eval.Completed; i++)
            {
                dummy.Attacking = eval.DummyShouldAttack;
                FighterIntent dummyIntent = dummy.Sample(dummyFighter.View, hero.View, Dt);
                m.Tick(guard, dummyIntent, Dt);
                eval.Tick(m.Events, hero.View, Dt);
            }
            Assert.That(eval.Completed, Is.True, $"coups lancés : {dummy.AttacksLaunched}");
            Assert.That(hero.IsAlive, Is.True);
        }

        [Test]
        public void Arc3_tutorial_teaches_the_perfect_dodge_after_the_blade()
        {
            TutorialNode tutorial = (TutorialNode)StoryCatalog.GetNode("arc3_cloches", StoryCatalog.IndexOfNode("arc3_cloches", "arc3_t1"));
            Assert.That(tutorial.Steps.Count, Is.EqualTo(2));
            TutorialStep dodge = tutorial.Steps[1];
            Assert.That(dodge.Condition.Kind, Is.EqualTo(TutorialConditionKind.PerfectDodge));
            Assert.That(dodge.Condition.Amount, Is.EqualTo(1f));
            Assert.That(dodge.DummyAttacks, Is.True, "le mannequin doit frapper pour qu'on l'esquive");
            Assert.That(dodge.Instruction, Does.Contain("DASH").And.Contain("côté"));
            Assert.That(dodge.Instruction.Length, Is.LessThanOrEqualTo(TutorialStep.MaxInstructionChars));
            // Une seule étape d'esquive parfaite dans toute l'histoire : celle-ci.
            int found = 0;
            foreach (Chapter chapter in StoryCatalog.Chapters)
                foreach (StoryNode node in chapter.Nodes)
                    if (node is TutorialNode t)
                        foreach (TutorialStep s in t.Steps)
                            if (s.Condition.Kind == TutorialConditionKind.PerfectDodge) { found++; Assert.That(chapter.Id, Is.EqualTo("arc3_cloches")); }
            Assert.That(found, Is.EqualTo(1));
        }

        [Test]
        public void Arc3_perfect_dodge_step_is_completed_against_the_real_dummy_in_a_match()
        {
            TutorialNode tutorial = (TutorialNode)StoryCatalog.GetNode("arc3_cloches", StoryCatalog.IndexOfNode("arc3_cloches", "arc3_t1"));
            TutorialStep step = tutorial.Steps[1];

            var hero = Roster.Get(Roster.Kevin).CreateFighter(new Planar(0f, -2f));
            var dummyFighter = Roster.Get(StoryBattleSetup.TutorialDummyCharacterId).CreateFighter(new Planar(0f, 3f));
            var m = Fighting(hero, dummyFighter, 999f);
            var eval = new TutorialEvaluator(new[] { step }, praiseSeconds: 0f);
            var dummy = new TrainingDummyIntent(attackInterval: 1.2f, firstAttackDelay: 0.5f);
            dummy.ConfigureFor(step);
            Assert.That(dummy.UseHeavy, Is.True, "coups lourds, plus lisibles");

            // Même règle que l'autopilote du StoryAutotest (Game/Story/StoryAutotest.cs, TutorialAutoPilot) :
            // dash latéral quand le coup du mannequin devient actif dans moins de 0,05 s, une fois par coup.
            bool dashedForThisAttack = false;
            int side = 1;
            for (int i = 0; i < Ticks(15f) && !eval.Completed; i++)
            {
                dummy.Attacking = eval.DummyShouldAttack;
                FighterIntent dummyIntent = dummy.Sample(dummyFighter.View, hero.View, Dt);
                var intent = new FighterIntent();
                bool attacking = dummyFighter.State == FighterState.Attack || dummyFighter.State == FighterState.HeavyAttack;
                bool dodgeNow = false;
                if (!attacking || dummyFighter.Phase == AttackPhase.Recovery) dashedForThisAttack = false;
                else if (!dashedForThisAttack && dummyFighter.Phase == AttackPhase.Startup)
                {
                    float startup = dummyFighter.State == FighterState.HeavyAttack ? dummyFighter.Stats.HeavyAttack.Startup : dummyFighter.CurrentStep.Startup;
                    if (startup - dummyFighter.StateTime <= 0.05f) { dashedForThisAttack = true; dodgeNow = true; }
                }
                if (dodgeNow)
                {
                    side = -side;
                    intent.MoveX = side;
                    intent.DashPressed = true;
                }
                else if (!attacking && Planar.Distance(hero.Position, dummyFighter.Position) > 2.5f) intent.MoveY = 1f;
                m.Tick(intent, dummyIntent, Dt);
                eval.Tick(m.Events, hero.View, Dt);
            }
            Assert.That(eval.Completed, Is.True, $"coups lancés : {dummy.AttacksLaunched}, esquives parfaites : {hero.PerfectDodges}");
            Assert.That(hero.PerfectDodges, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void SubstituteTimes_counts_only_the_substitutions_of_the_hero()
        {
            var eval = new TutorialEvaluator(new[] { Step(TutorialCondition.SubstituteTimes(2), dummy: true) }, praiseSeconds: 0f);
            FighterView idle = View(FighterState.Neutral);
            Assert.That(eval.CurrentStep.Condition.Kind, Is.EqualTo(TutorialConditionKind.SubstituteTimes));
            Assert.That(eval.DummyShouldAttack, Is.True);
            Assert.That(eval.DummyShouldUseHeavy, Is.False, "seule la garde parfaite arme des coups lourds");

            eval.Tick(new List<MatchEvent> { Ev(MatchEventType.Substitution, 1, 0) }, idle, Dt);
            Assert.That(eval.Progress, Is.EqualTo(0f), "la substitution du mannequin ne compte pas");
            eval.Tick(new List<MatchEvent> { Ev(MatchEventType.HeavyStarted, 0, -1), Ev(MatchEventType.Blocked, 1, 0) }, idle, Dt);
            Assert.That(eval.Progress, Is.EqualTo(0f), "un autre événement du héros ne compte pas");
            eval.Tick(new List<MatchEvent> { Ev(MatchEventType.Substitution, 0, 1) }, idle, Dt);
            Assert.That(eval.ProgressLabel, Is.EqualTo("1/2"));
            Assert.That(eval.Completed, Is.False);
            eval.Tick(new List<MatchEvent> { Ev(MatchEventType.Substitution, 0, 1) }, idle, Dt);
            Assert.That(eval.Completed, Is.True);
        }

        [Test]
        public void Substitution_tutorial_step_is_completed_by_a_real_substitution_in_a_match()
        {
            TutorialNode tutorial = (TutorialNode)StoryCatalog.GetNode("arc2_lanternes", StoryCatalog.IndexOfNode("arc2_lanternes", "arc2_t2"));
            TutorialStep step = tutorial.Steps[0];
            Assert.That(step.Condition.Kind, Is.EqualTo(TutorialConditionKind.SubstituteTimes));

            var hero = Roster.Get(Roster.Kevin).CreateFighter(new Planar(0f, -2f));
            var dummyFighter = Roster.Get(StoryBattleSetup.TutorialDummyCharacterId).CreateFighter(new Planar(0f, 3f));
            var m = Fighting(hero, dummyFighter, 999f);
            var eval = new TutorialEvaluator(new[] { step }, praiseSeconds: 0f);
            var dummy = new TrainingDummyIntent(attackInterval: 1.2f, firstAttackDelay: 0.3f);

            // Le héros se substitue dès que le mannequin arme un coup (ou, à défaut, à intervalle régulier).
            for (int i = 0; i < Ticks(12f) && !eval.Completed; i++)
            {
                dummy.Attacking = eval.DummyShouldAttack;
                FighterIntent dummyIntent = dummy.Sample(dummyFighter.View, hero.View, Dt);
                var intent = new FighterIntent { SubstitutePressed = dummyFighter.State == FighterState.Attack || i % 90 == 89 };
                m.Tick(intent, dummyIntent, Dt);
                eval.Tick(m.Events, hero.View, Dt);
                if (hero.Energy < hero.Stats.SubstituteEnergyCost) hero.SetEnergy(hero.Stats.EnergyMax);
            }
            Assert.That(eval.Completed, Is.True, "la substitution du héros émet bien MatchEventType.Substitution");
            Assert.That(hero.Substitutions, Is.GreaterThanOrEqualTo(1));
        }
    }
}
