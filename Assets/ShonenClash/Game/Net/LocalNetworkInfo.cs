using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using ShonenClash.Core.Net;
using UnityEngine;

namespace ShonenClash.Game.Net
{
    /// <summary>Adresse IPv4 locale retenue pour le jeu en réseau local.</summary>
    public struct LocalIpv4
    {
        /// <summary>IP du téléphone (port 0).</summary>
        public NetAddress Address;
        /// <summary>Masque de sous-réseau (255.255.255.0 si inconnu).</summary>
        public uint Mask;
        public string InterfaceName;
        /// <summary>Vrai si l'interface ressemble au Wi-Fi (wlan, point d'accès) plutôt qu'à l'Ethernet.</summary>
        public bool LooksLikeWifi;

        public string IpString => Address.IpString;

        /// <summary>Broadcast dirigé du sous-réseau (ex. 192.168.1.255) : passe sur des points d'accès qui bloquent 255.255.255.255.</summary>
        public NetAddress DirectedBroadcast(ushort port) => new NetAddress((Address.Ip & Mask) | ~Mask, port);
    }

    /// <summary>
    /// Trouve l'IPv4 locale à afficher pour la saisie manuelle (« Isolation client Wi-Fi : saisissez l'IP »).
    /// Ordre : interfaces réseau (Wi-Fi puis Ethernet ; cellulaire, VPN et liaison locale exclus), puis sous Android
    /// <c>WifiManager.getConnectionInfo().getIpAddress()</c>, puis l'astuce de la socket UDP « connectée » (aucun paquet émis).
    /// Ne lève jamais : renvoie faux si rien n'est trouvé (pas de réseau).
    /// </summary>
    public static class LocalNetworkInfo
    {
        const uint DefaultMask = 0xFFFFFF00u;

        public static bool TryGet(out LocalIpv4 result)
        {
            result = default;
            if (TryFromInterfaces(out result)) return true;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (TryFromAndroidWifi(out result)) return true;
#endif
            return TryFromRouting(out result);
        }

        /// <summary>Texte prêt à afficher : « 192.168.1.20 » (avec « :port » si le port n'est pas celui par défaut), ou null.</summary>
        public static string Describe(ushort gamePort)
        {
            if (!TryGet(out LocalIpv4 ip)) return null;
            return gamePort == 0 || gamePort == NetProtocol.DefaultGamePort ? ip.IpString : ip.IpString + ":" + gamePort;
        }

        static bool TryFromInterfaces(out LocalIpv4 best)
        {
            best = default;
            int bestScore = -1;
            NetworkInterface[] interfaces;
            try { interfaces = NetworkInterface.GetAllNetworkInterfaces(); }
            catch (Exception) { return false; } // certaines versions d'Android refusent l'énumération

            foreach (NetworkInterface ni in interfaces)
            {
                try
                {
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    // Android/Mono renvoie parfois Unknown pour une interface active.
                    if (ni.OperationalStatus != OperationalStatus.Up && ni.OperationalStatus != OperationalStatus.Unknown) continue;
                    int score = ScoreInterface(ni.Name ?? string.Empty, ni.NetworkInterfaceType);
                    if (score < 0) continue;

                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ua.Address)) continue;
                        byte[] b = ua.Address.GetAddressBytes();
                        if (b[0] == 169 && b[1] == 254) continue; // liaison locale (pas de DHCP)
                        int s = score + (IsPrivate(b) ? 1 : 0);
                        if (s <= bestScore) continue;
                        bestScore = s;
                        best = new LocalIpv4
                        {
                            Address = NetAddress.FromIpBytes(b, 0),
                            Mask = ReadMask(ua),
                            InterfaceName = ni.Name,
                            LooksLikeWifi = score >= 3,
                        };
                    }
                }
                catch (Exception) { /* interface illisible : on passe à la suivante */ }
            }
            return bestScore >= 0;
        }

        /// <summary>-1 = à exclure (cellulaire, VPN, virtuelle) ; 3 = Wi-Fi ou point d'accès ; 2 = Ethernet ; 1 = autre.</summary>
        static int ScoreInterface(string name, NetworkInterfaceType type)
        {
            string n = name.ToLowerInvariant();
            if (n.StartsWith("rmnet") || n.StartsWith("ccmni") || n.StartsWith("pdp") || n.StartsWith("v4-") || n.StartsWith("tun")
                || n.StartsWith("utun") || n.StartsWith("dummy") || n.StartsWith("docker") || n.StartsWith("veth") || n.StartsWith("vmnet")
                || n.StartsWith("bridge") || n.StartsWith("awdl") || n.StartsWith("llw") || n.StartsWith("ipsec"))
                return -1;
            if (n.StartsWith("wlan") || n.StartsWith("swlan") || n.StartsWith("ap") || n.StartsWith("softap") || type == NetworkInterfaceType.Wireless80211)
                return 3;
            if (n.StartsWith("en") || n.StartsWith("eth") || type == NetworkInterfaceType.Ethernet) return 2;
            return 1;
        }

        static bool IsPrivate(byte[] b) =>
            b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);

        static uint ReadMask(UnicastIPAddressInformation ua)
        {
            try
            {
                IPAddress mask = ua.IPv4Mask;
                if (mask == null) return DefaultMask;
                byte[] m = mask.GetAddressBytes();
                if (m.Length != 4) return DefaultMask;
                uint v = ((uint)m[0] << 24) | ((uint)m[1] << 16) | ((uint)m[2] << 8) | m[3];
                return v == 0 || v == 0xFFFFFFFFu ? DefaultMask : v;
            }
            catch (Exception) { return DefaultMask; } // non implémenté sur certaines plateformes
        }

        /// <summary>Socket UDP « connectée » vers une IP publique : le système choisit l'interface de sortie, aucun paquet ne part.</summary>
        static bool TryFromRouting(out LocalIpv4 result)
        {
            result = default;
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect(new IPEndPoint(IPAddress.Parse("8.8.8.8"), 53));
                    var ep = (IPEndPoint)s.LocalEndPoint;
                    byte[] b = ep.Address.GetAddressBytes();
                    if (b.Length != 4 || (b[0] == 0 && b[1] == 0 && b[2] == 0 && b[3] == 0) || b[0] == 127) return false;
                    result = new LocalIpv4 { Address = NetAddress.FromIpBytes(b, 0), Mask = DefaultMask, InterfaceName = "route", LooksLikeWifi = false };
                    return true;
                }
            }
            catch (Exception) { return false; }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>IP Wi-Fi via WifiManager (vaut 0 quand le téléphone est lui-même le point d'accès).</summary>
        static bool TryFromAndroidWifi(out LocalIpv4 result)
        {
            result = default;
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var context = activity.Call<AndroidJavaObject>("getApplicationContext"))
                using (var wifi = context.Call<AndroidJavaObject>("getSystemService", "wifi"))
                using (var info = wifi.Call<AndroidJavaObject>("getConnectionInfo"))
                {
                    int ip = info.Call<int>("getIpAddress"); // petit-boutiste : premier octet en poids faible
                    if (ip == 0) return false;
                    var bytes = new[] { (byte)ip, (byte)(ip >> 8), (byte)(ip >> 16), (byte)(ip >> 24) };
                    result = new LocalIpv4 { Address = NetAddress.FromIpBytes(bytes, 0), Mask = DefaultMask, InterfaceName = "wlan (WifiManager)", LooksLikeWifi = true };
                    return true;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ShonenClash][Net] WifiManager indisponible : " + e.Message);
                return false;
            }
        }
#endif
    }
}
