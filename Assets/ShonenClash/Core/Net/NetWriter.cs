using System;
using System.Runtime.InteropServices;
using System.Text;

namespace ShonenClash.Core.Net
{
    /// <summary>Conversion float ↔ bits sans code unsafe ni BitConverter (identique sur toutes les cibles IL2CPP).</summary>
    [StructLayout(LayoutKind.Explicit)]
    internal struct FloatBits
    {
        [FieldOffset(0)] public float Float;
        [FieldOffset(0)] public uint Bits;
    }

    /// <summary>
    /// Écriture binaire little-endian dans un tampon réutilisable. Pas d'allocation en régime établi
    /// (hors chaînes). Les blocs à longueur préfixée (<see cref="BeginBlock"/>) rendent le format extensible :
    /// un lecteur plus ancien saute les champs qu'il ne connaît pas.
    /// </summary>
    public sealed class NetWriter
    {
        /// <summary>Longueur maximale (en octets UTF-8) d'une chaîne par défaut.</summary>
        public const int DefaultMaxStringBytes = 64;

        byte[] _buffer;
        int _length;

        public NetWriter(int capacity = 256)
        {
            _buffer = new byte[Math.Max(16, capacity)];
        }

        public byte[] Buffer => _buffer;
        public int Length => _length;

        public void Reset() => _length = 0;

        public byte[] ToArray()
        {
            var copy = new byte[_length];
            System.Buffer.BlockCopy(_buffer, 0, copy, 0, _length);
            return copy;
        }

        void Ensure(int extra)
        {
            int needed = _length + extra;
            if (needed <= _buffer.Length) return;
            int size = _buffer.Length * 2;
            while (size < needed) size *= 2;
            Array.Resize(ref _buffer, size);
        }

        public void WriteByte(byte v)
        {
            Ensure(1);
            _buffer[_length++] = v;
        }

        public void WriteSByte(sbyte v) => WriteByte((byte)v);

        public void WriteBool(bool v) => WriteByte(v ? (byte)1 : (byte)0);

        public void WriteUInt16(ushort v)
        {
            Ensure(2);
            _buffer[_length++] = (byte)v;
            _buffer[_length++] = (byte)(v >> 8);
        }

        public void WriteInt16(short v) => WriteUInt16((ushort)v);

        public void WriteUInt32(uint v)
        {
            Ensure(4);
            _buffer[_length++] = (byte)v;
            _buffer[_length++] = (byte)(v >> 8);
            _buffer[_length++] = (byte)(v >> 16);
            _buffer[_length++] = (byte)(v >> 24);
        }

        public void WriteInt32(int v) => WriteUInt32((uint)v);

        public void WriteFloat(float v) => WriteUInt32(new FloatBits { Float = v }.Bits);

        /// <summary>Chaîne UTF-8 précédée de sa longueur sur un octet ; tronquée (sans couper un caractère) au-delà de <paramref name="maxBytes"/>.</summary>
        public void WriteString(string value, int maxBytes = DefaultMaxStringBytes)
        {
            if (maxBytes > 255) maxBytes = 255;
            if (string.IsNullOrEmpty(value)) { WriteByte(0); return; }
            string s = value;
            int count = Encoding.UTF8.GetByteCount(s);
            while (count > maxBytes)
            {
                int cut = s.Length - 1;
                if (cut > 0 && char.IsLowSurrogate(s[cut])) cut--;
                s = s.Substring(0, cut);
                count = Encoding.UTF8.GetByteCount(s);
            }
            WriteByte((byte)count);
            Ensure(count);
            Encoding.UTF8.GetBytes(s, 0, s.Length, _buffer, _length);
            _length += count;
        }

        /// <summary>Ouvre un bloc dont la longueur (1 octet, 255 max) sera écrite par <see cref="EndBlock"/>.</summary>
        public int BeginBlock()
        {
            WriteByte(0);
            return _length;
        }

        public void EndBlock(int marker)
        {
            int size = _length - marker;
            if (size > 255) throw new InvalidOperationException("bloc réseau trop long (255 octets max)");
            _buffer[marker - 1] = (byte)size;
        }
    }
}
