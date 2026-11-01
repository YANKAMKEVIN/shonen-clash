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
        public void Intent_codec_round_trips_every_p1_field_independently()
        {
            // Chaque booléen seul, puis tous ensemble : aucun bit ne déborde sur un autre.
            FighterIntent[] singles =
            {
                new FighterIntent { AttackPressed = true }, new FighterIntent { AttackHeld = true },
                new FighterIntent { DashPressed = true }, new FighterIntent { GuardHeld = true },
                new FighterIntent { Technique1Pressed = true }, new FighterIntent { Technique2Pressed = true },
                new FighterIntent { Technique3Pressed = true }, new FighterIntent { UltimatePressed = true },
                new FighterIntent { SubstitutePressed = true },
            };
            uint seen = 0;
            foreach (FighterIntent single in singles)
            {
                PackedIntent p = IntentCodec.Pack(single);
                Assert.That(System.Numerics.BitOperations.PopCount(p.Buttons), Is.EqualTo(1), "un seul bit par champ");
                Assert.That(seen & p.Buttons, Is.Zero, "bits distincts");
                seen |= p.Buttons;
                AssertIntentEqual(IntentCodec.Unpack(p), single);
            }

            var all = new FighterIntent
            {
                MoveX = 1f, MoveY = -1f, AttackPressed = true, AttackHeld = true, DashPressed = true, GuardHeld = true,
                Technique1Pressed = true, Technique2Pressed = true, Technique3Pressed = true, UltimatePressed = true, SubstitutePressed = true,
            };
            AssertIntentEqual(IntentCodec.Unpack(IntentCodec.Pack(all)), all);

            // Fronts montants vs maintenus.
            Assert.That(IntentCodec.EdgeMask & IntentCodec.AttackHeldBit, Is.Zero, "AttackHeld est maintenu");
            foreach (uint edge in new[] { IntentCodec.Technique1PressedBit, IntentCodec.Technique2PressedBit, IntentCodec.Technique3PressedBit,
                         IntentCodec.UltimatePressedBit, IntentCodec.SubstitutePressedBit, IntentCodec.DashPressedBit })
                Assert.That(IntentCodec.EdgeMask & edge, Is.Not.Zero);
        }

        static void AssertIntentEqual(in FighterIntent a, in FighterIntent b)
        {
            Assert.That(a.MoveX, Is.EqualTo(b.MoveX).Within(1e-4f));
            Assert.That(a.MoveY, Is.EqualTo(b.MoveY).Within(1e-4f));
            Assert.That(a.AttackPressed, Is.EqualTo(b.AttackPressed), "AttackPressed");
            Assert.That(a.AttackHeld, Is.EqualTo(b.AttackHeld), "AttackHeld");
            Assert.That(a.DashPressed, Is.EqualTo(b.DashPressed), "DashPressed");
            Assert.That(a.GuardHeld, Is.EqualTo(b.GuardHeld), "GuardHeld");
            Assert.That(a.Technique1Pressed, Is.EqualTo(b.Technique1Pressed), "Technique1Pressed");
            Assert.That(a.Technique2Pressed, Is.EqualTo(b.Technique2Pressed), "Technique2Pressed");
            Assert.That(a.Technique3Pressed, Is.EqualTo(b.Technique3Pressed), "Technique3Pressed");
            Assert.That(a.UltimatePressed, Is.EqualTo(b.UltimatePressed), "UltimatePressed");
            Assert.That(a.SubstitutePressed, Is.EqualTo(b.SubstitutePressed), "SubstitutePressed");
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
                Tick = 123456, Phase = MatchPhase.SuddenDeath, TimeLeft = 12.5f, Round = 3, ScoreA = 1, ScoreB = 1, Winner = -1,
                SetPhase = SetPhase.Round, RoundsToWin = 2, SetWinner = -1, RoundOverTimeLeft = 0f, PhaseTime = 2.5f,
                RoundDraw = false, RoundByKo = false, WentToSuddenDeath = true, SetDraw = false,
                CinematicActive = true, CinematicOwner = 1, CinematicTime = 1.25f, CinematicDuration = 3.5f, CinematicTechniqueId = "naruto_ulti",
                Projectiles = new[]
                {
                    new NetProjectileState { Id = 7, Owner = 0, TechniqueId = "goku_t1", Position = new Planar(1f, 2f), Direction = new Planar(0f, 1f),
                        Speed = 14f, Radius = 0.4f, Alive = true, IsUltimate = false },
                    new NetProjectileState { Id = 8, Owner = 1, TechniqueId = "naruto_ulti", Position = new Planar(-1f, 0.5f), Direction = new Planar(1f, 0f),
                        Speed = 20f, Radius = 0.8f, Alive = false, IsUltimate = true },
                },
                ProjectileCount = 2,
                Events = new[]
                {
                    new NetMatchEvent { Id = 65535, Type = MatchEventType.Hit, Fighter = 0, Target = 1, Amount = 42.5f, Position = new Planar(0.5f, 1f),
                        TechniqueId = null, Slot = -1, ProjectileId = 0, Outcome = HitOutcome.Hit, Reason = ProjectileEndReason.None, Hits = 3, Rank = ComboRank.None },
                    new NetMatchEvent { Id = 0, Type = MatchEventType.ComboEnded, Fighter = 1, Target = 0, Amount = 180f, Position = new Planar(-2f, 3f),
                        TechniqueId = "naruto_t2", Slot = 1, ProjectileId = 1234567, Outcome = HitOutcome.Killed, Reason = ProjectileEndReason.Clashed,
                        Hits = 9, Rank = ComboRank.A },
                },
                EventCount = 2,
                A = new NetFighterState
                {
                    Position = new Planar(1.5f, -2.25f), Facing = new Planar(0.6f, 0.8f), State = FighterState.Attack, Phase = AttackPhase.Active,
                    Hp = 73.5f, MaxHp = 100f, Energy = 55.5f, Stamina = 80f, StaminaMax = 100f, Ultimate = 0.75f, Combo = 7,
                    EnergyMax = 100f, GuardGauge = 33f, GuardGaugeMax = 100f, StateTime = 0.4f, ComboIndex = 2, ComboRank = ComboRank.C,
                    TechniqueReadyMask = 5, UltimateReady = false, Invulnerable = true, PhaseTwoReached = false, ActiveTechniqueId = "goku_t2",
                    AuraActive = true, AuraTimeLeft = 4.25f, IsReleased = false, ReleasedTimeLeft = 0f, HasFinalForm = true,
                },
                B = new NetFighterState
                {
                    Position = new Planar(-4f, 3f), Facing = new Planar(-1f, 0f), State = FighterState.Hitstun, Phase = AttackPhase.None,
                    Hp = 12f, MaxHp = 120f, Energy = 0f, Stamina = 5f, StaminaMax = 90f, Ultimate = 3f, Combo = 0,
                    EnergyMax = 120f, GuardGauge = 0f, GuardGaugeMax = 80f, StateTime = 1.5f, ComboIndex = -1, ComboRank = ComboRank.None,
                    TechniqueReadyMask = 0, UltimateReady = true, Invulnerable = false, PhaseTwoReached = true, ActiveTechniqueId = null,
                    AuraActive = false, AuraTimeLeft = 0f, IsReleased = true, ReleasedTimeLeft = 7.5f, HasFinalForm = false,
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
            Assert.That(a.EnergyMax, Is.EqualTo(b.EnergyMax));
            Assert.That(a.GuardGauge, Is.EqualTo(b.GuardGauge));
            Assert.That(a.GuardGaugeMax, Is.EqualTo(b.GuardGaugeMax));
            Assert.That(a.StateTime, Is.EqualTo(b.StateTime));
            Assert.That(a.ComboIndex, Is.EqualTo(b.ComboIndex));
            Assert.That(a.ComboRank, Is.EqualTo(b.ComboRank));
            Assert.That(a.TechniqueReadyMask, Is.EqualTo(b.TechniqueReadyMask));
            Assert.That(a.UltimateReady, Is.EqualTo(b.UltimateReady));
            Assert.That(a.Invulnerable, Is.EqualTo(b.Invulnerable));
            Assert.That(a.PhaseTwoReached, Is.EqualTo(b.PhaseTwoReached));
            Assert.That(a.ActiveTechniqueId, Is.EqualTo(b.ActiveTechniqueId));
            Assert.That(a.AuraActive, Is.EqualTo(b.AuraActive));
            Assert.That(a.AuraTimeLeft, Is.EqualTo(b.AuraTimeLeft));
            Assert.That(a.IsReleased, Is.EqualTo(b.IsReleased));
            Assert.That(a.ReleasedTimeLeft, Is.EqualTo(b.ReleasedTimeLeft));
            Assert.That(a.HasFinalForm, Is.EqualTo(b.HasFinalForm));
        }

        static void AssertMatchFieldsEqual(in NetMatchState back, in NetMatchState s)
        {
            Assert.That(back.Tick, Is.EqualTo(s.Tick));
            Assert.That(back.Phase, Is.EqualTo(s.Phase));
            Assert.That(back.TimeLeft, Is.EqualTo(s.TimeLeft));
            Assert.That(back.Round, Is.EqualTo(s.Round));
            Assert.That(back.ScoreA, Is.EqualTo(s.ScoreA));
            Assert.That(back.ScoreB, Is.EqualTo(s.ScoreB));
            Assert.That(back.Winner, Is.EqualTo(s.Winner));
            Assert.That(back.SetPhase, Is.EqualTo(s.SetPhase));
            Assert.That(back.RoundsToWin, Is.EqualTo(s.RoundsToWin));
            Assert.That(back.SetWinner, Is.EqualTo(s.SetWinner));
            Assert.That(back.SetDraw, Is.EqualTo(s.SetDraw));
            Assert.That(back.RoundOverTimeLeft, Is.EqualTo(s.RoundOverTimeLeft));
            Assert.That(back.PhaseTime, Is.EqualTo(s.PhaseTime));
            Assert.That(back.RoundDraw, Is.EqualTo(s.RoundDraw));
            Assert.That(back.RoundByKo, Is.EqualTo(s.RoundByKo));
            Assert.That(back.WentToSuddenDeath, Is.EqualTo(s.WentToSuddenDeath));
            Assert.That(back.IsSuddenDeath, Is.EqualTo(s.IsSuddenDeath));
            Assert.That(back.CinematicActive, Is.EqualTo(s.CinematicActive));
            Assert.That(back.CinematicOwner, Is.EqualTo(s.CinematicOwner));
            Assert.That(back.CinematicTime, Is.EqualTo(s.CinematicTime));
            Assert.That(back.CinematicDuration, Is.EqualTo(s.CinematicDuration));
            Assert.That(back.CinematicTechniqueId, Is.EqualTo(s.CinematicTechniqueId));
        }

        static void AssertListsEqual(in NetMatchState back, in NetMatchState s)
        {
            Assert.That(back.ProjectileCount, Is.EqualTo(s.ProjectileCount));
            for (int i = 0; i < s.ProjectileCount; i++)
            {
                NetProjectileState x = back.Projectiles[i], y = s.Projectiles[i];
                Assert.That(x.Id, Is.EqualTo(y.Id));
                Assert.That(x.Owner, Is.EqualTo(y.Owner));
                Assert.That(x.TechniqueId, Is.EqualTo(y.TechniqueId));
                Assert.That(x.Position.X, Is.EqualTo(y.Position.X));
                Assert.That(x.Position.Z, Is.EqualTo(y.Position.Z));
                Assert.That(x.Direction.X, Is.EqualTo(y.Direction.X));
                Assert.That(x.Direction.Z, Is.EqualTo(y.Direction.Z));
                Assert.That(x.Speed, Is.EqualTo(y.Speed));
                Assert.That(x.Radius, Is.EqualTo(y.Radius));
                Assert.That(x.Alive, Is.EqualTo(y.Alive));
                Assert.That(x.IsUltimate, Is.EqualTo(y.IsUltimate));
            }
            Assert.That(back.EventCount, Is.EqualTo(s.EventCount));
            for (int i = 0; i < s.EventCount; i++)
            {
                NetMatchEvent x = back.Events[i], y = s.Events[i];
                Assert.That(x.Id, Is.EqualTo(y.Id));
                Assert.That(x.Type, Is.EqualTo(y.Type));
                Assert.That(x.Fighter, Is.EqualTo(y.Fighter));
                Assert.That(x.Target, Is.EqualTo(y.Target));
                Assert.That(x.Amount, Is.EqualTo(y.Amount));
                Assert.That(x.Position.X, Is.EqualTo(y.Position.X));
                Assert.That(x.Position.Z, Is.EqualTo(y.Position.Z));
                Assert.That(x.TechniqueId, Is.EqualTo(y.TechniqueId));
                Assert.That(x.Slot, Is.EqualTo(y.Slot));
                Assert.That(x.ProjectileId, Is.EqualTo(y.ProjectileId));
                Assert.That(x.Outcome, Is.EqualTo(y.Outcome));
                Assert.That(x.Reason, Is.EqualTo(y.Reason));
                Assert.That(x.Hits, Is.EqualTo(y.Hits));
                Assert.That(x.Rank, Is.EqualTo(y.Rank));
            }
        }

        [Test]
        public void State_frame_round_trips_every_field()
        {
            NetMatchState s = SampleState();
            var r = RoundTripPacket(MessageType.StateFrame, w => s.Write(w));
            NetMatchState back = NetMatchState.Read(r);
            Assert.That(back.Version, Is.EqualTo(NetMatchState.FormatVersion));
            AssertMatchFieldsEqual(back, s);
            AssertFighterEqual(back.A, s.A);
            AssertFighterEqual(back.B, s.B);
            AssertListsEqual(back, s);
            Assert.That(r.Remaining, Is.Zero);
        }

        [Test]
        public void Full_state_with_max_lists_fits_in_one_datagram()
        {
            NetMatchState s = SampleState();
            s.Projectiles = new NetProjectileState[NetMatchState.MaxProjectiles + 5];
            for (int i = 0; i < s.Projectiles.Length; i++)
                s.Projectiles[i] = new NetProjectileState { Id = i, TechniqueId = "byakuya_ulti", Alive = true };
            s.ProjectileCount = s.Projectiles.Length;
            s.Events = new NetMatchEvent[NetMatchState.MaxEvents + 10];
            for (int i = 0; i < s.Events.Length; i++)
                s.Events[i] = new NetMatchEvent { Id = (ushort)i, Type = MatchEventType.Hit, TechniqueId = "byakuya_ulti" };
            s.EventCount = s.Events.Length;
            var w = new NetWriter();
            NetProtocol.WriteHeader(w, MessageType.StateFrame);
            s.Write(w);
            Assert.That(w.Length, Is.LessThan(UdpChannel.MaxDatagramSize - 100), "pire cas sous la taille d'un datagramme");
            var r = ReaderOf(w);
            NetProtocol.TryReadHeader(r, out _);
            NetMatchState back = NetMatchState.Read(r);
            Assert.That(back.ProjectileCount, Is.EqualTo(NetMatchState.MaxProjectiles), "projectiles tronqués au maximum");
            Assert.That(back.EventCount, Is.EqualTo(NetMatchState.MaxEvents), "événements tronqués au maximum");
            Assert.That(back.Events[back.EventCount - 1].Id, Is.EqualTo((ushort)(s.Events.Length - 1)), "on garde les plus récents");
        }

        [Test]
        public void Typical_state_without_lists_stays_small()
        {
            NetMatchState s = SampleState();
            s.ProjectileCount = 0;
            s.EventCount = 0;
            var w = new NetWriter();
            s.Write(w);
            Assert.That(w.Length, Is.LessThan(320), "état courant (≈ 30 Hz) compact");
        }

        [Test]
        public void State_blocks_skip_unknown_trailing_fields_and_default_missing_ones()
        {
            // Écrivain « futur » : un champ inconnu à la fin de chaque bloc, puis une section finale inconnue.
            NetMatchState s = SampleState();
            var current = new NetWriter();
            s.Write(current);
            var cr = new NetReader(current.ToArray());

            var w = new NetWriter();
            w.WriteByte(cr.ReadByte()); // version
            CopyBlockWithExtra(cr, w, 4);            // bloc match + champ inconnu
            CopyBlockWithExtra(cr, w, 4);            // combattant A + champ inconnu
            CopyBlockWithExtra(cr, w, 4);            // combattant B
            int pc = cr.ReadByte();
            w.WriteByte((byte)pc);
            for (int i = 0; i < pc; i++) CopyBlockWithExtra(cr, w, 2);
            int ec = cr.ReadByte();
            w.WriteByte((byte)ec);
            for (int i = 0; i < ec; i++) CopyBlockWithExtra(cr, w, 3);
            Assert.That(cr.Remaining, Is.Zero);
            w.WriteByte(0xEE); // section future : un lecteur actuel la laisse

            var r = ReaderOf(w);
            NetMatchState back = NetMatchState.Read(r);
            AssertMatchFieldsEqual(back, s);
            AssertFighterEqual(back.A, s.A);
            AssertFighterEqual(back.B, s.B);
            AssertListsEqual(back, s);
            Assert.That(r.ReadByte(), Is.EqualTo(0xEE));

            // Écrivain « ancien » (format 1) : combattants sans champs P1, ni sections finales.
            var v1 = new NetWriter();
            v1.WriteByte(1);
            int mb = v1.BeginBlock();
            v1.WriteUInt32(77); v1.WriteByte((byte)MatchPhase.Fighting); v1.WriteFloat(50f);
            v1.WriteByte(1); v1.WriteByte(0); v1.WriteByte(1); v1.WriteSByte(-1);
            v1.EndBlock(mb);
            for (int f = 0; f < 2; f++)
            {
                int fb = v1.BeginBlock();
                v1.WriteFloat(1f); v1.WriteFloat(2f); v1.WriteFloat(0f); v1.WriteFloat(1f);
                v1.WriteByte((byte)FighterState.Guard); v1.WriteByte(0);
                v1.WriteFloat(80f); v1.WriteFloat(100f); v1.WriteFloat(10f); v1.WriteFloat(50f); v1.WriteFloat(100f); v1.WriteFloat(0.5f); v1.WriteInt32(2);
                v1.EndBlock(fb);
            }
            v1.WriteByte(0xEE);
            r = ReaderOf(v1);
            NetMatchState old = NetMatchState.Read(r);
            Assert.That(old.Version, Is.EqualTo(1));
            Assert.That(old.Tick, Is.EqualTo(77u));
            Assert.That(old.ScoreB, Is.EqualTo(1));
            Assert.That(old.SetWinner, Is.EqualTo(-1), "champ absent : valeur neutre");
            Assert.That(old.CinematicOwner, Is.EqualTo(-1));
            Assert.That(old.A.Hp, Is.EqualTo(80f));
            Assert.That(old.A.Combo, Is.EqualTo(2));
            Assert.That(old.A.ComboIndex, Is.EqualTo(-1));
            Assert.That(old.A.EnergyMax, Is.Zero);
            Assert.That(old.A.ActiveTechniqueId, Is.Null);
            Assert.That(old.A.IsReleased, Is.False, "format 3 absent : forme libérée neutre");
            Assert.That(old.A.AuraTimeLeft, Is.Zero);
            Assert.That(old.ProjectileCount, Is.Zero);
            Assert.That(old.EventCount, Is.Zero);
            Assert.That(r.ReadByte(), Is.EqualTo(0xEE), "format 1 : rien de lu après les combattants");

            // Bloc combattant réduit aux positions → le reste vaut 0.
            var partialWriter = new NetWriter();
            int ob = partialWriter.BeginBlock();
            partialWriter.WriteFloat(1f); partialWriter.WriteFloat(2f); partialWriter.WriteFloat(0f); partialWriter.WriteFloat(1f);
            partialWriter.EndBlock(ob);
            NetFighterState partial = NetFighterState.Read(ReaderOf(partialWriter));
            Assert.That(partial.Position.X, Is.EqualTo(1f));
            Assert.That(partial.Position.Z, Is.EqualTo(2f));
            Assert.That(partial.Hp, Is.Zero);
            Assert.That(partial.Combo, Is.Zero);
        }

        /// <summary>Recopie un bloc de <paramref name="from"/> dans <paramref name="to"/> en ajoutant des octets inconnus à la fin.</summary>
        static void CopyBlockWithExtra(NetReader from, NetWriter to, int extraBytes)
        {
            int size = from.ReadByte();
            int block = to.BeginBlock();
            for (int i = 0; i < size; i++) to.WriteByte(from.ReadByte());
            for (int i = 0; i < extraBytes; i++) to.WriteByte(0x5A);
            to.EndBlock(block);
        }

        [Test]
        public void Fighter_state_from_view_and_back()
        {
            var view = new FighterView(new Planar(1f, 2f), new Planar(0f, 1f), FighterState.Technique, AttackPhase.Active, 80f, 100f, 50f, 100f, 0.45f, 1.6f,
                30f, 120f, 3f, true, 25f, 90f, 3, true, 0.7f, 6, "goku_t1", true, true, 5.5f, true, 6.25f, true);
            NetFighterState s = NetFighterState.FromView(view);
            Assert.That(s.Energy, Is.EqualTo(30f));
            Assert.That(s.EnergyMax, Is.EqualTo(120f));
            Assert.That(s.Ultimate, Is.EqualTo(3f));
            Assert.That(s.UltimateReady, Is.True);
            Assert.That(s.Combo, Is.EqualTo(3));
            Assert.That(s.State, Is.EqualTo(FighterState.Technique));
            Assert.That(s.Phase, Is.EqualTo(AttackPhase.Active));
            Assert.That(s.ActiveTechniqueId, Is.EqualTo("goku_t1"));

            // Aller-retour par le fil puis reconstruction de la vue.
            var w = new NetWriter();
            s.Write(w);
            FighterView back = NetFighterState.Read(ReaderOf(w)).ToView(0.45f, 1.6f);
            Assert.That(back.Position.X, Is.EqualTo(1f));
            Assert.That(back.State, Is.EqualTo(FighterState.Technique));
            Assert.That(back.Hp, Is.EqualTo(80f));
            Assert.That(back.StaminaMax, Is.EqualTo(100f));
            Assert.That(back.AttackReach, Is.EqualTo(1.6f));
            Assert.That(back.Energy, Is.EqualTo(30f));
            Assert.That(back.EnergyMax, Is.EqualTo(120f));
            Assert.That(back.UltimateGauge, Is.EqualTo(3f));
            Assert.That(back.UltimateReady, Is.True);
            Assert.That(back.GuardGauge, Is.EqualTo(25f));
            Assert.That(back.GuardGaugeMax, Is.EqualTo(90f));
            Assert.That(back.ComboCount, Is.EqualTo(3));
            Assert.That(back.Invulnerable, Is.True);
            Assert.That(back.StateTime, Is.EqualTo(0.7f));
            Assert.That(back.TechniqueReadyMask, Is.EqualTo(6));
            Assert.That(back.TechniqueReady(1), Is.True);
            Assert.That(back.ActiveTechniqueId, Is.EqualTo("goku_t1"));
            Assert.That(back.PhaseTwoReached, Is.True);
            Assert.That(back.AuraActive, Is.True);
            Assert.That(back.AuraTimeLeft, Is.EqualTo(5.5f));
            Assert.That(back.IsReleased, Is.True);
            Assert.That(back.ReleasedTimeLeft, Is.EqualTo(6.25f));
            Assert.That(back.HasFinalForm, Is.True);
        }

        [Test]
        public void Fighter_state_from_model_reads_combo_chain_and_rank()
        {
            FighterModel f = Roster.Get(Roster.Goku).CreateFighter(new Planar(0f, -3f));
            NetFighterState s = NetFighterState.FromFighter(f);
            Assert.That(s.MaxHp, Is.EqualTo(f.Stats.MaxHp));
            Assert.That(s.Energy, Is.EqualTo(f.Energy));
            Assert.That(s.ComboIndex, Is.EqualTo(f.ComboIndex));
            Assert.That(s.ComboRank, Is.EqualTo(f.ComboRank));
            FighterView v = s.ToView(Roster.Get(Roster.Goku));
            Assert.That(v.Radius, Is.EqualTo(f.Stats.Radius));
            Assert.That(v.AttackReach, Is.EqualTo(f.Stats.AttackReach));
        }

        [Test]
        public void Rules_message_round_trip_and_set_rules_conversion()
        {
            var rules = new NetMatchRules { RoundSeconds = 60f, RoundsToWin = 3, SuddenDeathSeconds = 10f, ArenaId = "pont_navire" };
            RulesMessage back = RulesMessage.Read(RoundTripPacket(MessageType.Rules, w => new RulesMessage { Rules = rules }.Write(w), 12));
            Assert.That(back.Rules.ArenaId, Is.EqualTo("pont_navire"));
            Assert.That(back.Rules.RoundsToWin, Is.EqualTo(3));
            Assert.That(NetProtocol.IsReliable(MessageType.Rules), Is.True);
            SetRules set = rules.ToSetRules();
            Assert.That(set.RoundsToWin, Is.EqualTo(3));
            Assert.That(set.RoundSeconds, Is.EqualTo(60f));
            Assert.That(set.SuddenDeathSeconds, Is.EqualTo(10f));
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

        [Test]
        public void Net_address_parses_manual_endpoint_entry()
        {
            Assert.That(NetAddress.TryParseEndPoint(" 192.168.1.42 ", 47778, out NetAddress a), Is.True);
            Assert.That(a, Is.EqualTo(new NetAddress(192, 168, 1, 42, 47778)));
            Assert.That(NetAddress.TryParseEndPoint("10.0.0.5:50123", 47778, out a), Is.True);
            Assert.That(a.Port, Is.EqualTo((ushort)50123));
            Assert.That(NetAddress.TryParseEndPoint("10.0.0.5:", 47778, out _), Is.False);
            Assert.That(NetAddress.TryParseEndPoint("10.0.0.5:0", 47778, out _), Is.False);
            Assert.That(NetAddress.TryParseEndPoint("10.0.0.5:70000", 47778, out _), Is.False);
            Assert.That(NetAddress.TryParseEndPoint("0.0.0.0", 47778, out _), Is.False);
            Assert.That(NetAddress.TryParseEndPoint("255.255.255.255", 47778, out _), Is.False);
            Assert.That(NetAddress.TryParseEndPoint("192.168.1", 47778, out _), Is.False);
            Assert.That(NetAddress.TryParseEndPoint("", 47778, out _), Is.False);
        }
    }
}
