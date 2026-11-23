using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Modes;

namespace ShonenClash.Tests
{
    /// <summary>Entraînement : le joueur pilote le mannequin 10 s, puis le mannequin rejoue la séquence.</summary>
    public class TrainingRecordTests
    {
        const float Dt = MatchModel.FixedStep;
        static readonly FighterView View = new FighterModel(new FighterStats(), "M", Planar.Zero).View;

        static FighterIntent Script(int t) => new FighterIntent
        {
            MoveX = t % 50 < 25 ? 1f : -1f, AttackPressed = t % 40 == 10, AttackHeld = t % 40 >= 10 && t % 40 < 30, DashPressed = t == 77,
        };

        [Test]
        public void Recording_plays_back_exactly_then_loops_after_a_pause()
        {
            var brain = new TrainingDummyBrain(DummyBehavior.Record);
            var recorded = new List<FighterIntent>();
            for (int t = 0; t < 120; t++)
            {
                brain.FeedPilotIntent(Script(t));
                recorded.Add(brain.Sample(View, View, Dt));
            }
            Assert.That(recorded[10].AttackPressed, Is.True, "le mannequin obéit au joueur pendant l'enregistrement");
            Assert.That(brain.RecordedTicks, Is.EqualTo(120));
            Assert.That(brain.RecordedSeconds, Is.EqualTo(2f).Within(1e-3f));

            brain.Behavior = DummyBehavior.Playback;
            Assert.That(brain.HasRecording, Is.True, "passer en lecture garde l'enregistrement");
            for (int t = 0; t < 120; t++)
            {
                FighterIntent p = brain.Sample(View, View, Dt);
                Assert.That(p.MoveX, Is.EqualTo(recorded[t].MoveX), $"tick {t}");
                Assert.That(p.AttackPressed, Is.EqualTo(recorded[t].AttackPressed), $"tick {t}");
                Assert.That(p.DashPressed, Is.EqualTo(recorded[t].DashPressed), $"tick {t}");
            }
            // Pause d'une seconde puis reprise au début.
            int neutral = 0;
            FighterIntent next;
            do { next = brain.Sample(View, View, Dt); neutral++; } while (next.MoveX == 0f && neutral < 200);
            Assert.That(neutral, Is.InRange(59, 62));
            Assert.That(next.MoveX, Is.EqualTo(recorded[0].MoveX));
        }

        [Test]
        public void Recording_stops_at_ten_seconds()
        {
            var brain = new TrainingDummyBrain(DummyBehavior.Record);
            for (int t = 0; t < 700; t++)
            {
                brain.FeedPilotIntent(new FighterIntent { MoveY = 1f });
                FighterIntent i = brain.Sample(View, View, Dt);
                if (t >= 601) Assert.That(i.MoveY, Is.Zero, "plus rien après 10 s");
            }
            Assert.That(brain.RecordingFull, Is.True);
            Assert.That(brain.RecordedTicks, Is.InRange(600, 601));
        }

        [Test]
        public void A_press_is_recorded_once_and_a_new_recording_starts_empty()
        {
            var brain = new TrainingDummyBrain(DummyBehavior.Record);
            brain.FeedPilotIntent(new FighterIntent { UltimatePressed = true });
            Assert.That(brain.Sample(View, View, Dt).UltimatePressed, Is.True);
            Assert.That(brain.Sample(View, View, Dt).UltimatePressed, Is.False, "sans nouvelle entrée du pont, pas de double appui");
            brain.Behavior = DummyBehavior.Record;
            Assert.That(brain.RecordedTicks, Is.Zero);
        }

        [Test]
        public void Playback_without_loop_stops_and_without_recording_does_nothing()
        {
            var empty = new TrainingDummyBrain(DummyBehavior.Playback);
            Assert.That(empty.Sample(View, View, Dt).MoveX, Is.Zero);
            var brain = new TrainingDummyBrain(DummyBehavior.Record);
            brain.FeedPilotIntent(new FighterIntent { MoveX = 1f });
            brain.Sample(View, View, Dt);
            brain.Behavior = DummyBehavior.Playback;
            brain.Loop = false;
            Assert.That(brain.Sample(View, View, Dt).MoveX, Is.EqualTo(1f));
            for (int i = 0; i < 120; i++) Assert.That(brain.Sample(View, View, Dt).MoveX, Is.Zero);
            Assert.That(brain.IsAi, Is.False);
        }
    }
}
