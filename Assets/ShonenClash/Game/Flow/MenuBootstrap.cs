using System;
using System.Collections.Generic;
using ShonenClash.Core.Progression;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Seul composant de la scène Menu. Les modes outillés (autotest, aperçu) sautent directement à l'arène ;
    /// sinon il construit par code la coquille du menu : Canvas, fond animé, conteneur de panneaux, pile de
    /// navigation, bouton Retour commun, puis les écrans Accueil, Sélection et Options. Il charge aussi le profil
    /// du joueur (<see cref="Profile"/>) et applique les options (<see cref="ApplyOptions"/>).
    /// Les écrans des autres modules (histoire, PvP local) s'enregistrent avec <see cref="MenuShell.RegisterPanel"/>.
    /// </summary>
    public sealed class MenuBootstrap : MonoBehaviour
    {
        public Material BaseMaterial;   // inutilisé par le menu (UI sans matériau) ; gardé car sérialisé dans la scène

        // ------------------------------------------------------------------ profil et options

        static PlayerPrefsSaveStore _store;
        static ProfileRepository _repository;
        static PlayerProfile _profile;
        static bool _dirty;

        /// <summary>Stockage clé/valeur (PlayerPrefs) partagé par le profil et <see cref="MenuPrefs"/>.</summary>
        public static ISaveStore Store { get { EnsureRepository(); return _store; } }
        public static ProfileRepository Repository { get { EnsureRepository(); return _repository; } }

        /// <summary>Profil du joueur, chargé au démarrage du menu (jamais null). Appeler <see cref="SaveProfile"/> après une modification.</summary>
        public static PlayerProfile Profile
        {
            get { if (_profile == null) Reload(); return _profile; }
            private set { _profile = value; }
        }

        static void EnsureRepository()
        {
            if (_store != null && _repository != null) return;
            _store = new PlayerPrefsSaveStore();
            _repository = new ProfileRepository(_store);
        }

        /// <summary>Relit le profil depuis la sauvegarde (reprise sur profil corrompu : voir ProfileRepository).</summary>
        public static void Reload()
        {
            EnsureRepository();
            ProfileLoadResult r = _repository.Load();
            _profile = r.Profile;
            _dirty = false;
            if (r.Status == ProfileLoadStatus.RecoveredFromCorruption) Debug.LogWarning("[ShonenClash] Sauvegarde illisible, copie dans " + r.BackupKey);
        }

        /// <summary>Écrit le profil sur le disque.</summary>
        public static void SaveProfile()
        {
            if (_profile == null) return;
            EnsureRepository();
            _repository.Save(_profile);
            _dirty = false;
        }

        /// <summary>Signale une modification du profil non sauvegardée (écrite à la sortie du panneau ou en quittant).</summary>
        public static void MarkProfileDirty() { _dirty = true; }

        /// <summary>Remplace le profil par un profil neuf (écrit sur le disque) et réapplique les options.</summary>
        public static void ResetProfile()
        {
            EnsureRepository();
            _profile = _repository.Reset();
            _dirty = false;
            ApplyOptions();
        }

        /// <summary>Copie <c>Profile.Options</c> vers les sources de vérité d'exécution (GameSession, AudioDirector).</summary>
        public static void ApplyOptions()
        {
            PlayerOptions o = Profile.Options;
            GameSession.ButtonScale = o.ButtonScale;
            GameSession.ButtonsOnLeft = o.ButtonsOnLeft;
            GameSession.Vibration = o.VibrationEnabled;
            AudioDirector.SfxVolume = o.SfxVolume;
            MusicDirector.Volume = o.MusicVolume;
            MusicDirector.Enabled = o.MusicVolume > 0.001f;
            // Relais vers l'arène (le HUD et les vibrations lisent ces réglages statiques).
            HudController.ButtonScale = o.ButtonScale;
            HudController.ButtonsOnLeft = o.ButtonsOnLeft;
            HudController.ShowFps = GameSession.ShowFps;
            ShonenClash.Game.Combat.Haptics.Enabled = o.VibrationEnabled;
        }

        // ------------------------------------------------------------------ coquille

        sealed class PanelEntry
        {
            public RectTransform Slot;
            public GameObject Root;
            public bool Placeholder;
        }

        /// <summary>Racine plein écran réservée aux fenêtres modales et messages (au-dessus de tout).</summary>
        public static RectTransform OverlayRoot { get; private set; }
        /// <summary>Panneau actuellement affiché (null avant le premier affichage).</summary>
        public static string CurrentPanel { get; private set; }

        readonly Dictionary<string, PanelEntry> _panels = new Dictionary<string, PanelEntry>();
        static readonly Dictionary<string, Action> OnShownHooks = new Dictionary<string, Action>();
        readonly List<string> _stack = new List<string>();
        RectTransform _safeArea, _panelHost;
        UiButton _backButton;
        bool _backAllowed = true;
        MenuBackground _background;
        Camera _camera;

        static MenuBootstrap _instance;

        /// <summary>Affiche ou masque le bouton Retour commun (coin haut gauche, 280×96) pour le panneau courant.</summary>
        public static void SetBackButtonVisible(bool visible)
        {
            if (_instance == null) return;
            _instance._backAllowed = visible;
            _instance.UpdateBackButton();
        }

        /// <summary>Un module demande à être prévenu à chaque affichage de son écran (après la construction).</summary>
        public static void SetOnShown(string panelId, Action onShown) { OnShownHooks[panelId] = onShown; }

        /// <summary>Change la couleur d'accent du fond (halo, bandes fines).</summary>
        public static void SetBackgroundAccent(Color c) { if (_instance != null && _instance._background != null) _instance._background.SetAccent(c); }

        void Awake()
        {
            if (HasArg("-shonen-autotest") || HasArg("-shonen-preview") || SoakSession.Requested)
            {
                SceneManager.LoadScene(GameSession.ArenaScene);
                return;
            }
            Time.timeScale = 1f;
            _instance = this;
            // L'histoire sauvegarde sur le même stockage que le menu (PlayerPrefs).
            ShonenClash.Game.Story.StoryRunner.SaveStoreFactory = () => new ShonenClash.Game.Save.PlayerPrefsSaveStore();
            UiModal.Reset();
            Reload();
            MenuPrefs.EnsureLoaded();
            ApplyOptions();
            AudioDirector.Warmup();
            MusicDirector.Play(MusicThemes.Menu, 0.5f);
            BuildMenu();
            LoadingOverlay.Hide();   // si un autre module a affiché l'écran de chargement avant de revenir ici
        }

        void OnDestroy()
        {
            if (_dirty) SaveProfile();
            if (_instance == this) _instance = null;
            CurrentPanel = null; // sinon, au rechargement de la scène Menu, ShowPanel(même écran) ne reconstruit rien (écran vide)
            if (MenuShell.ShowPanelHandler == (Action<string>)ShowPanelInternal) MenuShell.ShowPanelHandler = null;
            if (MenuShell.BackHandler == (Action)GoBack) MenuShell.BackHandler = null;
        }

        void OnApplicationPause(bool paused) { if (paused && _dirty) SaveProfile(); }

        void BuildMenu()
        {
            EnsureCamera();
            EnsureEventSystem();

            var canvasGo = new GameObject("MenuCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = MenuShell.ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var canvasRt = (RectTransform)canvasGo.transform;

            _background = MenuBackground.Create(canvasRt);

            // Zone sûre (encoche, coins arrondis) : tout le contenu des écrans vit dedans.
            _safeArea = UiKit.Stretch(canvasRt, "SafeArea");
            ApplySafeArea(_safeArea);
            _panelHost = UiKit.Stretch(_safeArea, "Panels");

            // Bouton Retour commun, au-dessus des panneaux.
            _backButton = UiKit.Button(_safeArea, "Back", "< RETOUR", UiKit.Neutral, MenuShell.Back, 34, SfxId.UiBack);
            RectTransform br = _backButton.Rect;
            br.anchorMin = new Vector2(0f, 1f); br.anchorMax = new Vector2(0f, 1f); br.pivot = new Vector2(0f, 1f);
            br.anchoredPosition = new Vector2(24f, -20f); br.sizeDelta = new Vector2(280f, UiKit.MinTouch);

            // Couche des fenêtres modales et messages.
            OverlayRoot = UiKit.Stretch(canvasRt, "Overlay");

            // Écrans propres au menu, enregistrés comme ceux des autres modules.
            MenuShell.RegisterPanel(MenuShell.Home, HomePanel.Build);
            MenuShell.RegisterPanel(MenuShell.Select, SelectPanel.Build);
            MenuShell.RegisterPanel(MenuShell.Options, OptionsPanel.Build);
            OnShownHooks[MenuShell.Home] = HomePanel.Refresh;
            OnShownHooks[MenuShell.Select] = SelectPanel.OnShown;
            OnShownHooks[MenuShell.Options] = OptionsPanel.OnShown;

            MenuShell.ShowPanelHandler = ShowPanelInternal;
            MenuShell.BackHandler = GoBack;

            OpenInitialPanel();
        }

        void OpenInitialPanel()
        {
            MatchOutcomeSummary outcome = GameSession.LastOutcome;
            if (outcome.Valid)
            {
                // Histoire et PvP local gèrent leur propre retour (et lisent LastOutcome eux-mêmes).
                if (GameSession.Mode == GameMode.Story) { ShowPanelInternal(MenuShell.Story); return; }
                if (GameSession.Mode == GameMode.LocalPvpHost || GameSession.Mode == GameMode.LocalPvpClient) { ShowPanelInternal(MenuShell.LocalPvp); return; }
            }
            ShowPanelInternal(MenuShell.Home);
            if (outcome.Valid)
            {
                GameSession.LastOutcome = default;   // consommé : ne s'affiche qu'une fois
                LastFightPanel.Show(OverlayRoot, outcome);
            }
        }

        // ------------------------------------------------------------------ navigation

        void ShowPanelInternal(string id)
        {
            if (string.IsNullOrEmpty(id)) id = MenuShell.Home;
            if (id == CurrentPanel) return;

            if (id == MenuShell.Home) _stack.Clear();
            else
            {
                int seen = _stack.IndexOf(id);
                if (seen >= 0) _stack.RemoveRange(seen, _stack.Count - seen);   // retour vers un écran déjà visité
                else if (CurrentPanel != null) _stack.Add(CurrentPanel);
            }
            Display(id);
        }

        void GoBack()
        {
            if (UiModal.HasOpen) { UiModal.CloseTop(); return; }
            if (_stack.Count > 0)
            {
                string previous = _stack[_stack.Count - 1];
                _stack.RemoveAt(_stack.Count - 1);
                Display(previous);
            }
            else if (CurrentPanel != MenuShell.Home) Display(MenuShell.Home);
        }

        void Display(string id)
        {
            foreach (var kv in _panels) if (kv.Value.Slot != null) kv.Value.Slot.gameObject.SetActive(false);

            PanelEntry entry;
            bool hasBuilder = MenuShell.TryGetBuilder(id, out var builder);
            if (_panels.TryGetValue(id, out entry) && entry.Placeholder && hasBuilder)
            {
                // L'écran s'est enregistré après un premier affichage « Bientôt » : on le construit pour de bon.
                if (entry.Slot != null) Destroy(entry.Slot.gameObject);
                _panels.Remove(id);
                entry = null;
            }
            if (entry == null || entry.Slot == null)
            {
                entry = BuildPanel(id, hasBuilder ? builder : null);
                _panels[id] = entry;
            }

            string previous = CurrentPanel;
            CurrentPanel = id;
            _backAllowed = true;
            entry.Slot.gameObject.SetActive(true);
            if (entry.Root != null) entry.Root.SetActive(true);
            if (OnShownHooks.TryGetValue(id, out var shown)) shown();
            UpdateBackButton();
            if (previous == MenuShell.Options && id != MenuShell.Options && _dirty) SaveProfile();
        }

        PanelEntry BuildPanel(string id, Func<RectTransform, GameObject> builder)
        {
            var entry = new PanelEntry { Slot = UiKit.Stretch(_panelHost, "Panel_" + id) };
            if (builder != null)
            {
                try { entry.Root = builder(entry.Slot); }
                catch (Exception e)
                {
                    Debug.LogError("[ShonenClash] Construction de l'écran « " + id + " » impossible : " + e);
                    for (int i = entry.Slot.childCount - 1; i >= 0; i--) Destroy(entry.Slot.GetChild(i).gameObject);
                    entry.Root = null;
                    builder = null;
                }
            }
            if (builder == null)
            {
                entry.Placeholder = true;
                entry.Root = BuildComingSoon(entry.Slot, id);
            }
            return entry;
        }

        void UpdateBackButton()
        {
            if (_backButton == null) return;
            bool show = _backAllowed && CurrentPanel != MenuShell.Home;
            if (_backButton.gameObject.activeSelf != show) _backButton.gameObject.SetActive(show);
            _backButton.transform.SetAsLastSibling();
        }

        static string TitleFor(string id)
        {
            switch (id)
            {
                case MenuShell.Story: return "HISTOIRE";
                case MenuShell.LocalPvp: return "PVP LOCAL";
                case MenuShell.Select: return "SÉLECTION";
                case MenuShell.Options: return "OPTIONS";
                default: return id.Replace('_', ' ').ToUpperInvariant();
            }
        }

        static GameObject BuildComingSoon(RectTransform slot, string id)
        {
            RectTransform root = UiKit.Stretch(slot, "ComingSoon");
            Text t = UiKit.Title(root, "Title", TitleFor(id), 120, UiKit.TextMain, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = new Vector2(0.1f, 0.5f); t.rectTransform.anchorMax = new Vector2(0.9f, 0.8f);
            t.rectTransform.offsetMin = Vector2.zero; t.rectTransform.offsetMax = Vector2.zero;
            Text s = UiKit.Title(root, "Soon", "BIENTÔT", 80, UiKit.Gold, TextAnchor.MiddleCenter);
            s.rectTransform.anchorMin = new Vector2(0.1f, 0.3f); s.rectTransform.anchorMax = new Vector2(0.9f, 0.5f);
            s.rectTransform.offsetMin = Vector2.zero; s.rectTransform.offsetMax = Vector2.zero;
            return root.gameObject;
        }

        // ------------------------------------------------------------------ entrées

        void Update()
        {
            // Bouton Retour Android = touche Escape de l'Input System.
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (UiModal.HasOpen || CurrentPanel != MenuShell.Home)
                {
                    AudioDirector.Sfx(SfxId.UiBack, 0.9f, 0f);
                    GoBack();
                }
            }
        }

        // ------------------------------------------------------------------ utilitaires de construction

        void EnsureCamera()
        {
            if (Camera.main != null || FindFirstObjectByType<Camera>() != null) return;
            var go = new GameObject("MenuCamera");
            go.transform.SetParent(transform, false);
            _camera = go.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = UiKit.Ink;
            _camera.cullingMask = 0;
            _camera.depth = -10f;
            if (FindFirstObjectByType<AudioListener>() == null) go.AddComponent<AudioListener>();
        }

        static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            var module = es.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        static void ApplySafeArea(RectTransform rt)
        {
            Rect sa = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            rt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        static bool HasArg(string name)
        {
            foreach (string a in Environment.GetCommandLineArgs()) if (a == name) return true;
            return false;
        }
    }
}
