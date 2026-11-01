using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    public class NetDiscoveryTests
    {
        const float Dt = MatchModel.FixedStep;

        [Test]
        public void Client_sees_host_beacon_with_room_name_and_game_port()
        {
            var net = new LoopbackNetwork();
            var hostChannel = net.CreateChannel(NetProtocol.DefaultGamePort);
            var listenerChannel = net.CreateChannel(NetProtocol.DiscoveryPort);
            var beacon = new LanBeacon(hostChannel, "Salon de Kevin", hostChannel.LocalAddress.Port);
            var discovery = new LanDiscovery(listenerChannel);
            var found = new List<DiscoveredHost>();
            discovery.HostFound += found.Add;

            beacon.Tick(Dt);
            discovery.Tick(Dt);
            Assert.That(discovery.Hosts.Count, Is.EqualTo(1));
            DiscoveredHost h = discovery.Hosts[0];
            Assert.That(h.RoomName, Is.EqualTo("Salon de Kevin"));
            Assert.That(h.Address, Is.EqualTo(hostChannel.LocalAddress), "IP de l'émetteur + port de jeu annoncé");
            Assert.That(h.CanJoin, Is.True);
            Assert.That(found.Count, Is.EqualTo(1));

            for (int i = 0; i < 60; i++) { beacon.Tick(Dt); discovery.Tick(Dt); }
            Assert.That(discovery.Hosts.Count, Is.EqualTo(1), "pas de doublon");
            Assert.That(found.Count, Is.EqualTo(1));
        }

        [Test]
        public void Beacon_is_sent_every_half_second()
        {
            var net = new LoopbackNetwork();
            var hostChannel = net.CreateChannel();
            var beacon = new LanBeacon(hostChannel, "Salon", 1234);
            for (int i = 0; i < 110; i++) beacon.Tick(Dt); // 1,83 s : beacons à 0 ; 0,5 ; 1 ; 1,5 s
            Assert.That(beacon.BeaconsSent, Is.EqualTo(4));
        }

        [Test]
        public void Host_expires_after_three_seconds_of_silence()
        {
            var net = new LoopbackNetwork();
            var hostChannel = net.CreateChannel();
            var listenerChannel = net.CreateChannel(NetProtocol.DiscoveryPort);
            var beacon = new LanBeacon(hostChannel, "Salon", hostChannel.LocalAddress.Port);
            var discovery = new LanDiscovery(listenerChannel);
            DiscoveredHost lost = null;
            discovery.HostLost += h => lost = h;

            for (int i = 0; i < 30; i++) { beacon.Tick(Dt); discovery.Tick(Dt); }
            Assert.That(discovery.Hosts.Count, Is.EqualTo(1));

            // L'hôte s'arrête (dernier beacon à t ≈ 0 s, le suivant serait parti à 0,5 s).
            for (int i = 0; i < (int)(2.4f / Dt); i++) discovery.Tick(Dt);
            Assert.That(discovery.Hosts.Count, Is.EqualTo(1), "encore visible avant 3 s");
            for (int i = 0; i < (int)(0.8f / Dt); i++) discovery.Tick(Dt);
            Assert.That(discovery.Hosts.Count, Is.Zero);
            Assert.That(lost, Is.Not.Null);
        }

        [Test]
        public void Several_hosts_are_listed_and_garbage_is_ignored()
        {
            var net = new LoopbackNetwork();
            var listenerChannel = net.CreateChannel(NetProtocol.DiscoveryPort);
            var other = net.CreateChannel();
            var discovery = new LanDiscovery(listenerChannel);
            var h1 = net.CreateChannel(NetProtocol.DefaultGamePort);
            var h2 = net.CreateChannel(NetProtocol.DefaultGamePort);
            new LanBeacon(h1, "Un", h1.LocalAddress.Port).SendNow();
            new LanBeacon(h2, "Deux", h2.LocalAddress.Port) { IsOpen = false }.SendNow();
            other.Send(NetAddress.Broadcast(NetProtocol.DiscoveryPort), new byte[] { 9, 9, 9 }, 3);
            discovery.Tick(Dt);
            Assert.That(discovery.Hosts.Count, Is.EqualTo(2));
            Assert.That(discovery.InvalidPackets, Is.EqualTo(1));
            DiscoveredHost two = discovery.Hosts[0].RoomName == "Deux" ? discovery.Hosts[0] : discovery.Hosts[1];
            Assert.That(two.IsOpen, Is.False);
            Assert.That(two.CanJoin, Is.False, "salon complet");
        }

        [Test]
        public void Host_session_advertises_until_a_client_joins_then_client_connects_from_discovery()
        {
            var net = new LoopbackNetwork();
            var hostChannel = net.CreateChannel(NetProtocol.DefaultGamePort);
            var host = new HostSession(hostChannel, new HostOptions { RoomName = "Arène", PlayerName = "Kevin" });
            host.Open();
            var listenerChannel = net.CreateChannel(NetProtocol.DiscoveryPort);
            var discovery = new LanDiscovery(listenerChannel);
            for (int i = 0; i < 10; i++) { net.Advance(Dt); host.Tick(Dt); discovery.Tick(Dt); }
            Assert.That(discovery.Hosts.Count, Is.EqualTo(1));
            Assert.That(discovery.Hosts[0].RoomName, Is.EqualTo("Arène"));

            var clientChannel = net.CreateChannel();
            var client = new ClientSession(clientChannel, "Ami", 1);
            client.Connect(discovery.Hosts[0].Address);
            for (int i = 0; i < 20; i++) { net.Advance(Dt); host.Tick(Dt); client.Tick(Dt); discovery.Tick(Dt); }
            Assert.That(client.State, Is.EqualTo(SessionState.Lobby));
            int sent = host.Beacon.BeaconsSent;
            for (int i = 0; i < 200; i++) { net.Advance(Dt); host.Tick(Dt); client.Tick(Dt); discovery.Tick(Dt); }
            Assert.That(host.Beacon.BeaconsSent, Is.EqualTo(sent), "plus de beacon une fois le salon complet");
            Assert.That(discovery.Hosts.Count, Is.Zero, "le salon complet disparaît de la liste après 3 s");
        }
    }
}
