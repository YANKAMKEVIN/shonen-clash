using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace ShonenClash.Core.Net
{
    /// <summary>
    /// Canal UDP IPv4 réel. Une socket liée à 0.0.0.0:port (0 = port éphémère), broadcast autorisé,
    /// un thread de fond qui reçoit et empile dans une file thread-safe ; <see cref="Poll"/> la vide sur le thread principal.
    /// Les envois sont synchrones mais ne bloquent pas en pratique (UDP).
    /// </summary>
    public sealed class UdpChannel : INetChannel
    {
        /// <summary>Taille maximale d'un datagramme accepté (nos paquets font moins de 200 octets).</summary>
        public const int MaxDatagramSize = 1400;

        readonly Socket _socket;
        readonly Thread _thread;
        readonly ConcurrentQueue<NetDatagram> _inbox = new ConcurrentQueue<NetDatagram>();
        volatile bool _running;
        int _sendErrors;
        int _receiveErrors;

        public NetAddress LocalAddress { get; }

        /// <summary>Nombre d'envois en échec (réseau injoignable…), pour le diagnostic.</summary>
        public int SendErrors => _sendErrors;
        /// <summary>Nombre d'erreurs de réception ignorées (ICMP « port injoignable » sous Windows…).</summary>
        public int ReceiveErrors => _receiveErrors;

        /// <param name="port">Port local ; 0 pour un port éphémère choisi par le système.</param>
        /// <param name="reuseAddress">Vrai pour le port de découverte, partagé par plusieurs écouteurs.</param>
        public UdpChannel(ushort port = 0, bool reuseAddress = false)
        {
            _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try
            {
                if (reuseAddress) _socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _socket.EnableBroadcast = true;
                _socket.ReceiveTimeout = 250; // le thread vérifie régulièrement s'il doit s'arrêter
                _socket.Bind(new IPEndPoint(IPAddress.Any, port));
            }
            catch
            {
                _socket.Close();
                throw;
            }
            var local = (IPEndPoint)_socket.LocalEndPoint;
            LocalAddress = new NetAddress(NetAddress.AnyIp, (ushort)local.Port);
            _running = true;
            _thread = new Thread(ReceiveLoop) { IsBackground = true, Name = "ShonenClash.UdpChannel" };
            _thread.Start();
        }

        public void Send(NetAddress to, byte[] data, int length)
        {
            if (!_running) return;
            try
            {
                _socket.SendTo(data, 0, length, SocketFlags.None, ToEndPoint(to));
            }
            catch (SocketException) { Interlocked.Increment(ref _sendErrors); }
            catch (ObjectDisposedException) { }
        }

        public int Poll(List<NetDatagram> received)
        {
            int n = 0;
            while (_inbox.TryDequeue(out NetDatagram d)) { received.Add(d); n++; }
            return n;
        }

        void ReceiveLoop()
        {
            var buffer = new byte[MaxDatagramSize];
            EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
            while (_running)
            {
                int length;
                try
                {
                    length = _socket.ReceiveFrom(buffer, 0, buffer.Length, SocketFlags.None, ref remote);
                }
                catch (SocketException e)
                {
                    if (!_running) break;
                    if (e.SocketErrorCode != SocketError.TimedOut && e.SocketErrorCode != SocketError.WouldBlock)
                        Interlocked.Increment(ref _receiveErrors);
                    continue;
                }
                catch (ObjectDisposedException) { break; }

                if (length <= 0) continue;
                var ep = (IPEndPoint)remote;
                byte[] ipBytes = ep.Address.GetAddressBytes();
                if (ipBytes.Length != 4) continue; // IPv4 uniquement
                var copy = new byte[length];
                Buffer.BlockCopy(buffer, 0, copy, 0, length);
                _inbox.Enqueue(new NetDatagram(NetAddress.FromIpBytes(ipBytes, (ushort)ep.Port), copy, length));
            }
        }

        static IPEndPoint ToEndPoint(NetAddress address) => new IPEndPoint(new IPAddress(address.GetIpBytes()), address.Port);

        public void Dispose()
        {
            if (!_running) return;
            _running = false;
            try { _socket.Close(); } catch (SocketException) { }
            if (_thread.IsAlive && Thread.CurrentThread != _thread) _thread.Join(1000);
        }
    }
}
