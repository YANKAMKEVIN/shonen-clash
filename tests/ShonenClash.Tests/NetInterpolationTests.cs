using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    public class NetInterpolationTests
    {
        const float Dt = MatchModel.FixedStep;

        static NetMatchState StateAt(uint tick, float ax, float bz = 3f, float hp = 100f)
        {
            return new NetMatchState
            {
                Tick = tick,
                A = new NetFighterState { Position = new Planar(ax, 0f), Facing = new Planar(1f, 0f), Hp = hp },
                B = new NetFighterState { Position = new Planar(0f, bz), Facing = new Planar(0f, -1f) },
            };
        }

        [Test]
        public void Interpolates_positions_between_two_states()
        {
            var interp = new StateInterpolator();
            Assert.That(interp.Push(StateAt(100, 0f)), Is.True);
            Assert.That(interp.Sample().A.Position.X, Is.EqualTo(0f));
            Assert.That(interp.Push(StateAt(102, 1f, hp: 80f)), Is.True);
            Assert.That(interp.Count, Is.EqualTo(2));

            Assert.That(interp.Sample().A.Position.X, Is.EqualTo(0f).Within(1e-5f), "départ : position affichée");
            Assert.That(interp.Sample().A.Hp, Is.EqualTo(80f), "les champs discrets suivent l'état le plus récent");
            interp.Advance(Dt);
            Assert.That(interp.Sample().A.Position.X, Is.EqualTo(0.5f).Within(1e-4f), "mi-chemin après un tick sur deux");
            interp.Advance(Dt);
            Assert.That(interp.Sample().A.Position.X, Is.EqualTo(1f).Within(1e-4f));
            interp.Advance(Dt * 5);
            Assert.That(interp.Sample().A.Position.X, Is.EqualTo(1f).Within(1e-4f), "pas d'extrapolation");
        }

        [Test]
        public void New_state_starts_from_displayed_position_without_jump()
        {
            var interp = new StateInterpolator();
            interp.Push(StateAt(0, 0f));
            interp.Push(StateAt(2, 1f));
            interp.Advance(Dt); // affiché : 0,5
            interp.Push(StateAt(4, 2f)); // arrivé en avance
            Assert.That(interp.Sample().A.Position.X, Is.EqualTo(0.5f).Within(1e-4f), "continuité de l'affichage");
            interp.Advance(Dt);
            Assert.That(interp.Sample().A.Position.X, Is.EqualTo(1.25f).Within(1e-4f));
        }

        [Test]
        public void Snaps_when_gap_exceeds_two_meters()
        {
            var interp = new StateInterpolator();
            interp.Push(StateAt(0, 0f));
            interp.Push(StateAt(2, 5f)); // téléportation de 5 m
            Assert.That(interp.Sample().A.Position.X, Is.EqualTo(5f), "saut immédiat");
            Assert.That(interp.Sample().B.Position.Z, Is.EqualTo(3f), "l'autre combattant n'est pas concerné");
            Assert.That(interp.SnapCount, Is.EqualTo(1));
            interp.Push(StateAt(4, 6.5f)); // 1,5 m : interpolé
            Assert.That(interp.Sample().A.Position.X, Is.EqualTo(5f).Within(1e-4f));
            Assert.That(interp.SnapCount, Is.EqualTo(1));
        }

        [Test]
        public void Ignores_stale_states_and_interpolates_facing()
        {
            var interp = new StateInterpolator();
            interp.Push(StateAt(10, 0f));
            Assert.That(interp.Push(StateAt(10, 1f)), Is.False, "même tick");
            Assert.That(interp.Push(StateAt(8, 1f)), Is.False, "plus ancien");
            var turned = StateAt(12, 0f);
            turned.A.Facing = new Planar(0f, 1f);
            interp.Push(turned);
            interp.Advance(Dt);
            Planar f = interp.Sample().A.Facing;
            Assert.That(f.Magnitude, Is.EqualTo(1f).Within(1e-4f), "orientation normalisée");
            Assert.That(f.X, Is.EqualTo(f.Z).Within(1e-4f), "à mi-chemin entre +X et +Z");
            interp.Reset();
            Assert.That(interp.HasState, Is.False);
        }
    }
}
