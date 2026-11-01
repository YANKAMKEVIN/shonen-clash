using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Net
{
    /// <summary>
    /// Format du beacon de découverte (broadcast UDP, port <see cref="NetProtocol.DiscoveryPort"/>) :
    /// magic u32 « SCLB » | version du protocole u8 | bloc { nom du salon, port de jeu u16, ouvert u8 }.
    /// Distinct des paquets de jeu (autre magic) : un écouteur ne confond jamais les deux.
    /// </summary>
    public struct BeaconMessage
    {
        public const uint Magic = 0x424C4353; // « SCLB » en little-endian

        public byte ProtocolVersion;
        public string RoomName;
        public ushort GamePort;
        public bool IsOpen;

        public void Write(NetWriter w)
        {
            w.WriteUInt32(Magic);
            w.WriteByte(ProtocolVersion);
            int block = w.BeginBlock();
            w.WriteString(RoomName, 32);
            w.WriteUInt16(GamePort);
            w.WriteBool(IsOpen);
            w.EndBlock(block);
        }

        public static bool TryRead(NetReader r, out BeaconMessage beacon)
        {
            beacon = default;
            try
            {
                if (r.Remaining < 5 || r.ReadUInt32() != Magic) return false;
                beacon.ProtocolVersion = r.ReadByte();
                int end = r.BeginBlock();
                beacon.RoomName = r.ReadString();
                beacon.GamePort = r.ReadUInt16();
                beacon.IsOpen = !r.Has(end, 1) || r.ReadBool();
                r.EndBlock(end);
                return beacon.GamePort != 0;
            }
            catch (NetProtocolException)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Côté hôte : émet un beacon toutes les <see cref="Interval"/> secondes vers l'adresse de broadcast
    /// (et d'éventuelles cibles supplémentaires, ex. broadcast dirigé du sous-réseau 192.168.1.255).
    /// N'écoute rien : il peut partager le canal de jeu de l'hôte (le port source importe peu, le port de jeu est dans le beacon).
    /// </summary>
    public sealed class LanBeacon
    {
        readonly INetChannel _channel;
        readonly NetWriter _writer = new NetWriter(64);
        readonly List<NetAddress> _targets = new List<NetAddress>();
        float _timer;

        public string RoomName { get; set; }
        public ushort GamePort { get; set; }
        /// <summary>Faux quand l'hôte a déjà un adversaire (le salon reste visible mais grisé).</summary>
        public bool IsOpen { get; set; } = true;
        public float Interval { get; set; } = 0.5f;
        public int BeaconsSent { get; private set; }
        public IReadOnlyList<NetAddress> Targets => _targets;

        public LanBeacon(INetChannel channel, string roomName, ushort gamePort, ushort discoveryPort = NetProtocol.DiscoveryPort)
        {
            _channel = channel ?? throw new ArgumentNullException(nameof(channel));
            RoomName = roomName ?? string.Empty;
            GamePort = gamePort;
            _targets.Add(NetAddress.Broadcast(discoveryPort));
        }

        public void AddTarget(NetAddress target)
        {
            if (!_targets.Contains(target)) _targets.Add(target);
        }

        /// <summary>Le premier beacon part au premier Tick, puis toutes les <see cref="Interval"/> secondes.</summary>
        public void Tick(float dt)
        {
            _timer -= dt;
            if (_timer > 1e-6f) return;
            _timer += Interval;
            if (_timer < 0f) _timer = Interval;
            SendNow();
        }

        public void SendNow()
        {
            _writer.Reset();
            new BeaconMessage { ProtocolVersion = NetProtocol.Version, RoomName = RoomName, GamePort = GamePort, IsOpen = IsOpen }.Write(_writer);
            for (int i = 0; i < _targets.Count; i++) _channel.Send(_targets[i], _writer.Buffer, _writer.Length);
            BeaconsSent++;
        }
    }

    /// <summary>Un hôte vu sur le réseau local.</summary>
    public sealed class DiscoveredHost
    {
        /// <summary>Adresse de jeu à passer à <see cref="ClientSession.Connect"/> (IP de l'émetteur + port annoncé).</summary>
        public NetAddress Address { get; internal set; }
        public string RoomName { get; internal set; }
        public byte ProtocolVersion { get; internal set; }
        public bool IsOpen { get; internal set; }
        /// <summary>Instant (horloge de la découverte) du dernier beacon reçu.</summary>
        public double LastSeen { get; internal set; }
        public bool IsCompatible => ProtocolVersion == NetProtocol.Version;
        /// <summary>Joignable : même version et pas encore d'adversaire.</summary>
        public bool CanJoin => IsCompatible && IsOpen;

        public override string ToString() => $"{RoomName} @ {Address}";
    }

    /// <summary>
    /// Côté client : écoute les beacons sur un canal lié au port de découverte et tient la liste des hôtes vus,
    /// chacun expirant après <see cref="ExpirySeconds"/> sans beacon. Piloté par <see cref="Tick"/> (thread principal).
    /// </summary>
    public sealed class LanDiscovery
    {
        readonly INetChannel _channel;
        readonly List<NetDatagram> _received = new List<NetDatagram>(16);
        readonly NetReader _reader = new NetReader();
        readonly List<DiscoveredHost> _hosts = new List<DiscoveredHost>();

        public float ExpirySeconds { get; set; } = 3f;
        public double Time { get; private set; }
        public IReadOnlyList<DiscoveredHost> Hosts => _hosts;
        public int InvalidPackets { get; private set; }

        public event Action<DiscoveredHost> HostFound;
        public event Action<DiscoveredHost> HostLost;
        /// <summary>Un hôte connu a changé (nom, ouverture).</summary>
        public event Action<DiscoveredHost> HostUpdated;

        public LanDiscovery(INetChannel channel)
        {
            _channel = channel ?? throw new ArgumentNullException(nameof(channel));
        }

        public void Tick(float dt)
        {
            Time += dt;
            _received.Clear();
            _channel.Poll(_received);
            for (int i = 0; i < _received.Count; i++)
            {
                NetDatagram d = _received[i];
                _reader.Reset(d.Data, 0, d.Length);
                if (!BeaconMessage.TryRead(_reader, out BeaconMessage beacon)) { InvalidPackets++; continue; }
                Upsert(d.From.WithPort(beacon.GamePort), beacon);
            }
            _received.Clear();

            for (int i = _hosts.Count - 1; i >= 0; i--)
            {
                DiscoveredHost h = _hosts[i];
                if (Time - h.LastSeen <= ExpirySeconds) continue;
                _hosts.RemoveAt(i);
                HostLost?.Invoke(h);
            }
        }

        void Upsert(NetAddress address, in BeaconMessage beacon)
        {
            for (int i = 0; i < _hosts.Count; i++)
            {
                DiscoveredHost h = _hosts[i];
                if (h.Address != address) continue;
                bool changed = h.RoomName != beacon.RoomName || h.IsOpen != beacon.IsOpen || h.ProtocolVersion != beacon.ProtocolVersion;
                h.RoomName = beacon.RoomName;
                h.IsOpen = beacon.IsOpen;
                h.ProtocolVersion = beacon.ProtocolVersion;
                h.LastSeen = Time;
                if (changed) HostUpdated?.Invoke(h);
                return;
            }
            var host = new DiscoveredHost
            {
                Address = address,
                RoomName = beacon.RoomName,
                ProtocolVersion = beacon.ProtocolVersion,
                IsOpen = beacon.IsOpen,
                LastSeen = Time,
            };
            _hosts.Add(host);
            HostFound?.Invoke(host);
        }

        public void Clear() => _hosts.Clear();
    }
}
