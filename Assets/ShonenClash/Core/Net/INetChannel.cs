using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Net
{
    /// <summary>
    /// Transport de datagrammes non bloquant. Les envois partent tout de suite (copie des octets) ; les réceptions
    /// s'accumulent dans une file thread-safe que le thread principal vide avec <see cref="Poll"/>.
    /// Aucune garantie : perte, doublon et désordre sont possibles (comme UDP).
    /// </summary>
    public interface INetChannel : IDisposable
    {
        /// <summary>Adresse locale (le port compte ; l'IP peut valoir 0.0.0.0 pour une socket liée à toutes les interfaces).</summary>
        NetAddress LocalAddress { get; }

        /// <summary>Envoie <paramref name="length"/> octets de <paramref name="data"/>. Les octets sont copiés : le tampon est réutilisable aussitôt.</summary>
        void Send(NetAddress to, byte[] data, int length);

        /// <summary>Déplace les datagrammes reçus dans <paramref name="received"/> (ajout en fin de liste) et renvoie leur nombre.</summary>
        int Poll(List<NetDatagram> received);
    }
}
