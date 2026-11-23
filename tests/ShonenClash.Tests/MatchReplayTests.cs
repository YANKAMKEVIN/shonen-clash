using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ai;

namespace ShonenClash.Tests
{
    /// <summary>Enregistreur / lecteur de combat par intentions.</summary>
    public class MatchReplayTests
    {
        const float Dt = MatchModel.FixedStep;

        static string Describe(in MatchEvent e) => $"{e.Type} {e.Fighter} {e.Target} {e.Amount:R} {e.TechniqueId}";

        /// <summary>Joue un set IA contre IA en l'enregistrant ; renvoie l'enregistrement et le journal des événements.</summary>
        static (MatchRecording rec, List<string> log, SetModel set) PlayAndRecord(string idA, string idB, int seed)
        {
            FighterModel a = Roster.Get(idA).CreateFighter(new Planar(0f, -3f));
            FighterModel b = Roster.Get(idB).CreateFighter(new Planar(0f, 3f));
            var set = new SetModel(a, b, SetRules.Versus);
            a.SetUltimateGauge(1.5f); // état de départ non standard : il doit être enregistré
            var aiA = new ArchetypeAi(Roster.Get(idA), AiLevel.Hard, seed);
            var aiB = new ArchetypeAi(Roster.Get(idB), AiLevel.Normal, seed + 1);
            aiA.Attach(set.Match, 0);
            aiB.Attach(set.Match, 1);
            var recorder = new MatchRecorder(set);
            var log = new List<string>();
            for (int t = 0; t < 60 * 400 && !set.IsFinished; t++)
            {
                FighterIntent ia = set.Phase == SetPhase.Round ? aiA.Sample(a.View, b.View, Dt) : FighterIntent.None;
                FighterIntent ib = set.Phase == SetPhase.Round ? aiB.Sample(b.View, a.View, Dt) : FighterIntent.None;
                recorder.Record(ia, ib, Dt);
                set.Tick(ia, ib, Dt);
                foreach (var e in set.Events)
                {
                    log.Add(Describe(e));
                    if (e.Type == MatchEventType.RoundStarted) { aiA.Reset(); aiB.Reset(); }
                }
            }
            return (recorder.Recording, log, set);
        }

        [TestCase("goku", "naruto", 3)]
        [TestCase("ichigo", "luffy", 11)]
        [TestCase("kevin", "gardien_noyau", 7)]
        public void Replay_finds_the_same_winner_and_the_same_events(string a, string b, int seed)
        {
            var (rec, log, original) = PlayAndRecord(a, b, seed);
            Assert.That(original.IsFinished, Is.True);
            Assert.That(MatchRecording.TryParse(rec.Serialize(), out MatchRecording parsed), Is.True);

            var replayLog = new List<string>();
            SetModel replay = MatchReplayer.Run(parsed, out bool faithful, s => { foreach (var e in s.Events) replayLog.Add(Describe(e)); });
            Assert.That(faithful, Is.True, "état de départ retrouvé");
            Assert.That(replay.IsFinished, Is.True);
            Assert.That(replay.SetWinner, Is.EqualTo(original.SetWinner));
            Assert.That(replay.WinsA, Is.EqualTo(original.WinsA));
            Assert.That(replay.Match.A.Hp, Is.EqualTo(original.Match.A.Hp));
            Assert.That(replay.Match.B.Hp, Is.EqualTo(original.Match.B.Hp));
            CollectionAssert.AreEqual(log, replayLog, "mêmes événements, dans le même ordre");
        }

        [Test]
        public void Recording_text_is_compact_and_round_trips_exactly()
        {
            var (rec, _, _) = PlayAndRecord("vegeta", "zoro", 5);
            string text = rec.Serialize();
            Assert.That(MatchRecording.TryParse(text, out MatchRecording back), Is.True);
            Assert.That(back.Serialize(), Is.EqualTo(text));
            Assert.That(back.Ticks, Is.EqualTo(rec.Ticks));
            Assert.That(text.Length, Is.LessThan(rec.Ticks * 30), "les ticks identiques sont regroupés");
        }

        [Test]
        public void Changed_settings_are_detected_as_unfaithful()
        {
            var (rec, _, _) = PlayAndRecord("goku", "gaara", 2);
            rec.StartFingerprint ^= 1u; // comme si les réglages avaient changé depuis l'enregistrement
            Assert.That(MatchReplayer.Run(rec, out bool faithful), Is.Not.Null);
            Assert.That(faithful, Is.False);
        }

        [TestCase("")]
        [TestCase("autre chose")]
        [TestCase("shonen-replay 99\n")]
        [TestCase("shonen-replay 1\na goku 0 0\n")]
        public void Garbage_is_refused(string text)
        {
            Assert.That(MatchRecording.TryParse(text, out _), Is.False);
        }

        [Test]
        public void Unknown_character_cannot_be_rebuilt()
        {
            var rec = new MatchRecording { CharacterA = "inconnu", CharacterB = "goku" };
            Assert.That(MatchReplayer.CreateSet(rec), Is.Null);
        }
    }
}
