using System;
using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Prédiction locale du déplacement du client PvP. Banc : un MatchModel joue le rôle de l'hôte ; les intentions du
    /// client (combattant B) lui arrivent avec <c>L</c> ticks de retard et ses états reviennent avec <c>L</c> ticks.
    /// </summary>
    public class NetPredictionTests
    {
        const float Dt = MatchModel.FixedStep;

        sealed class Bench
        {
            public readonly MatchModel Host;
            public readonly MovementPredictor Predictor = new MovementPredictor();
            readonly int _latency;
            readonly Queue<FighterIntent> _toHost = new Queue<FighterIntent>();
            readonly Queue<(uint tick, NetFighterState b, Planar a)> _toClient = new Queue<(uint, NetFighterState, Planar)>();
            uint _tick;
            NetFighterState _latestB;
            uint _latestTick;
            Planar _latestA;
            public Func<int, FighterIntent> HostA = _ => FighterIntent.None;

            public Bench(int latencyTicks)
            {
                _latency = latencyTicks;
                Host = new MatchModel(
                    new FighterModel(new FighterStats(), "Hôte", new Planar(0f, -4f)),
                    new FighterModel(new FighterStats(), "Client", new Planar(0f, 4f)), 90f) { IntroSeconds = 0f };
                for (int i = 0; i < latencyTicks; i++) _toHost.Enqueue(FighterIntent.None);
                _latestB = Snapshot(Host.B);
                _latestA = Host.A.Position;
            }

            static NetFighterState Snapshot(FighterModel f) =>
                new NetFighterState { Position = f.Position, Facing = f.Facing, State = f.State, Hp = f.Hp, MaxHp = f.Stats.MaxHp };

            /// <summary>Un tick : le client prédit avec son intention, l'hôte simule avec une intention vieille de L ticks.</summary>
            public void Step(in FighterIntent clientIntent)
            {
                Predictor.Tick(clientIntent, _latestB, _latestTick, _latestA, Host.B.Stats, 2 * _latency, Dt);
                _toHost.Enqueue(clientIntent);
                Host.Tick(HostA((int)_tick), _toHost.Dequeue(), Dt);
                _tick++;
                _toClient.Enqueue((_tick, Snapshot(Host.B), Host.A.Position));
                if (_toClient.Count > _latency)
                {
                    var s = _toClient.Dequeue();
                    _latestTick = s.tick; _latestB = s.b; _latestA = s.a;
                }
            }

            /// <summary>Position que l'hôte aura pour B quand il aura reçu toutes les intentions déjà envoyées.</summary>
            public Planar Truth => Host.B.Position;
            public Planar Displayed => _latestB.Position;
        }

        static FighterIntent Walk(float x, float y) => new FighterIntent { MoveX = x, MoveY = y };

        [Test]
        public void Stick_moves_the_local_fighter_on_the_first_tick()
        {
            var bench = new Bench(4); // 4 ticks par trajet : 133 ms d'aller-retour
            bench.Step(FighterIntent.None);
            Planar start = bench.Predictor.Position;
            bench.Step(Walk(1f, 0f));
            Assert.That(Planar.Distance(bench.Predictor.Position, start), Is.GreaterThan(0.05f), "retour immédiat");
            Assert.That(Planar.Distance(bench.Displayed, start), Is.LessThan(1e-4f), "sans prédiction, rien ne bouge encore");
        }

        [TestCase(2)]
        [TestCase(4)]
        public void Prediction_converges_to_the_host_after_walking(int latency)
        {
            var bench = new Bench(latency);
            for (int t = 0; t < 90; t++) bench.Step(Walk(t < 45 ? 1f : -0.5f, 0.3f));
            for (int t = 0; t < 40; t++) bench.Step(FighterIntent.None);
            Assert.That(Planar.Distance(bench.Predictor.Position, bench.Truth), Is.LessThan(0.05f));
        }

        [Test]
        public void While_walking_the_prediction_stays_close_to_what_the_host_will_compute()
        {
            var bench = new Bench(3);
            var predicted = new List<Planar>();
            var truth = new List<Planar>();
            for (int t = 0; t < 150; t++)
            {
                bench.Step(Walk((float)Math.Sin(t * 0.05), 0.5f));
                predicted.Add(bench.Predictor.Position);
                truth.Add(bench.Truth);
            }
            // La prédiction du tick t correspond à ce que l'hôte calcule au tick t + L.
            float worst = 0f;
            for (int t = 20; t < 147; t++) worst = Math.Max(worst, Planar.Distance(predicted[t], truth[t + 3]));
            Assert.That(worst, Is.LessThan(0.2f), $"écart maximal {worst:0.000} m");
        }

        [Test]
        public void Knockback_from_the_host_is_followed_softly()
        {
            var bench = new Bench(3);
            // L'hôte s'approche et frappe ; le client marche vers lui puis subit le coup.
            bench.HostA = t => new FighterIntent { MoveY = 1f, AttackPressed = t % 10 == 0 };
            for (int t = 0; t < 240; t++) bench.Step(Walk(0f, 0.2f));
            Assert.That(bench.Host.B.HitsTaken, Is.GreaterThan(0), "le client a été touché");
            bench.HostA = _ => FighterIntent.None;
            for (int t = 0; t < 60; t++) bench.Step(FighterIntent.None);
            Assert.That(Planar.Distance(bench.Predictor.Position, bench.Truth), Is.LessThan(0.05f));
            Assert.That(bench.Predictor.SnapCount, Is.Zero, "pas de saut visible pour un simple recul");
        }

        [Test]
        public void Teleport_snaps_to_the_host()
        {
            var bench = new Bench(2);
            for (int t = 0; t < 10; t++) bench.Step(FighterIntent.None);
            bench.Host.B.SetPosition(new Planar(6f, 6f)); // nouvelle manche, substitution…
            for (int t = 0; t < 10; t++) bench.Step(FighterIntent.None);
            Assert.That(Planar.Distance(bench.Predictor.Position, bench.Truth), Is.LessThan(1e-3f));
            Assert.That(bench.Predictor.SnapCount, Is.EqualTo(1));
        }
    }
}
