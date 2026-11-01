using System;

namespace ShonenClash.Core.Net
{
    /// <summary>
    /// Session côté client (slot 1, combattant B). Ne simule pas : envoie ses intentions à chaque tick
    /// (<see cref="SendIntent"/>, 60 Hz, avec redondance) et affiche les états reçus de l'hôte (~30 Hz)
    /// via <see cref="Interpolator"/>, avancé automatiquement par <see cref="NetSession.Tick"/>.
    /// </summary>
    public sealed class ClientSession : NetSession
    {
        readonly PackedIntent[] _history = new PackedIntent[NetProtocol.IntentRedundancy];
        readonly uint _nonce;
        int _historyCount;
        uint _intentTick;
        float _countdownLeft;
        bool _hasState;

        public override int LocalSlot => 1;
        public StateInterpolator Interpolator { get; } = new StateInterpolator();
        /// <summary>Dernier état accepté (non interpolé).</summary>
        public NetMatchState LatestState { get; private set; }
        public bool HasState => _hasState;
        /// <summary>Temps restant estimé avant le début du combat (état Ready).</summary>
        public float CountdownLeft => _countdownLeft;
        public int IntentsSent { get; private set; }
        public int StatesReceived { get; private set; }
        /// <summary>États ignorés car plus anciens que le dernier accepté ou issus du match précédent.</summary>
        public int StaleStates { get; private set; }
        /// <summary>Tick client de la dernière intention envoyée (monotone sur la session).</summary>
        public uint IntentTick => _intentTick;

        public event Action<NetMatchState> StateReceived;
        /// <summary>
        /// Événement de combat relayé par l'hôte, levé une seule fois par identifiant (les états répètent les
        /// événements récents), dans l'ordre, pendant Tick. Pour les VFX, sons et bannières du client.
        /// </summary>
        public event Action<NetMatchEvent> MatchEventReceived;
        /// <summary>Événements uniques reçus pendant le match en cours.</summary>
        public int MatchEventsReceived { get; private set; }

        ushort _lastEventId;
        bool _hasEventId;

        public ClientSession(INetChannel channel, string playerName, uint nonce = 0)
            : base(channel, playerName)
        {
            _nonce = nonce != 0 ? nonce : (uint)Environment.TickCount ^ 0x5C5C5C5Cu;
        }

        /// <summary>Se connecte à un hôte (adresse de <see cref="DiscoveredHost.Address"/> ou saisie manuelle) : Idle → Connecting.</summary>
        public void Connect(NetAddress host)
        {
            if (State != SessionState.Idle) throw new InvalidOperationException("Connect ne s'appelle qu'une fois, depuis Idle");
            RemoteAddress = host;
            HasPeer = true;
            LastReceiveTime = Time;
            SetState(SessionState.Connecting);
            new HelloMessage { PlayerName = LocalPlayerName, ProtocolVersion = NetProtocol.Version, Nonce = _nonce }.Write(BeginReliable(MessageType.Hello));
            EndReliable(MessageType.Hello);
        }

        /// <summary>
        /// Envoie l'intention locale du tick (appeler une fois par tick fixe, après Tick). Sans effet hors combat.
        /// Chaque paquet répète les <see cref="NetProtocol.IntentRedundancy"/> dernières intentions.
        /// </summary>
        public bool SendIntent(in FighterIntent intent)
        {
            if (State != SessionState.Fighting) return false;
            for (int i = _history.Length - 1; i > 0; i--) _history[i] = _history[i - 1];
            _history[0] = IntentCodec.Pack(intent);
            if (_historyCount < _history.Length) _historyCount++;
            _intentTick++;
            IntentFrameCodec.Write(BeginUnreliable(MessageType.IntentFrame), _intentTick, _history, _historyCount);
            SendUnreliable();
            IntentsSent++;
            return true;
        }

        protected override void OnTick(float dt)
        {
            if (State == SessionState.Ready || State == SessionState.Fighting || State == SessionState.Finished)
                Interpolator.Advance(dt);

            if (State == SessionState.Ready)
            {
                _countdownLeft -= dt;
                if (_countdownLeft <= 0f) EnterFighting();
            }
        }

        void EnterFighting()
        {
            _countdownLeft = 0f;
            SetState(SessionState.Fighting);
            RaiseMatchStarted();
        }

        protected override void OnReliableMessage(MessageType type, NetReader reader)
        {
            switch (type)
            {
                case MessageType.Welcome:
                {
                    if (State != SessionState.Connecting) return;
                    WelcomeMessage welcome = WelcomeMessage.Read(reader);
                    Seed = welcome.Seed;
                    Rules = welcome.Rules;
                    RemotePlayerName = welcome.HostName;
                    SetState(SessionState.Lobby);
                    RaisePeerConnected();
                    break;
                }
                case MessageType.Rules:
                {
                    NetMatchRules rules = RulesMessage.Read(reader).Rules;
                    if (State != SessionState.Lobby) return;
                    Rules = rules;
                    RaiseRulesChanged();
                    break;
                }
                case MessageType.Start:
                {
                    if (State != SessionState.Lobby) return;
                    StartMessage start = StartMessage.Read(reader);
                    MatchIssuedTick = start.IssuedTick;
                    MatchStartTick = start.StartTick;
                    CountdownSeconds = start.CountdownSeconds;
                    Seed = start.Seed;
                    RemoteCharacter = start.HostCharacterId;
                    ForceLocalCharacter(start.ClientCharacterId);
                    ClearRematchFlags();
                    Interpolator.Reset();
                    _hasState = false;
                    _hasEventId = false;
                    MatchEventsReceived = 0;
                    _historyCount = 0;
                    // L'hôte a lancé son compte à rebours il y a environ un demi aller-retour.
                    _countdownLeft = CountdownSeconds - (HasRoundTrip ? RoundTripSeconds * 0.5f : 0f);
                    SetState(SessionState.Ready);
                    RaiseMatchStarting();
                    if (_countdownLeft <= 0f) EnterFighting();
                    break;
                }
                case MessageType.MatchEnd:
                {
                    if (State != SessionState.Fighting && State != SessionState.Ready) return;
                    LastResult = MatchEndMessage.Read(reader);
                    SetState(SessionState.Finished);
                    RaiseMatchEnded(LastResult);
                    break;
                }
            }
        }

        void DispatchEvents(in NetMatchState state)
        {
            for (int i = 0; i < state.EventCount; i++)
            {
                NetMatchEvent e = state.Events[i];
                if (_hasEventId && NetProtocol.SequenceDiff(e.Id, _lastEventId) <= 0) continue;
                _lastEventId = e.Id;
                _hasEventId = true;
                MatchEventsReceived++;
                MatchEventReceived?.Invoke(e);
            }
        }

        protected override void OnUnreliableMessage(MessageType type, NetReader reader)
        {
            if (type != MessageType.StateFrame) return;
            if (State != SessionState.Ready && State != SessionState.Fighting && State != SessionState.Finished) return;
            NetMatchState state = NetMatchState.Read(reader);
            if (NetProtocol.TickDiff(state.Tick, MatchIssuedTick) < 0
                || (_hasState && NetProtocol.TickDiff(state.Tick, LatestState.Tick) <= 0))
            {
                StaleStates++;
                return;
            }
            LatestState = state;
            _hasState = true;
            StatesReceived++;
            Interpolator.Push(state);
            DispatchEvents(state);
            StateReceived?.Invoke(state);
            if (State == SessionState.Ready && NetProtocol.TickDiff(state.Tick, MatchStartTick) >= 0) EnterFighting();
        }
    }
}
