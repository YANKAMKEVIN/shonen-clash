using System;
using System.Globalization;
using System.IO;
using System.Text;
using ShonenClash.Core;
using ShonenClash.Core.Net;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShonenClash.Game.Net
{
    /// <summary>
    /// Mode de test réseau sans humain : valide le PvP local entre deux appareils (build Mac + téléphone sur le même Wi-Fi).
    /// Inactif par défaut ; activé par la ligne de commande ou, sur téléphone, par un fichier posé via adb.
    ///
    /// <para><b>Options</b> (ligne de commande) :
    /// <c>-shonen-net-autotest host</c> | <c>-shonen-net-autotest join</c> (découverte) | <c>-shonen-net-autotest join:192.168.1.20</c>
    /// (ou <c>join:IP:port</c>) ; <c>-shonen-net-rematch</c> (revanche, fin après le 2e set) ; <c>-shonen-net-out dossier</c>
    /// (dossier de <c>net-results.json</c>, défaut : <c>Application.persistentDataPath</c>).
    /// <b>Fichier</b> <c>Application.persistentDataPath/net-autotest.txt</c> (lu puis supprimé au lancement) : une ligne,
    /// mots séparés par des espaces : <c>host</c> ou <c>join</c> ou <c>join:IP</c>, puis <c>rematch</c> et <c>out:dossier</c> facultatifs.
    /// La ligne de commande l'emporte sur le fichier.</para>
    ///
    /// <para><b>Déroulé</b> : hôte « Autotest » (perso kevin, arène cimes_ambre, 1 manche gagnante) prêt dès qu'un client est
    /// au lobby ; client (perso sora) prêt dès le lobby ; dans l'arène le joueur local est remplacé par
    /// <see cref="GameBootstrap.AiFactory"/> (IA Normal). Fin du set → <c>net-results.json</c> puis
    /// <c>Application.Quit(ok ? 0 : 1)</c> 3 s plus tard ; avec revanche, après le 2e set. Déconnexion ou délai global
    /// dépassé (<see cref="TimeoutSeconds"/>) → résultat en échec et sortie.</para>
    /// </summary>
    public sealed class NetAutotest : MonoBehaviour
    {
        public const string FileName = "net-autotest.txt";
        public const string ResultFileName = "net-results.json";
        /// <summary>Délai global : au-delà, échec et sortie.</summary>
        public const float TimeoutSeconds = 900f;
        const float QuitDelay = 3f;

        public static NetAutotest Instance { get; private set; }
        public static bool IsActive => Instance != null;

        enum Role { Host, Join }

        Role _role;
        string _joinText;          // null = découverte
        bool _rematch;
        string _outDir;

        NetRunner _runner;
        float _startTime;
        float _retryAt = -1f;
        bool _started, _finished, _failed;
        string _failure;
        int _setsDone, _setsWanted;
        int _scoreA, _scoreB;
        double _rttSum;
        int _rttSamples;
        float _rttTimer;
        float _quitAt = -1f;
        float _rematchAt = -1f;
        bool _loggedLobby, _loggedReady;
        NetMatchBridge _bridge;
        System.Collections.Generic.List<string> _sets = new System.Collections.Generic.List<string>();

        // ---- Activation ------------------------------------------------------------------------------------------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Detect()
        {
            if (!TryReadOptions(out Role role, out string join, out bool rematch, out string outDir)) return;
            var go = new GameObject("NetAutotest");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<NetAutotest>();
            t._role = role;
            t._joinText = join;
            t._rematch = rematch;
            t._outDir = string.IsNullOrEmpty(outDir) ? Application.persistentDataPath : outDir;
            t._setsWanted = rematch ? 2 : 1;
            Instance = t;
            Log($"mode test réseau : {(role == Role.Host ? "hôte" : "client " + (join ?? "(découverte)"))}, revanche {rematch}, résultats dans {t._outDir}");
        }

        static bool TryReadOptions(out Role role, out string join, out bool rematch, out string outDir)
        {
            role = Role.Host;
            join = null;
            rematch = false;
            outDir = null;
            string mode = null;

            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-shonen-net-autotest" && i + 1 < args.Length) mode = args[i + 1];
                else if (args[i] == "-shonen-net-rematch") rematch = true;
                else if (args[i] == "-shonen-net-out" && i + 1 < args.Length) outDir = args[i + 1];
            }

            // Téléphone : pas de ligne de commande, un fichier posé par adb (supprimé après lecture).
            string file = null;
            try { file = Path.Combine(Application.persistentDataPath, FileName); }
            catch (Exception) { /* chemin indisponible */ }
            if (file != null && File.Exists(file))
            {
                try
                {
                    string text = File.ReadAllText(file).Trim();
                    File.Delete(file);
                    foreach (string word in text.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (word == "rematch") rematch = true;
                        else if (word.StartsWith("out:")) outDir = outDir ?? word.Substring(4);
                        else if (mode == null) mode = word;
                    }
                }
                catch (Exception e) { Debug.LogWarning("[ShonenClash][Net] " + FileName + " illisible : " + e.Message); }
            }

            if (string.IsNullOrEmpty(mode)) return false;
            if (mode == "host") { role = Role.Host; return true; }
            if (mode == "join") { role = Role.Join; return true; }
            if (mode.StartsWith("join:")) { role = Role.Join; join = mode.Substring(5); return true; }
            Debug.LogWarning("[ShonenClash][Net] option de test réseau inconnue : " + mode);
            return false;
        }

        // ---- Cycle de vie ----------------------------------------------------------------------------------------

        void Start()
        {
            _startTime = Time.realtimeSinceStartup;
            _runner = NetRunner.Ensure();
            _runner.ShutdownOnMenuScene = false; // la scène Menu se charge après nous : ne pas fermer la session
            _runner.Disconnected += OnDisconnected;
            _runner.MatchStart += OnMatchStart;
            _runner.FightStarted += () => Log("début du combat");
            NetMatchBridge.LocalSourceFactory = CreateLocalAi;
            NetMatchBridge.Created += OnBridgeCreated;
            _retryAt = Time.realtimeSinceStartup + 0.5f; // laisser la scène Menu se construire
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            NetMatchBridge.Created -= OnBridgeCreated;
            if (NetMatchBridge.LocalSourceFactory == (Func<MatchManager, IIntentSource>)CreateLocalAi) NetMatchBridge.LocalSourceFactory = null;
            if (_runner != null)
            {
                _runner.Disconnected -= OnDisconnected;
                _runner.MatchStart -= OnMatchStart;
            }
        }

        void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (_quitAt > 0f)
            {
                if (now >= _quitAt) Quit();
                return;
            }
            if (now - _startTime > TimeoutSeconds)
            {
                Fail("délai global dépassé (" + TimeoutSeconds + " s)");
                return;
            }

            if (_retryAt > 0f && now >= _retryAt)
            {
                _retryAt = -1f;
                StartSession();
            }
            DriveLobby();

            // RTT moyen : un échantillon par seconde dès qu'un aller-retour est mesuré.
            _rttTimer -= Time.unscaledDeltaTime;
            if (_rttTimer <= 0f)
            {
                _rttTimer = 1f;
                float rtt = _runner.RoundTripMs;
                if (rtt >= 0f && _runner.IsActive) { _rttSum += rtt; _rttSamples++; }
            }

            if (_rematchAt > 0f && now >= _rematchAt)
            {
                _rematchAt = -1f;
                if (_bridge != null && _bridge.RequestRematch()) Log("revanche demandée");
                else Fail("revanche impossible");
            }
        }

        // ---- Session et lobby ------------------------------------------------------------------------------------

        void StartSession()
        {
            if (_role == Role.Host)
            {
                var rules = NetMatchRules.Versus;
                rules.ArenaId = "cimes_ambre";
                rules.RoundsToWin = 1;
                if (!_runner.StartHost("Autotest", rules)) { Fail("hébergement impossible : " + _runner.LastError); return; }
                _runner.Session.SelectCharacter(Roster.Kevin);
                Log($"salon ouvert, IP {_runner.LocalIpText ?? "inconnue"}, perso kevin, arène cimes_ambre, 1 manche gagnante");
                _started = true;
                return;
            }

            if (_joinText != null)
            {
                if (!NetAddress.TryParseEndPoint(_joinText, NetProtocol.DefaultGamePort, out NetAddress address)) { Fail("IP invalide : " + _joinText); return; }
                Join(address);
            }
            else
            {
                if (!_runner.StartBrowsing()) { Fail("découverte impossible : " + _runner.LastError); return; }
                Log("recherche d'un salon…");
                _started = true;
            }
        }

        void Join(NetAddress address)
        {
            if (!_runner.Join(address, "Autotest-client")) { Fail("connexion impossible : " + _runner.LastError); return; }
            Log("connexion à " + address);
            _started = true;
        }

        void DriveLobby()
        {
            if (!_started || _runner == null) return;

            // Client en découverte : premier salon joignable.
            if (_role == Role.Join && _runner.Session == null && _runner.Discovery != null)
            {
                foreach (DiscoveredHost h in _runner.Discovery.Hosts)
                {
                    if (!h.CanJoin) continue;
                    Log($"salon trouvé : {h.RoomName} ({h.Address})");
                    Join(h.Address);
                    break;
                }
                return;
            }

            NetSession s = _runner.Session;
            if (s == null || s.State != SessionState.Lobby || !s.IsPeerConnected) return;
            if (!_loggedLobby)
            {
                _loggedLobby = true;
                Log($"lobby : {s.LocalPlayerName} contre {s.RemotePlayerName}");
            }
            if (_role == Role.Join && string.IsNullOrEmpty(s.LocalCharacter)) s.SelectCharacter(Roster.Sora);
            if (_role == Role.Host && string.IsNullOrEmpty(s.LocalCharacter)) s.SelectCharacter(Roster.Kevin);
            // Hôte : prêt dès que le client est là (et a choisi) ; client : prêt dès le lobby.
            bool canReady = _role == Role.Join || !string.IsNullOrEmpty(s.RemoteCharacter);
            if (canReady && !s.LocalReady && _setsDone == 0 && s.SetReady(true) && !_loggedReady)
            {
                _loggedReady = true;
                Log("prêt");
            }
        }

        void OnMatchStart()
        {
            NetSession s = _runner.Session;
            Log($"compte à rebours : {s.LocalCharacter} contre {s.RemoteCharacter}, arène {s.Rules.ArenaId}, {s.Rules.RoundsToWin} manche(s) gagnante(s)");
            // Premier match : l'écran PvP n'est pas ouvert, on charge l'arène nous-mêmes. Revanche : le pont s'en charge.
            if (NetMatchBridge.Current != null) return;
            LocalPvpPanel.ConfigureGameSession(_runner);
            SceneManager.LoadSceneAsync(GameSession.ArenaScene);
        }

        void OnDisconnected(DisconnectReason reason)
        {
            if (_finished && _quitAt > 0f) return; // fin normale : l'autre appareil peut quitter avant nous
            if (!_loggedLobby && _role == Role.Join && reason == DisconnectReason.Timeout && _setsDone == 0)
            {
                // L'hôte n'est peut-être pas encore lancé : on réessaie.
                Log("pas de réponse de l'hôte, nouvel essai dans 1 s");
                _runner.Shutdown();
                _started = false;
                _retryAt = Time.realtimeSinceStartup + 1f;
                return;
            }
            Log($"déconnexion : {reason}");
            if (!_finished) Fail("déconnexion (" + reason + ")");
        }

        // ---- Arène -----------------------------------------------------------------------------------------------

        static IIntentSource CreateLocalAi(MatchManager match)
        {
            FighterController local = match.LocalFighter;
            CharacterData data = local != null ? local.Data : null;
            int seed = Environment.TickCount;
            IIntentSource ai = null;
            try { ai = GameBootstrap.AiFactory != null ? GameBootstrap.AiFactory(data, AiLevel.Normal, seed) : null; }
            catch (Exception e) { Debug.LogException(e); }
            return ai ?? new SimpleAi(AiLevel.Normal, seed);
        }

        void OnBridgeCreated(NetMatchBridge bridge)
        {
            _bridge = bridge;
            Log($"arène prête : {(bridge.IsHost ? "hôte" : "client")}, slot local {bridge.LocalSlot}, joueur local = IA Normal");
            MatchManager match = bridge.Match;
            match.Finished += OnSetFinished;
            if (bridge.IsHost) match.EventRaised += OnHostEvent;
            else if (bridge.NetSession is ClientSession client) client.MatchEventReceived += OnClientEvent;
        }

        void OnHostEvent(MatchEvent e)
        {
            if (e.Type != MatchEventType.RoundFinished || _bridge == null) return;
            SetModel set = _bridge.Match.Set;
            Log($"fin de manche {set.Round} : vainqueur {Side(e.Fighter)}, manches {set.WinsA}-{set.WinsB}");
        }

        void OnClientEvent(NetMatchEvent e)
        {
            if (e.Type != MatchEventType.RoundFinished || !(_runner.Session is ClientSession c)) return;
            NetMatchState s = c.LatestState;
            Log($"fin de manche {s.Round} : vainqueur {Side(e.Fighter)}, manches {s.ScoreA}-{s.ScoreB}");
        }

        void OnSetFinished(MatchOutcomeSummary o)
        {
            if (_bridge != null && _bridge.NetSession is ClientSession client) client.MatchEventReceived -= OnClientEvent;
            _setsDone++;
            _scoreA = o.P1Rounds;
            _scoreB = o.P2Rounds;
            _sets.Add("[" + o.P1Rounds + "," + o.P2Rounds + "]");
            Log($"fin du set {_setsDone} : manches {o.P1Rounds}-{o.P2Rounds}, vainqueur {(o.Draw ? "aucun" : o.P1Won ? "A (hôte)" : "B (client)")}, RTT moyen {RttAvg():0.0} ms");
            if (_setsDone < _setsWanted) _rematchAt = Time.realtimeSinceStartup + 2.5f;
            else
            {
                _finished = true;
                WriteResults(true);
                _quitAt = Time.realtimeSinceStartup + QuitDelay;
            }
        }

        // ---- Résultats -------------------------------------------------------------------------------------------

        void Fail(string reason)
        {
            if (_failed || (_finished && _quitAt > 0f)) return;
            _failed = true;
            _failure = reason;
            Log("ÉCHEC : " + reason);
            WriteResults(false);
            _quitAt = Time.realtimeSinceStartup + QuitDelay;
        }

        double RttAvg() => _rttSamples > 0 ? _rttSum / _rttSamples : -1.0;

        void WriteResults(bool ok)
        {
            NetSession s = _runner != null ? _runner.Session : null;
            var host = s as HostSession;
            var client = s as ClientSession;
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(512);
            sb.Append("{\n");
            sb.Append("  \"ok\": ").Append(ok ? "true" : "false").Append(",\n");
            sb.Append("  \"role\": \"").Append(_role == Role.Host ? "host" : "client").Append("\",\n");
            sb.Append("  \"scoresA\": ").Append(_scoreA).Append(",\n");
            sb.Append("  \"scoresB\": ").Append(_scoreB).Append(",\n");
            sb.Append("  \"sets\": [").Append(string.Join(",", _sets)).Append("],\n");
            sb.Append("  \"setsWanted\": ").Append(_setsWanted).Append(",\n");
            sb.Append("  \"rttAvgMs\": ").Append(RttAvg().ToString("0.0", ci)).Append(",\n");
            sb.Append("  \"statesReceived\": ").Append(client != null ? client.StatesReceived : 0).Append(",\n");
            sb.Append("  \"statesSent\": ").Append(host != null ? host.StatesSent : 0).Append(",\n");
            sb.Append("  \"intentsSent\": ").Append(client != null ? client.IntentsSent : 0).Append(",\n");
            sb.Append("  \"intentsReceived\": ").Append(host != null ? host.IntentFramesReceived : 0).Append(",\n");
            sb.Append("  \"desyncs\": ").Append(client != null ? client.Interpolator.SnapCount : 0).Append(",\n");
            sb.Append("  \"elapsed\": ").Append((Time.realtimeSinceStartup - _startTime).ToString("0.0", ci)).Append(",\n");
            sb.Append("  \"error\": ").Append(_failure == null ? "null" : "\"" + Escape(_failure) + "\"").Append('\n');
            sb.Append("}\n");
            try
            {
                Directory.CreateDirectory(_outDir);
                string path = Path.Combine(_outDir, ResultFileName);
                File.WriteAllText(path, sb.ToString());
                Log("résultats écrits : " + path);
            }
            catch (Exception e) { Debug.LogWarning("[ShonenClash][Net] écriture des résultats impossible : " + e.Message); }
        }

        void Quit()
        {
            bool ok = _finished && !_failed;
            Log("sortie (" + (ok ? 0 : 1) + ")");
            _quitAt = -1f;
            if (_runner != null) _runner.Shutdown();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(ok ? 0 : 1);
#endif
        }

        static string Side(int slot) => slot == 0 ? "A (hôte)" : slot == 1 ? "B (client)" : "aucun";

        static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");

        static void Log(string message) => Debug.Log("[ShonenClash][Net] autotest : " + message);
    }
}
