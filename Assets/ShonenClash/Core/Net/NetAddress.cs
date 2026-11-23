using System;

namespace ShonenClash.Core.Net
{
    /// <summary>
    /// Adresse IPv4 + port, indépendante de System.Net (utilisable par le loopback en mémoire comme par l'UDP réel).
    /// L'IP est rangée en « ordre de lecture » : a.b.c.d → (a &lt;&lt; 24) | (b &lt;&lt; 16) | (c &lt;&lt; 8) | d.
    /// </summary>
    public readonly struct NetAddress : IEquatable<NetAddress>
    {
        public readonly uint Ip;
        public readonly ushort Port;

        public NetAddress(uint ip, ushort port) { Ip = ip; Port = port; }

        public NetAddress(byte a, byte b, byte c, byte d, ushort port)
        {
            Ip = ((uint)a << 24) | ((uint)b << 16) | ((uint)c << 8) | d;
            Port = port;
        }

        public const uint LoopbackIp = 0x7F000001u;
        public const uint BroadcastIp = 0xFFFFFFFFu;
        public const uint AnyIp = 0u;

        public static NetAddress Loopback(ushort port) => new NetAddress(LoopbackIp, port);
        public static NetAddress Broadcast(ushort port) => new NetAddress(BroadcastIp, port);

        public bool IsBroadcast => Ip == BroadcastIp;
        public bool IsValid => Port != 0;

        public NetAddress WithPort(ushort port) => new NetAddress(Ip, port);

        /// <summary>Les quatre octets de l'IP, dans l'ordre réseau.</summary>
        public byte[] GetIpBytes() => new[] { (byte)(Ip >> 24), (byte)(Ip >> 16), (byte)(Ip >> 8), (byte)Ip };

        public static NetAddress FromIpBytes(byte[] bytes, ushort port)
        {
            if (bytes == null || bytes.Length != 4) throw new ArgumentException("IPv4 attendue (4 octets)", nameof(bytes));
            return new NetAddress(bytes[0], bytes[1], bytes[2], bytes[3], port);
        }

        /// <summary>Lit « a.b.c.d » ; renvoie faux si le texte n'est pas une IPv4 valide.</summary>
        public static bool TryParse(string text, ushort port, out NetAddress address)
        {
            address = default;
            if (string.IsNullOrEmpty(text)) return false;
            string[] parts = text.Trim().Split('.');
            if (parts.Length != 4) return false;
            uint ip = 0;
            for (int i = 0; i < 4; i++)
            {
                if (!byte.TryParse(parts[i], out byte b)) return false;
                ip = (ip << 8) | b;
            }
            address = new NetAddress(ip, port);
            return true;
        }

        /// <summary>
        /// Lit « a.b.c.d » ou « a.b.c.d:port » (saisie manuelle de l'IP de l'hôte) ; sans port, <paramref name="defaultPort"/>.
        /// Refuse un port nul ou hors limites, et 0.0.0.0 / 255.255.255.255 (pas des hôtes joignables).
        /// </summary>
        public static bool TryParseEndPoint(string text, ushort defaultPort, out NetAddress address)
        {
            address = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string s = text.Trim();
            ushort port = defaultPort;
            int colon = s.IndexOf(':');
            if (colon >= 0)
            {
                if (!ushort.TryParse(s.Substring(colon + 1), out port) || port == 0) return false;
                s = s.Substring(0, colon);
            }
            if (!TryParse(s, port, out NetAddress parsed)) return false;
            if (parsed.Ip == AnyIp || parsed.Ip == BroadcastIp || port == 0) return false;
            address = parsed;
            return true;
        }

        /// <summary>
        /// Code de salon court à afficher par l'hôte : le dernier octet de son IP (« 124 » pour 192.168.1.124). Le client
        /// le complète avec son propre sous-réseau (<see cref="TryParseHostInput"/>), ce qui suffit sur un Wi-Fi domestique
        /// (/24). Sur un réseau plus large, l'hôte affiche les deux derniers octets (<paramref name="octets"/> = 2, « 1.124 »).
        /// </summary>
        public string RoomCode(int octets = 1)
        {
            byte[] b = GetIpBytes();
            return octets >= 2 ? b[2] + "." + b[3] : b[3].ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Saisie du client : code de salon (« 124 », ou « 1.124 »), complété avec le début de l'IP locale
        /// <paramref name="local"/>, ou adresse complète (« 192.168.1.124 », « …:port », voir <see cref="TryParseEndPoint"/>).
        /// Refuse les octets 0 et 255 en dernière position (réseau, diffusion) et un code sans IP locale connue.
        /// </summary>
        public static bool TryParseHostInput(string text, NetAddress local, ushort defaultPort, out NetAddress address)
        {
            address = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string s = text.Trim();
            string[] parts = s.Split('.');
            if (parts.Length == 4 || s.IndexOf(':') >= 0) return TryParseEndPoint(s, defaultPort, out address);
            if (parts.Length > 2 || local.Ip == AnyIp) return false;
            var bytes = local.GetIpBytes();
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length == 0 || parts[i].Length > 3) return false;
                foreach (char c in parts[i]) if (c < '0' || c > '9') return false;
                int v = int.Parse(parts[i], System.Globalization.CultureInfo.InvariantCulture);
                if (v > 255) return false;
                bytes[4 - parts.Length + i] = (byte)v;
            }
            if (bytes[3] == 0 || bytes[3] == 255 || defaultPort == 0) return false;
            address = FromIpBytes(bytes, defaultPort);
            return true;
        }

        public bool Equals(NetAddress other) => Ip == other.Ip && Port == other.Port;
        public override bool Equals(object obj) => obj is NetAddress other && Equals(other);
        public override int GetHashCode() => (int)(Ip * 31u + Port);
        public static bool operator ==(NetAddress a, NetAddress b) => a.Equals(b);
        public static bool operator !=(NetAddress a, NetAddress b) => !a.Equals(b);

        public string IpString => $"{Ip >> 24}.{(Ip >> 16) & 0xFF}.{(Ip >> 8) & 0xFF}.{Ip & 0xFF}";
        public override string ToString() => $"{IpString}:{Port}";
    }

    /// <summary>Un datagramme reçu : l'expéditeur et une copie privée des octets.</summary>
    public readonly struct NetDatagram
    {
        public readonly NetAddress From;
        public readonly byte[] Data;
        public readonly int Length;

        public NetDatagram(NetAddress from, byte[] data, int length)
        {
            From = from; Data = data; Length = length;
        }
    }
}
