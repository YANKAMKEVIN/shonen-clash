namespace ShonenClash.Core.Net
{
    /// <summary>Types de messages. Les valeurs &lt; 16 sont fiables (numéro de séquence + accusé), les autres non.</summary>
    public enum MessageType : byte
    {
        // Fiables (contrôle)
        Hello = 1,
        Welcome = 2,
        SelectCharacter = 3,
        Ready = 4,
        Start = 5,
        MatchEnd = 6,
        Rematch = 7,
        Bye = 8,
        /// <summary>Règles changées par l'hôte au lobby (arène, manches). Ajouté en P4 : pas de changement de version.</summary>
        Rules = 9,
        /// <summary>
        /// Absence annoncée (application en arrière-plan : appel, notification) ou retour. Ajouté après P4 : un ancien
        /// pair l'ignore (il garde alors l'ancien délai de 3 s), pas de changement de version.
        /// </summary>
        Pause = 10,

        // Non fiables
        Ack = 16,
        Ping = 17,
        Pong = 18,
        IntentFrame = 19,
        StateFrame = 20,
    }

    /// <summary>Raison d'une fin de session (aussi transmise dans Bye).</summary>
    public enum DisconnectReason : byte
    {
        None = 0,
        /// <summary>Plus aucun paquet du pair depuis <see cref="NetSession.TimeoutSeconds"/>.</summary>
        Timeout = 1,
        /// <summary>Le pair a envoyé Bye (retour au menu).</summary>
        RemoteLeft = 2,
        /// <summary>Ce côté a appelé Leave().</summary>
        LocalLeft = 3,
        /// <summary>Versions de protocole incompatibles.</summary>
        VersionMismatch = 4,
        /// <summary>L'hôte a déjà un adversaire.</summary>
        SessionFull = 5,
        /// <summary>Message incohérent avec l'état de la session.</summary>
        ProtocolError = 6,
    }

    /// <summary>En-tête commun à tous les paquets de jeu.</summary>
    public struct PacketHeader
    {
        public byte Version;
        public MessageType Type;
        /// <summary>Numéro de séquence (messages fiables seulement).</summary>
        public ushort Sequence;
        public bool IsReliable => NetProtocol.IsReliable(Type);
    }

    /// <summary>
    /// Constantes et codec des messages. Format : little-endian, écrit à la main.
    /// En-tête : magic u16 (0x4353 « SC ») | version u8 | type u8 | [séquence u16 si fiable] | corps.
    /// </summary>
    public static class NetProtocol
    {
        public const ushort Magic = 0x4353;
        /// <summary>À incrémenter à chaque changement incompatible du format (pas pour un ajout en fin de bloc).</summary>
        public const byte Version = 1;
        public const ushort DefaultGamePort = 47_778;
        public const ushort DiscoveryPort = 47_777;
        /// <summary>Nombre d'intentions passées répétées dans chaque IntentFrame (redondance contre la perte).</summary>
        public const int IntentRedundancy = 4;

        public static bool IsReliable(MessageType type) => (byte)type < 16;

        public static void WriteHeader(NetWriter w, MessageType type, ushort sequence = 0, byte version = Version)
        {
            w.WriteUInt16(Magic);
            w.WriteByte(version);
            w.WriteByte((byte)type);
            if (IsReliable(type)) w.WriteUInt16(sequence);
        }

        /// <summary>Lit l'en-tête ; faux si le paquet n'est pas à nous (magic) ou trop court.</summary>
        public static bool TryReadHeader(NetReader r, out PacketHeader header)
        {
            header = default;
            if (r.Remaining < 4) return false;
            if (r.ReadUInt16() != Magic) return false;
            header.Version = r.ReadByte();
            header.Type = (MessageType)r.ReadByte();
            if (header.IsReliable)
            {
                if (r.Remaining < 2) return false;
                header.Sequence = r.ReadUInt16();
            }
            return true;
        }

        /// <summary>Compare deux numéros de séquence 16 bits avec rebouclage : &gt; 0 si a est plus récent que b.</summary>
        public static int SequenceDiff(ushort a, ushort b) => (short)(a - b);

        /// <summary>Compare deux ticks 32 bits avec rebouclage : &gt; 0 si a est plus récent que b.</summary>
        public static int TickDiff(uint a, uint b) => (int)(a - b);
    }

    public struct HelloMessage
    {
        public string PlayerName;
        public byte ProtocolVersion;
        /// <summary>Nombre aléatoire du client, pour reconnaître une nouvelle tentative de connexion.</summary>
        public uint Nonce;

        public void Write(NetWriter w)
        {
            w.WriteString(PlayerName, 24);
            w.WriteByte(ProtocolVersion);
            w.WriteUInt32(Nonce);
        }

        public static HelloMessage Read(NetReader r) =>
            new HelloMessage { PlayerName = r.ReadString(), ProtocolVersion = r.ReadByte(), Nonce = r.ReadUInt32() };
    }

    public struct WelcomeMessage
    {
        /// <summary>Slot attribué au client (1 ; l'hôte est le slot 0).</summary>
        public byte Slot;
        public int Seed;
        public NetMatchRules Rules;
        public string HostName;

        public void Write(NetWriter w)
        {
            w.WriteByte(Slot);
            w.WriteInt32(Seed);
            Rules.Write(w);
            w.WriteString(HostName, 24);
        }

        public static WelcomeMessage Read(NetReader r) =>
            new WelcomeMessage { Slot = r.ReadByte(), Seed = r.ReadInt32(), Rules = NetMatchRules.Read(r), HostName = r.ReadString() };
    }

    public struct SelectCharacterMessage
    {
        public string CharacterId;

        public void Write(NetWriter w) => w.WriteString(CharacterId, 32);

        public static SelectCharacterMessage Read(NetReader r) => new SelectCharacterMessage { CharacterId = r.ReadString() };
    }

    /// <summary>Absence du pair : vrai = l'application part en arrière-plan, faux = elle revient.</summary>
    public struct PauseMessage
    {
        public bool Away;

        public void Write(NetWriter w) => w.WriteBool(Away);

        public static PauseMessage Read(NetReader r) => new PauseMessage { Away = r.ReadBool() };
    }

    public struct ReadyMessage
    {
        public bool IsReady;

        public void Write(NetWriter w) => w.WriteBool(IsReady);

        public static ReadyMessage Read(NetReader r) => new ReadyMessage { IsReady = r.ReadBool() };
    }

    public struct StartMessage
    {
        /// <summary>Tick de l'hôte au moment de l'envoi : les états plus anciens appartiennent au match précédent.</summary>
        public uint IssuedTick;
        /// <summary>Tick de l'hôte où le combat commence (fin du compte à rebours).</summary>
        public uint StartTick;
        public float CountdownSeconds;
        public int Seed;
        public string HostCharacterId;
        public string ClientCharacterId;

        public void Write(NetWriter w)
        {
            w.WriteUInt32(IssuedTick);
            w.WriteUInt32(StartTick);
            w.WriteFloat(CountdownSeconds);
            w.WriteInt32(Seed);
            w.WriteString(HostCharacterId, 32);
            w.WriteString(ClientCharacterId, 32);
        }

        public static StartMessage Read(NetReader r) => new StartMessage
        {
            IssuedTick = r.ReadUInt32(),
            StartTick = r.ReadUInt32(),
            CountdownSeconds = r.ReadFloat(),
            Seed = r.ReadInt32(),
            HostCharacterId = r.ReadString(),
            ClientCharacterId = r.ReadString(),
        };
    }

    public struct MatchEndMessage
    {
        /// <summary>0 = hôte, 1 = client, -1 = égalité.</summary>
        public sbyte Winner;
        public byte ScoreHost;
        public byte ScoreClient;

        public void Write(NetWriter w)
        {
            w.WriteSByte(Winner);
            w.WriteByte(ScoreHost);
            w.WriteByte(ScoreClient);
        }

        public static MatchEndMessage Read(NetReader r) =>
            new MatchEndMessage { Winner = r.ReadSByte(), ScoreHost = r.ReadByte(), ScoreClient = r.ReadByte() };
    }

    /// <summary>Règles du salon (hôte → client, au lobby). Corps = bloc <see cref="NetMatchRules"/>.</summary>
    public struct RulesMessage
    {
        public NetMatchRules Rules;

        public void Write(NetWriter w) => Rules.Write(w);

        public static RulesMessage Read(NetReader r) => new RulesMessage { Rules = NetMatchRules.Read(r) };
    }

    public struct ByeMessage
    {
        public DisconnectReason Reason;

        public void Write(NetWriter w) => w.WriteByte((byte)Reason);

        public static ByeMessage Read(NetReader r) => new ByeMessage { Reason = (DisconnectReason)r.ReadByte() };
    }

    public struct AckMessage
    {
        public ushort Sequence;

        public void Write(NetWriter w) => w.WriteUInt16(Sequence);

        public static AckMessage Read(NetReader r) => new AckMessage { Sequence = r.ReadUInt16() };
    }

    /// <summary>Ping et Pong partagent ce corps : l'horloge de l'émetteur du Ping en millisecondes, renvoyée telle quelle.</summary>
    public struct PingMessage
    {
        public uint TimeMs;

        public void Write(NetWriter w) => w.WriteUInt32(TimeMs);

        public static PingMessage Read(NetReader r) => new PingMessage { TimeMs = r.ReadUInt32() };
    }

    /// <summary>
    /// Trame d'intentions client → hôte : tick du client puis les N dernières intentions, la plus récente d'abord
    /// (history[i] correspond au tick <c>Tick - i</c>). Pas d'allocation : on écrit et lit dans des tableaux fournis.
    /// </summary>
    public static class IntentFrameCodec
    {
        public static void Write(NetWriter w, uint tick, PackedIntent[] history, int count)
        {
            if (count < 1) count = 1;
            if (count > history.Length) count = history.Length;
            if (count > 255) count = 255;
            w.WriteUInt32(tick);
            w.WriteByte((byte)count);
            for (int i = 0; i < count; i++) IntentCodec.Write(w, history[i]);
        }

        /// <summary>Lit une trame ; les intentions au-delà de la capacité de <paramref name="history"/> sont ignorées.</summary>
        public static void Read(NetReader r, out uint tick, PackedIntent[] history, out int count)
        {
            tick = r.ReadUInt32();
            int n = r.ReadByte();
            if (n == 0) throw new NetProtocolException("trame d'intentions vide");
            count = 0;
            for (int i = 0; i < n; i++)
            {
                PackedIntent p = IntentCodec.Read(r);
                if (i < history.Length) { history[i] = p; count++; }
            }
        }
    }
}
