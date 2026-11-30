using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Net
{
    /// <summary>
    /// États d'une session. Hôte : Idle → Lobby (attente + sélection) → Ready (compte à rebours) → Fighting → Finished
    /// → Lobby (revanche)… Client : Idle → Connecting → Lobby → … Toute fin (Bye, timeout) mène à Disconnected, état terminal.
    /// </summary>
    public enum SessionState
    {
        Idle,
        Connecting,
        Lobby,
        Ready,
        Fighting,
        Finished,
        Disconnected,
    }

    /// <summary>
    /// Socle commun à <see cref="HostSession"/> et <see cref="ClientSession"/> : réception et aiguillage des paquets,
    /// fiabilité légère des messages de contrôle (séquence + accusé, ré-émission, traitement dans l'ordre),
    /// ping/pong (RTT), délai d'expiration, Bye, sélection de perso / prêt / revanche (symétriques).
    /// Tout se passe dans <see cref="Tick"/>, sur le thread principal ; les événements sont levés pendant Tick.
    /// Le canal n'appartient pas à la session : c'est l'appelant qui le libère.
    /// </summary>
    public abstract class NetSession : IDisposable
    {
        struct PendingReliable
        {
            public ushort Sequence;
            public MessageType Type;
            public byte[] Data;
            public double LastSent;
        }

        protected readonly INetChannel Channel;
        readonly List<NetDatagram> _received = new List<NetDatagram>(32);
        readonly NetWriter _writer = new NetWriter(256);
        readonly NetReader _reader = new NetReader();
        readonly List<PendingReliable> _pending = new List<PendingReliable>();
        ushort _nextSequence;
        ushort _expectedSequence;
        double _lastPingTime = double.NegativeInfinity;
        double _byeDeadline;

        /// <summary>Délai sans aucun paquet du pair avant Disconnected(Timeout).</summary>
        public float TimeoutSeconds { get; set; } = 3f;
        public float PingInterval { get; set; } = 0.5f;
        /// <summary>Intervalle de ré-émission des messages fiables non acquittés.</summary>
        public float ResendInterval { get; set; } = 0.1f;
        /// <summary>Après Leave(), durée pendant laquelle Tick continue de ré-émettre Bye s'il n'est pas acquitté.</summary>
        public float ByeFlushSeconds { get; set; } = 1f;
        /// <summary>
        /// Délai accordé à un pair qui a annoncé son absence (<see cref="SetLocalAway"/> : appel, notification) avant
        /// Disconnected(Timeout), à la place de <see cref="TimeoutSeconds"/>.
        /// </summary>
        public float AwayTimeoutSeconds { get; set; } = 20f;

        public SessionState State { get; private set; } = SessionState.Idle;
        public DisconnectReason DisconnectReason { get; private set; }
        /// <summary>Horloge de session (somme des dt passés à Tick), en secondes.</summary>
        public double Time { get; private set; }
        /// <summary>Nombre d'appels à Tick : le tick de simulation local (monotone sur toute la session).</summary>
        public uint CurrentTick { get; private set; }
        public NetAddress RemoteAddress { get; protected set; }
        /// <summary>Vrai dès que l'adresse du pair est connue (client : à Connect ; hôte : au Hello accepté).</summary>
        public bool HasPeer { get; protected set; }
        public double LastReceiveTime { get; protected set; }
        /// <summary>Aller-retour lissé (s), 0 tant qu'aucun Pong n'est revenu.</summary>
        public float RoundTripSeconds { get; private set; }
        public bool HasRoundTrip { get; private set; }

        public string LocalPlayerName { get; protected set; }
        public string RemotePlayerName { get; protected set; }
        public string LocalCharacter { get; private set; }
        public string RemoteCharacter { get; protected set; }
        public bool LocalReady { get; private set; }
        public bool RemoteReady { get; private set; }
        public bool LocalRematch { get; private set; }
        public bool RemoteRematch { get; private set; }
        /// <summary>Ce côté a annoncé son absence (application en arrière-plan).</summary>
        public bool LocalAway { get; private set; }
        /// <summary>Le pair a annoncé son absence : le combat est gelé, « adversaire absent ».</summary>
        public bool RemoteAway { get; private set; }
        /// <summary>Un des deux joueurs est absent.</summary>
        public bool IsPaused => LocalAway || RemoteAway;
        /// <summary>
        /// Vrai quand l'hôte doit geler la manche (ne plus avancer le MatchModel) : combat en cours et un joueur absent.
        /// </summary>
        public bool MatchFrozen => State == SessionState.Fighting && IsPaused;
        /// <summary>Temps restant avant l'abandon pour absence du pair (0 s'il n'est pas absent).</summary>
        public float RemoteAwayTimeLeft =>
            RemoteAway ? (float)Math.Max(0.0, Math.Max(TimeoutSeconds, AwayTimeoutSeconds) - (Time - LastReceiveTime)) : 0f;
        public int Seed { get; protected set; }
        public NetMatchRules Rules { get; protected set; } = NetMatchRules.Versus;

        /// <summary>Tick de l'hôte auquel le combat en cours commence.</summary>
        public uint MatchStartTick { get; protected set; }
        /// <summary>Tick de l'hôte à l'envoi de Start (filtre les paquets du match précédent).</summary>
        public uint MatchIssuedTick { get; protected set; }
        public float CountdownSeconds { get; protected set; }
        public MatchEndMessage LastResult { get; protected set; }

        /// <summary>Slot local : 0 pour l'hôte (combattant A), 1 pour le client (combattant B).</summary>
        public abstract int LocalSlot { get; }

        // Statistiques (diagnostic, tests)
        public int ResentCount { get; private set; }
        public int PendingReliableCount => _pending.Count;
        public int ProtocolErrors { get; private set; }
        public int PacketsReceived { get; private set; }

        public event Action<SessionState> StateChanged;
        public event Action<DisconnectReason> Disconnected;
        /// <summary>Le pair est là (hôte : Hello reçu ; client : Welcome reçu).</summary>
        public event Action PeerConnected;
        public event Action<string> RemoteCharacterChanged;
        public event Action<bool> RemoteReadyChanged;
        /// <summary>Start échangé : compte à rebours lancé (état Ready).</summary>
        public event Action MatchStarting;
        /// <summary>Fin du compte à rebours : le combat commence (état Fighting).</summary>
        public event Action MatchStarted;
        public event Action<MatchEndMessage> MatchEnded;
        /// <summary>Le pair demande une revanche (nous ne l'avons pas forcément encore demandée).</summary>
        public event Action RematchRequested;
        /// <summary>Règles du salon modifiées (client : reçues de l'hôte ; hôte : <see cref="HostSession.SetRules"/>).</summary>
        public event Action<NetMatchRules> RulesChanged;
        /// <summary>Le pair part (vrai) ou revient (faux) : afficher / masquer « adversaire absent ».</summary>
        public event Action<bool> RemoteAwayChanged;

        protected NetSession(INetChannel channel, string localPlayerName)
        {
            Channel = channel ?? throw new ArgumentNullException(nameof(channel));
            LocalPlayerName = localPlayerName ?? string.Empty;
        }

        /// <summary>À appeler une fois par tick de simulation (FixedUpdate, dt = 1/60 s).</summary>
        public void Tick(float dt)
        {
            Time += dt;
            CurrentTick++;
            Receive();

            if (State == SessionState.Disconnected)
            {
                if (_pending.Count > 0 && Time < _byeDeadline) Resend();
                else _pending.Clear();
                return;
            }
            if (State == SessionState.Idle) return;

            if (HasPeer)
            {
                Resend();
                if (State >= SessionState.Lobby && Time - _lastPingTime >= PingInterval) SendPing();
                float timeout = RemoteAway ? Math.Max(TimeoutSeconds, AwayTimeoutSeconds) : TimeoutSeconds;
                if (Time - LastReceiveTime > timeout)
                {
                    Disconnect(DisconnectReason.Timeout, false);
                    return;
                }
            }
            OnTick(dt);
        }

        /// <summary>Quitte proprement : Bye (ré-émis jusqu'à accusé tant que Tick est appelé), puis Disconnected(LocalLeft).</summary>
        public void Leave()
        {
            if (State == SessionState.Disconnected) return;
            Disconnect(DisconnectReason.LocalLeft, true);
        }

        public void Dispose() => Leave();

        /// <summary>
        /// Annonce que l'application part en arrière-plan (vrai, à appeler dans OnApplicationPause(true) AVANT la
        /// suspension) ou qu'elle revient (faux). Le pair gèle le combat et attend jusqu'à <see cref="AwayTimeoutSeconds"/>.
        /// Le départ est envoyé en rafale : Tick ne sera plus appelé pendant l'absence. Renvoie faux sans pair connecté.
        /// </summary>
        public bool SetLocalAway(bool away)
        {
            if (!IsPeerConnected) return false;
            if (LocalAway == away) return true;
            LocalAway = away;
            new PauseMessage { Away = away }.Write(BeginReliable(MessageType.Pause));
            EndReliable(MessageType.Pause);
            if (away)
            {
                PendingReliable pause = _pending[_pending.Count - 1];
                Channel.Send(RemoteAddress, pause.Data, pause.Data.Length);
            }
            return true;
        }

        // ---- Lobby (symétrique) -------------------------------------------------------------------------------

        /// <summary>
        /// Choisit son perso (lobby seulement, possible avant l'arrivée de l'adversaire : il sera transmis à la connexion).
        /// Annule l'état prêt local.
        /// </summary>
        public bool SelectCharacter(string characterId)
        {
            if (State != SessionState.Lobby || string.IsNullOrEmpty(characterId)) return false;
            LocalCharacter = characterId;
            if (IsPeerConnected) SendLocalCharacter();
            if (LocalReady)
            {
                LocalReady = false;
                SendReady(false);
            }
            OnLobbyChanged();
            return true;
        }

        /// <summary>Se déclare prêt (il faut avoir choisi un perso et avoir un adversaire).</summary>
        public bool SetReady(bool ready)
        {
            if (State != SessionState.Lobby || !IsPeerConnected) return false;
            if (ready && string.IsNullOrEmpty(LocalCharacter)) return false;
            if (LocalReady == ready) return true;
            LocalReady = ready;
            SendReady(ready);
            OnLobbyChanged();
            return true;
        }

        /// <summary>Demande une revanche (écran de résultat). Quand les deux l'ont demandée, retour au lobby (persos conservés).</summary>
        public bool RequestRematch()
        {
            if (State != SessionState.Finished) return false;
            if (!LocalRematch)
            {
                LocalRematch = true;
                BeginReliable(MessageType.Rematch);
                EndReliable(MessageType.Rematch);
            }
            CheckRematch();
            return true;
        }

        protected void SendLocalCharacter()
        {
            if (string.IsNullOrEmpty(LocalCharacter)) return;
            new SelectCharacterMessage { CharacterId = LocalCharacter }.Write(BeginReliable(MessageType.SelectCharacter));
            EndReliable(MessageType.SelectCharacter);
        }

        void SendReady(bool ready)
        {
            new ReadyMessage { IsReady = ready }.Write(BeginReliable(MessageType.Ready));
            EndReliable(MessageType.Ready);
        }

        void CheckRematch()
        {
            if (!LocalRematch || !RemoteRematch) return;
            LocalRematch = RemoteRematch = false;
            LocalReady = RemoteReady = false;
            SetState(SessionState.Lobby);
            OnLobbyChanged();
        }

        /// <summary>Vrai quand le pair a terminé la poignée de main (au moins en lobby).</summary>
        public bool IsPeerConnected => HasPeer && State >= SessionState.Lobby && State != SessionState.Disconnected;

        // ---- Pour les sous-classes ----------------------------------------------------------------------------

        protected virtual void OnTick(float dt) { }

        /// <summary>Appelé quand persos/prêts changent (l'hôte y décide du Start).</summary>
        protected virtual void OnLobbyChanged() { }

        /// <summary>Message fiable reçu dans l'ordre (hors Bye, géré ici).</summary>
        protected abstract void OnReliableMessage(MessageType type, NetReader reader);

        /// <summary>Message non fiable reçu (hors Ack/Ping/Pong, gérés ici).</summary>
        protected abstract void OnUnreliableMessage(MessageType type, NetReader reader);

        /// <summary>
        /// Paquet d'une adresse qui n'est pas le pair. Renvoyer vrai pour l'adopter comme pair (l'hôte le fait sur Hello) :
        /// le paquet est alors traité normalement.
        /// </summary>
        protected virtual bool OnForeignPacket(NetAddress from, in PacketHeader header) => false;

        protected void SetState(SessionState state)
        {
            if (State == state) return;
            State = state;
            StateChanged?.Invoke(state);
        }

        protected void RaisePeerConnected() => PeerConnected?.Invoke();
        protected void RaiseMatchStarting() => MatchStarting?.Invoke();
        protected void RaiseMatchStarted() => MatchStarted?.Invoke();
        protected void RaiseMatchEnded(MatchEndMessage result) => MatchEnded?.Invoke(result);
        protected void RaiseRulesChanged() => RulesChanged?.Invoke(Rules);

        /// <summary>Remet à zéro les drapeaux de lobby (nouveau match).</summary>
        protected void ClearRematchFlags()
        {
            LocalRematch = RemoteRematch = false;
        }

        protected void ForceLocalCharacter(string characterId)
        {
            if (!string.IsNullOrEmpty(characterId)) LocalCharacter = characterId;
        }

        protected NetWriter BeginReliable(MessageType type)
        {
            _writer.Reset();
            NetProtocol.WriteHeader(_writer, type, _nextSequence);
            return _writer;
        }

        protected void EndReliable(MessageType type)
        {
            var pending = new PendingReliable { Sequence = _nextSequence, Type = type, Data = _writer.ToArray(), LastSent = Time };
            _nextSequence++;
            _pending.Add(pending);
            if (HasPeer) Channel.Send(RemoteAddress, pending.Data, pending.Data.Length);
        }

        protected NetWriter BeginUnreliable(MessageType type)
        {
            _writer.Reset();
            NetProtocol.WriteHeader(_writer, type);
            return _writer;
        }

        protected void SendUnreliable() => SendCurrentTo(RemoteAddress);

        protected void SendCurrentTo(NetAddress to) => Channel.Send(to, _writer.Buffer, _writer.Length);

        /// <summary>Bye hors session (refus d'un second client, version incompatible) : un seul envoi, sans attente d'accusé.</summary>
        protected void SendRefusal(NetAddress to, DisconnectReason reason)
        {
            _writer.Reset();
            NetProtocol.WriteHeader(_writer, MessageType.Bye, 0);
            new ByeMessage { Reason = reason }.Write(_writer);
            SendCurrentTo(to);
        }

        protected void Disconnect(DisconnectReason reason, bool notifyRemote)
        {
            if (State == SessionState.Disconnected) return;
            _pending.Clear();
            if (notifyRemote && HasPeer)
            {
                new ByeMessage { Reason = reason }.Write(BeginReliable(MessageType.Bye));
                EndReliable(MessageType.Bye);
                // Rafale : celui qui part ne peut pas toujours attendre l'accusé (Tick peut cesser d'être appelé).
                PendingReliable bye = _pending[_pending.Count - 1];
                Channel.Send(RemoteAddress, bye.Data, bye.Data.Length);
                Channel.Send(RemoteAddress, bye.Data, bye.Data.Length);
                _byeDeadline = Time + ByeFlushSeconds;
            }
            DisconnectReason = reason;
            SetState(SessionState.Disconnected);
            OnDisconnected(reason);
            Disconnected?.Invoke(reason);
        }

        protected virtual void OnDisconnected(DisconnectReason reason) { }

        // ---- Réception ----------------------------------------------------------------------------------------

        void Receive()
        {
            _received.Clear();
            Channel.Poll(_received);
            for (int i = 0; i < _received.Count; i++)
            {
                NetDatagram d = _received[i];
                try
                {
                    HandleDatagram(d);
                }
                catch (NetProtocolException)
                {
                    ProtocolErrors++;
                }
            }
            _received.Clear();
        }

        void HandleDatagram(in NetDatagram d)
        {
            _reader.Reset(d.Data, 0, d.Length);
            if (!NetProtocol.TryReadHeader(_reader, out PacketHeader header)) return;

            if (State == SessionState.Disconnected)
            {
                // On n'écoute plus que les accusés de notre Bye.
                if (HasPeer && d.From == RemoteAddress && header.Type == MessageType.Ack) RemovePending(AckMessage.Read(_reader).Sequence);
                return;
            }
            if (State == SessionState.Idle) return;

            if (!HasPeer || d.From != RemoteAddress)
            {
                if (!OnForeignPacket(d.From, header)) return;
            }

            if (header.Version != NetProtocol.Version)
            {
                // Seul Bye garde un format stable entre versions (il annonce justement l'incompatibilité).
                if (header.Type == MessageType.Bye) HandleBye(ByeMessage.Read(_reader));
                return;
            }

            PacketsReceived++;
            LastReceiveTime = Time;

            if (header.IsReliable)
            {
                if (header.Type == MessageType.Bye)
                {
                    SendAck(header.Sequence);
                    HandleBye(ByeMessage.Read(_reader));
                    return;
                }
                int diff = NetProtocol.SequenceDiff(header.Sequence, _expectedSequence);
                // En avance : ni traité ni acquitté, l'émetteur le ré-émettra après le message manquant.
                if (diff > 0) return;
                SendAck(header.Sequence);
                if (diff < 0) return; // doublon déjà traité : ré-acquitté (l'accusé précédent s'est perdu)
                _expectedSequence++;
                switch (header.Type)
                {
                    case MessageType.SelectCharacter:
                        RemoteCharacter = SelectCharacterMessage.Read(_reader).CharacterId;
                        RemoteCharacterChanged?.Invoke(RemoteCharacter);
                        OnLobbyChanged();
                        break;
                    case MessageType.Ready:
                        RemoteReady = ReadyMessage.Read(_reader).IsReady;
                        RemoteReadyChanged?.Invoke(RemoteReady);
                        OnLobbyChanged();
                        break;
                    case MessageType.Pause:
                    {
                        bool away = PauseMessage.Read(_reader).Away;
                        if (away == RemoteAway) break;
                        RemoteAway = away;
                        RemoteAwayChanged?.Invoke(away);
                        break;
                    }
                    case MessageType.Rematch:
                        if (State == SessionState.Finished && !RemoteRematch)
                        {
                            RemoteRematch = true;
                            RematchRequested?.Invoke();
                            CheckRematch();
                        }
                        break;
                    default:
                        OnReliableMessage(header.Type, _reader);
                        break;
                }
                return;
            }

            switch (header.Type)
            {
                case MessageType.Ack:
                    RemovePending(AckMessage.Read(_reader).Sequence);
                    break;
                case MessageType.Ping:
                {
                    PingMessage ping = PingMessage.Read(_reader);
                    ping.Write(BeginUnreliable(MessageType.Pong));
                    SendUnreliable();
                    break;
                }
                case MessageType.Pong:
                {
                    uint sentMs = PingMessage.Read(_reader).TimeMs;
                    float sample = (float)(Time - sentMs / 1000.0);
                    if (sample < 0f) sample = 0f;
                    RoundTripSeconds = HasRoundTrip ? RoundTripSeconds * 0.875f + sample * 0.125f : sample;
                    HasRoundTrip = true;
                    break;
                }
                default:
                    OnUnreliableMessage(header.Type, _reader);
                    break;
            }
        }

        void HandleBye(ByeMessage bye)
        {
            DisconnectReason reason;
            switch (bye.Reason)
            {
                case DisconnectReason.VersionMismatch: reason = DisconnectReason.VersionMismatch; break;
                case DisconnectReason.SessionFull: reason = DisconnectReason.SessionFull; break;
                case DisconnectReason.ProtocolError: reason = DisconnectReason.ProtocolError; break;
                default: reason = DisconnectReason.RemoteLeft; break;
            }
            Disconnect(reason, false);
        }

        void SendAck(ushort sequence)
        {
            new AckMessage { Sequence = sequence }.Write(BeginUnreliable(MessageType.Ack));
            SendUnreliable();
        }

        void RemovePending(ushort sequence)
        {
            for (int i = 0; i < _pending.Count; i++)
            {
                if (_pending[i].Sequence != sequence) continue;
                _pending.RemoveAt(i);
                return;
            }
        }

        void Resend()
        {
            for (int i = 0; i < _pending.Count; i++)
            {
                PendingReliable p = _pending[i];
                if (Time - p.LastSent < ResendInterval - 1e-6) continue;
                p.LastSent = Time;
                _pending[i] = p;
                Channel.Send(RemoteAddress, p.Data, p.Data.Length);
                ResentCount++;
            }
        }

        void SendPing()
        {
            _lastPingTime = Time;
            new PingMessage { TimeMs = (uint)(Time * 1000.0) }.Write(BeginUnreliable(MessageType.Ping));
            SendUnreliable();
        }
    }
}
