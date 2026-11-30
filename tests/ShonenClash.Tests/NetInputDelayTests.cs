using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    /// <summary>Délai d'entrée de l'hôte égal à environ un demi aller-retour (équité hôte / client).</summary>
    public class NetInputDelayTests
    {
        static FighterIntent Press() => new FighterIntent { AttackPressed = true, AttackHeld = true };

        [Test]
        public void Delay_line_returns_each_intent_n_ticks_later()
        {
            var line = new IntentDelayLine(2);
            Assert.That(line.Push(Press()).AttackPressed, Is.False);
            Assert.That(line.Push(new FighterIntent { MoveX = 1f }).AttackPressed, Is.False);
            Assert.That(line.Push(FighterIntent.None).AttackPressed, Is.True, "l'appui sort 2 ticks plus tard");
            Assert.That(line.Push(FighterIntent.None).MoveX, Is.EqualTo(1f));
            Assert.That(line.Pending, Is.EqualTo(2));
        }

        [Test]
        public void Zero_delay_is_transparent()
        {
            var line = new IntentDelayLine(0);
            Assert.That(line.Push(Press()).AttackPressed, Is.True);
            Assert.That(line.Push(new FighterIntent { MoveY = -1f }).MoveY, Is.EqualTo(-1f));
        }

        [Test]
        public void Lowering_the_delay_never_drops_a_press()
        {
            var line = new IntentDelayLine(3);
            line.Push(Press());
            line.Push(new FighterIntent { DashPressed = true });
            line.Push(FighterIntent.None);
            line.DelayTicks = 0;
            FighterIntent caught = line.Push(new FighterIntent { MoveX = 0.5f });
            Assert.That(caught.AttackPressed, Is.True);
            Assert.That(caught.DashPressed, Is.True);
            Assert.That(caught.MoveX, Is.EqualTo(0.5f), "on rend l'intention la plus récente");
            Assert.That(line.Pending, Is.Zero);
        }

        [Test]
        public void Recommended_delay_is_half_the_round_trip()
        {
            Assert.That(IntentDelayLine.RecommendedTicks(0f), Is.Zero);
            Assert.That(IntentDelayLine.RecommendedTicks(0.066f), Is.EqualTo(2));
            Assert.That(IntentDelayLine.RecommendedTicks(0.1f), Is.EqualTo(3));
            Assert.That(IntentDelayLine.RecommendedTicks(2f), Is.EqualTo(IntentDelayLine.MaxDelayTicks), "borné");
        }

        [Test]
        public void Delayed_source_wraps_the_local_player()
        {
            var src = new DelayedIntentSource(new ScriptSource(), 1);
            var view = new FighterModel(new FighterStats(), "A", Planar.Zero).View;
            Assert.That(src.Sample(view, view, NetRig.Dt).AttackPressed, Is.False);
            Assert.That(src.Sample(view, view, NetRig.Dt).AttackPressed, Is.True);
        }

        sealed class ScriptSource : IIntentSource
        {
            int _n;
            public FighterIntent Sample(in FighterView self, in FighterView opponent, float dt) =>
                _n++ == 0 ? Press() : FighterIntent.None;
        }

        [TestCase(0.03f)]
        [TestCase(0.04f)]
        public void Host_delay_matches_the_time_the_client_input_takes_to_arrive(float oneWayLatency)
        {
            var rig = new NetRig(latency: oneWayLatency);
            Assert.That(rig.Connect(), Is.True);
            rig.Step(120); // pings : aller-retour mesuré (60 à 80 ms)
            Assert.That(rig.StartMatch(), Is.True);
            int delay = rig.Host.MatchLocalInputDelayTicks;
            Assert.That(delay, Is.InRange(2, 3), $"RTT {rig.Host.RoundTripSeconds * 1000f:0} ms");

            // Le client appuie au tick k ; combien de ticks avant que l'hôte l'applique ?
            int clientTick = 0, pressAt = 30, arrivedAfter = -1, hostTicks = 0;
            rig.ClientIntent = () => clientTick++ == pressAt ? Press() : FighterIntent.None;
            int pressHostTick = -1;
            rig.OnHostSample = i =>
            {
                hostTicks++;
                if (clientTick > pressAt && pressHostTick < 0) pressHostTick = hostTicks - 1;
                if (i.AttackPressed && arrivedAfter < 0) arrivedAfter = hostTicks - 1 - pressHostTick;
            };
            rig.Step(120);
            Assert.That(arrivedAfter, Is.GreaterThanOrEqualTo(0), "l'appui du client est arrivé");
            Assert.That(System.Math.Abs(arrivedAfter - delay), Is.LessThanOrEqualTo(1),
                $"l'hôte se retarde de {delay} ticks, l'appui du client met {arrivedAfter} ticks");
        }

        [Test]
        public void Fixed_or_disabled_delay_from_the_options()
        {
            var rig = new NetRig(latency: 0.04f, options: new HostOptions { PlayerName = "Kevin", Seed = 42, Advertise = false, LocalInputDelayTicks = 0 });
            Assert.That(rig.Connect(), Is.True);
            rig.Step(120);
            Assert.That(rig.StartMatch(), Is.True);
            Assert.That(rig.Host.MatchLocalInputDelayTicks, Is.Zero, "0 = comportement d'avant");
        }
    }
}
