using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    /// <summary>Constructeur d'états côté hôte, relais des événements de combat et règles du salon.</summary>
    public class NetStateBuilderTests
    {
        const float Dt = NetRig.Dt;

        static SetModel NewSet(SetRules rules = null)
        {
            var a = Roster.Get(Roster.Sora).CreateFighter(new Planar(0f, -3f));
            var b = Roster.Get(Roster.Mio).CreateFighter(new Planar(0f, 3f));
            return new SetModel(a, b, rules ?? new SetRules { RoundSeconds = 30f });
        }

        [Test]
        public void Build_reflects_set_round_scores_and_fighters()
        {
            SetModel set = NewSet();
            var builder = new NetStateBuilder();
            NetMatchState s = builder.Capture(set);
            Assert.That(s.Round, Is.EqualTo(1));
            Assert.That(s.RoundsToWin, Is.EqualTo(2));
            Assert.That(s.SetPhase, Is.EqualTo(SetPhase.Round));
            Assert.That(s.SetWinner, Is.EqualTo(-1));
            Assert.That(s.Phase, Is.EqualTo(MatchPhase.Intro));
            Assert.That(s.A.Position.Z, Is.EqualTo(-3f).Within(0.01f));
            Assert.That(s.B.MaxHp, Is.EqualTo(set.Match.B.Stats.MaxHp));
            Assert.That(s.A.Energy, Is.EqualTo(set.Match.A.Energy));
            Assert.That(s.A.EnergyMax, Is.EqualTo(set.Match.A.Stats.EnergyMax));
            Assert.That(s.CinematicOwner, Is.EqualTo(-1));

            // Jusqu'à la fin du set, IA contre IA.
            var aiA = new SimpleAi(AiLevel.Hard, 1);
            var aiB = new SimpleAi(AiLevel.Hard, 2);
            int guard = 0;
            while (!set.IsFinished && guard++ < 60 * 400)
            {
                set.Tick(aiA.Sample(set.Match.A.View, set.Match.B.View, Dt), aiB.Sample(set.Match.B.View, set.Match.A.View, Dt), Dt);
                s = builder.Capture(set);
                Assert.That(s.ScoreA, Is.EqualTo(set.WinsA));
                Assert.That(s.ScoreB, Is.EqualTo(set.WinsB));
                Assert.That(s.Round, Is.EqualTo(set.Round));
                Assert.That(s.A.Hp, Is.EqualTo(set.Match.A.Hp));
                Assert.That(s.ProjectileCount, Is.EqualTo(System.Math.Min(set.Match.Projectiles.Count, NetMatchState.MaxProjectiles)));
            }
            Assert.That(set.IsFinished, Is.True);
            Assert.That(s.SetPhase, Is.EqualTo(SetPhase.Finished));
            Assert.That(s.SetWinner, Is.EqualTo(set.SetWinner));
            Assert.That(builder.EventsRecorded, Is.GreaterThan(10));
        }

        [Test]
        public void Events_are_repeated_within_the_window_then_dropped()
        {
            SetModel set = NewSet();
            var builder = new NetStateBuilder { EventWindowTicks = 15 };
            ushort fightStartedId = 0;
            int ticksVisible = 0;
            for (int i = 0; i < 200; i++)
            {
                set.Tick(FighterIntent.None, FighterIntent.None, Dt);
                NetMatchState s = builder.Capture(set);
                bool seen = false;
                ushort previous = 0;
                for (int e = 0; e < s.EventCount; e++)
                {
                    if (e > 0) Assert.That(NetProtocol.SequenceDiff(s.Events[e].Id, previous), Is.GreaterThan(0), "identifiants croissants");
                    previous = s.Events[e].Id;
                    if (s.Events[e].Type != MatchEventType.FightStarted) continue;
                    if (fightStartedId == 0) fightStartedId = s.Events[e].Id;
                    Assert.That(s.Events[e].Id, Is.EqualTo(fightStartedId), "même identifiant à chaque répétition");
                    seen = true;
                }
                if (seen) ticksVisible++;
            }
            Assert.That(fightStartedId, Is.Not.Zero, "FightStarted relayé");
            Assert.That(ticksVisible, Is.EqualTo(15), "répété pendant la fenêtre, puis oublié");
        }

        [Test]
        public void Client_receives_each_event_once_and_in_order_despite_loss()
        {
            var rig = new NetRig(latency: 0.03f, loss: 0.25f, jitter: 0.01f, seed: 3);
            SetModel set = NewSet();
            var builder = new NetStateBuilder();
            var aiA = new SimpleAi(AiLevel.Hard, 5);
            var aiB = new SimpleAi(AiLevel.Hard, 6);
            var sent = new List<NetMatchEvent>();
            var received = new List<NetMatchEvent>();
            rig.Client.MatchEventReceived += e => received.Add(e);
            rig.HostState = () =>
            {
                if (rig.Host.State == SessionState.Fighting && !set.IsFinished)
                {
                    set.Tick(aiA.Sample(set.Match.A.View, set.Match.B.View, Dt), aiB.Sample(set.Match.B.View, set.Match.A.View, Dt), Dt);
                    builder.RecordTick(set);
                    foreach (MatchEvent e in set.Events) sent.Add(NetMatchEvent.From(e, 0));
                }
                return builder.Build(set);
            };

            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.StartMatch(), Is.True);
            rig.Step(60 * 20);
            Assert.That(sent.Count, Is.GreaterThan(20), "le combat produit des événements");
            // Les derniers événements peuvent être encore en vol : on compare le préfixe reçu.
            Assert.That(received.Count, Is.GreaterThan(sent.Count - 10));
            for (int i = 0; i < received.Count; i++)
            {
                Assert.That(received[i].Type, Is.EqualTo(sent[i].Type), $"événement {i}");
                Assert.That(received[i].Fighter, Is.EqualTo(sent[i].Fighter), $"événement {i}");
                if (i > 0) Assert.That(NetProtocol.SequenceDiff(received[i].Id, received[i - 1].Id), Is.EqualTo(1), "aucun trou ni doublon");
            }
            Assert.That(rig.Client.MatchEventsReceived, Is.EqualTo(received.Count));
        }

        [Test]
        public void Interpolator_places_projectiles_on_the_fighters_timeline()
        {
            var interp = new StateInterpolator();
            var p = new NetProjectileState { Id = 1, Position = new Planar(0f, 4f), Direction = new Planar(0f, 1f), Speed = 12f, Alive = true };
            var s1 = new NetMatchState { Tick = 100 };
            var s2 = new NetMatchState { Tick = 102, Projectiles = new[] { p }, ProjectileCount = 1 };
            interp.Push(s1);
            Assert.That(interp.ProjectilePosition(p).Z, Is.EqualTo(4f), "un seul état : position brute");
            interp.Push(s2);
            // Début de l'intervalle : le projectile est reculé de vitesse × écart (2 ticks).
            Assert.That(interp.ProjectilePosition(p).Z, Is.EqualTo(4f - 12f * 2f * Dt).Within(1e-4f));
            interp.Advance(Dt);
            Assert.That(interp.ProjectilePosition(p).Z, Is.EqualTo(4f - 12f * Dt).Within(1e-4f));
            interp.Advance(Dt);
            Assert.That(interp.ProjectilePosition(p).Z, Is.EqualTo(4f).Within(1e-4f));
            p.Alive = false;
            Assert.That(interp.ProjectilePosition(p).Z, Is.EqualTo(4f), "projectile détruit : position de destruction");
        }

        [Test]
        public void Host_rules_changed_in_lobby_reach_the_client_before_start()
        {
            var rig = new NetRig(latency: 0.02f, loss: 0.2f);
            Assert.That(rig.Connect(), Is.True);
            NetMatchRules seen = default;
            int changes = 0;
            rig.Client.RulesChanged += r => { seen = r; changes++; };
            var rules = new NetMatchRules { RoundSeconds = 60f, RoundsToWin = 3, SuddenDeathSeconds = 15f, ArenaId = "val_lanternes" };
            Assert.That(rig.Host.SetRules(rules), Is.True);
            Assert.That(rig.Host.Rules.ArenaId, Is.EqualTo("val_lanternes"));
            Assert.That(rig.StepUntil(() => changes > 0, 5f), Is.True);
            Assert.That(seen.ArenaId, Is.EqualTo("val_lanternes"));
            Assert.That(rig.Client.Rules.RoundsToWin, Is.EqualTo(3));
            Assert.That(rig.Client.Rules.RoundSeconds, Is.EqualTo(60f));

            // Changement juste avant de se déclarer prêts : l'ordre fiable garantit Rules avant Start.
            rig.Host.SetRules(new NetMatchRules { RoundSeconds = 45f, RoundsToWin = 1, SuddenDeathSeconds = 10f, ArenaId = "cite_cloches" });
            Assert.That(rig.StartMatch(), Is.True);
            Assert.That(rig.Client.Rules.ArenaId, Is.EqualTo("cite_cloches"));
            Assert.That(rig.Client.Rules.RoundsToWin, Is.EqualTo(1));
            Assert.That(rig.Host.SetRules(rules), Is.False, "règles figées hors lobby");
        }

        [Test]
        public void Rules_set_before_a_client_joins_are_sent_in_welcome()
        {
            var rig = new NetRig();
            rig.Host.SetRules(new NetMatchRules { RoundSeconds = 90f, RoundsToWin = 3, SuddenDeathSeconds = 15f, ArenaId = "cimes_ambre" });
            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.Client.Rules.ArenaId, Is.EqualTo("cimes_ambre"));
            Assert.That(rig.Client.Rules.RoundsToWin, Is.EqualTo(3));
        }
    }
}
