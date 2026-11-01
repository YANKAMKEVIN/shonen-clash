using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    public class NetSessionTests
    {
        const float Dt = NetRig.Dt;

        [Test]
        public void Handshake_brings_both_sides_to_lobby_with_names_seed_and_rules()
        {
            var rig = new NetRig();
            int hostPeerEvents = 0, clientPeerEvents = 0;
            rig.Host.PeerConnected += () => hostPeerEvents++;
            rig.Client.PeerConnected += () => clientPeerEvents++;

            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.Host.RemotePlayerName, Is.EqualTo("Ami"));
            Assert.That(rig.Client.RemotePlayerName, Is.EqualTo("Kevin"));
            Assert.That(rig.Client.Seed, Is.EqualTo(42));
            Assert.That(rig.Client.Rules.RoundsToWin, Is.EqualTo(2));
            Assert.That(rig.Client.Rules.RoundSeconds, Is.EqualTo(90f));
            Assert.That(rig.Client.LocalSlot, Is.EqualTo(1));
            Assert.That(rig.Host.LocalSlot, Is.EqualTo(0));
            Assert.That(rig.Host.RemoteAddress, Is.EqualTo(rig.ClientChannel.LocalAddress));
            Assert.That(hostPeerEvents, Is.EqualTo(1));
            Assert.That(clientPeerEvents, Is.EqualTo(1));
            rig.Step(10);
            Assert.That(rig.Host.PendingReliableCount, Is.Zero, "tout a été acquitté");
            Assert.That(rig.Client.PendingReliableCount, Is.Zero);
        }

        [Test]
        public void Selection_and_ready_start_a_synchronized_countdown()
        {
            var rig = new NetRig(latency: 0.02f);
            Assert.That(rig.Connect(), Is.True);
            var hostStates = new List<SessionState>();
            rig.Host.StateChanged += hostStates.Add;

            rig.Host.SelectCharacter("goku");
            rig.Client.SelectCharacter("naruto");
            rig.Step(10);
            Assert.That(rig.Host.RemoteCharacter, Is.EqualTo("naruto"));
            Assert.That(rig.Client.RemoteCharacter, Is.EqualTo("goku"));
            Assert.That(rig.Client.SetReady(true), Is.True);
            rig.Step(10);
            Assert.That(rig.Host.RemoteReady, Is.True);
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Lobby), "il faut les deux prêts");

            Assert.That(rig.Host.SetReady(true), Is.True);
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Ready));
            uint startTick = rig.Host.MatchStartTick;
            Assert.That(startTick - rig.Host.MatchIssuedTick, Is.EqualTo(180u), "3 s de compte à rebours à 60 Hz");

            Assert.That(rig.StepUntil(() => rig.Client.State == SessionState.Ready, 1f), Is.True);
            Assert.That(rig.Client.MatchStartTick, Is.EqualTo(startTick));
            Assert.That(rig.StepUntil(() => rig.Host.State == SessionState.Fighting, 4f), Is.True);
            Assert.That(rig.Host.CurrentTick, Is.EqualTo(startTick));
            Assert.That(rig.StepUntil(() => rig.Client.State == SessionState.Fighting, 0.2f), Is.True,
                "le client démarre à quelques ticks près");
            CollectionAssert.AreEqual(new[] { SessionState.Ready, SessionState.Fighting }, hostStates);
        }

        [Test]
        public void Changing_character_cancels_ready()
        {
            var rig = new NetRig();
            Assert.That(rig.Connect(), Is.True);
            rig.Host.SelectCharacter("goku");
            rig.Client.SelectCharacter("naruto");
            rig.Client.SetReady(true);
            rig.Step(5);
            Assert.That(rig.Host.RemoteReady, Is.True);
            rig.Client.SelectCharacter("gaara");
            rig.Step(5);
            Assert.That(rig.Host.RemoteCharacter, Is.EqualTo("gaara"));
            Assert.That(rig.Host.RemoteReady, Is.False);
            rig.Host.SetReady(true);
            rig.Step(5);
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Lobby));
        }

        [Test]
        public void Host_character_chosen_before_client_joins_is_transmitted()
        {
            var rig = new NetRig();
            rig.Host.Open();
            Assert.That(rig.Host.SelectCharacter("vegeta"), Is.True);
            Assert.That(rig.Host.SetReady(true), Is.False, "pas prêt sans adversaire");
            rig.Client.Connect(rig.HostChannel.LocalAddress);
            rig.Step(10);
            Assert.That(rig.Client.RemoteCharacter, Is.EqualTo("vegeta"));
        }

        [Test]
        public void Full_session_survives_20_percent_loss_and_80ms_latency()
        {
            var rig = new NetRig(latency: 0.08f, loss: 0.2f, jitter: 0.01f, seed: 2026);
            Assert.That(rig.Connect(10f), Is.True, "handshake malgré les pertes");
            Assert.That(rig.StartMatch(maxSeconds: 20f), Is.True, "lobby et compte à rebours malgré les pertes");
            rig.Step(120);
            Assert.That(rig.Client.StatesReceived, Is.GreaterThan(30), "des états arrivent (30 Hz, 20 % perdus)");
            Assert.That(rig.Host.IntentFramesReceived, Is.GreaterThan(60));
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Fighting));
            Assert.That(rig.Client.State, Is.EqualTo(SessionState.Fighting));
            Assert.That(rig.Host.ResentCount + rig.Client.ResentCount, Is.GreaterThan(0), "les messages perdus ont été ré-émis");
            Assert.That(rig.Client.RoundTripSeconds, Is.EqualTo(0.17f).Within(0.04f), "RTT ≈ 2 × 80 ms + gigue");
        }

        [Test]
        public void Lobby_to_fight_succeeds_for_many_loss_patterns()
        {
            for (int seed = 1; seed <= 25; seed++)
            {
                var rig = new NetRig(latency: 0.08f, loss: 0.2f, jitter: 0.02f, seed: seed);
                Assert.That(rig.Connect(10f), Is.True, $"handshake, graine {seed}");
                Assert.That(rig.StartMatch(maxSeconds: 20f), Is.True, $"début du combat, graine {seed}");
                Assert.That(rig.Host.EndMatch(0, 2, 0), Is.True);
                Assert.That(rig.StepUntil(() => rig.Client.State == SessionState.Finished, 5f), Is.True, $"fin du match, graine {seed}");
            }
        }

        [Test]
        public void Remote_intents_reach_host_and_presses_are_consumed_once()
        {
            var rig = new NetRig();
            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.StartMatch(), Is.True);

            int presses = 0, tick = 0;
            var sampled = new List<FighterIntent>();
            rig.ClientIntent = () =>
            {
                tick++;
                bool press = tick % 10 == 0;
                if (press) presses++;
                return new FighterIntent { MoveX = 0.25f, MoveY = 1f, AttackPressed = press, GuardHeld = tick > 50 };
            };
            rig.OnHostSample = sampled.Add;
            rig.Step(100);
            rig.ClientIntent = () => new FighterIntent { MoveX = 0.25f, MoveY = 1f, GuardHeld = true };
            rig.Step(3); // la dernière trame envoyée est échantillonnée au tick suivant

            int received = 0;
            foreach (var i in sampled) if (i.AttackPressed) received++;
            Assert.That(received, Is.EqualTo(presses), "chaque appui donne exactement une attaque côté hôte");
            FighterIntent last = sampled[sampled.Count - 1];
            Assert.That(last.MoveY, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(last.MoveX, Is.EqualTo(0.25f).Within(1e-3f));
            Assert.That(last.GuardHeld, Is.True);
        }

        [Test]
        public void Presses_survive_packet_loss_thanks_to_redundancy()
        {
            var rig = new NetRig(latency: 0.03f, loss: 0.2f, seed: 11);
            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.StartMatch(), Is.True);
            int presses = 0, tick = 0, received = 0;
            rig.ClientIntent = () =>
            {
                tick++;
                bool press = tick % 12 == 0;
                if (press) presses++;
                return new FighterIntent { AttackPressed = press };
            };
            rig.OnHostSample = i => { if (i.AttackPressed) received++; };
            rig.Step(600);
            rig.ClientIntent = null;
            rig.Step(30);
            Assert.That(presses, Is.EqualTo(50));
            Assert.That(received, Is.EqualTo(presses), "redondance ×4 : aucun appui perdu à 20 % de perte");
            Assert.That(rig.Host.RemoteIntents.StarvedSamples, Is.GreaterThan(0), "des ticks sans trame neuve ont repris la précédente");
        }

        [Test]
        public void Remote_intent_source_ignores_older_frames_and_counts_gaps()
        {
            var src = new RemoteIntentSource();
            var frame = new PackedIntent[4];
            frame[0] = IntentCodec.Pack(new FighterIntent { MoveY = 1f });
            Assert.That(src.Receive(10, frame, 1), Is.EqualTo(1));

            frame[0] = IntentCodec.Pack(new FighterIntent { MoveY = -1f, AttackPressed = true });
            Assert.That(src.Receive(5, frame, 1), Is.Zero, "trame plus ancienne ignorée");
            Assert.That(src.StaleFrames, Is.EqualTo(1));
            FighterIntent now = src.Next();
            Assert.That(now.MoveY, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(now.AttackPressed, Is.False);

            // Le tick 20 arrive avec 2 intentions d'historique : 7 ticks (11..17) jamais reçus.
            frame[0] = IntentCodec.Pack(new FighterIntent { MoveX = 1f });
            frame[1] = IntentCodec.Pack(new FighterIntent { DashPressed = true });
            Assert.That(src.Receive(20, frame, 2), Is.EqualTo(2));
            Assert.That(src.LostFrames, Is.EqualTo(8));
            now = src.Next();
            Assert.That(now.DashPressed, Is.True, "le front de l'historique est récupéré");
            Assert.That(now.MoveX, Is.EqualTo(1f).Within(1e-3f));

            // Rien de neuf : l'intention maintenue est conservée, le front ne se répète pas.
            now = src.Next();
            Assert.That(now.MoveX, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(now.DashPressed, Is.False);
            Assert.That(src.StarvedSamples, Is.EqualTo(1));
        }

        [Test]
        public void Host_publishes_states_at_30_hz_and_client_ignores_older_ones()
        {
            var rig = new NetRig(latency: 0.03f, jitter: 0.05f, seed: 3);
            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.StartMatch(), Is.True);
            int sentBefore = rig.Host.StatesSent;
            var ticks = new List<uint>();
            rig.Client.StateReceived += s => ticks.Add(s.Tick);
            rig.Step(120);
            Assert.That(rig.Host.StatesSent - sentBefore, Is.EqualTo(60), "120 ticks à 60 Hz → 60 états à 30 Hz");
            Assert.That(rig.Client.StaleStates, Is.GreaterThan(0), "la gigue de 50 ms réordonne des paquets");
            for (int i = 1; i < ticks.Count; i++) Assert.That(ticks[i], Is.GreaterThan(ticks[i - 1]), "états acceptés strictement croissants");
        }

        [Test]
        public void Timeout_disconnects_both_sides_after_three_seconds()
        {
            var rig = new NetRig();
            Assert.That(rig.Connect(), Is.True);
            DisconnectReason hostReason = DisconnectReason.None, clientReason = DisconnectReason.None;
            rig.Host.Disconnected += r => hostReason = r;
            rig.Client.Disconnected += r => clientReason = r;

            rig.Net.LossRate = 1f; // le Wi-Fi tombe
            rig.Step((int)(2.8f / Dt));
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Lobby), "pas avant 3 s");
            Assert.That(rig.Client.State, Is.EqualTo(SessionState.Lobby));
            rig.Step((int)(0.4f / Dt));
            Assert.That(hostReason, Is.EqualTo(DisconnectReason.Timeout));
            Assert.That(clientReason, Is.EqualTo(DisconnectReason.Timeout));
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Disconnected));
            Assert.That(rig.Client.State, Is.EqualTo(SessionState.Disconnected));
        }

        [Test]
        public void Connecting_to_nobody_times_out()
        {
            var net = new LoopbackNetwork();
            var channel = net.CreateChannel();
            var client = new ClientSession(channel, "Seul", 1);
            client.Connect(new NetAddress(10, 9, 9, 9, 1234));
            for (int i = 0; i < 200; i++) { net.Advance(Dt); client.Tick(Dt); }
            Assert.That(client.State, Is.EqualTo(SessionState.Disconnected));
            Assert.That(client.DisconnectReason, Is.EqualTo(DisconnectReason.Timeout));
        }

        [Test]
        public void Bye_disconnects_cleanly_in_the_middle_of_a_fight()
        {
            var rig = new NetRig(latency: 0.02f);
            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.StartMatch(), Is.True);
            DisconnectReason hostReason = DisconnectReason.None;
            rig.Host.Disconnected += r => hostReason = r;

            rig.Client.Leave();
            Assert.That(rig.Client.State, Is.EqualTo(SessionState.Disconnected));
            Assert.That(rig.Client.DisconnectReason, Is.EqualTo(DisconnectReason.LocalLeft));
            rig.Step(5);
            Assert.That(hostReason, Is.EqualTo(DisconnectReason.RemoteLeft), "bien avant le timeout de 3 s");
            Assert.That(rig.Client.PendingReliableCount, Is.Zero, "Bye acquitté");
        }

        [Test]
        public void Bye_gets_through_even_with_heavy_loss()
        {
            var rig = new NetRig(loss: 0.5f, seed: 5);
            Assert.That(rig.Connect(), Is.True);
            rig.Host.Leave();
            rig.Step(60);
            Assert.That(rig.Client.State, Is.EqualTo(SessionState.Disconnected));
            Assert.That(rig.Client.DisconnectReason, Is.EqualTo(DisconnectReason.RemoteLeft));
        }

        [Test]
        public void Rematch_returns_both_to_lobby_and_a_second_match_starts()
        {
            var rig = new NetRig(latency: 0.03f, loss: 0.1f, seed: 8);
            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.StartMatch(), Is.True);
            rig.Step(60);

            MatchEndMessage clientResult = default;
            rig.Client.MatchEnded += r => clientResult = r;
            Assert.That(rig.Host.EndMatch(1, 1, 2), Is.True);
            Assert.That(rig.StepUntil(() => rig.Client.State == SessionState.Finished, 2f), Is.True);
            Assert.That(clientResult.Winner, Is.EqualTo(1));
            Assert.That(clientResult.ScoreClient, Is.EqualTo(2));

            bool hostSawRequest = false;
            rig.Host.RematchRequested += () => hostSawRequest = true;
            rig.Client.RequestRematch();
            rig.Step(30);
            Assert.That(hostSawRequest, Is.True);
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Finished), "il faut les deux demandes");
            rig.Host.RequestRematch();
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Lobby));
            Assert.That(rig.StepUntil(() => rig.Client.State == SessionState.Lobby, 2f), Is.True);
            Assert.That(rig.Host.LocalReady || rig.Host.RemoteReady || rig.Client.LocalReady, Is.False, "prêts remis à zéro");
            Assert.That(rig.Client.LocalCharacter, Is.EqualTo("naruto"), "persos conservés");

            uint firstMatchLast = rig.Client.LatestState.Tick;
            rig.Host.SetReady(true);
            rig.Client.SetReady(true);
            Assert.That(rig.StepUntil(() => rig.Host.State == SessionState.Fighting && rig.Client.State == SessionState.Fighting, 10f), Is.True);
            rig.Step(30);
            Assert.That(rig.Client.LatestState.Tick, Is.GreaterThan(firstMatchLast));
            Assert.That(rig.Client.LatestState.Tick, Is.GreaterThanOrEqualTo(rig.Client.MatchIssuedTick), "aucun état du match précédent");
        }

        [Test]
        public void Second_client_is_refused_with_session_full()
        {
            var rig = new NetRig();
            Assert.That(rig.Connect(), Is.True);
            var intruderChannel = rig.Net.CreateChannel();
            var intruder = new ClientSession(intruderChannel, "Intrus", 5);
            intruder.Connect(rig.HostChannel.LocalAddress);
            for (int i = 0; i < 20; i++) { rig.Step(); intruder.Tick(Dt); }
            Assert.That(intruder.State, Is.EqualTo(SessionState.Disconnected));
            Assert.That(intruder.DisconnectReason, Is.EqualTo(DisconnectReason.SessionFull));
            Assert.That(rig.Host.RemotePlayerName, Is.EqualTo("Ami"), "le premier client garde sa place");
            Assert.That(rig.Client.State, Is.EqualTo(SessionState.Lobby));
        }

        [Test]
        public void Protocol_version_mismatch_is_reported_to_the_client()
        {
            var net = new LoopbackNetwork();
            var hostChannel = net.CreateChannel(NetProtocol.DefaultGamePort);
            var host = new HostSession(hostChannel, new HostOptions { Advertise = false });
            host.Open();
            var clientChannel = net.CreateChannel();
            var client = new ClientSession(clientChannel, "Ancien", 3);
            clientChannel.Unplugged = true; // le Hello v1 de Connect se perd…
            client.Connect(hostChannel.LocalAddress);
            clientChannel.Unplugged = false;

            // … et on simule un client d'une autre version (en-tête version 99).
            var w = new NetWriter();
            NetProtocol.WriteHeader(w, MessageType.Hello, 0, 99);
            new HelloMessage { PlayerName = "Ancien", ProtocolVersion = 99 }.Write(w);
            clientChannel.Send(hostChannel.LocalAddress, w.Buffer, w.Length);

            host.Tick(Dt);
            client.Tick(Dt);
            Assert.That(host.HasPeer, Is.False, "l'hôte n'adopte pas un client incompatible");
            Assert.That(client.State, Is.EqualTo(SessionState.Disconnected));
            Assert.That(client.DisconnectReason, Is.EqualTo(DisconnectReason.VersionMismatch));
        }

        [Test]
        public void Garbage_packets_are_ignored()
        {
            var rig = new NetRig();
            Assert.That(rig.Connect(), Is.True);
            var rogue = rig.Net.CreateChannel();
            rogue.Send(rig.HostChannel.LocalAddress, new byte[] { 1, 2, 3, 4, 5 }, 5);
            // Paquet du vrai client mais tronqué : en-tête valide, corps manquant.
            var w = new NetWriter();
            NetProtocol.WriteHeader(w, MessageType.Ping);
            rig.ClientChannel.Send(rig.HostChannel.LocalAddress, w.Buffer, w.Length);
            Assert.DoesNotThrow(() => rig.Step(5));
            Assert.That(rig.Host.ProtocolErrors, Is.EqualTo(1));
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Lobby));
        }

        [Test]
        public void Host_remote_intents_plug_into_match_model()
        {
            var rig = new NetRig();
            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.StartMatch(), Is.True);
            var match = new MatchModel(
                new FighterModel(new FighterStats(), "A", new Planar(0f, -3f)),
                new FighterModel(new FighterStats(), "B", new Planar(0f, 3f)));
            match.IntroSeconds = 0f;
            IIntentSource remote = rig.Host.RemoteIntents;
            rig.ClientIntent = () => new FighterIntent { MoveY = 1f }; // le client avance vers l'hôte
            rig.HostState = () => new NetMatchState
            {
                Phase = match.Phase, TimeLeft = match.TimeLeft, Winner = (sbyte)match.Winner,
                A = NetFighterState.FromView(match.A.View), B = NetFighterState.FromView(match.B.View),
            };
            rig.OnHostSample = null;
            for (int i = 0; i < 90; i++)
            {
                rig.Step();
                FighterIntent b = remote.Sample(match.B.View, match.A.View, Dt);
                match.Tick(FighterIntent.None, b, Dt);
            }
            Assert.That(match.B.Position.Z, Is.LessThan(2.5f), "B piloté par le réseau s'est rapproché");
            Assert.That(rig.Client.Interpolator.Sample().B.Position.Z, Is.LessThan(2.6f), "le client voit son combattant avancer");
        }
    }
}
