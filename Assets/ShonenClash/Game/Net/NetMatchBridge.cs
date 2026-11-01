using System.Collections.Generic;
using ShonenClash.Core;
using ShonenClash.Core.Net;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ShonenClash.Game.Net
{
    /// <summary>
    /// Pont entre la session réseau (<see cref="NetRunner"/>) et l'arène (<see cref="MatchManager"/>), créé par
    /// <see cref="GameBootstrap.OnMatchCreated"/> quand <see cref="GameSession.Mode"/> vaut LocalPvpHost ou LocalPvpClient.
    /// Sur les deux téléphones P1 = combattant A = hôte, P2 = B = client ; le joueur local est <see cref="NetSession.LocalSlot"/>.
    ///
    /// <para><b>Hôte</b> : P1 piloté par le tactile, <c>P2.Source = host.RemoteIntents</c>. Simulation gelée pendant le compte
    /// à rebours (session en Ready), libérée au passage en Fighting. Après chaque tick (<see cref="MatchManager.AfterTick"/>) :
    /// <see cref="NetStateBuilder.RecordTick"/> puis <see cref="HostSession.PublishState"/> (30 Hz). Fin du set →
    /// <see cref="HostSession.EndMatch"/>, et l'état continue d'être publié pendant l'écran de résultat.</para>
    ///
    /// <para><b>Client</b> : <c>SimulationEnabled = false</c>. À chaque pas réseau (<see cref="NetRunner.SessionTicked"/>),
    /// intention du <see cref="PlayerIntentSource"/> local → <see cref="ClientSession.SendIntent"/>. À chaque image
    /// (<see cref="MatchManager.BeforeVisualUpdate"/>) : état interpolé → <see cref="FighterController.ApplyExternalState"/>,
    /// projectiles (<c>ProjectileView.Report</c>), cinématique (<c>UltimateDirector.SetExternalState</c>), chrono et manches
    /// (<c>HudController.SetExternalScore</c>), événements de combat rejoués par <see cref="MatchManager.DispatchEvents"/>
    /// (VFX, sons, bannières). Caméra et contrôles tactiles côté B. Fin : <c>MatchEnd</c> → <see cref="MatchManager.FinishExternal"/>.</para>
    ///
    /// <para><b>Résultat</b> (écran propre au PvP, au-dessus du HUD) : « REVANCHE » → <see cref="NetSession.RequestRematch"/> ;
    /// quand les deux l'ont demandée la session revient au lobby, chacun se remet prêt automatiquement (persos et règles
    /// conservés) et au Start suivant l'arène est rechargée avec la MÊME session (sockets ouvertes). « MENU » →
    /// <see cref="NetRunner.Shutdown"/>. Le bouton pause du HUD devient « quitter » (pas de pause en réseau).
    /// Déconnexion (hors départ volontaire) → <c>LastOutcome.Disconnected</c>, bannière, retour au menu.</para>
    /// </summary>
    public sealed class NetMatchBridge : MonoBehaviour
    {
        /// <summary>Délai entre la fin du set et l'écran de résultat (comme le HUD solo).</summary>
        const float ResultDelay = 1.6f;
        /// <summary>Délai entre une déconnexion et le retour au menu.</summary>
        const float DisconnectMenuDelay = 3f;

        /// <summary>Vrai si la partie en cours est un PvP local configuré par l'écran réseau.</summary>
        public static bool IsNetworkMatch =>
            (GameSession.Mode == GameMode.LocalPvpHost || GameSession.Mode == GameMode.LocalPvpClient)
            && GameSession.NetSession is NetSession;

        /// <summary>Session réseau de la partie (null hors PvP local).</summary>
        public static NetSession Session => GameSession.NetSession as NetSession;

        /// <summary>Pont de l'arène en cours (null hors PvP local).</summary>
        public static NetMatchBridge Current { get; private set; }

        /// <summary>Levé à la création de chaque pont (une arène = un set), après sa mise en place.</summary>
        public static event System.Action<NetMatchBridge> Created;

        /// <summary>
        /// Remplace la source d'intentions du joueur local (null = tactile). Utilisé par le mode de test réseau
        /// (<see cref="NetAutotest"/>) pour faire jouer une IA à la place du joueur.
        /// </summary>
        public static System.Func<MatchManager, IIntentSource> LocalSourceFactory;

        public MatchManager Match => _match;
        public NetSession NetSession => _session;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            GameBootstrap.OnMatchCreated -= OnMatchCreated;
            GameBootstrap.OnMatchCreated += OnMatchCreated;
        }

        static void OnMatchCreated(MatchManager match)
        {
            if (match == null || (GameSession.Mode != GameMode.LocalPvpHost && GameSession.Mode != GameMode.LocalPvpClient)) return;
            NetRunner runner = NetRunner.Instance;
            if (runner == null || runner.Session == null || !ReferenceEquals(runner.Session, GameSession.NetSession))
            {
                Debug.LogWarning("[ShonenClash][Net] Arène en mode PvP sans session réseau : combat local.");
                return;
            }
            match.gameObject.AddComponent<NetMatchBridge>().Begin(match, runner);
        }

        MatchManager _match;
        NetRunner _runner;
        NetSession _session;
        HostSession _host;
        ClientSession _client;
        PlayerIntentSource _input;
        IIntentSource _local;
        NetStateBuilder _builder;
        CharacterData _dataA, _dataB;

        bool _simStarted;
        bool _reloading;
        bool _disconnected;
        bool _rematchRequested;
        float _resultDelay = -1f;
        float _menuDelay = -1f;

        readonly List<NetMatchEvent> _received = new List<NetMatchEvent>(32);
        readonly List<MatchEvent> _dispatch = new List<MatchEvent>(32);

        // Couche d'interface propre au PvP.
        RectTransform _overlay;
        Text _countdown, _status;
        GameObject _resultPanel, _quitPanel;
        Button _rematchButton;
        Text _rematchStatus;

        public bool IsHost => _host != null;
        public int LocalSlot => _session != null ? _session.LocalSlot : 0;

        // ---- Mise en place ---------------------------------------------------------------------------------------

        void Begin(MatchManager match, NetRunner runner)
        {
            Current = this;
            _match = match;
            _runner = runner;
            _session = runner.Session;
            _host = _session as HostSession;
            _client = _session as ClientSession;
            _dataA = match.P1.Data;
            _dataB = match.P2.Data;

            match.LocalSlot = _session.LocalSlot;
            match.ShowResultOnFinish = false;
            _input = match.P1.GetComponent<PlayerIntentSource>();
            if (_input == null) _input = match.P1.gameObject.AddComponent<PlayerIntentSource>();
            _local = _input;
            if (LocalSourceFactory != null)
            {
                IIntentSource custom = null;
                try { custom = LocalSourceFactory(match); }
                catch (System.Exception e) { Debug.LogException(e); }
                if (custom != null) _local = custom;
            }

            if (_host != null)
            {
                match.P1.Source = _local;
                match.P2.Source = _host.RemoteIntents;
                _builder = new NetStateBuilder();
                _simStarted = _host.State >= SessionState.Fighting && _host.State != SessionState.Disconnected;
                match.SimulationEnabled = _simStarted;
                match.AfterTick += OnHostAfterTick;
            }
            else
            {
                match.SimulationEnabled = false;
                match.P1.SetExternallyDriven(true);
                match.P2.SetExternallyDriven(true);
                if (match.CameraRig != null) match.CameraRig.SetTargets(match.P2.transform, match.P1.transform);
                if (match.Hud != null && match.Hud.Touch != null) match.Hud.Touch.SetFighter(match.P2);
                if (match.Ultimate != null) match.Ultimate.SetExternalState(false, -1, null, 0f, 0f);
                _client.MatchEventReceived += OnClientEvent;
                _runner.SessionTicked += OnClientNetTick;
                match.BeforeVisualUpdate += OnClientBeforeVisual;
            }

            match.Finished += OnMatchFinished;
            _runner.Disconnected += OnDisconnected;
            _runner.MatchStart += OnNextMatchStart;
            _runner.MatchEnded += OnSessionMatchEnded;
            _session.RematchRequested += OnRemoteRematch;

            if (match.Hud != null) match.Hud.SetLocalSlot(LocalSlot); // panneau du joueur local à gauche
            BuildOverlay();
            HijackPauseButton();
            Debug.Log($"[ShonenClash][Net] Arène réseau : {(IsHost ? "hôte" : "client")}, slot local {LocalSlot}, état {_session.State}");

            if (_session.State == SessionState.Disconnected) OnDisconnected(_session.DisconnectReason);
            Created?.Invoke(this);
        }

        /// <summary>Demande la revanche comme le bouton REVANCHE (mode de test réseau). Faux hors écran de fin.</summary>
        public bool RequestRematch()
        {
            if (_disconnected || _session == null || _session.State != SessionState.Finished) return false;
            OnRematchClicked();
            return true;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_runner != null)
            {
                _runner.Disconnected -= OnDisconnected;
                _runner.MatchStart -= OnNextMatchStart;
                _runner.MatchEnded -= OnSessionMatchEnded;
                _runner.SessionTicked -= OnClientNetTick;
            }
            if (_session != null) _session.RematchRequested -= OnRemoteRematch;
            if (_client != null) _client.MatchEventReceived -= OnClientEvent;
            if (_match != null)
            {
                _match.AfterTick -= OnHostAfterTick;
                _match.BeforeVisualUpdate -= OnClientBeforeVisual;
                _match.Finished -= OnMatchFinished;
            }
            if (_overlay != null) Destroy(_overlay.gameObject);
        }

        // ---- Boucle ----------------------------------------------------------------------------------------------

        void Update()
        {
            if (_session == null) return;
            float dt = Time.unscaledDeltaTime;

            if (_host != null && !_disconnected)
            {
                // Le combat commence pour de bon à la fin du compte à rebours commun.
                if (!_simStarted && (_host.State == SessionState.Fighting || _host.State == SessionState.Finished))
                {
                    _simStarted = true;
                    _match.SimulationEnabled = true;
                }
                // Pendant le compte à rebours, le client reçoit déjà les positions de départ.
                if (!_simStarted && _host.State == SessionState.Ready) _host.PublishState(_builder.Build(_match.Set));
            }

            // Compte à rebours synchronisé.
            float left = _runner.CountdownLeft;
            bool counting = !_disconnected && _session.State == SessionState.Ready && left > 0f;
            if (_countdown.gameObject.activeSelf != counting) _countdown.gameObject.SetActive(counting);
            if (counting) _countdown.text = Digit(Mathf.CeilToInt(left));

            // Revanche acceptée des deux côtés : la session est revenue au lobby, on se remet prêt.
            if (_rematchRequested && _session.State == SessionState.Lobby)
            {
                _rematchRequested = false;
                _session.SetReady(true);
                if (_rematchStatus != null) _rematchStatus.text = "La revanche commence…";
            }

            if (_resultDelay > 0f)
            {
                _resultDelay -= dt;
                if (_resultDelay <= 0f) ShowResultPanel();
            }
            if (_menuDelay > 0f)
            {
                _menuDelay -= dt;
                if (_menuDelay <= 0f) GoToMenu();
            }
        }

        // ---- Hôte ------------------------------------------------------------------------------------------------

        void OnHostAfterTick()
        {
            if (_host == null || _disconnected) return;
            _builder.RecordTick(_match.Set);
            _host.PublishState(_builder.Build(_match.Set));
        }

        // ---- Client ----------------------------------------------------------------------------------------------

        /// <summary>Un pas réseau (1/60 s) : intention locale du combattant B.</summary>
        void OnClientNetTick(float dt)
        {
            if (_client == null || _local == null) return;
            FighterView self, foe;
            if (_client.Interpolator.HasState)
            {
                NetMatchState s = _client.Interpolator.Sample();
                self = s.B.ToView(_dataB);
                foe = s.A.ToView(_dataA);
            }
            else
            {
                self = _match.P2.Model.View;
                foe = _match.P1.Model.View;
            }
            // Échantillonné à chaque pas même hors combat : les appuis faits pendant le compte à rebours ne partent pas en retard.
            FighterIntent intent = _local.Sample(self, foe, dt);
            if (_client.State == SessionState.Fighting && !_match.IsFinished) _client.SendIntent(intent);
        }

        void OnClientEvent(NetMatchEvent e) => _received.Add(e);

        /// <summary>Chaque image, avant le visuel : applique l'état interpolé et rejoue les événements reçus.</summary>
        void OnClientBeforeVisual()
        {
            if (_client == null || !_client.Interpolator.HasState) return;
            StateInterpolator interp = _client.Interpolator;
            NetMatchState s = interp.Sample();
            float lag = interp.Lag;

            Apply(_match.P1, s.A);
            Apply(_match.P2, s.B);

            if (_match.Projectiles != null)
            {
                _match.Projectiles.BeginFrame();
                for (int i = 0; i < s.ProjectileCount; i++)
                {
                    NetProjectileState p = s.Projectiles[i];
                    if (!p.Alive) continue;
                    _match.Projectiles.Report(p.Id, p.Owner, p.TechniqueId, interp.ProjectilePosition(p), p.Radius, p.IsUltimate);
                }
                _match.Projectiles.EndFrame();
            }

            if (_match.Ultimate != null)
                _match.Ultimate.SetExternalState(s.CinematicActive, s.CinematicOwner, s.CinematicTechniqueId,
                    Mathf.Max(0f, s.CinematicTime - lag), s.CinematicDuration);

            if (_match.Hud != null)
            {
                bool live = s.Phase == MatchPhase.Fighting || s.Phase == MatchPhase.SuddenDeath;
                _match.Hud.SetExternalScore(s.TimeLeft, s.ScoreA, s.ScoreB, live, s.IsSuddenDeath);
            }

            if (_received.Count > 0) DispatchReceived(s);
        }

        static void Apply(FighterController f, in NetFighterState st)
        {
            if (f == null) return;
            f.ApplyExternalState(st.Position, st.Facing, st.State, st.Phase, st.Hp, st.Energy, st.Ultimate, st.Combo,
                st.ComboIndex, st.StateTime, st.ActiveTechniqueId,
                st.AuraActive, st.AuraTimeLeft, st.IsReleased, st.ReleasedTimeLeft, st.HasFinalForm);
        }

        void DispatchReceived(in NetMatchState latest)
        {
            _dispatch.Clear();
            for (int i = 0; i < _received.Count; i++)
            {
                NetMatchEvent e = _received[i];
                switch (e.Type)
                {
                    case MatchEventType.SetFinished:
                        break; // fin annoncée par MatchEnd (fiable) : FinishExternal
                    case MatchEventType.RoundFinished:
                        // Le routeur lirait K.O. / temps écoulé sur le modèle local, qui n'est pas simulé ici.
                        Flush();
                        ShowRoundFinished(e.Fighter, _client.LatestState.RoundByKo);
                        break;
                    default:
                        _dispatch.Add(e.ToMatchEvent());
                        break;
                }
            }
            Flush();
            _received.Clear();
        }

        void Flush()
        {
            if (_dispatch.Count == 0) return;
            _match.DispatchEvents(_dispatch);
            _dispatch.Clear();
        }

        void ShowRoundFinished(int winner, bool ko)
        {
            if (_match.Hud != null) _match.Hud.ShowBanner(winner < 0 ? "ÉGALITÉ" : ko ? "K.O. !" : "TEMPS ÉCOULÉ", 2f);
            FighterController w = _match.Get(winner);
            if (w != null) w.SetVictoryPose(true);
            if (!ko) AudioDirector.Sfx(SfxId.Ko, 0.7f, 0f);
        }

        /// <summary>MatchEnd reçu : le client clôt le set avec le résultat de l'hôte (du point de vue de P1 = A).</summary>
        void OnSessionMatchEnded(MatchEndMessage result)
        {
            if (_client == null || _match.IsFinished) return;
            NetMatchState s = _client.LatestState;
            var o = new MatchOutcomeSummary
            {
                Valid = true,
                P1Won = result.Winner == 0,
                Draw = result.Winner < 0,
                P1Rounds = result.ScoreHost,
                P2Rounds = result.ScoreClient,
                P1HpRatioEnd = s.A.MaxHp > 0f ? Mathf.Clamp01(s.A.Hp / s.A.MaxHp) : 0f,
            };
            _match.FinishExternal(o);
        }

        // ---- Fin, revanche, menu ---------------------------------------------------------------------------------

        void OnMatchFinished(MatchOutcomeSummary outcome)
        {
            if (_host != null && !_disconnected) _host.EndMatch(_match.Set.SetWinner, _match.Set.WinsA, _match.Set.WinsB);
            if (_input != null) _input.InputEnabled = false;
            _resultDelay = ResultDelay;
        }

        void OnRemoteRematch()
        {
            if (_rematchStatus == null) return;
            _rematchStatus.text = _session.LocalRematch ? "La revanche commence…" : "L'adversaire veut une revanche !";
        }

        void OnRematchClicked()
        {
            if (_disconnected || _session == null) return;
            if (_session.RequestRematch())
            {
                _rematchRequested = true;
                if (_rematchButton != null) _rematchButton.interactable = false;
                if (_rematchStatus != null)
                    _rematchStatus.text = _session.RemoteRematch || _session.State == SessionState.Lobby
                        ? "La revanche commence…" : "En attente de l'adversaire…";
                Debug.Log("[ShonenClash][Net] revanche demandée");
            }
        }

        /// <summary>Start de la revanche : on recharge l'arène avec la même session (GameSession inchangée).</summary>
        void OnNextMatchStart()
        {
            if (_reloading || _disconnected) return;
            _reloading = true;
            GameSession.LastOutcome = default;
            GameSession.IsConfigured = true;
            Time.timeScale = 1f;
            Debug.Log("[ShonenClash][Net] Revanche : rechargement de l'arène");
            SceneManager.LoadSceneAsync(GameSession.ArenaScene);
        }

        void OnDisconnected(DisconnectReason reason)
        {
            if (_disconnected || reason == DisconnectReason.LocalLeft) return;
            _disconnected = true;
            string text = NetRunner.Describe(reason, _runner.StateBeforeDisconnect);

            if (_resultPanel != null || _match.IsFinished)
            {
                // Écran de résultat : on reste dessus, sans revanche possible.
                if (_rematchButton != null) _rematchButton.interactable = false;
                if (_rematchStatus != null) _rematchStatus.text = text;
                return;
            }

            MatchOutcomeSummary o = _host != null ? _match.BuildOutcome() : new MatchOutcomeSummary();
            o.Valid = true;
            o.Disconnected = true;
            GameSession.LastOutcome = o;
            _match.SimulationEnabled = false;
            if (_input != null) _input.InputEnabled = false;
            if (_match.Hud != null) _match.Hud.ShowBanner(reason == DisconnectReason.RemoteLeft ? "ADVERSAIRE PARTI" : "CONNEXION PERDUE", DisconnectMenuDelay);
            _status.text = text + "\nRetour au menu…";
            _status.gameObject.SetActive(true);
            _menuDelay = DisconnectMenuDelay;
        }

        void GoToMenu()
        {
            _menuDelay = -1f;
            // Shutdown ne touche pas à LastOutcome ; GoToMenu ne le remplace que si le set est terminé.
            _runner.Shutdown();
            _match.GoToMenu();
        }

        void Quit()
        {
            if (!_disconnected && !_match.IsFinished) GameSession.LastOutcome = default;
            _disconnected = true; // départ volontaire : plus de bannière de déconnexion
            GoToMenu();
        }

        // ---- Interface -------------------------------------------------------------------------------------------

        void BuildOverlay()
        {
            var go = new GameObject("NetOverlay", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20; // au-dessus du HUD (10)
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = MenuShell.ReferenceResolution;
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            _overlay = (RectTransform)go.transform;

            // Repères « VOUS » / « ADV » sous les barres de vie (A à gauche, B à droite dans le HUD).
            string nameA = IsHost ? _session.LocalPlayerName : _session.RemotePlayerName;
            string nameB = IsHost ? _session.RemotePlayerName : _session.LocalPlayerName;
            Text tagA = NetUi.Text(_overlay, "TagA", (LocalSlot == 0 ? "VOUS · " : "ADV · ") + nameA, 28, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(44f, -212f), new Vector2(700f, 40f));
            Text tagB = NetUi.Text(_overlay, "TagB", (LocalSlot == 1 ? "VOUS · " : "ADV · ") + nameB, 28, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(-44f, -212f), new Vector2(700f, 40f));
            Color you = new Color(1f, 0.85f, 0.3f), them = new Color(1f, 1f, 1f, 0.7f);
            tagA.color = LocalSlot == 0 ? you : them;
            tagB.color = LocalSlot == 1 ? you : them;

            _countdown = NetUi.Text(_overlay, "Countdown", "3", 220, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(600f, 300f));
            _countdown.fontStyle = FontStyle.Bold;
            _countdown.gameObject.SetActive(false);

            _status = NetUi.Text(_overlay, "Status", "", 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(1500f, 140f));
            _status.gameObject.SetActive(false);
        }

        /// <summary>Le bouton pause du HUD gèlerait le temps : en réseau il propose de quitter le combat.</summary>
        void HijackPauseButton()
        {
            if (_match.Hud == null) return;
            Transform t = _match.Hud.transform.Find("Top/Pause");
            Button pause = t != null ? t.GetComponent<Button>() : null;
            if (pause == null) return;
            pause.onClick.RemoveAllListeners();
            pause.onClick.AddListener(() => AudioDirector.Sfx(SfxId.UiTap, 0.8f, 0f));
            pause.onClick.AddListener(ShowQuitPanel);
        }

        void ShowQuitPanel()
        {
            if (_quitPanel == null)
            {
                Image dim = NetUi.Image(_overlay, "Quit", new Color(0f, 0f, 0f, 0.65f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                NetUi.Fill(dim.rectTransform);
                dim.raycastTarget = true;
                _quitPanel = dim.gameObject;
                NetUi.Text(dim.transform, "Title", "Quitter le combat ?", 80, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 180f), new Vector2(1400f, 120f))
                    .fontStyle = FontStyle.Bold;
                NetUi.Text(dim.transform, "Sub", "Le combat continue pendant ce temps (pas de pause en réseau).", 34, TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(1400f, 60f)).color = NetUi.Muted;
                NetUi.Button(dim.transform, "Yes", "QUITTER", 44, new Vector2(0.5f, 0.5f), new Vector2(-280f, -100f), new Vector2(460f, 120f), NetUi.Neutral, Quit);
                NetUi.Button(dim.transform, "No", "CONTINUER", 44, new Vector2(0.5f, 0.5f), new Vector2(280f, -100f), new Vector2(460f, 120f), NetUi.Accent,
                    () => _quitPanel.SetActive(false));
            }
            _quitPanel.transform.SetAsLastSibling();
            _quitPanel.SetActive(true);
        }

        void ShowResultPanel()
        {
            if (_resultPanel != null) { _resultPanel.SetActive(true); return; }
            if (_quitPanel != null) _quitPanel.SetActive(false);
            if (_match.Hud != null)
            {
                _match.Hud.SetCinematicMode(false);
                _match.Hud.SetControlsVisible(false);
            }

            MatchOutcomeSummary o = _match.Outcome;
            int winner = MatchManager.WinnerOf(o);
            string title = winner < 0 ? "ÉGALITÉ" : winner == LocalSlot ? "VICTOIRE !" : "DÉFAITE";
            Color titleColor = winner < 0 ? Color.white : winner == LocalSlot ? new Color(1f, 0.85f, 0.25f) : new Color(0.75f, 0.8f, 0.95f);
            string nameA = IsHost ? _session.LocalPlayerName : _session.RemotePlayerName;
            string nameB = IsHost ? _session.RemotePlayerName : _session.LocalPlayerName;

            Image dim = NetUi.Image(_overlay, "Result", new Color(0f, 0f, 0f, 0.62f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            NetUi.Fill(dim.rectTransform);
            dim.raycastTarget = true;
            _resultPanel = dim.gameObject;
            Transform p = dim.transform;
            Vector2 c = new Vector2(0.5f, 0.5f);
            Text t = NetUi.Text(p, "Title", title, 130, TextAnchor.MiddleCenter, c, new Vector2(0f, 290f), new Vector2(1600f, 170f));
            t.fontStyle = FontStyle.Bold;
            t.color = titleColor;
            FighterController w = _match.Get(winner);
            string sub = winner < 0 ? "Aucun vainqueur" : (winner == 0 ? nameA : nameB) + " (" + (w != null ? w.DisplayName : "?") + ") remporte le combat";
            NetUi.Text(p, "Winner", sub, 46, TextAnchor.MiddleCenter, c, new Vector2(0f, 180f), new Vector2(1600f, 60f));
            NetUi.Text(p, "Rounds", nameA + "   " + o.P1Rounds + "  -  " + o.P2Rounds + "   " + nameB, 54, TextAnchor.MiddleCenter,
                c, new Vector2(0f, 90f), new Vector2(1600f, 70f)).color = new Color(1f, 0.95f, 0.85f);
            _rematchStatus = NetUi.Text(p, "RematchStatus", _disconnected ? NetRunner.Describe(_runner.LastDisconnectReason, _runner.StateBeforeDisconnect)
                    : _session.RemoteRematch ? "L'adversaire veut une revanche !" : string.Empty,
                38, TextAnchor.MiddleCenter, c, new Vector2(0f, -10f), new Vector2(1600f, 60f));
            _rematchButton = NetUi.Button(p, "Rematch", "REVANCHE", 46, c, new Vector2(-300f, -200f), new Vector2(480f, 130f), NetUi.Accent, OnRematchClicked);
            _rematchButton.interactable = !_disconnected;
            NetUi.Button(p, "Menu", "MENU", 46, c, new Vector2(300f, -200f), new Vector2(480f, 130f), NetUi.Neutral, Quit);
        }

        static readonly string[] Digits = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        static string Digit(int n) => n >= 0 && n < Digits.Length ? Digits[n] : n.ToString();
    }
}
