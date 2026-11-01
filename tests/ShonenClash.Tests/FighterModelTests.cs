using NUnit.Framework;
using ShonenClash.Core;

namespace ShonenClash.Tests
{
    public class FighterModelTests
    {
        const float Dt = MatchModel.FixedStep;
        static readonly Planar Forward = new Planar(0f, 1f);

        static FighterModel NewFighter(Planar? pos = null) =>
            new FighterModel(new FighterStats(), "T", pos ?? Planar.Zero);

        static void Advance(FighterModel f, FighterIntent intent, float seconds)
        {
            int ticks = (int)System.Math.Round(seconds / Dt);
            for (int i = 0; i < ticks; i++) { f.Tick(intent, Forward, Dt); f.Integrate(Dt); }
        }

        [Test]
        public void Neutral_moves_in_lock_space()
        {
            var f = NewFighter();
            f.Tick(new FighterIntent { MoveY = 1f }, Forward, Dt);
            Assert.That(f.Velocity.Z, Is.EqualTo(f.Stats.MoveSpeed).Within(1e-4f));
            Assert.That(f.Velocity.X, Is.EqualTo(0f).Within(1e-4f));

            f.Tick(new FighterIntent { MoveX = 1f }, Forward, Dt);
            Assert.That(f.Velocity.X, Is.EqualTo(f.Stats.MoveSpeed).Within(1e-4f), "droite = +X quand on regarde +Z");
        }

        [Test]
        public void Dash_costs_stamina_then_cooldown_blocks_second_dash()
        {
            var f = NewFighter();
            f.Tick(new FighterIntent { DashPressed = true }, Forward, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Dash));
            Assert.That(f.Stamina, Is.EqualTo(f.Stats.StaminaMax - f.Stats.DashStaminaCost).Within(1e-3f));
            Assert.That(f.Velocity.Z, Is.EqualTo(f.Stats.DashSpeed).Within(1e-4f));

            Advance(f, FighterIntent.None, f.Stats.DashDuration + Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Neutral));

