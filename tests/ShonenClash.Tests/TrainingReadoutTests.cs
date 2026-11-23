using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Modes;

namespace ShonenClash.Tests
{
    public class TrainingReadoutTests
    {
        const float Dt = MatchModel.FixedStep;

        static (MatchModel m, FrameAdvantageMeter meter) Play(FighterIntent first, bool defenderGuards, int ticks = 120)
        {
            var m = new MatchModel(
                new FighterModel(new FighterStats(), "Joueur", new Planar(0f, 0f)),
                new FighterModel(new FighterStats(), "Mannequin", new Planar(0f, 1.8f)), 60f) { IntroSeconds = 0f };
            var meter = new FrameAdvantageMeter();
            for (int t = 0; t < ticks; t++)
            {
                FighterIntent a = t == 2 ? first : (first.AttackHeld && t < 40 ? new FighterIntent { AttackHeld = true } : FighterIntent.None);
                m.Tick(a, new FighterIntent { GuardHeld = defenderGuards }, Dt);
                meter.Observe(m);
            }
            return (m, meter);
        }

        [Test]
        public void Light_hit_on_hit_is_close_to_even()
        {
            var (m, meter) = Play(new FighterIntent { AttackPressed = true }, false);
            Assert.That(m.B.HitsTaken, Is.EqualTo(1));
            Assert.That(meter.LastAdvantage.HasValue, Is.True);
            Assert.That(meter.LastKind, Is.EqualTo(MatchEventType.Hit));
            // Hitstun 0,35 s contre le reste du coup (actif 0,08 + récupération 0,26) : quasi à égalité.
            Assert.That(meter.LastAdvantage.Value, Is.InRange(-2, 3));
        }

        [Test]
        public void Blocked_heavy_leaves_the_attacker_punishable()
        {
            var (m, meter) = Play(new FighterIntent { AttackPressed = true, AttackHeld = true }, true);
            Assert.That(meter.LastKind, Is.EqualTo(MatchEventType.Blocked));
            Assert.That(meter.LastAdvantage.Value, Is.LessThan(-20), "la garde ne bloque pas le défenseur : récupération du lourd à punir");
            Assert.That(meter.Label, Does.StartWith("-"));
        }

        [Test]
        public void Labels_are_signed()
        {
            Assert.That(FrameAdvantageMeter.Format(3), Is.EqualTo("+3"));
            Assert.That(FrameAdvantageMeter.Format(-5), Is.EqualTo("-5"));
            Assert.That(FrameAdvantageMeter.Format(0), Is.EqualTo("±0"));
            Assert.That(new FrameAdvantageMeter().Label, Is.Empty);
        }

        [Test]
        public void Knockdown_is_not_measured_as_frames()
        {
            var meter = new FrameAdvantageMeter { MaxTicks = 30 };
            var m = new MatchModel(new FighterModel(new FighterStats(), "A", new Planar(0f, 0f)),
                new FighterModel(new FighterStats(), "B", new Planar(0f, 1.8f)), 60f) { IntroSeconds = 0f };
            for (int t = 0; t < 90; t++)
            {
                m.Tick(new FighterIntent { AttackPressed = t == 2, AttackHeld = t >= 2 && t < 40 }, FighterIntent.None, Dt);
                meter.Observe(m);
            }
            Assert.That(m.B.Knockdowns, Is.EqualTo(1));
            Assert.That(meter.LastAdvantage.HasValue, Is.False, "projeté au sol : mesure abandonnée au plafond");
        }

        [Test]
        public void Input_history_lists_the_last_presses_newest_first()
        {
            var h = new InputHistory(4);
            h.Record(new FighterIntent { AttackPressed = true }, Dt);
            h.Record(new FighterIntent { DashPressed = true, MoveX = 1f }, Dt);
            h.Record(new FighterIntent { GuardHeld = true }, Dt);
            h.Record(new FighterIntent { GuardHeld = true }, Dt); // maintien : pas de nouvelle entrée
            h.Record(new FighterIntent { GuardHeld = true, AttackPressed = true }, Dt);
            CollectionAssert.AreEqual(new[] { "SAISIE", "GARDE", "DASH →", "ATK" }, h.Entries);
            h.Record(new FighterIntent { Technique2Pressed = true }, Dt);
            Assert.That(h.Entries.Count, Is.EqualTo(4), "capacité");
            Assert.That(h.Entries[0], Is.EqualTo("T2"));
        }

        [Test]
        public void Held_attack_shows_the_heavy_once()
        {
            var h = new InputHistory();
            h.Record(new FighterIntent { AttackPressed = true, AttackHeld = true }, Dt);
            for (int i = 0; i < 30; i++) h.Record(new FighterIntent { AttackHeld = true }, Dt);
            CollectionAssert.AreEqual(new[] { "LOURD", "ATK" }, h.Entries);
            Assert.That(InputHistory.Arrow(0f, -1f), Is.EqualTo(" ↓"));
            Assert.That(InputHistory.Arrow(0f, 0f), Is.Empty);
        }

        [Test]
        public void Held_ki_button_shows_its_label_once()
        {
            var h = new InputHistory();
            for (int i = 0; i < 30; i++) h.Record(new FighterIntent { ChargeHeld = true }, Dt);
            h.Record(FighterIntent.None, Dt);
            h.Record(new FighterIntent { ChargeHeld = true }, Dt);
            CollectionAssert.AreEqual(new[] { "KI", "KI" }, h.Entries, "une entrée par appui sur le bouton dédié");
        }
    }
}
