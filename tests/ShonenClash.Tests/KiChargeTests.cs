using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    /// <summary>Charge de ki volontaire (GDD 3.4) : pose immobile et vulnérable qui remplit l'énergie.</summary>
    public class KiChargeTests
    {
        const float Dt = MatchModel.FixedStep;
        static readonly Planar Toward = new Planar(0f, 1f);

        static FighterModel Fresh()
        {
            var f = new FighterModel(new FighterStats(), "K", Planar.Zero);
            f.SetEnergy(0f);
            return f;
        }

        static void Hold(FighterModel f, FighterIntent intent, float seconds)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += Dt) { f.Tick(intent, Toward, Dt); f.Integrate(Dt); }
        }

        [Test]
        public void Charging_fills_energy_much_faster_than_resting()
        {
            var rest = Fresh();
            Hold(rest, FighterIntent.None, 2f);
            var charge = Fresh();
            Hold(charge, new FighterIntent { ChargeHeld = true }, 2f);
            Assert.That(charge.State, Is.EqualTo(FighterState.Charge));
            Assert.That(charge.Energy, Is.EqualTo(25f * 1.8f).Within(0.6f), "25/s après 0,2 s de mise en pose");
            Assert.That(charge.Energy, Is.GreaterThan(rest.Energy * 5f));
        }

        [Test]
        public void Short_charge_gives_nothing_and_releasing_returns_to_neutral()
        {
            var f = Fresh();
            Hold(f, new FighterIntent { ChargeHeld = true }, 0.15f);
            Assert.That(f.Energy, Is.LessThan(0.1f), "seulement la régénération neutre du premier tick");
            Hold(f, FighterIntent.None, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Neutral));
        }

        [Test]
        public void Charging_fighter_cannot_move_or_guard_but_can_cancel_into_an_action()
        {
            var f = Fresh();
            Hold(f, new FighterIntent { ChargeHeld = true }, 0.5f);
            Planar before = f.Position;
            Hold(f, new FighterIntent { ChargeHeld = true, MoveX = 1f, MoveY = 1f }, 0.5f);
            Assert.That(Planar.Distance(before, f.Position), Is.LessThan(1e-4f), "immobile");
            Hold(f, new FighterIntent { ChargeHeld = true, AttackPressed = true }, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Attack), "une action annule la charge");
            var g = Fresh();
            Hold(g, new FighterIntent { ChargeHeld = true }, 0.5f);
            Hold(g, new FighterIntent { ChargeHeld = true, GuardHeld = true }, Dt);
            Assert.That(g.State, Is.EqualTo(FighterState.Guard), "garder interrompt la charge");
        }

        [Test]
        public void Hit_while_charging_hurts_more()
        {
            var f = Fresh();
            Hold(f, new FighterIntent { ChargeHeld = true }, 0.5f);
            f.ReceiveHit(100f, new Planar(0f, -1f), 0f);
            Assert.That(f.LastHitDamage, Is.EqualTo(120f).Within(1e-3f));
            Assert.That(f.State, Is.EqualTo(FighterState.Hitstun));
        }

        [Test]
        public void Charge_is_carried_by_the_network_codec_and_the_replay()
        {
            var i = new FighterIntent { ChargeHeld = true, MoveX = 0.5f };
            Assert.That(IntentCodec.Unpack(IntentCodec.Pack(i)).ChargeHeld, Is.True);
            Assert.That(IntentCodec.EdgeMask & IntentCodec.ChargeHeldBit, Is.Zero, "état maintenu, pas un front");
            var rec = new MatchRecording { CharacterA = "goku", CharacterB = "naruto" };
            rec.IntentsA.Add(i);
            rec.IntentsB.Add(FighterIntent.None);
            Assert.That(MatchRecording.TryParse(rec.Serialize(), out MatchRecording back), Is.True);
            Assert.That(back.IntentsA[0].ChargeHeld, Is.True);
        }

        [Test]
        public void Dedicated_button_charges_even_with_the_stick_held()
        {
            // Bouton à part : le pouce gauche peut rester sur le stick, la charge prime sur le déplacement.
            var f = Fresh();
            Hold(f, new FighterIntent { ChargeHeld = true, MoveX = 0.6f, MoveY = -0.8f }, 1f);
            Assert.That(f.State, Is.EqualTo(FighterState.Charge));
            Assert.That(f.Energy, Is.GreaterThan(15f));
        }

        [Test]
        public void Guard_with_the_stick_down_is_still_a_moving_guard_not_a_charge()
        {
            // Décision de Kevin : pas de geste GARDE + stick bas pour la charge.
            var f = Fresh();
            Planar before = f.Position;
            Hold(f, new FighterIntent { GuardHeld = true, MoveY = -1f }, 1f);
            Assert.That(f.State, Is.EqualTo(FighterState.Guard));
            Assert.That(f.Energy, Is.LessThan(5f), "pas de charge");
            Assert.That(Planar.Distance(before, f.Position), Is.GreaterThan(0.1f), "la garde recule");
        }

        [Test]
        public void Disabled_by_data()
        {
            var f = Fresh();
            f.Stats.ChargeEnergyPerSecond = 0f;
            Hold(f, new FighterIntent { ChargeHeld = true }, 1f);
            Assert.That(f.State, Is.EqualTo(FighterState.Neutral));
        }
    }
}
