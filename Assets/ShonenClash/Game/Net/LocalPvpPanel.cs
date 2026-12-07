using System.Collections.Generic;
using ShonenClash.Core;
using ShonenClash.Core.Net;
using ShonenClash.Game.Art;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ShonenClash.Game.Net
{
    /// <summary>
    /// Écran « PvP local » (Wi-Fi), uGUI construit par code, enregistré dans <see cref="MenuShell"/> sous
    /// <see cref="MenuShell.LocalPvp"/>. Vues : accueil (nom du joueur, Héberger / Rejoindre) → attente (hôte) ou
    /// recherche (client : salons découverts + IP manuelle) → lobby (persos, arène et manches choisies par l'hôte, Prêt)
    /// → compte à rebours synchronisé (Start) et chargement de l'arène. Erreurs : message puis retour à l'accueil.
    /// Toute la logique réseau est dans <see cref="NetRunner"/> ; l'écran lit son état à chaque image.
    /// </summary>
    public sealed class LocalPvpPanel : MonoBehaviour
    {
        public const string PlayerNameKey = "player_name";
        const string CharacterKey = "pvp_character";
        static readonly int[] RoundOptions = { 1, 2, 3 };
        static readonly string[] Dots = { ".", "..", "..." };

        enum View { Home, Waiting, Join, Lobby, Starting, Message }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            MenuShell.RegisterPanel(MenuShell.LocalPvp, Build);
            LoadPlayerName();
        }

        /// <summary>Construit l'écran dans le conteneur plein écran fourni par la coquille du menu.</summary>
        public static GameObject Build(RectTransform parent)
        {
            RectTransform root = NetUi.Stretch(parent, "LocalPvpPanel");
            // Inactif pendant la construction : OnEnable ne doit s'exécuter qu'une fois l'interface prête.
            root.gameObject.SetActive(false);
            var panel = root.gameObject.AddComponent<LocalPvpPanel>();
            panel.BuildUi(root);
            root.gameObject.SetActive(true);
            return root.gameObject;
        }

        /// <summary>Lit le nom mémorisé (PlayerPrefs « player_name ») dans <see cref="GameSession.LocalPlayerName"/>.</summary>
        public static void LoadPlayerName()
        {
            try
            {
                string saved = PlayerPrefs.GetString(PlayerNameKey, string.Empty);
                if (!string.IsNullOrWhiteSpace(saved)) GameSession.LocalPlayerName = NetRunner.SanitizeName(saved);
            }
            catch (System.Exception e) { Debug.LogWarning("[ShonenClash][Net] nom du joueur illisible : " + e.Message); }
        }

        public static void SavePlayerName(string name)
        {
            GameSession.LocalPlayerName = NetRunner.SanitizeName(name);
            PlayerPrefs.SetString(PlayerNameKey, GameSession.LocalPlayerName);
            PlayerPrefs.Save();
        }

        NetRunner _runner;
        System.Action _previousBack;
        View _view;
        bool _loadingArena;
        float _anim;
        int _lastDots = -1;
        int _lobbyKey;
        float _listRefresh;
        int _arenaIndex;
        int _roundsIndex = 1;

        readonly Dictionary<View, GameObject> _views = new Dictionary<View, GameObject>();

        // Accueil
        InputField _nameField;
        // Attente (hôte)
        Text _waitingTitle, _waitingDots, _waitingIp;
        // Recherche (client)
        readonly List<Button> _hostRows = new List<Button>();
        readonly List<DiscoveredHost> _rowHosts = new List<DiscoveredHost>();
        Text _searchStatus, _joinStatus, _joinOwnIp;
        InputField _ipField;
        Button _connectButton;
        bool _connecting;
        // Lobby
        Text _lobbyYou, _lobbyThem, _lobbyPing, _lobbyArena, _lobbyRounds, _lobbyStatus, _lobbyHint;
        readonly List<Button> _charButtons = new List<Button>();
        readonly List<Text> _charTags = new List<Text>();
        readonly List<Outline> _charOutlines = new List<Outline>();
        Button _readyButton, _arenaPrev, _arenaNext, _roundsPrev, _roundsNext;
        // Compte à rebours / message
        Text _countdown, _countdownSub, _messageText;

        // ---- Construction ----------------------------------------------------------------------------------------

        void BuildUi(RectTransform root)
        {
            var bg = root.gameObject.AddComponent<Image>();
            bg.sprite = NetUi.White;
            bg.color = NetUi.Panel;

            NetUi.Text(root, "Title", "DUEL LOCAL · WI-FI", 64, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1400f, 90f))
                .fontStyle = FontStyle.Bold;

            BuildHome(NewView(root, View.Home));
            BuildWaiting(NewView(root, View.Waiting));
            BuildJoin(NewView(root, View.Join));
            BuildLobby(NewView(root, View.Lobby));
            BuildStarting(NewView(root, View.Starting));
            BuildMessage(NewView(root, View.Message));
        }

        RectTransform NewView(RectTransform root, View view)
        {
            RectTransform rt = NetUi.Stretch(root, view.ToString());
            _views[view] = rt.gameObject;
            rt.gameObject.SetActive(false);
            return rt;
        }

        static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        void BuildHome(RectTransform v)
        {
            NetUi.Text(v, "NameLabel", "Votre nom", 40, TextAnchor.MiddleCenter, Center, new Vector2(0f, 250f), new Vector2(800f, 60f));
            _nameField = NetUi.Input(v, "NameField", "Joueur", 46, Center, new Vector2(0f, 160f), new Vector2(640f, 100f), 16);
            _nameField.onEndEdit.AddListener(SavePlayerName);
            NetUi.Button(v, "Host", "HÉBERGER", 52, Center, new Vector2(-310f, -40f), new Vector2(540f, 150f), NetUi.Accent, OnHostClicked);
            NetUi.Button(v, "Join", "REJOINDRE", 52, Center, new Vector2(310f, -40f), new Vector2(540f, 150f), NetUi.Blue, OnJoinClicked);
            NetUi.Text(v, "Hint", "Les deux téléphones doivent être sur le même réseau Wi-Fi (ou sur le point d'accès de l'un des deux).",
                32, TextAnchor.MiddleCenter, Center, new Vector2(0f, -220f), new Vector2(1300f, 100f)).color = NetUi.Muted;
        }

        void BuildWaiting(RectTransform v)
        {
            _waitingTitle = NetUi.Text(v, "Room", "", 46, TextAnchor.MiddleCenter, Center, new Vector2(0f, 230f), new Vector2(1400f, 70f));
            _waitingDots = NetUi.Text(v, "Waiting", "En attente d'un adversaire…", 64, TextAnchor.MiddleCenter, Center, new Vector2(0f, 110f), new Vector2(1400f, 100f));
            _waitingDots.fontStyle = FontStyle.Bold;
            _waitingIp = NetUi.Text(v, "Ip", "", 52, TextAnchor.MiddleCenter, Center, new Vector2(0f, -30f), new Vector2(1400f, 80f));
            NetUi.Text(v, "IpHint", "Si l'autre téléphone ne voit pas le salon (isolation client Wi-Fi), il peut saisir cette IP dans « Rejoindre ».",
                32, TextAnchor.MiddleCenter, Center, new Vector2(0f, -140f), new Vector2(1300f, 100f)).color = NetUi.Muted;
            NetUi.Button(v, "Cancel", "ANNULER", 42, Center, new Vector2(0f, -320f), new Vector2(420f, 110f), NetUi.Neutral, OnLeaveClicked);
        }

        void BuildJoin(RectTransform v)
        {
            NetUi.Text(v, "ListTitle", "Salons trouvés", 44, TextAnchor.MiddleLeft, Center, new Vector2(-440f, 330f), new Vector2(760f, 60f))
                .rectTransform.pivot = Center;
            for (int i = 0; i < 5; i++)
            {
                int index = i;
                Button row = NetUi.Button(v, "Host" + i, "", 36, Center, new Vector2(-440f, 230f - i * 108f), new Vector2(780f, 92f), NetUi.Card, () => OnHostRowClicked(index));
                NetUi.LabelOf(row).alignment = TextAnchor.MiddleLeft;
                row.gameObject.SetActive(false);
                _hostRows.Add(row);
                _rowHosts.Add(null);
            }
            _searchStatus = NetUi.Text(v, "SearchStatus", "Recherche des salons…", 34, TextAnchor.MiddleCenter, Center, new Vector2(-440f, 100f), new Vector2(760f, 200f));
            _searchStatus.color = NetUi.Muted;

            NetUi.Text(v, "ManualTitle", "Connexion manuelle", 44, TextAnchor.MiddleCenter, Center, new Vector2(470f, 330f), new Vector2(640f, 60f));
            _ipField = NetUi.Input(v, "IpField", "192.168.1.20", 44, Center, new Vector2(470f, 225f), new Vector2(560f, 100f), 21);
            _ipField.contentType = InputField.ContentType.Standard;
            _ipField.keyboardType = TouchScreenKeyboardType.NumbersAndPunctuation;
            _connectButton = NetUi.Button(v, "Connect", "CONNECTER", 44, Center, new Vector2(470f, 100f), new Vector2(560f, 110f), NetUi.Blue, OnConnectManualClicked);
            NetUi.Text(v, "ManualHint", "Isolation client Wi-Fi : saisissez l'IP affichée sur l'écran de l'hôte.",
                30, TextAnchor.UpperCenter, Center, new Vector2(470f, -20f), new Vector2(600f, 120f)).color = NetUi.Muted;
            _joinOwnIp = NetUi.Text(v, "OwnIp", "", 28, TextAnchor.UpperCenter, Center, new Vector2(470f, -130f), new Vector2(600f, 50f));
            _joinOwnIp.color = NetUi.Muted;

            _joinStatus = NetUi.Text(v, "Status", "", 40, TextAnchor.MiddleCenter, Center, new Vector2(0f, -330f), new Vector2(1300f, 70f));
        }

        void BuildLobby(RectTransform v)
        {
            _lobbyYou = NetUi.Text(v, "You", "", 38, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(60f, -150f), new Vector2(860f, 60f));
            _lobbyThem = NetUi.Text(v, "Them", "", 38, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-60f, -150f), new Vector2(860f, 60f));
            _lobbyPing = NetUi.Text(v, "Ping", "", 26, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-60f, -200f), new Vector2(400f, 40f));
            _lobbyPing.color = NetUi.Muted;

            // Grille des persos (3 × 3), à gauche.
            IReadOnlyList<CharacterData> roster = Roster.Playable;
            for (int i = 0; i < roster.Count; i++)
            {
                int col = i % 3, row = i / 3;
                CharacterData c = roster[i];
                string id = c.Id;
                var pos = new Vector2(-610f + col * 280f, 150f - row * 150f);
                Color tint = Color.Lerp(NetUi.ToColor(c.EnergyColor), Color.black, 0.45f);
                tint.a = 0.95f;
                Button b = NetUi.Button(v, "Char_" + id, c.DisplayName, 34, Center, pos, new Vector2(260f, 130f), tint, () => OnCharacterClicked(id));
                Outline outline = b.gameObject.AddComponent<Outline>();
                outline.effectColor = Color.white;
                outline.effectDistance = new Vector2(6f, -6f);
                outline.enabled = false;
                Text tag = NetUi.Text(b.transform, "Tag", "", 22, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(-8f, -4f), new Vector2(240f, 30f));
                _charButtons.Add(b);
                _charOutlines.Add(outline);
                _charTags.Add(tag);
            }

            // Règles à droite (l'hôte choisit, le client voit).
            NetUi.Text(v, "ArenaLabel", "Arène", 34, TextAnchor.MiddleCenter, Center, new Vector2(520f, 220f), new Vector2(560f, 50f)).color = NetUi.Muted;
            _arenaPrev = NetUi.Button(v, "ArenaPrev", "<", 48, Center, new Vector2(300f, 150f), new Vector2(90f, 90f), NetUi.Neutral, () => OnArenaStep(-1));
            _lobbyArena = NetUi.Text(v, "Arena", "", 40, TextAnchor.MiddleCenter, Center, new Vector2(520f, 150f), new Vector2(340f, 90f));
            _arenaNext = NetUi.Button(v, "ArenaNext", ">", 48, Center, new Vector2(740f, 150f), new Vector2(90f, 90f), NetUi.Neutral, () => OnArenaStep(1));
            NetUi.Text(v, "RoundsLabel", "Manches gagnantes", 34, TextAnchor.MiddleCenter, Center, new Vector2(520f, 60f), new Vector2(560f, 50f)).color = NetUi.Muted;
            _roundsPrev = NetUi.Button(v, "RoundsPrev", "<", 48, Center, new Vector2(300f, -10f), new Vector2(90f, 90f), NetUi.Neutral, () => OnRoundsStep(-1));
            _lobbyRounds = NetUi.Text(v, "Rounds", "", 44, TextAnchor.MiddleCenter, Center, new Vector2(520f, -10f), new Vector2(340f, 90f));
            _roundsNext = NetUi.Button(v, "RoundsNext", ">", 48, Center, new Vector2(740f, -10f), new Vector2(90f, 90f), NetUi.Neutral, () => OnRoundsStep(1));
            _lobbyHint = NetUi.Text(v, "RulesHint", "", 26, TextAnchor.MiddleCenter, Center, new Vector2(520f, -85f), new Vector2(560f, 40f));
            _lobbyHint.color = NetUi.Muted;

            _lobbyStatus = NetUi.Text(v, "Status", "", 36, TextAnchor.MiddleCenter, Center, new Vector2(520f, -170f), new Vector2(700f, 60f));
            _readyButton = NetUi.Button(v, "Ready", "PRÊT", 54, Center, new Vector2(520f, -300f), new Vector2(520f, 130f), NetUi.Green, OnReadyClicked);
        }

        void BuildStarting(RectTransform v)
        {
            _countdown = NetUi.Text(v, "Countdown", "3", 220, TextAnchor.MiddleCenter, Center, new Vector2(0f, 60f), new Vector2(800f, 300f));
            _countdown.fontStyle = FontStyle.Bold;
            _countdownSub = NetUi.Text(v, "Sub", "Chargement de l'arène…", 40, TextAnchor.MiddleCenter, Center, new Vector2(0f, -170f), new Vector2(1400f, 70f));
        }

        void BuildMessage(RectTransform v)
        {
            _messageText = NetUi.Text(v, "Message", "", 46, TextAnchor.MiddleCenter, Center, new Vector2(0f, 60f), new Vector2(1400f, 300f));
            NetUi.Button(v, "Ok", "OK", 46, Center, new Vector2(0f, -220f), new Vector2(360f, 120f), NetUi.Accent, OnMessageOk);
        }

        // ---- Cycle de vie ----------------------------------------------------------------------------------------

        void OnEnable()
        {
            _runner = NetRunner.Ensure();
            // Le retour de la coquille passe par nous tant que l'écran est affiché.
            if (MenuShell.BackHandler != (System.Action)OnShellBack)
            {
                _previousBack = MenuShell.BackHandler;
                MenuShell.BackHandler = OnShellBack;
            }
            _runner.Disconnected += OnDisconnected;
            _runner.MatchStart += OnMatchStart;
            _loadingArena = false;
            if (_nameField != null) _nameField.text = GameSession.LocalPlayerName;

            // Retour sur l'écran avec une session encore ouverte (lobby) : on la reprend.
            if (_runner.IsActive && _runner.State == SessionState.Lobby && _runner.Session.IsPeerConnected) ShowLobby();
            else if (_runner.IsActive && _runner.IsHost && _runner.State == SessionState.Lobby) Show(View.Waiting);
            else
            {
                _runner.Shutdown();
                Show(View.Home);
                ShowLastOutcome();
            }
        }

        /// <summary>
        /// Retour de l'arène : le menu rouvre cet écran quand <see cref="GameSession.LastOutcome"/> est valide en PvP local
        /// (MenuBootstrap). On affiche le motif d'une partie interrompue, puis on consomme le résultat.
        /// </summary>
        void ShowLastOutcome()
        {
            MatchOutcomeSummary o = GameSession.LastOutcome;
            bool pvp = GameSession.Mode == GameMode.LocalPvpHost || GameSession.Mode == GameMode.LocalPvpClient;
            if (!o.Valid || !pvp) return;
            GameSession.LastOutcome = default;
            if (o.Disconnected)
                ShowMessage("Partie interrompue.\n" + NetRunner.Describe(_runner.LastDisconnectReason, _runner.StateBeforeDisconnect));
        }

        void OnDisable()
        {
            if (MenuShell.BackHandler == (System.Action)OnShellBack)
                MenuShell.BackHandler = _previousBack != null && !(_previousBack.Target is Object o && o == null) ? _previousBack : null;
            if (_runner == null) return;
            if (_nameField != null) SavePlayerName(_nameField.text);
            _runner.Disconnected -= OnDisconnected;
            _runner.MatchStart -= OnMatchStart;
            // L'écran se ferme sans lancer de match : on ne laisse pas de socket ouverte.
            if (!_loadingArena) _runner.Shutdown();
        }

        void Show(View view)
        {
            _view = view;
            foreach (var kv in _views) kv.Value.SetActive(kv.Key == view);
            _anim = 0f;
            _listRefresh = 0f;
            _lastDots = -1;
            _lobbyKey = 0;
        }

        void ShowMessage(string text)
        {
            _messageText.text = text;
            Show(View.Message);
        }

        void ShowLobby()
        {
            NetSession s = _runner.Session;
            if (string.IsNullOrEmpty(s.LocalCharacter)) s.SelectCharacter(DefaultCharacter());
            if (_runner.IsHost) SyncRuleIndices(s.Rules);
            Show(View.Lobby);
            RefreshLobby();
        }

        void Update()
        {
            _anim += Time.unscaledDeltaTime;
            switch (_view)
            {
                case View.Waiting: UpdateWaiting(); break;
                case View.Join: UpdateJoin(); break;
                case View.Lobby: RefreshLobby(); break;
                case View.Starting: UpdateStarting(); break;
            }
        }

        // ---- Accueil ---------------------------------------------------------------------------------------------

        void OnHostClicked()
        {
            SavePlayerName(_nameField.text);
            var rules = NetMatchRules.Versus;
            rules.ArenaId = ArenaTheme.Ids[_arenaIndex];
            rules.RoundsToWin = (byte)RoundOptions[_roundsIndex];
            if (!_runner.StartHost(GameSession.LocalPlayerName, rules))
            {
                ShowMessage(_runner.LastError);
                return;
            }
            _runner.Session.SelectCharacter(DefaultCharacter());
            _waitingTitle.text = "Salon « " + GameSession.LocalPlayerName + " » ouvert";
            Show(View.Waiting);
            UpdateWaiting();
        }

        void OnJoinClicked()
        {
            SavePlayerName(_nameField.text);
            _connecting = false;
            _joinStatus.text = string.Empty;
            _runner.StartBrowsing();
            Show(View.Join);
            UpdateJoin();
        }

        /// <summary>
        /// « &lt; RETOUR » de la coquille du menu (seul bouton retour de l'écran) : sur un sous-écran (attente, recherche,
        /// lobby, message) il annule proprement (Bye + fermeture des sockets) et revient à l'accueil du PvP ; sur l'accueil
        /// il rend la main à la coquille. Pendant le chargement de l'arène, il est ignoré.
        /// </summary>
        void OnShellBack()
        {
            switch (_view)
            {
                case View.Home:
                    SavePlayerName(_nameField.text);
                    _runner.Shutdown();
                    InvokePreviousBack();
                    break;
                case View.Starting:
                    break;
                default:
                    OnLeaveClicked();
                    break;
            }
        }

        void InvokePreviousBack()
        {
            System.Action previous = _previousBack;
            if (previous == null) return;
            // Gestionnaire d'une coquille détruite (changement de scène) : on ne l'appelle pas.
            if (previous.Target is Object o && o == null) return;
            previous();
        }

        // ---- Attente (hôte) --------------------------------------------------------------------------------------

        void UpdateWaiting()
        {
            HostSession host = _runner.Host;
            if (host == null) { Show(View.Home); return; }
            if (host.IsPeerConnected)
            {
                ShowLobby();
                return;
            }
            int dots = (int)(_anim * 2f) % 3;
            if (dots != _lastDots)
            {
                _lastDots = dots;
                _waitingDots.text = "En attente d'un adversaire" + Dots[dots];
            }
            if (_listRefresh <= 0f)
            {
                _runner.RefreshLocalIp();
                _waitingIp.text = _runner.LocalIpText != null ? "IP de ce téléphone : " + _runner.LocalIpText : "Aucun réseau Wi-Fi détecté";
                _listRefresh = 2f;
            }
            _listRefresh -= Time.unscaledDeltaTime;
        }

        // ---- Recherche (client) ----------------------------------------------------------------------------------

        void UpdateJoin()
        {
            ClientSession client = _runner.Client;
            if (_connecting && client != null)
            {
                if (client.State == SessionState.Lobby)
                {
                    _connecting = false;
                    ShowLobby();
                    return;
                }
                int dots = (int)(_anim * 2f) % 3;
                if (dots != _lastDots)
                {
                    _lastDots = dots;
                    _joinStatus.text = "Connexion à " + client.RemoteAddress.IpString + Dots[dots];
                }
            }

            _listRefresh -= Time.unscaledDeltaTime;
            if (_listRefresh > 0f) return;
            _listRefresh = 0.25f;

            _connectButton.interactable = !_connecting;
            _joinOwnIp.text = _runner.LocalIpText != null ? "IP de ce téléphone : " + _runner.LocalIpText : "Aucun réseau Wi-Fi détecté";

            LanDiscovery discovery = _runner.Discovery;
            IReadOnlyList<DiscoveredHost> hosts = discovery != null ? discovery.Hosts : null;
            int count = hosts != null ? hosts.Count : 0;
            for (int i = 0; i < _hostRows.Count; i++)
            {
                Button row = _hostRows[i];
                if (i >= count)
                {
                    _rowHosts[i] = null;
                    row.gameObject.SetActive(false);
                    continue;
                }
                DiscoveredHost h = hosts[i];
                _rowHosts[i] = h;
                row.gameObject.SetActive(true);
                row.interactable = h.CanJoin && !_connecting;
                string suffix = !h.IsCompatible ? "  (version différente)" : !h.IsOpen ? "  (complet)" : string.Empty;
                NetUi.LabelOf(row).text = "  " + h.RoomName + "   ·   " + h.Address.IpString + suffix;
            }
            if (_runner.DiscoveryUnavailable) _searchStatus.text = _runner.LastError;
            else if (count == 0) _searchStatus.text = "Recherche des salons…\nAucun salon ? Saisissez l'IP de l'hôte à droite.";
            else _searchStatus.text = string.Empty;
        }

        void OnHostRowClicked(int index)
        {
            DiscoveredHost h = index < _rowHosts.Count ? _rowHosts[index] : null;
            if (h == null || !h.CanJoin || _connecting) return;
            Connect(h.Address);
        }

        void OnConnectManualClicked()
        {
            if (_connecting) return;
            if (!NetAddress.TryParseEndPoint(_ipField.text, NetProtocol.DefaultGamePort, out NetAddress address))
            {
                _joinStatus.text = "Adresse IP invalide (exemple : 192.168.1.20).";
                return;
            }
            Connect(address);
        }

        void Connect(NetAddress address)
        {
            if (!_runner.Join(address, GameSession.LocalPlayerName))
            {
                ShowMessage(_runner.LastError);
                return;
            }
            _connecting = true;
            _listRefresh = 0f;
        }

        // ---- Lobby -----------------------------------------------------------------------------------------------

        void RefreshLobby()
        {
            NetSession s = _runner.Session;
            if (s == null || s.State == SessionState.Disconnected) return;
            bool host = _runner.IsHost;
            float rtt = _runner.RoundTripMs;
            int key = Key(s.LocalCharacter, s.RemoteCharacter, s.RemotePlayerName, s.Rules.ArenaId)
                      ^ (s.LocalReady ? 0x100 : 0) ^ (s.RemoteReady ? 0x200 : 0) ^ (s.Rules.RoundsToWin << 12) ^ (Mathf.RoundToInt(rtt) << 16);
            if (key == _lobbyKey) return;
            _lobbyKey = key;

            _lobbyYou.text = "Vous : " + s.LocalPlayerName + "  ·  " + CharacterName(s.LocalCharacter);
            _lobbyThem.text = "Adversaire : " + (s.RemotePlayerName ?? "…") + "  ·  " + CharacterName(s.RemoteCharacter);
            _lobbyPing.text = rtt >= 0f ? "Ping " + Mathf.RoundToInt(rtt) + " ms" : string.Empty;

            IReadOnlyList<CharacterData> roster = Roster.Playable;
            for (int i = 0; i < _charButtons.Count; i++)
            {
                string id = roster[i].Id;
                bool mine = id == s.LocalCharacter, theirs = id == s.RemoteCharacter;
                _charOutlines[i].enabled = mine;
                _charTags[i].text = mine && theirs ? "VOUS · ADV" : mine ? "VOUS" : theirs ? "ADV" : string.Empty;
                _charTags[i].color = theirs && !mine ? new Color(1f, 0.55f, 0.45f) : Color.white;
            }

            NetMatchRules rules = s.Rules;
            _lobbyArena.text = ArenaName(rules.ArenaId);
            _lobbyRounds.text = rules.RoundsToWin.ToString();
            bool canEditRules = host && !s.LocalReady;
            _arenaPrev.interactable = _arenaNext.interactable = _roundsPrev.interactable = _roundsNext.interactable = canEditRules;
            _arenaPrev.gameObject.SetActive(host);
            _arenaNext.gameObject.SetActive(host);
            _roundsPrev.gameObject.SetActive(host);
            _roundsNext.gameObject.SetActive(host);
            _lobbyHint.text = host ? (s.LocalReady ? "Annulez « Prêt » pour changer les règles" : "Vous choisissez l'arène et les manches") : "Choisies par l'hôte";

            _lobbyStatus.text = s.RemoteReady ? "Adversaire : PRÊT !" : "Adversaire : en train de choisir…";
            _readyButton.interactable = !string.IsNullOrEmpty(s.LocalCharacter);
            NetUi.LabelOf(_readyButton).text = s.LocalReady ? "PRÊT !  (annuler)" : "PRÊT";
        }

        void OnCharacterClicked(string id)
        {
            NetSession s = _runner.Session;
            if (s == null || s.State != SessionState.Lobby) return;
            if (s.SelectCharacter(id)) PlayerPrefs.SetString(CharacterKey, id);
        }

        void OnReadyClicked()
        {
            NetSession s = _runner.Session;
            if (s == null) return;
            s.SetReady(!s.LocalReady);
        }

        void OnArenaStep(int step)
        {
            _arenaIndex = (_arenaIndex + step + ArenaTheme.Ids.Length) % ArenaTheme.Ids.Length;
            PushRules();
        }

        void OnRoundsStep(int step)
        {
            _roundsIndex = Mathf.Clamp(_roundsIndex + step, 0, RoundOptions.Length - 1);
            PushRules();
        }

        void PushRules()
        {
            HostSession host = _runner.Host;
            if (host == null) return;
            NetMatchRules rules = host.Rules;
            rules.ArenaId = ArenaTheme.Ids[_arenaIndex];
            rules.RoundsToWin = (byte)RoundOptions[_roundsIndex];
            host.SetRules(rules);
        }

        void SyncRuleIndices(NetMatchRules rules)
        {
            int a = System.Array.IndexOf(ArenaTheme.Ids, rules.ArenaId);
            _arenaIndex = a < 0 ? 0 : a;
            int r = System.Array.IndexOf(RoundOptions, (int)rules.RoundsToWin);
            _roundsIndex = r < 0 ? 1 : r;
        }

        void OnLeaveClicked()
        {
            _connecting = false;
            _runner.Shutdown();
            Show(View.Home);
        }

        // ---- Départ du match -------------------------------------------------------------------------------------

        /// <summary>Start reçu ou émis : configuration de la partie puis chargement de l'arène pendant le compte à rebours.</summary>
        void OnMatchStart()
        {
            if (_runner.Session == null || _loadingArena) return;
            ConfigureGameSession(_runner);

            _loadingArena = true;
            Show(View.Starting);
            UpdateStarting();
            // Chargement asynchrone : le NetRunner continue de tourner (pings, compte à rebours) pendant le chargement.
            SceneManager.LoadSceneAsync(GameSession.ArenaScene);
        }

        /// <summary>
        /// Remplit <see cref="GameSession"/> pour le match qui commence (persos, arène, manches, session). Partagé avec
        /// le mode de test réseau (<see cref="NetAutotest"/>).
        /// </summary>
        public static void ConfigureGameSession(NetRunner runner)
        {
            NetSession s = runner.Session;
            bool host = runner.IsHost;
            NetMatchRules rules = s.Rules;

            GameSession.ResetToQuick();
            GameSession.Mode = host ? GameMode.LocalPvpHost : GameMode.LocalPvpClient;
            // Sur les deux téléphones, P1 = combattant A = hôte, P2 = combattant B = client (slot local : NetSession.LocalSlot).
            GameSession.P1CharacterId = host ? s.LocalCharacter : s.RemoteCharacter;
            GameSession.P2CharacterId = host ? s.RemoteCharacter : s.LocalCharacter;
            GameSession.ArenaId = string.IsNullOrEmpty(rules.ArenaId) ? ArenaTheme.NoyauId : rules.ArenaId;
            GameSession.RoundsToWin = Mathf.Max(1, rules.RoundsToWin);
            GameSession.RoundSeconds = rules.RoundSeconds;
            GameSession.NetSession = s;
            GameSession.LocalPlayerName = s.LocalPlayerName;
            GameSession.LastOutcome = default;
            GameSession.IsConfigured = true;
        }

        void UpdateStarting()
        {
            float left = _runner.CountdownLeft;
            _countdown.text = left > 0f ? Mathf.CeilToInt(left).ToString() : "COMBAT !";
            _countdownSub.text = "Chargement de l'arène " + ArenaName(GameSession.ArenaId) + "…";
        }

        // ---- Erreurs ---------------------------------------------------------------------------------------------

        void OnDisconnected(DisconnectReason reason)
        {
            if (_loadingArena || reason == DisconnectReason.LocalLeft) return;
            _connecting = false;
            string text = NetRunner.Describe(reason, _runner.StateBeforeDisconnect);
            _runner.Shutdown();
            ShowMessage(text);
        }

        void OnMessageOk()
        {
            _runner.Shutdown();
            Show(View.Home);
        }

        // ---- Outils ----------------------------------------------------------------------------------------------

        static int Key(string a, string b, string c, string d)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + (a?.GetHashCode() ?? 0);
                h = h * 31 + (b?.GetHashCode() ?? 0);
                h = h * 31 + (c?.GetHashCode() ?? 0);
                h = h * 31 + (d?.GetHashCode() ?? 0);
                return h | 1; // jamais 0 (valeur « à rafraîchir »)
            }
        }

        static string DefaultCharacter()
        {
            string saved = ShonenClash.Core.Progression.LegacyIds.Upgrade(PlayerPrefs.GetString(CharacterKey, string.Empty));
            return Roster.TryGet(saved, out CharacterData c) && !c.IsBoss ? saved : Roster.Playable[0].Id;
        }

        static string CharacterName(string id) =>
            !string.IsNullOrEmpty(id) && Roster.TryGet(id, out CharacterData c) ? c.DisplayName : "…";

        static string ArenaName(string id) => ArenaTheme.ForId(id).DisplayName;
    }
}
