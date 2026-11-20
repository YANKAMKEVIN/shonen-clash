using System;
using ShonenClash.Core;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ShonenClash.Game.Modes
{
    /// <summary>
    /// Pont entre un mode (Arcade, Survie, Entraînement) et l'arène. <see cref="GameBootstrap.OnMatchCreated"/> ajoute le pont
    /// du mode quand <c>GameSession.Mode</c> correspond (avant le premier tick). Base commune :
    /// <list type="bullet">
    /// <item>pas d'écran de résultat du HUD (<c>ShowResultOnFinish = false</c>) : les écrans du mode s'affichent dans une
    /// superposition propre (Canvas d'ordre 30, référence 1920 × 1080) ;</item>
    /// <item>PV de départ de P1 (<see cref="GameSession.P1StartHpRatio"/>), réappliqués si une égalité relance une manche ;</item>
    /// <item>bouton pause du HUD détourné : REPRENDRE / COMMANDES (aide-mémoire du HUD) / QUITTER (avec confirmation
    /// propre au mode) ; la touche Retour (Échap) ouvre ou ferme la pause.</item>
    /// </list>
    /// </summary>
    public abstract class ModeBridge : MonoBehaviour
    {
        protected const int OverlaySortingOrder = 30;
        /// <summary>Délai entre la fin du combat (K.O., pose de victoire) et l'écran du mode.</summary>
        protected const float ScreenDelay = 2.2f;

        protected MatchManager Match;
        protected RectTransform Overlay;
        GameObject _pausePanel, _commandsPanel;
        float _screenTimer = -1f;
        Action _pendingScreen;
        bool _screenOpen;

        /// <summary>Pont du match en cours (null hors modes).</summary>
        public static ModeBridge Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            Current = null;
            GameBootstrap.OnMatchCreated -= OnMatchCreated;
            GameBootstrap.OnMatchCreated += OnMatchCreated;
        }

        static void OnMatchCreated(MatchManager match)
        {
            if (match == null || !GameSession.IsConfigured) return;
            ModeBridge bridge;
            switch (GameSession.Mode)
            {
                case GameMode.Arcade:
                    if (ModeSession.Arcade == null) return;
                    bridge = match.gameObject.AddComponent<ArcadeBridge>();
                    break;
                case GameMode.Survival:
                    if (ModeSession.Survival == null) return;
                    bridge = match.gameObject.AddComponent<SurvivalBridge>();
                    break;
                case GameMode.Training:
                    bridge = match.gameObject.AddComponent<TrainingBridge>();
                    break;
                default:
                    return;
            }
            bridge.Init(match);
        }

        void Init(MatchManager match)
        {
            Current = this;
            Match = match;
            match.ShowResultOnFinish = false;
            BuildOverlay();
            HijackPauseButton();
            match.Finished += OnFinishedInternal;
            match.EventRaised += OnEventInternal;
            OnInit();
            Debug.Log($"[Modes] Pont {GetType().Name} actif : {GameSession.P1CharacterId} contre {GameSession.P2CharacterId}, " +
                      $"arène {GameSession.ArenaId}, IA {GameSession.AiLevel}, PV de départ {GameSession.P1StartHpRatio:P0}");
        }

        protected virtual void OnDestroy()
        {
            if (Current == this) Current = null;
            if (Match == null) return;
            Match.Finished -= OnFinishedInternal;
            Match.EventRaised -= OnEventInternal;
        }

        // ------------------------------------------------------------------ à fournir par chaque mode

        protected abstract void OnInit();
        /// <summary>Fin du combat (une fois) : enregistrer le résultat puis appeler <see cref="ShowAfterDelay"/>.</summary>
        protected abstract void OnFinished(MatchOutcomeSummary outcome);
        /// <summary>Titre de la confirmation de sortie depuis la pause (« QUITTER LA TOURNÉE ? »…).</summary>
        protected abstract string QuitTitle { get; }
        protected abstract string QuitBody { get; }
        /// <summary>Sortie confirmée depuis la pause.</summary>
        protected abstract void OnQuitConfirmed();
        protected virtual void OnEvent(in MatchEvent e) { }

        // ------------------------------------------------------------------ PV de départ

        /// <summary>Applique <see cref="GameSession.P1StartHpRatio"/> à P1 (Arcade et Survie).</summary>
        protected void ApplyStartHp()
        {
            FighterModel hero = Match.P1 != null ? Match.P1.Model : null;
            if (hero == null) return;
            float ratio = Mathf.Clamp(GameSession.P1StartHpRatio, 0.05f, 1f);
            if (ratio < 0.999f) hero.SetHp(hero.Stats.MaxHp * ratio);
        }

        void OnEventInternal(MatchEvent e)
        {
            // Égalité : le set relance une manche à PV pleins ; les PV conservés de la série restent la règle.
            if (e.Type == MatchEventType.RoundStarted && GameSession.Mode != GameMode.Training) ApplyStartHp();
            OnEvent(e);
        }

        void OnFinishedInternal(MatchOutcomeSummary outcome)
        {
            if (_pausePanel != null) _pausePanel.SetActive(false);
            if (Match.Hud != null) Match.Hud.SetControlsVisible(false);
            try { OnFinished(outcome); }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                ShowAfterDelay(() => ShowScreen("ERREUR", UiKit.Danger, "Le mode n'a pas pu continuer.", new UiModalButton("MENU", UiKit.Neutral, ModeSession.ReturnToMenu)));
            }
        }

        // ------------------------------------------------------------------ superposition

        void BuildOverlay()
        {
            var go = new GameObject("ModeOverlay");
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = OverlaySortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = MenuShell.ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            RectTransform root = (RectTransform)go.transform;

            // Zone sûre (encoche) : tout le contenu interactif du mode y vit.
            Overlay = UiKit.Stretch(root, "SafeArea");
            Rect sa = Screen.safeArea;
            if (Screen.width > 0 && Screen.height > 0 && sa.width > 0f && sa.height > 0f)
            {
                Overlay.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
                Overlay.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
                Overlay.offsetMin = Vector2.zero; Overlay.offsetMax = Vector2.zero;
            }
        }

        /// <summary>Bandeau d'information sous le bouton pause (série, combat, score).</summary>
        protected Text AddInfoBanner(string text)
        {
            Image bg = UiKit.Panel9(Overlay, "Info", new Color(0.04f, 0.05f, 0.12f, 0.78f), true, UiKit.Gold);
            RectTransform rt = bg.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 1f); rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -216f); rt.sizeDelta = new Vector2(860f, 64f);
            return UiKit.Label(rt, "Text", text, 30, TextAnchor.MiddleCenter, UiKit.TextMain, FontStyle.BoldAndItalic);
        }

        /// <summary>Écran plein (titre, texte, boutons) au-dessus de l'arène. Un bouton ferme l'écran puis agit.</summary>
        protected void ShowScreen(string title, Color color, string body, params UiModalButton[] buttons)
        {
            _screenOpen = true;
            if (Match.Hud != null) Match.Hud.SetControlsVisible(false);
            UiModal.Show(Overlay, title, body, color, buttons);
        }

        /// <summary>Affiche un écran après <see cref="ScreenDelay"/> (temps réel).</summary>
        protected void ShowAfterDelay(Action show, float delay = ScreenDelay)
        {
            _pendingScreen = show;
            _screenTimer = Mathf.Max(0.01f, delay);
        }

        // ------------------------------------------------------------------ pause

        void HijackPauseButton()
        {
            if (Match.Hud == null) return;
            Transform t = Match.Hud.transform.Find("Top/Pause");
            Button b = t != null ? t.GetComponent<Button>() : null;
            if (b == null)
            {
                Debug.LogWarning("[Modes] Bouton pause du HUD introuvable : la pause standard reste active.");
                return;
            }
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(OpenPause);
        }

        protected bool IsPauseOpen => _pausePanel != null && _pausePanel.activeSelf;

        void OpenPause()
        {
            if (Match == null || Match.IsFinished || _screenOpen || IsPauseOpen) return;
            AudioDirector.Sfx(SfxId.UiTap, 0.8f, 0f);
            Match.Pause(true);
            if (_pausePanel == null) BuildPausePanel();
            _pausePanel.SetActive(true);
            _pausePanel.transform.SetAsLastSibling();
        }

        void ShowCommands()
        {
            CloseCommands();
            _commandsPanel = HudController.BuildCommandsPanel(Overlay, Match != null ? Match.LocalFighter : null, CloseCommands);
        }

        void CloseCommands()
        {
            if (_commandsPanel != null) Destroy(_commandsPanel);
            _commandsPanel = null;
        }

        void ClosePause()
        {
            CloseCommands();
            if (_pausePanel != null) _pausePanel.SetActive(false);
            if (Match != null && !Match.IsFinished) Match.Pause(false);
        }

        void BuildPausePanel()
        {
            Image dim = UiKit.Fill(Overlay, "Pause", new Color(0f, 0f, 0f, 0.68f), true);
            _pausePanel = dim.gameObject;
            Text title = UiKit.Title(dim.transform, "Title", "PAUSE", 110, UiKit.TextMain, TextAnchor.MiddleCenter);
            title.rectTransform.anchorMin = new Vector2(0f, 0.68f); title.rectTransform.anchorMax = new Vector2(1f, 0.88f);
            title.rectTransform.offsetMin = Vector2.zero; title.rectTransform.offsetMax = Vector2.zero;

            UiButton resume = UiKit.Button(dim.transform, "Resume", "REPRENDRE", UiKit.Accent, ClosePause, 46, SfxId.UiConfirm);
            Center(resume.Rect, 140f);
            UiButton commands = UiKit.Button(dim.transform, "Commands", "COMMANDES", new Color(0.16f, 0.5f, 0.62f, 1f), ShowCommands, 40, SfxId.UiTap);
            Center(commands.Rect, -10f);
            // La sortie reste à l'écart de REPRENDRE, sous l'aide-mémoire.
            UiButton quit = UiKit.Button(dim.transform, "Quit", QuitTitle.TrimEnd('?', ' '), UiKit.Neutral, AskQuit, 40, SfxId.UiBack);
            Center(quit.Rect, -190f);
        }

        static void Center(RectTransform rt, float y)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, y); rt.sizeDelta = new Vector2(640f, 124f);
        }

        void AskQuit()
        {
            UiModal.Show(Overlay, QuitTitle, QuitBody, UiKit.Gold,
                new UiModalButton("ANNULER", UiKit.Neutral, null),
                new UiModalButton("QUITTER", UiKit.Danger, () =>
                {
                    if (_pausePanel != null) _pausePanel.SetActive(false);
                    OnQuitConfirmed();
                }));
        }

        // ------------------------------------------------------------------ boucle

        protected virtual void Update()
        {
            if (_screenTimer > 0f)
            {
                _screenTimer -= Time.unscaledDeltaTime;
                if (_screenTimer <= 0f)
                {
                    Action show = _pendingScreen;
                    _pendingScreen = null;
                    show?.Invoke();
                }
            }

            // Touche Retour d'Android (Échap) : ouvre la pause, ou ferme la fenêtre du dessus.
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !_screenOpen)
            {
                if (UiModal.HasOpen) UiModal.CloseTop();
                else if (_commandsPanel != null) CloseCommands();
                else if (IsPauseOpen) ClosePause();
                else OpenPause();
            }
        }
    }
}
