using System;
using System.Collections.Generic;
using System.Net.Sockets;
using ShonenClash.Core;
using ShonenClash.Core.Net;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShonenClash.Game.Net
{
    /// <summary>
    /// Propriétaire unique du réseau local, persistant d'une scène à l'autre (<c>DontDestroyOnLoad</c>) :
    /// sockets UDP, session (<see cref="HostSession"/> ou <see cref="ClientSession"/>), découverte LAN, verrou multicast Android.
    /// <list type="bullet">
    /// <item><c>Update</c> (ordre d'exécution −200, avant l'arène) : accumulateur à pas fixe en temps RÉEL
    /// (<c>Time.unscaledDeltaTime</c>) et <see cref="NetSession.Tick"/> exactement une fois par pas de 1/60 s, comme la
    /// boucle de <c>MatchManager</c> (elle aussi dans <c>Update</c>) : la session reçoit intentions / états AVANT que l'arène
    /// simule. Temps réel car le ralenti de la cinématique d'ultime baisse <c>Time.timeScale</c> (et ralentirait FixedUpdate,
    /// donc les pings et les états) ; au plus <see cref="MaxTicksPerFrame"/> pas par image (gel, chargement).</item>
    /// <item>Puis découverte LAN (lecture des beacons) et purge des sessions terminées.</item>
    /// <item>Nettoyage : <see cref="Shutdown"/> (Bye, fermeture des sockets) au retour au menu, à la fermeture de
    /// l'application et à la destruction.</item>
    /// </list>
    /// Tout se passe sur le thread principal ; les événements sont levés pendant <c>Update</c> du NetRunner.
    /// L'application en pause (téléphone verrouillé) ne tique plus : l'autre téléphone expire au bout de 3 s.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class NetRunner : MonoBehaviour
    {
        public static NetRunner Instance { get; private set; }
        /// <summary>Pas réseau maximum rattrapés en une image (0,25 s).</summary>
        public const int MaxTicksPerFrame = 15;

        float _accumulator;

        UdpChannel _gameChannel;
        UdpChannel _discoveryChannel;
        // Sessions terminées dont le Bye est encore ré-émis quelques ticks avant de fermer leur socket.
        readonly List<(NetSession session, UdpChannel channel, float until)> _flushing = new List<(NetSession, UdpChannel, float)>();
        bool _disconnectRaised;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject _multicastLock;
#endif

        public NetSession Session { get; private set; }
        public HostSession Host => Session as HostSession;
        public ClientSession Client => Session as ClientSession;
        public bool IsHost => Session is HostSession;
        public LanDiscovery Discovery { get; private set; }
        public bool IsBrowsing => Discovery != null;

        public SessionState State => Session != null ? Session.State : SessionState.Idle;
        /// <summary>Session en cours et non terminée.</summary>
        public bool IsActive => Session != null && Session.State != SessionState.Disconnected;
        /// <summary>Aller-retour lissé en millisecondes, -1 tant qu'aucun Pong n'est revenu.</summary>
        public float RoundTripMs => Session != null && Session.HasRoundTrip ? Session.RoundTripSeconds * 1000f : -1f;
        /// <summary>Port de jeu local (le port par défaut, ou un port éphémère s'il était occupé).</summary>
        public ushort GamePort => _gameChannel != null ? _gameChannel.LocalAddress.Port : (ushort)0;
        /// <summary>IP locale à afficher (« 192.168.1.20 » ou « 192.168.1.20:50123 »), null sans réseau.</summary>
        public string LocalIpText { get; private set; }
        public DisconnectReason LastDisconnectReason { get; private set; }
        /// <summary>État de la session au moment de la déconnexion (Connecting = échec de connexion, Lobby, Fighting…).</summary>
        public SessionState StateBeforeDisconnect { get; private set; }
        /// <summary>Dernier message d'erreur (français) d'un démarrage raté.</summary>
        public string LastError { get; private set; }
        /// <summary>Vrai si la recherche automatique est indisponible (port de découverte occupé) : saisie manuelle seulement.</summary>
        public bool DiscoveryUnavailable { get; private set; }
        /// <summary>Retour au menu (scène <see cref="GameSession.MenuScene"/>) : fermer la session. Vrai par défaut.</summary>
        public bool ShutdownOnMenuScene { get; set; } = true;

        /// <summary>Temps restant du compte à rebours (état Ready), 0 sinon. Hôte : calculé depuis le tick de départ.</summary>
        public float CountdownLeft
        {
            get
            {
                if (Session == null || Session.State != SessionState.Ready) return 0f;
                if (Session is ClientSession c) return Mathf.Max(0f, c.CountdownLeft);
                int ticks = NetProtocol.TickDiff(Session.MatchStartTick, Session.CurrentTick);
                return Mathf.Max(0f, ticks * MatchModel.FixedStep);
            }
        }

        /// <summary>La session vient de se terminer (raison, état juste avant). Levé une fois par session.</summary>
        public event Action<DisconnectReason> Disconnected;
        /// <summary>Start échangé : compte à rebours lancé, persos et règles figés (c'est le moment de charger l'arène).</summary>
        public event Action MatchStart;
        /// <summary>Fin du compte à rebours : combat (état Fighting).</summary>
        public event Action FightStarted;
        public event Action<MatchEndMessage> MatchEnded;
        /// <summary>Après chaque <see cref="NetSession.Tick"/> (dt du tick), pour le pont arène (envoi des intentions du client).</summary>
        public event Action<float> SessionTicked;

        /// <summary>Renvoie l'instance, en la créant au besoin.</summary>
        public static NetRunner Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("NetRunner");
            return go.AddComponent<NetRunner>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
        }

        // ---- Démarrage -------------------------------------------------------------------------------------------

        /// <summary>
        /// Ouvre un salon : socket sur le port de jeu par défaut (ou éphémère s'il est occupé), beacon de découverte
        /// (salon = nom du joueur, broadcast général + broadcast dirigé du sous-réseau). Faux + <see cref="LastError"/> en cas d'échec.
        /// </summary>
        public bool StartHost(string playerName, NetMatchRules rules)
        {
            Shutdown();
            LastError = null;
            if (!TryOpenGameChannel(NetProtocol.DefaultGamePort, out _gameChannel)
                && !TryOpenGameChannel(0, out _gameChannel))
            {
                LastError = "Impossible d'ouvrir le réseau (port occupé). Fermez les autres applications de jeu et réessayez.";
                return false;
            }

            string name = SanitizeName(playerName);
            var host = new HostSession(_gameChannel, new HostOptions
            {
                PlayerName = name,
                RoomName = name,
                Seed = Environment.TickCount & 0x7FFFFFFF,
                Rules = rules,
            });
            RefreshLocalIp();
            if (host.Beacon != null && LocalNetworkInfo.TryGet(out LocalIpv4 ip))
                host.Beacon.AddTarget(ip.DirectedBroadcast(NetProtocol.DiscoveryPort));
            Attach(host);
            host.Open();
            AcquireMulticastLock();
            Log($"salon « {name} » ouvert sur le port {GamePort}, IP {LocalIpText ?? "inconnue"}");
            return true;
        }

        /// <summary>Écoute les beacons des hôtes (liste dans <see cref="Discovery"/>). Faux si le port de découverte est pris.</summary>
        public bool StartBrowsing()
        {
            if (Discovery != null) return true;
            LastError = null;
            RefreshLocalIp();
            AcquireMulticastLock();
            try
            {
                _discoveryChannel = new UdpChannel(NetProtocol.DiscoveryPort, reuseAddress: true);
                Discovery = new LanDiscovery(_discoveryChannel);
                DiscoveryUnavailable = false;
                return true;
            }
            catch (SocketException e)
            {
                DiscoveryUnavailable = true;
                LastError = "Recherche automatique indisponible (port " + NetProtocol.DiscoveryPort + " occupé) : saisissez l'IP de l'hôte.";
                Log("découverte impossible : " + e.SocketErrorCode);
                return false;
            }
        }

        public void StopBrowsing()
        {
            Discovery = null;
            if (_discoveryChannel != null)
            {
                _discoveryChannel.Dispose();
                _discoveryChannel = null;
            }
            if (Session == null) ReleaseMulticastLock();
        }

        /// <summary>Rejoint un hôte (salon découvert ou IP saisie). Le délai de connexion est celui de la session (3 s sans réponse).</summary>
        public bool Join(NetAddress hostAddress, string playerName)
        {
            Shutdown();
            LastError = null;
            if (!hostAddress.IsValid)
            {
                LastError = "Adresse invalide.";
                return false;
            }
            if (!TryOpenGameChannel(0, out _gameChannel))
            {
                LastError = "Impossible d'ouvrir le réseau sur ce téléphone.";
                return false;
            }
            RefreshLocalIp();
            var client = new ClientSession(_gameChannel, SanitizeName(playerName), (uint)UnityEngine.Random.Range(1, int.MaxValue));
            Attach(client);
            client.Connect(hostAddress);
            AcquireMulticastLock();
            Log("connexion à " + hostAddress);
            return true;
        }

        /// <summary>
        /// Termine proprement : Bye au pair (rafale immédiate puis ré-émission pendant 1 s si l'application tourne encore),
        /// fermeture des sockets, arrêt de la découverte, libération du verrou multicast. Sans effet si rien n'est ouvert.
        /// </summary>
        public void Shutdown()
        {
            StopBrowsing();
            if (Session != null)
            {
                NetSession s = Session;
                Detach();
                bool wasActive = s.State != SessionState.Disconnected;
                s.Leave();
                if (wasActive && s.PendingReliableCount > 0 && _gameChannel != null)
                    _flushing.Add((s, _gameChannel, Time.unscaledTime + s.ByeFlushSeconds + 0.1f));
                else _gameChannel?.Dispose();
                _gameChannel = null;
                Log("session fermée");
            }
            else if (_gameChannel != null)
            {
                _gameChannel.Dispose();
                _gameChannel = null;
            }
            if (GameSession.NetSession is NetSession) GameSession.NetSession = null;
            ReleaseMulticastLock();
        }

        /// <summary>Fermeture immédiate (application qui se termine) : Bye en rafale, sockets fermées sans attendre.</summary>
        void HardShutdown()
        {
            Shutdown();
            foreach (var f in _flushing) f.channel.Dispose();
            _flushing.Clear();
        }

        // ---- Boucles ---------------------------------------------------------------------------------------------

        void Update()
        {
            const float dt = MatchModel.FixedStep;
            _accumulator += Mathf.Min(Time.unscaledDeltaTime, dt * MaxTicksPerFrame);
            int ticks = 0;
            while (_accumulator >= dt && ticks < MaxTicksPerFrame)
            {
                _accumulator -= dt;
                ticks++;
                Step(dt);
            }
            if (ticks >= MaxTicksPerFrame) _accumulator = 0f;
            Discovery?.Tick(Time.unscaledDeltaTime);
        }

        void Step(float dt)
        {
            if (Session != null)
            {
                Session.Tick(dt);
                SessionTicked?.Invoke(dt);
            }
            for (int i = _flushing.Count - 1; i >= 0; i--)
            {
                var f = _flushing[i];
                f.session.Tick(dt);
                if (f.session.PendingReliableCount == 0 || Time.unscaledTime >= f.until)
                {
                    f.channel.Dispose();
                    _flushing.RemoveAt(i);
                }
            }
        }

        void OnApplicationQuit() => HardShutdown();

        void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            HardShutdown();
            Instance = null;
        }

        void OnActiveSceneChanged(Scene previous, Scene next)
        {
            if (ShutdownOnMenuScene && next.name == GameSession.MenuScene && (Session != null || Discovery != null)) Shutdown();
        }

        // ---- Session ---------------------------------------------------------------------------------------------

        void Attach(NetSession session)
        {
            Session = session;
            _disconnectRaised = false;
            _lastState = session.State;
            session.Disconnected += OnSessionDisconnected;
            session.StateChanged += OnSessionStateChanged;
            session.MatchStarting += OnMatchStarting;
            session.MatchStarted += OnMatchStarted;
            session.MatchEnded += OnMatchEnded;
        }

        void Detach()
        {
            if (Session == null) return;
            Session.Disconnected -= OnSessionDisconnected;
            Session.StateChanged -= OnSessionStateChanged;
            Session.MatchStarting -= OnMatchStarting;
            Session.MatchStarted -= OnMatchStarted;
            Session.MatchEnded -= OnMatchEnded;
            Session = null;
        }

        SessionState _lastState;

        void OnSessionStateChanged(SessionState state)
        {
            if (state != SessionState.Disconnected) _lastState = state;
        }

        void OnSessionDisconnected(DisconnectReason reason)
        {
            if (_disconnectRaised) return;
            _disconnectRaised = true;
            LastDisconnectReason = reason;
            StateBeforeDisconnect = _lastState;
            Log($"déconnecté : {reason} (état {_lastState})");
            Disconnected?.Invoke(reason);
        }

        void OnMatchStarting() => MatchStart?.Invoke();
        void OnMatchStarted() => FightStarted?.Invoke();
        void OnMatchEnded(MatchEndMessage result) => MatchEnded?.Invoke(result);

        /// <summary>Message français pour une fin de session (écran d'erreur, retour au menu).</summary>
        public static string Describe(DisconnectReason reason, SessionState before)
        {
            switch (reason)
            {
                case DisconnectReason.Timeout:
                    return before == SessionState.Connecting
                        ? "Aucune réponse de l'hôte. Vérifiez l'IP et que les deux téléphones sont sur le même Wi-Fi (l'isolation client du routeur peut bloquer la connexion)."
                        : "Connexion perdue avec l'adversaire.";
                case DisconnectReason.RemoteLeft: return before == SessionState.Lobby ? "L'adversaire a quitté le salon." : "L'adversaire a quitté la partie.";
                case DisconnectReason.SessionFull: return "Ce salon a déjà un adversaire.";
                case DisconnectReason.VersionMismatch: return "Versions du jeu différentes : mettez les deux téléphones à jour.";
                case DisconnectReason.ProtocolError: return "Erreur de communication avec l'autre téléphone.";
                case DisconnectReason.LocalLeft: return "Vous avez quitté la partie.";
                default: return "Connexion terminée.";
            }
        }

        // ---- Outils ----------------------------------------------------------------------------------------------

        static bool TryOpenGameChannel(ushort port, out UdpChannel channel)
        {
            try
            {
                channel = new UdpChannel(port);
                return true;
            }
            catch (SocketException e)
            {
                Log($"port {port} indisponible : {e.SocketErrorCode}");
                channel = null;
                return false;
            }
        }

        public void RefreshLocalIp() => LocalIpText = LocalNetworkInfo.Describe(GamePort);

        /// <summary>Nom affiché : espaces retirés, 16 caractères au plus, « Joueur » si vide.</summary>
        public static string SanitizeName(string name)
        {
            string n = (name ?? string.Empty).Trim();
            if (n.Length > 16) n = n.Substring(0, 16);
            return n.Length == 0 ? "Joueur" : n;
        }

        static void Log(string message) => Debug.Log("[ShonenClash][Net] " + message);

        // ---- Android : verrou multicast (réception des broadcasts Wi-Fi) ----------------------------------------

        void AcquireMulticastLock()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_multicastLock != null) return;
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var context = activity.Call<AndroidJavaObject>("getApplicationContext"))
                using (var wifi = context.Call<AndroidJavaObject>("getSystemService", "wifi"))
                {
                    _multicastLock = wifi.Call<AndroidJavaObject>("createMulticastLock", "shonenclash-lan");
                    _multicastLock.Call("setReferenceCounted", false);
                    _multicastLock.Call("acquire");
                }
                Log("verrou multicast pris");
            }
            catch (Exception e)
            {
                // Sans CHANGE_WIFI_MULTICAST_STATE : la découverte peut échouer, la saisie d'IP reste possible.
                Debug.LogWarning("[ShonenClash][Net] verrou multicast impossible : " + e.Message);
                _multicastLock?.Dispose();
                _multicastLock = null;
            }
#endif
        }

        void ReleaseMulticastLock()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_multicastLock == null) return;
            try
            {
                if (_multicastLock.Call<bool>("isHeld")) _multicastLock.Call("release");
            }
            catch (Exception e) { Debug.LogWarning("[ShonenClash][Net] libération du verrou multicast : " + e.Message); }
            _multicastLock.Dispose();
            _multicastLock = null;
            Log("verrou multicast libéré");
#endif
        }
    }
}
