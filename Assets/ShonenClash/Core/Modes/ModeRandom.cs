using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Modes
{
    /// <summary>
    /// Générateur pseudo-aléatoire déterministe (xorshift32) des modes : même graine = mêmes tirages sur toutes les
    /// plateformes (on n'utilise pas System.Random, dont l'algorithme n'est pas garanti identique partout).
    /// </summary>
    public sealed class ModeRandom
    {
        uint _state;

        public ModeRandom(int seed)
        {
            // Mélange de la graine (une graine 0 donnerait un xorshift bloqué à 0).
            uint s = (uint)seed * 2654435761u ^ 0x9E3779B9u;
            _state = s == 0 ? 0x6D2B79F5u : s;
            for (int i = 0; i < 4; i++) NextUInt();
        }

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>Entier dans [0, max[ (0 si max ≤ 0).</summary>
        public int Next(int max) => max <= 0 ? 0 : (int)(NextUInt() % (uint)max);

        /// <summary>Mélange de Fisher-Yates en place.</summary>
        public void Shuffle<T>(IList<T> list)
        {
            if (list == null) throw new ArgumentNullException(nameof(list));
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
