using System;
using System.Text;

namespace ShonenClash.Core.Net
{
    /// <summary>Paquet mal formé (trop court, bloc incohérent…). Le paquet est simplement ignoré par les sessions.</summary>
    public sealed class NetProtocolException : Exception
    {
        public NetProtocolException(string message) : base(message) { }
    }

    /// <summary>Lecture binaire little-endian, symétrique de <see cref="NetWriter"/>, avec contrôle des bornes.</summary>
    public sealed class NetReader
    {
        byte[] _data;
        int _position;
        int _end;

        public NetReader() { _data = Array.Empty<byte>(); }

        public NetReader(byte[] data) : this(data, 0, data.Length) { }

        public NetReader(byte[] data, int offset, int length) { Reset(data, offset, length); }

        public void Reset(byte[] data, int offset, int length)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (offset < 0 || length < 0 || offset + length > data.Length) throw new ArgumentOutOfRangeException(nameof(length));
            _data = data;
            _position = offset;
            _end = offset + length;
        }

        public int Position => _position;
        public int End => _end;
        public int Remaining => _end - _position;

        void Need(int n)
        {
            if (_end - _position < n) throw new NetProtocolException("paquet tronqué");
        }

        public byte ReadByte()
        {
            Need(1);
            return _data[_position++];
        }

        public sbyte ReadSByte() => (sbyte)ReadByte();

        public bool ReadBool() => ReadByte() != 0;

        public ushort ReadUInt16()
        {
            Need(2);
            int v = _data[_position] | (_data[_position + 1] << 8);
            _position += 2;
            return (ushort)v;
        }

        public short ReadInt16() => (short)ReadUInt16();

        public uint ReadUInt32()
        {
            Need(4);
            uint v = _data[_position] | ((uint)_data[_position + 1] << 8) | ((uint)_data[_position + 2] << 16) | ((uint)_data[_position + 3] << 24);
            _position += 4;
            return v;
        }

        public int ReadInt32() => (int)ReadUInt32();

        public float ReadFloat() => new FloatBits { Bits = ReadUInt32() }.Float;

        public string ReadString()
        {
            int count = ReadByte();
            if (count == 0) return string.Empty;
            Need(count);
            string s = Encoding.UTF8.GetString(_data, _position, count);
            _position += count;
            return s;
        }

        /// <summary>Lit l'en-tête d'un bloc et renvoie la position de sa fin (à passer à <see cref="EndBlock"/>).</summary>
        public int BeginBlock()
        {
            int size = ReadByte();
            Need(size);
            return _position + size;
        }

        /// <summary>Vrai s'il reste au moins <paramref name="bytes"/> octets avant <paramref name="blockEnd"/> (champ présent).</summary>
        public bool Has(int blockEnd, int bytes) => blockEnd - _position >= bytes;

        /// <summary>Saute les champs inconnus (écrits par une version plus récente) jusqu'à la fin du bloc.</summary>
        public void EndBlock(int blockEnd)
        {
            if (blockEnd < _position || blockEnd > _end) throw new NetProtocolException("bloc incohérent");
            _position = blockEnd;
        }
    }
}
