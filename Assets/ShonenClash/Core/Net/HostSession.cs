using System;

namespace ShonenClash.Core.Net
{
    /// <summary>Réglages d'un hôte.</summary>
    public sealed class HostOptions
    {
        public string PlayerName = "Hôte";
        public string RoomName = "Salon";
        public int Seed = 1;
        public NetMatchRules Rules = NetMatchRules.Versus;
        /// <summary>Durée du compte à rebours entre Start et le début du combat.</summary>
        public float CountdownSeconds = 3f;
        /// <summary>Un état est diffusé tous les N ticks (2 → 30 Hz à 60 Hz de simulation).</summary>
        public int StateSendInterval = 2;
        /// <summary>Émettre des beacons de découverte tant que le salon attend un adversaire.</summary>
        public bool Advertise = true;
        public ushort DiscoveryPort = NetProtocol.DiscoveryPort;
        /// <summary>
        /// Délai appliqué aux entrées du joueur local de l'hôte, en ticks : -1 = automatique (un demi aller-retour mesuré
        /// au lancement du combat, voir <see cref="IntentDelayLine.RecommendedTicks"/>), 0 = aucun (comportement d'avant).
        /// </summary>
        public int LocalInputDelayTicks = -1;
    }

    /// <summary>
    /// Session côté hôte (slot 0, combattant A, autorité de la simulation). Accepte un seul client.
    /// Le jeu Unity : appelle <see cref="NetSession.Tick"/> à chaque tick fixe ; en Fighting, échantillonne
    /// <see cref="RemoteIntents"/> pour le combattant B, simule, puis appelle <see cref="PublishState"/> (limité à 30 Hz) ;
    /// à la fin du match, appelle <see cref="EndMatch"/>.
    /// </summary>
    public sealed class HostSession : NetSession
    {
        readonly HostOptions _options;
        readonly PackedIntent[] _intentBuffer = new PackedIntent[NetProtocol.IntentRedundancy * 2];
        uint _lastStateTick;
        bool _sentState;

        public override int LocalSlot => 0;
        /// <summary>Intentions du combattant distant (B), à brancher comme <see cref="IIntentSource"/>.</summary>
        public RemoteIntentSource RemoteIntents { get; } = new RemoteIntentSource();
        /// <summary>Beacon de découverte (null si <see cref="HostOptions.Advertise"/> est faux).</summary>
        public LanBeacon Beacon { get; }
        public int StatesSent { get; private set; }
        public int IntentFramesReceived { get; private set; }
        public string RoomName => _options.RoomName;
        /// <summary>
        /// Délai des entrées locales de l'hôte pour le combat en cours (figé au Start) : à passer à un
        /// <see cref="DelayedIntentSource"/> autour de la source tactile.
        /// </summary>
        public int MatchLocalInputDelayTicks { get; private set; }

        public HostSession(INetChannel channel, HostOptions options = null)
            : base(channel, (options ?? new HostOptions()).PlayerName)
        {
            _options = options ?? new HostOptions();
            Seed = _options.Seed;
            Rules = _options.Rules;
            if (_options.Advertise)
                Beacon = new LanBeacon(channel, _options.RoomName, channel.LocalAddress.Port, _options.DiscoveryPort);
        }

        /// <summary>Ouvre le salon : Idle → Lobby, attente d'un adversaire.</summary>
        public void Open()
        {
            if (State != SessionState.Idle) return;
            SetState(SessionState.Lobby);
        }

        protected override void OnTick(float dt)
        {
            if (Beacon != null && State == SessionState.Lobby && !HasPeer)
            {
                Beacon.IsOpen = true;
                Beacon.Tick(dt);
            }

            if (State == SessionState.Ready && NetProtocol.TickDiff(CurrentTick, MatchStartTick) >= 0)
            {
                SetState(SessionState.Fighting);
                RaiseMatchStarted();
            }
        }

        protected override bool OnForeignPacket(NetAddress from, in PacketHeader header)
        {
            if (header.Type != MessageType.Hello) return false;
            if (header.Version != NetProtocol.Version)
            {
                SendRefusal(from, DisconnectReason.VersionMismatch);
                return false;
            }
            if (HasPeer || State != SessionState.Lobby)
            {
                SendRefusal(from, DisconnectReason.SessionFull);
                return false;
            }
            RemoteAddress = from;
            HasPeer = true;
            LastReceiveTime = Time;
            return true;
        }

        protected override void OnReliableMessage(MessageType type, NetReader reader)
        {
            if (type != MessageType.Hello) return; // le reste (Welcome, Start, MatchEnd) ne vient jamais d'un client
            HelloMessage hello = HelloMessage.Read(reader);
            if (hello.ProtocolVersion != NetProtocol.Version)
            {
                Disconnect(DisconnectReason.VersionMismatch, true);
                return;
            }
            RemotePlayerName = hello.PlayerName;
            new WelcomeMessage { Slot = 1, Seed = Seed, Rules = Rules, HostName = LocalPlayerName }.Write(BeginReliable(MessageType.Welcome));
            EndReliable(MessageType.Welcome);
            SendLocalCharacter();
            if (Beacon != null) Beacon.IsOpen = false;
            RaisePeerConnected();
        }

