using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace ShonenClash.Core.Net
{
    /// <summary>
    /// Réseau simulé en mémoire pour les tests : latence (aller simple), gigue, perte, broadcast.
    /// Le temps est manuel (<see cref="Advance"/>) et l'aléa est seedé : un test donne toujours le même résultat.
    /// Sans latence ni gigue, un envoi est livré immédiatement (sous réserve de la perte).
    /// </summary>
    public sealed class LoopbackNetwork
    {
        struct InFlight
        {
            public double DueTime;
            public long Order;
            public NetAddress From;
            public NetAddress To;
            public byte[] Data;
        }

        readonly object _lock = new object();
        readonly Dictionary<NetAddress, LoopbackChannel> _channels = new Dictionary<NetAddress, LoopbackChannel>();
        readonly List<InFlight> _inFlight = new List<InFlight>();
        readonly Random _rng;
        long _order;
        byte _nextHost = 1;
        ushort _nextPort = 50000;

        /// <summary>Latence aller simple en secondes.</summary>
        public float Latency { get; set; }
        /// <summary>Gigue en secondes : chaque paquet reçoit en plus un délai uniforme dans [0, Jitter] (peut réordonner).</summary>
        public float Jitter { get; set; }
        /// <summary>Probabilité de perte de chaque paquet (0 à 1).</summary>
        public float LossRate { get; set; }
        /// <summary>Horloge simulée en secondes.</summary>
        public double Now { get; private set; }

        public long SentCount { get; private set; }
        public long DroppedCount { get; private set; }
        public long DeliveredCount { get; private set; }

        public LoopbackNetwork(int seed = 12345)
        {
            _rng = new Random(seed);
        }

        /// <summary>Crée un canal ; chaque appel simule un appareil distinct (IP 10.0.0.N) sauf adresse explicite.</summary>
        public LoopbackChannel CreateChannel(ushort port = 0)
        {
            lock (_lock)
            {
                var address = new NetAddress(10, 0, 0, _nextHost++, port == 0 ? _nextPort++ : port);
                return CreateChannelLocked(address);
            }
        }

        public LoopbackChannel CreateChannel(NetAddress address)
        {
            lock (_lock) return CreateChannelLocked(address);
        }

        LoopbackChannel CreateChannelLocked(NetAddress address)
        {
            if (_channels.ContainsKey(address)) throw new InvalidOperationException($"adresse déjà utilisée : {address}");
            var channel = new LoopbackChannel(this, address);
            _channels.Add(address, channel);
            return channel;
        }

        /// <summary>Raccourci : deux canaux reliés (deux « appareils »).</summary>
        public void CreatePair(out LoopbackChannel a, out LoopbackChannel b)
        {
            a = CreateChannel();
            b = CreateChannel();
        }

        /// <summary>Fait avancer l'horloge et livre les paquets arrivés à échéance (dans l'ordre d'échéance).</summary>
        public void Advance(float dt)
        {
            lock (_lock)
            {
                Now += dt;
                if (_inFlight.Count == 0) return;
                _inFlight.Sort((x, y) => x.DueTime != y.DueTime ? x.DueTime.CompareTo(y.DueTime) : x.Order.CompareTo(y.Order));
                int delivered = 0;
                while (delivered < _inFlight.Count && _inFlight[delivered].DueTime <= Now + 1e-9)
                {
                    InFlight p = _inFlight[delivered];
                    DeliverLocked(p.From, p.To, p.Data);
                    delivered++;
                }
                _inFlight.RemoveRange(0, delivered);
            }
        }

        internal void Send(NetAddress from, NetAddress to, byte[] data, int length)
        {
            lock (_lock)
            {
                if (to.IsBroadcast)
                {
                    foreach (var kv in _channels)
                        if (kv.Key.Port == to.Port && kv.Key != from)
                            Route(from, kv.Key, data, length);
                }
                else Route(from, to, data, length);
            }
        }

        void Route(NetAddress from, NetAddress to, byte[] data, int length)
        {
            SentCount++;
            if (LossRate > 0f && _rng.NextDouble() < LossRate) { DroppedCount++; return; }
            var copy = new byte[length];
            Buffer.BlockCopy(data, 0, copy, 0, length);
            double delay = Latency + (Jitter > 0f ? _rng.NextDouble() * Jitter : 0.0);
            if (delay <= 0.0)
            {
                DeliverLocked(from, to, copy);
                return;
            }
            _inFlight.Add(new InFlight { DueTime = Now + delay, Order = _order++, From = from, To = to, Data = copy });
        }

        void DeliverLocked(NetAddress from, NetAddress to, byte[] data)
        {
            if (!_channels.TryGetValue(to, out LoopbackChannel target)) { DroppedCount++; return; }
            DeliveredCount++;
            target.Enqueue(new NetDatagram(from, data, data.Length));
        }

        internal void Remove(LoopbackChannel channel)
        {
            lock (_lock) _channels.Remove(channel.LocalAddress);
        }
    }

    /// <summary>Canal en mémoire attaché à un <see cref="LoopbackNetwork"/>.</summary>
    public sealed class LoopbackChannel : INetChannel
    {
        readonly LoopbackNetwork _network;
        readonly ConcurrentQueue<NetDatagram> _inbox = new ConcurrentQueue<NetDatagram>();
        bool _disposed;

        /// <summary>Coupe ce canal (envois et réceptions perdus), pour simuler un téléphone qui quitte le Wi-Fi.</summary>
        public bool Unplugged { get; set; }

        public NetAddress LocalAddress { get; }

        internal LoopbackChannel(LoopbackNetwork network, NetAddress address)
        {
            _network = network;
            LocalAddress = address;
        }

        public void Send(NetAddress to, byte[] data, int length)
        {
            if (_disposed || Unplugged) return;
            _network.Send(LocalAddress, to, data, length);
        }

        internal void Enqueue(NetDatagram datagram)
        {
            if (_disposed || Unplugged) return;
            _inbox.Enqueue(datagram);
        }

        public int Poll(List<NetDatagram> received)
        {
            int n = 0;
            while (_inbox.TryDequeue(out NetDatagram d)) { received.Add(d); n++; }
            return n;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _network.Remove(this);
        }
    }
}
