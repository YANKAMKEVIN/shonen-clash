using System;

namespace ShonenClash.Core.Net
{
    /// <summary>
    /// Intention compactée pour le réseau : un masque de boutons (32 bits) + les deux axes quantifiés sur 16 bits.
    /// Le transport ne connaît pas le sens des boutons : seul <see cref="IntentCodec"/> fait le lien avec <see cref="FighterIntent"/>.
    /// </summary>
    public struct PackedIntent : IEquatable<PackedIntent>
    {
        public uint Buttons;
        public short MoveX;
        public short MoveY;

        public bool Equals(PackedIntent other) => Buttons == other.Buttons && MoveX == other.MoveX && MoveY == other.MoveY;
        public override bool Equals(object obj) => obj is PackedIntent other && Equals(other);
        public override int GetHashCode() => (int)Buttons ^ (MoveX << 8) ^ (MoveY << 20);
    }

    /// <summary>
    /// Codec des intentions. POINT D'EXTENSION : pour un nouveau booléen de <see cref="FighterIntent"/>,
    /// (1) lui attribuer un bit libre ci-dessous, (2) l'ajouter dans <see cref="Pack"/> et <see cref="Unpack"/>,
    /// (3) s'il s'agit d'un front montant (« ...Pressed »), l'ajouter à <see cref="EdgeMask"/> pour qu'il ne soit
    /// consommé qu'une fois par l'hôte et survive aux pertes grâce à la redondance des trames.
    /// Le format binaire ne change pas (32 bits réservés) : pas besoin d'augmenter la version du protocole.
    /// </summary>
    public static class IntentCodec
    {
        public const uint AttackPressedBit = 1u << 0;
        public const uint DashPressedBit = 1u << 1;
        public const uint GuardHeldBit = 1u << 2;
        // Champs P1 (maintenu : AttackHeld ; fronts : techniques, ultime, substitution).
        public const uint AttackHeldBit = 1u << 3;
        public const uint Technique1PressedBit = 1u << 4;
        public const uint Technique2PressedBit = 1u << 5;
        public const uint Technique3PressedBit = 1u << 6;
        public const uint UltimatePressedBit = 1u << 7;
        public const uint SubstitutePressedBit = 1u << 8;
        /// <summary>Charge de ki maintenue (état maintenu, hors <see cref="EdgeMask"/>).</summary>
        public const uint ChargeHeldBit = 1u << 9;

        /// <summary>
        /// Bits « front montant » : cumulés entre deux échantillonnages côté hôte puis remis à zéro.
        /// Les bits hors masque (maintenus) prennent la valeur de la trame la plus récente.
        /// AttackHeld est un état maintenu (le modèle mesure lui-même la durée du maintien pour le coup lourd).
        /// </summary>
        public const uint EdgeMask = AttackPressedBit | DashPressedBit
            | Technique1PressedBit | Technique2PressedBit | Technique3PressedBit | UltimatePressedBit | SubstitutePressedBit;

        /// <summary>Taille d'une intention sur le fil.</summary>
        public const int WireSize = 8;

        const float AxisScale = 32767f;

        public static PackedIntent Pack(in FighterIntent intent)
        {
            uint b = 0;
            if (intent.AttackPressed) b |= AttackPressedBit;
            if (intent.DashPressed) b |= DashPressedBit;
            if (intent.GuardHeld) b |= GuardHeldBit;
            if (intent.AttackHeld) b |= AttackHeldBit;
            if (intent.Technique1Pressed) b |= Technique1PressedBit;
            if (intent.Technique2Pressed) b |= Technique2PressedBit;
            if (intent.Technique3Pressed) b |= Technique3PressedBit;
            if (intent.UltimatePressed) b |= UltimatePressedBit;
            if (intent.SubstitutePressed) b |= SubstitutePressedBit;
            if (intent.ChargeHeld) b |= ChargeHeldBit;
            return new PackedIntent { Buttons = b, MoveX = QuantizeAxis(intent.MoveX), MoveY = QuantizeAxis(intent.MoveY) };
        }

        public static FighterIntent Unpack(in PackedIntent packed)
        {
            uint b = packed.Buttons;
            return new FighterIntent
            {
                MoveX = packed.MoveX / AxisScale,
                MoveY = packed.MoveY / AxisScale,
                AttackPressed = (b & AttackPressedBit) != 0,
                DashPressed = (b & DashPressedBit) != 0,
                GuardHeld = (b & GuardHeldBit) != 0,
                AttackHeld = (b & AttackHeldBit) != 0,
                Technique1Pressed = (b & Technique1PressedBit) != 0,
                Technique2Pressed = (b & Technique2PressedBit) != 0,
                Technique3Pressed = (b & Technique3PressedBit) != 0,
                UltimatePressed = (b & UltimatePressedBit) != 0,
                SubstitutePressed = (b & SubstitutePressedBit) != 0,
                ChargeHeld = (b & ChargeHeldBit) != 0,
            };
        }

        public static short QuantizeAxis(float v)
        {
            if (float.IsNaN(v)) return 0;
            if (v > 1f) v = 1f;
            else if (v < -1f) v = -1f;
            return (short)Math.Round(v * AxisScale);
        }

        public static void Write(NetWriter w, in PackedIntent p)
        {
            w.WriteUInt32(p.Buttons);
            w.WriteInt16(p.MoveX);
            w.WriteInt16(p.MoveY);
        }

        public static PackedIntent Read(NetReader r)
        {
            return new PackedIntent { Buttons = r.ReadUInt32(), MoveX = r.ReadInt16(), MoveY = r.ReadInt16() };
        }
    }
}