        protected override void OnUnreliableMessage(MessageType type, NetReader reader)
        {
            if (type != MessageType.IntentFrame) return;
            if (State != SessionState.Ready && State != SessionState.Fighting) return;
            IntentFrameCodec.Read(reader, out uint tick, _intentBuffer, out int count);
            IntentFramesReceived++;
            RemoteIntents.Receive(tick, _intentBuffer, count);
        }

        protected override void OnLobbyChanged()
        {
            if (State != SessionState.Lobby || !IsPeerConnected) return;
            if (!LocalReady || !RemoteReady) return;
            if (string.IsNullOrEmpty(LocalCharacter) || string.IsNullOrEmpty(RemoteCharacter)) return;

            CountdownSeconds = _options.CountdownSeconds;
            MatchLocalInputDelayTicks = _options.LocalInputDelayTicks >= 0
                ? Math.Min(IntentDelayLine.MaxDelayTicks, _options.LocalInputDelayTicks)
                : (HasRoundTrip ? IntentDelayLine.RecommendedTicks(RoundTripSeconds) : 0);
            uint countdownTicks = (uint)Math.Max(1, (int)Math.Ceiling(CountdownSeconds / MatchModel.FixedStep - 1e-3));
            MatchIssuedTick = CurrentTick;
            MatchStartTick = CurrentTick + countdownTicks;
            ClearRematchFlags();
            RemoteIntents.ResetForMatch();
            _sentState = false;
            new StartMessage
            {
                IssuedTick = MatchIssuedTick,
                StartTick = MatchStartTick,
                CountdownSeconds = CountdownSeconds,
                Seed = Seed,
                HostCharacterId = LocalCharacter,
                ClientCharacterId = RemoteCharacter,
            }.Write(BeginReliable(MessageType.Start));
            EndReliable(MessageType.Start);
            SetState(SessionState.Ready);
            RaiseMatchStarting();
        }

        /// <summary>
        /// Change les règles du salon (arène, manches, durée) avant le combat : Idle ou Lobby seulement.
        /// Transmises au client (message Rules fiable, reçu avant un éventuel Start). Renvoie faux hors lobby.
        /// </summary>
        public bool SetRules(NetMatchRules rules)
        {
            if (State != SessionState.Idle && State != SessionState.Lobby) return false;
            if (rules.RoundsToWin < 1) rules.RoundsToWin = 1;
            if (string.IsNullOrEmpty(rules.ArenaId)) rules.ArenaId = NetMatchRules.Versus.ArenaId;
            Rules = rules;
            _options.Rules = rules;
            if (IsPeerConnected)
            {
                new RulesMessage { Rules = rules }.Write(BeginReliable(MessageType.Rules));
                EndReliable(MessageType.Rules);
            }
            RaiseRulesChanged();
            return true;
        }

        /// <summary>
        /// Diffuse l'état du match (appeler à chaque tick ; l'envoi est limité à un tick sur <see cref="HostOptions.StateSendInterval"/>).
        /// Le tick est rempli automatiquement. Renvoie vrai si un paquet est parti.
        /// </summary>
        public bool PublishState(NetMatchState state, bool force = false)
        {
            if (!IsPeerConnected) return false;
            if (State != SessionState.Ready && State != SessionState.Fighting && State != SessionState.Finished) return false;
            if (!force && _sentState && NetProtocol.TickDiff(CurrentTick, _lastStateTick) < Math.Max(1, _options.StateSendInterval)) return false;
            if (_sentState && CurrentTick == _lastStateTick) return false;
            state.Tick = CurrentTick;
            state.Write(BeginUnreliable(MessageType.StateFrame));
            SendUnreliable();
            _lastStateTick = CurrentTick;
            _sentState = true;
            StatesSent++;
            return true;
        }

        /// <summary>Fin du match (toutes manches jouées) : MatchEnd fiable, état Finished, écran de résultat.</summary>
        public bool EndMatch(int winner, int scoreHost, int scoreClient)
        {
            if (State != SessionState.Fighting && State != SessionState.Ready) return false;
            var result = new MatchEndMessage
            {
                Winner = (sbyte)(winner < 0 ? -1 : winner > 1 ? 1 : winner),
                ScoreHost = (byte)Math.Max(0, Math.Min(255, scoreHost)),
                ScoreClient = (byte)Math.Max(0, Math.Min(255, scoreClient)),
            };
            result.Write(BeginReliable(MessageType.MatchEnd));
            EndReliable(MessageType.MatchEnd);
            LastResult = result;
            SetState(SessionState.Finished);
            RaiseMatchEnded(result);
            return true;
        }
    }
}
