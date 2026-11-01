using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    public class NetCodecTests
    {
        static NetReader ReaderOf(NetWriter w) => new NetReader(w.ToArray());

        /// <summary>Écrit un paquet complet (en-tête + corps) puis relit l'en-tête : vérifie le type et la séquence.</summary>
        static NetReader RoundTripPacket(MessageType type, System.Action<NetWriter> body, ushort seq = 0)
        {
            var w = new NetWriter();
            NetProtocol.WriteHeader(w, type, seq);
            body(w);
            var r = ReaderOf(w);
            Assert.That(NetProtocol.TryReadHeader(r, out PacketHeader h), Is.True);
            Assert.That(h.Type, Is.EqualTo(type));
            Assert.That(h.Version, Is.EqualTo(NetProtocol.Version));
            if (h.IsReliable) Assert.That(h.Sequence, Is.EqualTo(seq));
            return r;
        }

        [Test]
        public void Primitives_round_trip_little_endian()
        {
            var w = new NetWriter(16);
            w.WriteByte(0xAB);
            w.WriteSByte(-5);
            w.WriteBool(true);
            w.WriteUInt16(0xBEEF);
            w.WriteInt16(-1234);
            w.WriteUInt32(0xDEADBEEF);
            w.WriteInt32(-123456789);
            w.WriteFloat(-3.25f);
            w.WriteFloat(float.MaxValue);
            w.WriteString("Kévin ⚡");
            byte[] bytes = w.ToArray();
            Assert.That(bytes[3], Is.EqualTo(0xEF), "little-endian : octet de poids faible d'abord");
            Assert.That(bytes[4], Is.EqualTo(0xBE));

            var r = new NetReader(bytes);
            Assert.That(r.ReadByte(), Is.EqualTo(0xAB));
            Assert.That(r.ReadSByte(), Is.EqualTo(-5));
            Assert.That(r.ReadBool(), Is.True);
            Assert.That(r.ReadUInt16(), Is.EqualTo(0xBEEF));
            Assert.That(r.ReadInt16(), Is.EqualTo(-1234));
            Assert.That(r.ReadUInt32(), Is.EqualTo(0xDEADBEEF));
            Assert.That(r.ReadInt32(), Is.EqualTo(-123456789));
            Assert.That(r.ReadFloat(), Is.EqualTo(-3.25f));
            Assert.That(r.ReadFloat(), Is.EqualTo(float.MaxValue));
            Assert.That(r.ReadString(), Is.EqualTo("Kévin ⚡"));
            Assert.That(r.Remaining, Is.Zero);
        }

        [Test]
        public void Long_string_is_truncated_without_breaking_characters()
        {
            var w = new NetWriter();
            w.WriteString(new string('é', 40), 25); // 2 octets par « é » : 12 caractères tiennent dans 25 octets
            string s = new NetReader(w.ToArray()).ReadString();
            Assert.That(s, Is.EqualTo(new string('é', 12)));
        }

        [Test]
        public void Truncated_packet_throws_protocol_exception()
        {
            var r = new NetReader(new byte[] { 1, 2, 3 });
            Assert.Throws<NetProtocolException>(() => r.ReadUInt32());
            var s = new NetReader(new byte[] { 10, 65 }); // chaîne annoncée sur 10 octets, 1 seul présent
            Assert.Throws<NetProtocolException>(() => s.ReadString());
        }

        [Test]
        public void Header_rejects_foreign_magic_and_marks_reliability()
        {
            Assert.That(NetProtocol.TryReadHeader(new NetReader(new byte[] { 0x00, 0x00, 1, 1, 0, 0 }), out _), Is.False);
            Assert.That(NetProtocol.IsReliable(MessageType.Hello), Is.True);
            Assert.That(NetProtocol.IsReliable(MessageType.Bye), Is.True);
            Assert.That(NetProtocol.IsReliable(MessageType.IntentFrame), Is.False);
            Assert.That(NetProtocol.IsReliable(MessageType.StateFrame), Is.False);
            Assert.That(NetProtocol.SequenceDiff(2, 65534), Is.EqualTo(4), "rebouclage des séquences");
            Assert.That(NetProtocol.TickDiff(1, uint.MaxValue), Is.EqualTo(2), "rebouclage des ticks");
        }

        [Test]
        public void Hello_and_welcome_round_trip()
        {
            var r = RoundTripPacket(MessageType.Hello, w => new HelloMessage { PlayerName = "Ami", ProtocolVersion = 1, Nonce = 777 }.Write(w), 3);
            HelloMessage hello = HelloMessage.Read(r);
            Assert.That(hello.PlayerName, Is.EqualTo("Ami"));
            Assert.That(hello.ProtocolVersion, Is.EqualTo(1));
            Assert.That(hello.Nonce, Is.EqualTo(777u));

            var rules = new NetMatchRules { RoundSeconds = 60f, RoundsToWin = 3, SuddenDeathSeconds = 10f, ArenaId = "foret_ninja" };
            r = RoundTripPacket(MessageType.Welcome, w => new WelcomeMessage { Slot = 1, Seed = -42, Rules = rules, HostName = "Kevin" }.Write(w), 65535);
            WelcomeMessage welcome = WelcomeMessage.Read(r);
            Assert.That(welcome.Slot, Is.EqualTo(1));
            Assert.That(welcome.Seed, Is.EqualTo(-42));
            Assert.That(welcome.Rules.RoundSeconds, Is.EqualTo(60f));
            Assert.That(welcome.Rules.RoundsToWin, Is.EqualTo(3));
            Assert.That(welcome.Rules.SuddenDeathSeconds, Is.EqualTo(10f));
            Assert.That(welcome.Rules.ArenaId, Is.EqualTo("foret_ninja"));
            Assert.That(welcome.HostName, Is.EqualTo("Kevin"));
        }

        [Test]
        public void Lobby_messages_round_trip()
        {
            Assert.That(SelectCharacterMessage.Read(RoundTripPacket(MessageType.SelectCharacter,
                w => new SelectCharacterMessage { CharacterId = "byakuya" }.Write(w), 1)).CharacterId, Is.EqualTo("byakuya"));
            Assert.That(ReadyMessage.Read(RoundTripPacket(MessageType.Ready, w => new ReadyMessage { IsReady = true }.Write(w), 2)).IsReady, Is.True);
            Assert.That(ReadyMessage.Read(RoundTripPacket(MessageType.Ready, w => new ReadyMessage { IsReady = false }.Write(w), 2)).IsReady, Is.False);
            var rematch = RoundTripPacket(MessageType.Rematch, w => { }, 9);
            Assert.That(rematch.Remaining, Is.Zero, "Rematch n'a pas de corps");
            Assert.That(ByeMessage.Read(RoundTripPacket(MessageType.Bye, w => new ByeMessage { Reason = DisconnectReason.LocalLeft }.Write(w), 4)).Reason,
                Is.EqualTo(DisconnectReason.LocalLeft));
        }

        [Test]
        public void Start_and_match_end_round_trip()
        {
            var r = RoundTripPacket(MessageType.Start, w => new StartMessage
            {
                IssuedTick = 1000, StartTick = 1180, CountdownSeconds = 3f, Seed = 5, HostCharacterId = "goku", ClientCharacterId = "luffy",
            }.Write(w), 7);
            StartMessage start = StartMessage.Read(r);
            Assert.That(start.IssuedTick, Is.EqualTo(1000u));
            Assert.That(start.StartTick, Is.EqualTo(1180u));
            Assert.That(start.CountdownSeconds, Is.EqualTo(3f));
            Assert.That(start.Seed, Is.EqualTo(5));
            Assert.That(start.HostCharacterId, Is.EqualTo("goku"));
            Assert.That(start.ClientCharacterId, Is.EqualTo("luffy"));

            r = RoundTripPacket(MessageType.MatchEnd, w => new MatchEndMessage { Winner = 1, ScoreHost = 1, ScoreClient = 2 }.Write(w), 8);
            MatchEndMessage end = MatchEndMessage.Read(r);
            Assert.That(end.Winner, Is.EqualTo(1));
            Assert.That(end.ScoreHost, Is.EqualTo(1));
            Assert.That(end.ScoreClient, Is.EqualTo(2));
        }

        [Test]
        public void Ping_pong_and_ack_round_trip()
        {
            Assert.That(PingMessage.Read(RoundTripPacket(MessageType.Ping, w => new PingMessage { TimeMs = 123456 }.Write(w))).TimeMs, Is.EqualTo(123456u));
            Assert.That(PingMessage.Read(RoundTripPacket(MessageType.Pong, w => new PingMessage { TimeMs = 42 }.Write(w))).TimeMs, Is.EqualTo(42u));
            Assert.That(AckMessage.Read(RoundTripPacket(MessageType.Ack, w => new AckMessage { Sequence = 513 }.Write(w))).Sequence, Is.EqualTo((ushort)513));
        }

        [Test]
        public void Intent_codec_packs_buttons_and_quantizes_axes()
        {
            var intent = new FighterIntent { MoveX = -0.5f, MoveY = 0.123f, AttackPressed = true, DashPressed = false, GuardHeld = true };
            PackedIntent p = IntentCodec.Pack(intent);
            Assert.That(p.Buttons, Is.EqualTo(IntentCodec.AttackPressedBit | IntentCodec.GuardHeldBit));
            FighterIntent back = IntentCodec.Unpack(p);
            Assert.That(back.MoveX, Is.EqualTo(-0.5f).Within(1e-4f));
            Assert.That(back.MoveY, Is.EqualTo(0.123f).Within(1e-4f));
            Assert.That(back.AttackPressed, Is.True);
            Assert.That(back.DashPressed, Is.False);
            Assert.That(back.GuardHeld, Is.True);
            Assert.That(IntentCodec.QuantizeAxis(5f), Is.EqualTo(short.MaxValue), "axes bornés à [-1, 1]");
            Assert.That(IntentCodec.QuantizeAxis(float.NaN), Is.Zero);
            Assert.That(IntentCodec.EdgeMask & IntentCodec.GuardHeldBit, Is.Zero, "un bouton maintenu n'est pas un front");
            Assert.That(IntentCodec.EdgeMask & IntentCodec.AttackPressedBit, Is.Not.Zero);
        }

        [Test]
        public void Intent_frame_round_trip_with_redundant_history()
        {
            var history = new PackedIntent[NetProtocol.IntentRedundancy];
            for (int i = 0; i < history.Length; i++) history[i] = new PackedIntent { Buttons = (uint)i, MoveX = (short)(i * 100), MoveY = (short)-i };
            var r = RoundTripPacket(MessageType.IntentFrame, w => IntentFrameCodec.Write(w, 5000, history, history.Length));
            var read = new PackedIntent[8];
            IntentFrameCodec.Read(r, out uint tick, read, out int count);
            Assert.That(tick, Is.EqualTo(5000u));
            Assert.That(count, Is.EqualTo(history.Length));
            for (int i = 0; i < count; i++) Assert.That(read[i], Is.EqualTo(history[i]));
            Assert.That(r.Remaining, Is.Zero);
        }

        static NetMatchState SampleState()
        {
            return new NetMatchState
            {
                Tick = 123456, Phase = MatchPhase.Fighting, TimeLeft = 42.5f, Round = 2, ScoreA = 1, ScoreB = 1, Winner = -1,
                A = new NetFighterState
                {
                    Position = new Planar(1.5f, -2.25f), Facing = new Planar(0.6f, 0.8f), State = FighterState.Attack, Phase = AttackPhase.Active,
                    Hp = 73.5f, MaxHp = 100f, Energy = 55.5f, Stamina = 80f, StaminaMax = 100f, Ultimate = 0.75f, Combo = 7,
                },
                B = new NetFighterState
                {
                    Position = new Planar(-4f, 3f), Facing = new Planar(-1f, 0f), State = FighterState.Hitstun, Phase = AttackPhase.None,
                    Hp = 12f, MaxHp = 120f, Energy = 0f, Stamina = 5f, StaminaMax = 90f, Ultimate = 1f, Combo = 0,
                },
            };
        }

        static void AssertFighterEqual(in NetFighterState a, in NetFighterState b)
        {
            Assert.That(a.Position.X, Is.EqualTo(b.Position.X));
            Assert.That(a.Position.Z, Is.EqualTo(b.Position.Z));
            Assert.That(a.Facing.X, Is.EqualTo(b.Facing.X));
            Assert.That(a.Facing.Z, Is.EqualTo(b.Facing.Z));
            Assert.That(a.State, Is.EqualTo(b.State));
            Assert.That(a.Phase, Is.EqualTo(b.Phase));
            Assert.That(a.Hp, Is.EqualTo(b.Hp));
            Assert.That(a.MaxHp, Is.EqualTo(b.MaxHp));
            Assert.That(a.Energy, Is.EqualTo(b.Energy));
            Assert.That(a.Stamina, Is.EqualTo(b.Stamina));
            Assert.That(a.StaminaMax, Is.EqualTo(b.StaminaMax));
            Assert.That(a.Ultimate, Is.EqualTo(b.Ultimate));
            Assert.That(a.Combo, Is.EqualTo(b.Combo));
        }

        [Test]
        public void State_frame_round_trips_every_field()
        {
            NetMatchState s = SampleState();
            var r = RoundTripPacket(MessageType.StateFrame, w => s.Write(w));
            NetMatchState back = NetMatchState.Read(r);
            Assert.That(back.Version, Is.EqualTo(NetMatchState.FormatVersion));
            Assert.That(back.Tick, Is.EqualTo(s.Tick));
            Assert.That(back.Phase, Is.EqualTo(s.Phase));
            Assert.That(back.TimeLeft, Is.EqualTo(s.TimeLeft));
            Assert.That(back.Round, Is.EqualTo(s.Round));
            Assert.That(back.ScoreA, Is.EqualTo(s.ScoreA));
            Assert.That(back.ScoreB, Is.EqualTo(s.ScoreB));
            Assert.That(back.Winner, Is.EqualTo(s.Winner));
            AssertFighterEqual(back.A, s.A);
            AssertFighterEqual(back.B, s.B);
            Assert.That(r.Remaining, Is.Zero);
            Assert.That(r.End, Is.LessThan(160), "un état tient largement dans un datagramme");
        }

        [Test]
        public void State_blocks_skip_unknown_trailing_fields_and_default_missing_ones()
        {
            // Écrivain « futur » : un champ inconnu ajouté à la fin de chaque bloc combattant.
            var w = new NetWriter();
            NetMatchState s = SampleState();
            w.WriteByte(2);
            int block = w.BeginBlock();
            w.WriteUInt32(s.Tick);
            w.WriteByte((byte)s.Phase);
            w.WriteFloat(s.TimeLeft);
            w.WriteByte(s.Round); w.WriteByte(s.ScoreA); w.WriteByte(s.ScoreB); w.WriteSByte(s.Winner);
            w.WriteFloat(999f); // champ de match inconnu
            w.EndBlock(block);
            for (int f = 0; f < 2; f++)
            {
                var tmp = new NetWriter();
                (f == 0 ? s.A : s.B).Write(tmp);
                byte[] fighter = tmp.ToArray();
                int fb = w.BeginBlock();
                for (int i = 1; i < fighter.Length; i++) w.WriteByte(fighter[i]);
                w.WriteInt32(31337); // champ combattant inconnu
                w.EndBlock(fb);
            }
            w.WriteByte(0xEE); // octet après l'état : doit rester lisible
            var r = ReaderOf(w);
            NetMatchState back = NetMatchState.Read(r);
            Assert.That(back.Version, Is.EqualTo(2));
            Assert.That(back.Tick, Is.EqualTo(s.Tick));
            AssertFighterEqual(back.A, s.A);
            AssertFighterEqual(back.B, s.B);
            Assert.That(r.ReadByte(), Is.EqualTo(0xEE));

            // Écrivain « ancien » : bloc combattant réduit aux positions → le reste vaut 0.
            var old = new NetWriter();
            int ob = old.BeginBlock();
            old.WriteFloat(1f); old.WriteFloat(2f); old.WriteFloat(0f); old.WriteFloat(1f);
            old.EndBlock(ob);
            NetFighterState partial = NetFighterState.Read(ReaderOf(old));
            Assert.That(partial.Position.X, Is.EqualTo(1f));
            Assert.That(partial.Position.Z, Is.EqualTo(2f));
            Assert.That(partial.Hp, Is.Zero);
            Assert.That(partial.Combo, Is.Zero);
        }

        [Test]
        public void Fighter_state_from_view_and_back()
        {
            var view = new FighterView(new Planar(1f, 2f), new Planar(0f, 1f), FighterState.Guard, AttackPhase.None, 80f, 100f, 50f, 100f, 0.45f, 1.6f);
            NetFighterState s = NetFighterState.FromView(view, energy: 30f, ultimate: 0.5f, combo: 3);
            Assert.That(s.Energy, Is.EqualTo(30f));
            Assert.That(s.Combo, Is.EqualTo(3));
            FighterView back = s.ToView(0.45f, 1.6f);
            Assert.That(back.Position.X, Is.EqualTo(1f));
            Assert.That(back.State, Is.EqualTo(FighterState.Guard));
            Assert.That(back.Hp, Is.EqualTo(80f));
            Assert.That(back.StaminaMax, Is.EqualTo(100f));
            Assert.That(back.AttackReach, Is.EqualTo(1.6f));
        }

        [Test]
        public void Net_address_parse_and_format()
        {
            Assert.That(NetAddress.TryParse("192.168.1.42", 47778, out NetAddress a), Is.True);
            Assert.That(a.ToString(), Is.EqualTo("192.168.1.42:47778"));
            Assert.That(a.GetIpBytes(), Is.EqualTo(new byte[] { 192, 168, 1, 42 }));
            Assert.That(NetAddress.FromIpBytes(a.GetIpBytes(), 47778), Is.EqualTo(a));
            Assert.That(NetAddress.TryParse("300.1.1.1", 1, out _), Is.False);
            Assert.That(NetAddress.TryParse("abc", 1, out _), Is.False);
            Assert.That(NetAddress.Broadcast(47777).IsBroadcast, Is.True);
        }
    }
}