            f.Tick(new FighterIntent { DashPressed = true }, Forward, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Neutral), "le dash est en recharge");
        }

        [Test]
        public void Dash_without_stamina_is_refused()
        {
            var stats = new FighterStats { StaminaMax = 30f, DashStaminaCost = 35f };
            var f = new FighterModel(stats, "T", Planar.Zero);
            f.Tick(new FighterIntent { DashPressed = true }, Forward, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Neutral));
        }

        [Test]
        public void Attack_opens_hit_window_exactly_once_per_step()
        {
            var f = NewFighter();
            int windows = 0;
            f.Tick(new FighterIntent { AttackPressed = true }, Forward, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Attack));
            Assert.That(f.ComboIndex, Is.EqualTo(0));
            float total = f.Stats.LightChain[0].Total;
            for (float t = 0f; t < total + 0.1f; t += Dt)
            {
                f.Tick(FighterIntent.None, Forward, Dt);
                if (f.HitWindowOpened) windows++;
            }
            Assert.That(windows, Is.EqualTo(1));
            Assert.That(f.State, Is.EqualTo(FighterState.Neutral));
        }

        [Test]
        public void Tapping_during_attack_chains_three_hits()
        {
            var f = NewFighter();
            int windows = 0;
            int maxCombo = -1;
            var tap = new FighterIntent { AttackPressed = true };
            for (float t = 0f; t < 2.5f; t += Dt)
            {
                // Un tap toutes les 0,15 s : simule le joueur qui martèle le bouton.
                bool pressNow = ((int)System.Math.Round(t / Dt)) % 9 == 0 && t < 0.8f;
                f.Tick(pressNow ? tap : FighterIntent.None, Forward, Dt);
                if (f.HitWindowOpened) windows++;
                if (f.ComboIndex > maxCombo) maxCombo = f.ComboIndex;
            }
            Assert.That(maxCombo, Is.EqualTo(2), "la chaîne va jusqu'au 3e coup");
            Assert.That(windows, Is.EqualTo(3));
            Assert.That(f.State, Is.EqualTo(FighterState.Neutral));
        }

        [Test]
        public void Guard_reduces_damage_and_keeps_guard()
        {
            var f = NewFighter();
            // Garde maintenue au-delà de la fenêtre de garde parfaite (0,12 s).
            Advance(f, new FighterIntent { GuardHeld = true }, 0.3f);
            Assert.That(f.State, Is.EqualTo(FighterState.Guard));
            var outcome = f.ReceiveHit(100f, -Forward, 3f); // coup venant de devant
            Assert.That(outcome, Is.EqualTo(HitOutcome.Blocked));
            Assert.That(f.Hp, Is.EqualTo(f.Stats.MaxHp - 100f * f.Stats.GuardDamageFactor).Within(1e-3f));
            Assert.That(f.State, Is.EqualTo(FighterState.Guard));
        }

        [Test]
        public void Guard_from_behind_does_not_block()
        {
            var f = NewFighter();
            f.Tick(new FighterIntent { GuardHeld = true }, Forward, Dt);
            var outcome = f.ReceiveHit(100f, Forward, 3f); // attaquant derrière : direction attaquant→défenseur = +Z
            Assert.That(outcome, Is.EqualTo(HitOutcome.Hit));
            Assert.That(f.State, Is.EqualTo(FighterState.Hitstun));
        }

        [Test]
        public void Hit_puts_in_hitstun_then_back_to_neutral_and_knockback_decays()
        {
            var f = NewFighter();
            f.ReceiveHit(50f, Forward, 4f);
            Assert.That(f.State, Is.EqualTo(FighterState.Hitstun));
            f.Tick(new FighterIntent { MoveY = 1f }, Forward, Dt);
            Assert.That(f.Velocity.Z, Is.GreaterThan(0f), "recul appliqué");
            Assert.That(f.Velocity.Z, Is.LessThan(4f), "le recul s'amortit dès le premier tick");
            Advance(f, FighterIntent.None, f.Stats.HitstunDuration + Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Neutral));
            Advance(f, FighterIntent.None, 1f);
            Assert.That(f.Velocity.Magnitude, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void Lethal_hit_kills_and_dead_ignores_intents()
        {
            var f = NewFighter();
            var outcome = f.ReceiveHit(5000f, Forward, 1f);
            Assert.That(outcome, Is.EqualTo(HitOutcome.Killed));
            Assert.That(f.Hp, Is.EqualTo(0f));
            Assert.That(f.IsAlive, Is.False);
            Advance(f, new FighterIntent { MoveY = 1f, AttackPressed = true }, 1f);
            Assert.That(f.State, Is.EqualTo(FighterState.Dead));
            Assert.That(f.ReceiveHit(10f, Forward, 1f), Is.EqualTo(HitOutcome.Miss));
        }

        [Test]
        public void Attack_pressed_during_hitstun_is_buffered_and_fires_after()
        {
            var f = NewFighter();
            f.ReceiveHit(10f, Forward, 0f);
            // Appui 0,1 s avant la fin du hitstun : dans la fenêtre de mémoire (0,18 s).
            Advance(f, FighterIntent.None, f.Stats.HitstunDuration - 0.1f);
            f.Tick(new FighterIntent { AttackPressed = true }, Forward, Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Hitstun));
            Advance(f, FighterIntent.None, 0.1f + Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Attack), "l'appui mémorisé part au premier tick possible");
        }

        [Test]
        public void Attack_pressed_too_early_in_hitstun_is_forgotten()
        {
            var f = NewFighter();
            f.ReceiveHit(10f, Forward, 0f);
            f.Tick(new FighterIntent { AttackPressed = true }, Forward, Dt);
            Advance(f, FighterIntent.None, f.Stats.HitstunDuration + 2 * Dt);
            Assert.That(f.State, Is.EqualTo(FighterState.Neutral));
        }

        [Test]
        public void Stamina_regenerates_outside_dash()
        {
            var f = NewFighter();
            f.Tick(new FighterIntent { DashPressed = true }, Forward, Dt);
            float after = f.Stamina;
            Advance(f, FighterIntent.None, 2f);
            Assert.That(f.Stamina, Is.GreaterThan(after));
            Assert.That(f.Stamina, Is.LessThanOrEqualTo(f.Stats.StaminaMax));
        }
    }
}
