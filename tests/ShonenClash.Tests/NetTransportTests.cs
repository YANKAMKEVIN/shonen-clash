using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    public class NetTransportTests
    {
        const float Dt = MatchModel.FixedStep;

        [Test]
        public void Loopback_delivers_immediately_without_latency_and_copies_bytes()
        {
            var net = new LoopbackNetwork();
            net.CreatePair(out LoopbackChannel a, out LoopbackChannel b);
            var payload = new byte[] { 1, 2, 3 };
            a.Send(b.LocalAddress, payload, 3);
            payload[0] = 99; // le tampon de l'appelant est réutilisable aussitôt
            var got = new List<NetDatagram>();
            Assert.That(b.Poll(got), Is.EqualTo(1));
            Assert.That(got[0].From, Is.EqualTo(a.LocalAddress));
            Assert.That(got[0].Data, Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(a.Poll(got), Is.Zero);
        }

        [Test]
        public void Loopback_applies_latency_and_loss_rate()
        {
            var net = new LoopbackNetwork(seed: 4) { Latency = 0.08f };
            net.CreatePair(out LoopbackChannel a, out LoopbackChannel b);
            var got = new List<NetDatagram>();
            a.Send(b.LocalAddress, new byte[] { 7 }, 1);
            net.Advance(0.05f);
            Assert.That(b.Poll(got), Is.Zero, "pas encore arrivé à 50 ms");
            net.Advance(0.031f);
            Assert.That(b.Poll(got), Is.EqualTo(1), "arrivé à 80 ms");

            net.Latency = 0f;
            net.LossRate = 0.2f;
            got.Clear();
            for (int i = 0; i < 2000; i++) a.Send(b.LocalAddress, new byte[] { 1 }, 1);
            b.Poll(got);
            Assert.That(got.Count, Is.InRange(1500, 1700), "≈ 20 % de perte");
        }

        [Test]
        public void Loopback_broadcast_reaches_every_listener_on_the_port()
        {
            var net = new LoopbackNetwork();
            var sender = net.CreateChannel();
            var l1 = net.CreateChannel(NetProtocol.DiscoveryPort);
            var l2 = net.CreateChannel(NetProtocol.DiscoveryPort);
            var elsewhere = net.CreateChannel(1234);
            sender.Send(NetAddress.Broadcast(NetProtocol.DiscoveryPort), new byte[] { 5 }, 1);
            var got = new List<NetDatagram>();
            Assert.That(l1.Poll(got), Is.EqualTo(1));
            Assert.That(l2.Poll(got), Is.EqualTo(1));
            Assert.That(elsewhere.Poll(got), Is.Zero);
        }

        [Test]
        public void Udp_channels_exchange_datagrams_on_localhost()
        {
            using (var a = new UdpChannel())
            using (var b = new UdpChannel())
            {
                Assert.That(a.LocalAddress.Port, Is.Not.Zero, "port éphémère attribué");
                a.Send(NetAddress.Loopback(b.LocalAddress.Port), new byte[] { 0xCA, 0xFE }, 2);
                var got = new List<NetDatagram>();
                var watch = Stopwatch.StartNew();
                while (got.Count == 0 && watch.ElapsedMilliseconds < 2000) { b.Poll(got); Thread.Sleep(2); }
                Assert.That(got.Count, Is.EqualTo(1), "datagramme reçu en moins de 2 s");
                Assert.That(got[0].Data, Is.EqualTo(new byte[] { 0xCA, 0xFE }));
                Assert.That(got[0].From, Is.EqualTo(NetAddress.Loopback(a.LocalAddress.Port)));
            }
        }

        [Test]
        public void Udp_full_session_handshake_and_fight_on_localhost()
        {
            using (var hostChannel = new UdpChannel())
            using (var clientChannel = new UdpChannel())
            {
                var host = new HostSession(hostChannel, new HostOptions { PlayerName = "Kevin", Advertise = false, CountdownSeconds = 0.2f });
                var client = new ClientSession(clientChannel, "Ami", 1);
                host.Open();
                client.Connect(NetAddress.Loopback(hostChannel.LocalAddress.Port));

                var watch = Stopwatch.StartNew();
                bool selected = false, readied = false;
                int pressesReceived = 0;
                while (watch.ElapsedMilliseconds < 5000)
                {
                    host.Tick(Dt);
                    if (host.State == SessionState.Fighting)
                    {
                        if (host.RemoteIntents.Next().AttackPressed) pressesReceived++;
                        host.PublishState(NetRig.SyntheticState(host.CurrentTick));
                    }
                    client.Tick(Dt);
                    if (client.State == SessionState.Fighting) client.SendIntent(new FighterIntent { AttackPressed = client.IntentTick % 5 == 0 });

                    if (!selected && client.State == SessionState.Lobby)
                    {
                        host.SelectCharacter("zoro");
                        client.SelectCharacter("ichigo");
                        selected = true;
                    }
                    if (selected && !readied && host.RemoteCharacter == "ichigo" && client.RemoteCharacter == "zoro")
                    {
                        host.SetReady(true);
                        client.SetReady(true);
                        readied = true;
                    }
                    if (client.StatesReceived >= 10 && pressesReceived >= 3) break;
                    Thread.Sleep(2);
                }
                Assert.That(client.State, Is.EqualTo(SessionState.Fighting), "combat lancé en UDP réel");
                Assert.That(client.StatesReceived, Is.GreaterThanOrEqualTo(10));
                Assert.That(pressesReceived, Is.GreaterThanOrEqualTo(3));

                client.Leave();
                watch.Restart();
                while (host.State != SessionState.Disconnected && watch.ElapsedMilliseconds < 2000) { host.Tick(Dt); client.Tick(Dt); Thread.Sleep(2); }
                Assert.That(host.DisconnectReason, Is.EqualTo(DisconnectReason.RemoteLeft));
            }
        }
    }
}
