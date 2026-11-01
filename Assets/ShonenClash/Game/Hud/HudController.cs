using ShonenClash.Core;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Flow;
using ShonenClash.Game.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ShonenClash.Game
{
    /// <summary>
    /// HUD de combat construit par code (uGUI, 1920×1080 de référence, adapté à la hauteur) :
    /// blocs des deux combattants (<see cref="FighterPanel"/>), timer, fps, bouton pause, bannières, bandeau d'ultime,
    /// messages courts, indice de tutoriel, flash plein écran, bandes cinéma, contrôles tactiles (<see cref="TouchControls"/>),
    /// menu pause et écran de résultat du set.
    ///
    /// Mise en page : tout le contenu interactif (barres, timer, pause, contrôles tactiles) vit dans la zone sûre de l'écran
    /// (<see cref="Screen.safeArea"/>, encoche et coins arrondis) avec des ancres relatives ; les blocs de combattants rétrécissent
    /// si la largeur manque (4:3). Miroir PvP : voir <see cref="MirrorPanels"/> et <see cref="SetLocalSlot"/>.
    ///
    /// API pour les autres modules : <see cref="ShowBanner"/>, <see cref="ShowHint"/>, <see cref="HideHint"/>,
    /// <see cref="SetControlsVisible"/>, <see cref="ShowCallout"/>, <see cref="Flash"/>, <see cref="ShowUltimateBanner"/>.
    /// Tout le HUD tourne en temps réel (insensible au ralenti et à la pause).
    /// </summary>
    public sealed class HudController : MonoBehaviour
    {
        /// <summary>Taille des boutons tactiles (option du menu), 1 = taille du GDD. Lue à la création du HUD.</summary>
        public static float ButtonScale = 1f;
        /// <summary>Affiche le compteur d'images par seconde.</summary>
        public static bool ShowFps = true;
        /// <summary>
        /// Miroir PvP : le bloc du joueur local est toujours à gauche, même en slot B (l'adversaire est à droite). Sans effet quand le joueur
        /// local est en slot A. Lue à la construction du HUD et à chaque <see cref="SetLocalSlot"/>.
        /// </summary>
        public static bool MirrorPanels = true;

        const float TimerHalfWidth = 116f;   // chrono + marge entre le chrono et les barres
        const float EdgeMargin = 24f;

        MatchManager _match;
        PerfLogger _perf;
        RectTransform _root, _top, _touchHolder;
        int _localSlot;
        bool _mirrored;
        Rect _safeShown = new Rect(-1f, -1f, 0f, 0f);
        Vector2Int _screenShown;
        float _panelScale = 1f;
        CanvasGroup _topGroup, _touchGroup;
        FighterPanel _panelA, _panelB;
        TouchControls _touch;
        Text _timer, _fps;
        int _timerShown = -1;
        bool _timerRed;
        int _fpsShown = -1;
        float _fpsRefresh;

        // Bannière centrale.
        RectTransform _banner;
        Image _bannerBand;
        Text _bannerText;
        float _bannerLeft, _bannerTotal;

        // Bandeau d'ultime.
        RectTransform _ultiBanner;
        Image _ultiBand;
        Text _ultiName, _ultiOwner;
        float _ultiLeft, _ultiTotal;

        // Messages courts par côté.
        readonly Text[] _callouts = new Text[2];
        readonly float[] _calloutLeft = new float[2];

        Text _hint;
        Image _hintBg;
        Image _flash;
        float _flashLeft, _flashTotal;
        Color _flashColor;
        Image _barTop, _barBottom;
        float _letterbox, _letterboxTarget;
        bool _controlsVisible = true, _cinematic;
        float _controlsAlpha = 1f;

        GameObject _pausePanel, _resultPanel;

        // Score et chrono reçus de l'hôte (client PvP, simulation locale coupée).
        bool _externalScore;
        float _extTimeLeft;
        int _extWinsA, _extWinsB;
        bool _extSuddenDeath, _extLive;

        public bool ControlsVisible => _controlsVisible;
        /// <summary>Slot du joueur local tel que le HUD le connaît (voir <see cref="SetLocalSlot"/>).</summary>
        public int LocalSlot => _localSlot;
        /// <summary>Vrai si les blocs sont inversés (joueur local en slot B avec <see cref="MirrorPanels"/>).</summary>
        public bool PanelsMirrored => _mirrored;
        /// <summary>Vrai si le bloc de ce slot est dessiné au bord droit de l'écran (pour placer des repères à côté).</summary>
        public bool IsPanelOnRight(int slot) => slot == 1 ? !_mirrored : _mirrored;
        public TouchControls Touch => _touch;

        static string[] _fpsTexts;

        // ------------------------------------------------------------------ construction

        public static HudController Create(MatchManager match, PerfLogger perf, bool showTouchControls)
        {
            var go = new GameObject("HUD");
            var hud = go.AddComponent<HudController>();
            hud._match = match;
            hud._perf = perf;
            hud.Build(showTouchControls);
            if (match != null) match.Hud = hud;
            return hud;
        }

        void Build(bool showTouchControls)
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }
            if (_fpsTexts == null)
            {
                _fpsTexts = new string[241];
                for (int i = 0; i < _fpsTexts.Length; i++) _fpsTexts[i] = i + " fps";
            }

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = MenuShell.ReferenceResolution;
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            _root = (RectTransform)transform;

            // Contrôles tactiles en premier (dessous), dans un canvas imbriqué : leurs rares changements
            // ne reconstruisent pas les barres.
            if (showTouchControls && _match != null)
            {
                var touchHolder = HudKit.Stretch(_root, "TouchLayer");
                _touchHolder = touchHolder;
                touchHolder.gameObject.AddComponent<Canvas>();
                touchHolder.gameObject.AddComponent<GraphicRaycaster>();
                _touchGroup = touchHolder.gameObject.AddComponent<CanvasGroup>();
                _touch = TouchControls.Build(touchHolder, _match.LocalFighter, ButtonScale);
            }

            // Bannières sous le bloc du haut : le bouton pause et les barres ne sont jamais masqués par une bannière.
            BuildBanners();

            // Bloc du haut (barres, timer, combo).
            _top = HudKit.Stretch(_root, "Top");
            _topGroup = _top.gameObject.AddComponent<CanvasGroup>();
            _topGroup.blocksRaycasts = true;
            int roundsToWin = _match != null && _match.Set != null ? _match.Set.Rules.RoundsToWin : 2;
            _localSlot = _match != null && _match.LocalSlot == 1 ? 1 : 0;
            _mirrored = MirrorPanels && _localSlot == 1;
            if (_match != null)
            {
                _panelA = new FighterPanel(_top, _match.P1, _mirrored, roundsToWin);
                _panelB = new FighterPanel(_top, _match.P2, !_mirrored, roundsToWin);
            }
            _timer = HudKit.Text(_top, "Timer", "90", 72, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(300f, 90f), null, true);
            _fps = HudKit.Text(_top, "Fps", "", 22, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(300f, 28f), new Color(1f, 1f, 1f, 0.55f));
            Button pause = HudKit.Button(_top, "Pause", "II", 34, new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(72f, 72f),
                new Color(0f, 0f, 0f, 0.4f), OnPausePressed, HudKit.Circle);
            _ = pause;

            // Messages courts sous le bloc de chaque combattant (côté réglé par PlaceCallouts selon le miroir).
            for (int i = 0; i < 2; i++)
            {
                _callouts[i] = HudKit.Text(_top, "Callout" + i, "", 38, TextAnchor.UpperLeft, new Vector2(0f, 1f),
                    new Vector2(140f, -160f), new Vector2(600f, 44f), new Color(1f, 0.95f, 0.6f), true);
                _callouts[i].canvasRenderer.SetAlpha(0f);
            }
            PlaceCallouts();

            // Indice de tutoriel : en haut au centre sous le chrono (en bas il passait sous les boutons GARDE / DASH).
            _hintBg = HudKit.Image(_top, "Hint", new Color(0f, 0f, 0f, 0.6f), new Vector2(0.5f, 1f), new Vector2(0f, -216f), new Vector2(1000f, 100f), null, new Vector2(0.5f, 1f));
            _hint = HudKit.Text(_hintBg.transform, "Text", "", 36, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 90f), null, true);
            _hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            _hintBg.gameObject.SetActive(false);

            // Bandes cinéma et flash.
            _barTop = HudKit.Image(_root, "LetterboxTop", Color.black, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(4000f, 0f), null, new Vector2(0.5f, 1f));
            _barBottom = HudKit.Image(_root, "LetterboxBottom", Color.black, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4000f, 0f), null, new Vector2(0.5f, 0f));
            _barTop.gameObject.SetActive(false);
            _barBottom.gameObject.SetActive(false);
            _flash = HudKit.StretchImage(_root, "Flash", Color.white);
            _flash.gameObject.SetActive(false);

            ApplySafeArea();

            if (_match != null && _match.Set != null && _match.Set.Match.Phase == MatchPhase.Intro) ShowBanner("PRÊT ?", 1.2f);
        }

        void BuildBanners()
        {
            // Bannière centrale : bande inclinée + texte.
            _banner = HudKit.Rect(_root, "Banner", new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(2600f, 170f), new Vector2(0.5f, 0.5f));
            _bannerBand = HudKit.Image(_banner, "Band", new Color(0f, 0f, 0f, 0.6f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2600f, 170f), null, new Vector2(0.5f, 0.5f));
            _bannerBand.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -3f);
            _bannerText = HudKit.Text(_banner, "Text", "", 110, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1800f, 170f), null, true);
            _bannerText.alignByGeometry = true;
            _banner.gameObject.SetActive(false);

            // Bandeau d'ultime : bande colorée qui traverse l'écran.
            _ultiBanner = HudKit.Rect(_root, "UltimateBanner", new Vector2(0.5f, 0.5f), new Vector2(0f, -250f), new Vector2(2600f, 190f), new Vector2(0.5f, 0.5f));
            _ultiBand = HudKit.Image(_ultiBanner, "Band", Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2600f, 150f), null, new Vector2(0.5f, 0.5f));
            _ultiBand.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 4f);
            _ultiName = HudKit.Text(_ultiBanner, "Name", "", 92, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1800f, 120f), null, true);
            _ultiOwner = HudKit.Text(_ultiBanner, "Owner", "", 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 62f), new Vector2(1200f, 44f), new Color(1f, 1f, 1f, 0.9f), true);
            _ultiBanner.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ zone sûre, miroir

        /// <summary>
        /// Cale le bloc du haut et les contrôles tactiles dans <see cref="Screen.safeArea"/> et adapte la taille des blocs de
        /// combattants à la largeur utile (16:9 : 1, 20:9 : 1, 4:3 : environ 0,75). Appelée à la construction puis à chaque changement.
        /// </summary>
        void ApplySafeArea()
        {
            int w = Screen.width, h = Screen.height;
            if (w <= 0 || h <= 0) return;
            Rect sa = Screen.safeArea;
            if (sa.width <= 0f || sa.height <= 0f) sa = new Rect(0f, 0f, w, h);
            if (sa == _safeShown && w == _screenShown.x && h == _screenShown.y) return;
            _safeShown = sa;
            _screenShown = new Vector2Int(w, h);

            var min = new Vector2(sa.xMin / w, sa.yMin / h);
            var max = new Vector2(sa.xMax / w, sa.yMax / h);
            SetAnchors(_top, min, max);
            SetAnchors(_touchHolder, min, max);

            // Largeur utile du canvas en unités de référence (le CanvasScaler suit la hauteur).
            float unit = h / MenuShell.ReferenceResolution.y;
            float usable = sa.width / unit;
            _panelScale = Mathf.Clamp((usable * 0.5f - TimerHalfWidth - EdgeMargin * 0.5f) / FighterPanel.ContentWidth, 0.55f, 1f);
            if (_panelA != null) _panelA.SetScale(_panelScale);
            if (_panelB != null) _panelB.SetScale(_panelScale);

            // Indice de tutoriel : jamais plus large que l'espace entre les deux marges.
            if (_hintBg != null)
            {
                float hw = Mathf.Clamp(usable - 2f * (EdgeMargin + 220f), 480f, 1000f);
                _hintBg.rectTransform.sizeDelta = new Vector2(hw, 100f);
                ((RectTransform)_hint.transform).sizeDelta = new Vector2(hw - 40f, 90f);
            }
        }

        static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max)
        {
            if (rt == null) return;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// Slot du joueur local (0 = A, 1 = B). Avec <see cref="MirrorPanels"/>, le bloc du joueur local passe à gauche et l'adversaire
        /// à droite quand le slot est B. Idempotent : sans changement de côté, ne reconstruit rien. À appeler par le pont réseau
        /// dès que le slot est connu (le HUD lit déjà <c>MatchManager.LocalSlot</c> à sa construction).
        /// </summary>
        public void SetLocalSlot(int slot)
        {
            _localSlot = slot == 1 ? 1 : 0;
            bool mirrored = MirrorPanels && _localSlot == 1;
            if (_panelA != null) _panelA.SetSide(mirrored);
            if (_panelB != null) _panelB.SetSide(!mirrored);
            _mirrored = mirrored;
            if (_panelA != null) _panelA.SetScale(_panelScale);
            if (_panelB != null) _panelB.SetScale(_panelScale);
            PlaceCallouts();
        }

        /// <summary>Messages courts : sous le bloc de leur combattant, du bon côté, alignés vers l'intérieur.</summary>
        void PlaceCallouts()
        {
            for (int i = 0; i < 2; i++)
            {
                if (_callouts[i] == null) continue;
                bool right = IsPanelOnRight(i);
                RectTransform rt = _callouts[i].rectTransform;
                Vector2 a = right ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
                rt.anchorMin = a;
                rt.anchorMax = a;
                rt.pivot = a;
                rt.anchoredPosition = new Vector2(right ? -140f : 140f, -160f);
                _callouts[i].alignment = right ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            }
        }

        // ------------------------------------------------------------------ API publique

        /// <summary>Bannière centrale (PRÊT ?, COMBAT !, K.O. !, MANCHE 2, MORT SUBITE…) pendant <paramref name="seconds"/> s.</summary>
        public void ShowBanner(string text, float seconds)
        {
            if (_bannerText == null) return;
            _bannerText.text = text;
            _bannerTotal = Mathf.Max(0.2f, seconds);
            _bannerLeft = _bannerTotal;
            _banner.gameObject.SetActive(true);
        }

        /// <summary>Bandeau d'ouverture d'ultime : nom de l'ultime + nom du lanceur, aux couleurs de son énergie.</summary>
        public void ShowUltimateBanner(string ultimateName, string ownerName, Color color, float seconds)
        {
            if (_ultiName == null) return;
            _ultiName.text = ultimateName;
            _ultiOwner.text = ownerName;
            _ultiBand.color = new Color(color.r * 0.55f, color.g * 0.55f, color.b * 0.55f, 0.88f);
            _ultiTotal = Mathf.Max(0.3f, seconds);
            _ultiLeft = _ultiTotal;
            _ultiBanner.gameObject.SetActive(true);
        }

        /// <summary>Message court sous le bloc d'un combattant (GARDE PARFAITE, SUBSTITUTION…).</summary>
        public void ShowCallout(int slot, string text)
        {
            if (slot < 0 || slot > 1 || _callouts[slot] == null) return;
            _callouts[slot].text = text;
            _calloutLeft[slot] = 1.1f;
            _callouts[slot].canvasRenderer.SetAlpha(1f);
        }

        /// <summary>Fin de combo : total et rang sur le côté de l'attaquant.</summary>
        public void ShowComboResult(int slot, int hits, ComboRank rank)
        {
            FighterPanel p = slot == 0 ? _panelA : slot == 1 ? _panelB : null;
            if (p != null) p.ShowComboResult(hits, rank);
        }

        /// <summary>Indice de tutoriel persistant (mode histoire) jusqu'à <see cref="HideHint"/>.</summary>
        public void ShowHint(string text)
        {
            if (_hint == null) return;
            _hint.text = text;
            _hintBg.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        public void HideHint()
        {
            if (_hintBg != null) _hintBg.gameObject.SetActive(false);
        }

        /// <summary>Affiche ou masque les contrôles tactiles (cinématique, dialogue, tutoriel).</summary>
        public void SetControlsVisible(bool visible)
        {
            _controlsVisible = visible;
        }

        /// <summary>Flash plein écran (impact d'ultime).</summary>
        public void Flash(Color color, float seconds)
        {
            if (_flash == null) return;
            _flashColor = color;
            _flashTotal = Mathf.Max(0.05f, seconds);
            _flashLeft = _flashTotal;
            _flash.color = color;
            _flash.gameObject.SetActive(true);
        }

        /// <summary>
        /// Client PvP : chrono et manches fournis par l'hôte au lieu du modèle local (non tiqué).
        /// <see cref="ClearExternalScore"/> revient au modèle local.
        /// </summary>
        public void SetExternalScore(float timeLeft, int winsA, int winsB, bool live, bool suddenDeath)
        {
            _externalScore = true;
            _extTimeLeft = timeLeft;
            _extWinsA = winsA;
            _extWinsB = winsB;
            _extLive = live;
            _extSuddenDeath = suddenDeath;
        }

        public void ClearExternalScore() { _externalScore = false; }

        /// <summary>Mode cinématique : bandes noires, barres et contrôles masqués.</summary>
        public void SetCinematicMode(bool on)
        {
            _cinematic = on;
            _letterboxTarget = on ? 1f : 0f;
        }

        // ------------------------------------------------------------------ boucle

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (_match != null && _match.Set != null)
            {
                SetModel set = _match.Set;
                MatchModel m = set.Match;
                int winsA = _externalScore ? _extWinsA : set.WinsA;
                int winsB = _externalScore ? _extWinsB : set.WinsB;
                if (_panelA != null) _panelA.Update(dt, winsA);
                if (_panelB != null) _panelB.Update(dt, winsB);
                if (_externalScore) UpdateTimer(_extTimeLeft, _extLive, _extSuddenDeath);
                else UpdateTimer(m.TimeLeft, m.IsLive, m.Phase == MatchPhase.SuddenDeath);
            }
            ApplySafeArea();
            UpdateFps(dt);
            UpdateBanner(dt);
            UpdateCallouts(dt);
            UpdateFlash(dt);
            UpdateCinematic(dt);
        }

        void UpdateTimer(float timeLeft, bool live, bool suddenDeath)
        {
            int secs = Mathf.CeilToInt(Mathf.Max(0f, timeLeft));
            if (secs != _timerShown)
            {
                if (live && secs <= 10 && secs < _timerShown && secs > 0) AudioDirector.Sfx(SfxId.TimerTick, 0.5f, 0f);
                _timerShown = secs;
                _timer.text = HudKit.Number(secs);
            }
            bool red = suddenDeath || (live && secs <= 10);
            if (red != _timerRed)
            {
                _timerRed = red;
                _timer.color = red ? new Color(1f, 0.35f, 0.3f) : Color.white;
            }
        }

        void UpdateFps(float dt)
        {
            if (_fps == null) return;
            if (!ShowFps || _perf == null)
            {
                if (_fpsShown != -2) { _fps.text = string.Empty; _fpsShown = -2; }
                return;
            }
            _fpsRefresh -= dt;
            if (_fpsRefresh > 0f) return;
            _fpsRefresh = 0.5f;
            int f = Mathf.Clamp(Mathf.RoundToInt(_perf.CurrentFps), 0, _fpsTexts.Length - 1);
            if (f == _fpsShown) return;
            _fpsShown = f;
            _fps.text = _fpsTexts[f];
        }

        void UpdateBanner(float dt)
        {
            if (_bannerLeft > 0f)
            {
                _bannerLeft -= dt;
                float t = _bannerTotal - _bannerLeft;
                float pop = t < 0.12f ? Mathf.Lerp(1.35f, 1f, t / 0.12f) : 1f;
                _banner.localScale = new Vector3(pop, pop, 1f);
                float a = Mathf.Clamp01(_bannerLeft / 0.2f);
                _bannerText.canvasRenderer.SetAlpha(a);
                _bannerBand.canvasRenderer.SetAlpha(a);
                if (_bannerLeft <= 0f) _banner.gameObject.SetActive(false);
            }
            if (_ultiLeft > 0f)
            {
                _ultiLeft -= dt;
                float t = _ultiTotal - _ultiLeft;
                float slide = t < 0.15f ? Mathf.Lerp(-1400f, 0f, t / 0.15f) : 0f;
                _ultiBanner.anchoredPosition = new Vector2(slide, -250f);
                float a = Mathf.Clamp01(_ultiLeft / 0.25f);
                _ultiBand.canvasRenderer.SetAlpha(a);
                _ultiName.canvasRenderer.SetAlpha(a);
                _ultiOwner.canvasRenderer.SetAlpha(a);
                if (_ultiLeft <= 0f) _ultiBanner.gameObject.SetActive(false);
            }
        }

        void UpdateCallouts(float dt)
        {
            for (int i = 0; i < 2; i++)
            {
                if (_calloutLeft[i] <= 0f) continue;
                _calloutLeft[i] -= dt;
                _callouts[i].canvasRenderer.SetAlpha(Mathf.Clamp01(_calloutLeft[i] / 0.3f));
            }
        }

        void UpdateFlash(float dt)
        {
            if (_flashLeft <= 0f) return;
            _flashLeft -= dt;
            _flash.canvasRenderer.SetAlpha(Mathf.Clamp01(_flashLeft / _flashTotal) * _flashColor.a);
            if (_flashLeft <= 0f) _flash.gameObject.SetActive(false);
        }

        void UpdateCinematic(float dt)
        {
            if (!Mathf.Approximately(_letterbox, _letterboxTarget))
            {
                _letterbox = Mathf.MoveTowards(_letterbox, _letterboxTarget, dt * 5f);
                bool on = _letterbox > 0.001f;
                if (_barTop.gameObject.activeSelf != on) { _barTop.gameObject.SetActive(on); _barBottom.gameObject.SetActive(on); }
                float h = 120f * _letterbox;
                _barTop.rectTransform.sizeDelta = new Vector2(4000f, h);
                _barBottom.rectTransform.sizeDelta = new Vector2(4000f, h);
            }

            float target = _controlsVisible && !_cinematic ? 1f : 0f;
            if (!Mathf.Approximately(_controlsAlpha, target))
            {
                _controlsAlpha = Mathf.MoveTowards(_controlsAlpha, target, dt * 6f);
                if (_touchGroup != null)
                {
                    _touchGroup.alpha = _controlsAlpha;
                    bool interactive = _controlsAlpha > 0.5f;
                    _touchGroup.blocksRaycasts = interactive;
                    _touchGroup.interactable = interactive;
                }
            }
            float topTarget = _cinematic ? 0f : 1f;
            if (_topGroup != null && !Mathf.Approximately(_topGroup.alpha, topTarget))
                _topGroup.alpha = Mathf.MoveTowards(_topGroup.alpha, topTarget, dt * 6f);
        }

        // ------------------------------------------------------------------ pause

        void OnPausePressed()
        {
            if (_match == null || _match.IsFinished) return;
            _match.Pause(true);
            if (_pausePanel == null) BuildPausePanel();
            _pausePanel.SetActive(true);
        }

        void BuildPausePanel()
        {
            Image dim = HudKit.StretchImage(_root, "Pause", new Color(0f, 0f, 0f, 0.65f));
            dim.raycastTarget = true;
            _pausePanel = dim.gameObject;
            Transform p = dim.transform;
            HudKit.Text(p, "Title", "PAUSE", 110, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(1200f, 150f), null, true);
            HudKit.Button(p, "Resume", "REPRENDRE", 44, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(520f, 120f),
                new Color(0.95f, 0.35f, 0.15f, 0.95f), () => { _pausePanel.SetActive(false); _match.Pause(false); });
            HudKit.Button(p, "Replay", "REJOUER", 44, new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(520f, 120f),
                new Color(0.2f, 0.45f, 0.9f, 0.95f), () => _match.Restart());
            HudKit.Button(p, "Menu", "MENU", 44, new Vector2(0.5f, 0.5f), new Vector2(0f, -240f), new Vector2(520f, 120f),
                new Color(0.25f, 0.25f, 0.3f, 0.95f), () => _match.GoToMenu());
            _pausePanel.transform.SetAsLastSibling();
        }

        // ------------------------------------------------------------------ résultat

        /// <summary>Écran de résultat du set : vainqueur, manches, rang de combo, REJOUER / MENU.</summary>
        public void ShowResult(MatchOutcomeSummary o)
        {
            if (_resultPanel != null) { _resultPanel.SetActive(true); return; }
            SetCinematicMode(false);
            _controlsVisible = false;
            if (_pausePanel != null) _pausePanel.SetActive(false);

            Image dim = HudKit.StretchImage(_root, "Result", new Color(0f, 0f, 0f, 0.62f));
            dim.raycastTarget = true;
            _resultPanel = dim.gameObject;
            Transform p = dim.transform;

            int local = _match != null ? _match.LocalSlot : 0;
            int winner = MatchManager.WinnerOf(o);
            FighterController w = _match != null ? _match.Get(winner) : null;
            string title = winner < 0 ? "ÉGALITÉ" : winner == local ? "VICTOIRE !" : "DÉFAITE";
            Color titleColor = winner < 0 ? Color.white : winner == local ? new Color(1f, 0.85f, 0.25f) : new Color(0.75f, 0.8f, 0.95f);
            HudKit.Text(p, "Title", title, 130, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(1600f, 170f), titleColor, true);
            string sub = w != null ? w.DisplayName + " remporte le combat" : "Aucun vainqueur";
            HudKit.Text(p, "Winner", sub, 46, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(1600f, 60f), null, true);

            int roundsA = o.P1Rounds, roundsB = o.P2Rounds;
            string nameA = _match != null && _match.P1 != null ? _match.P1.DisplayName : "J1";
            string nameB = _match != null && _match.P2 != null ? _match.P2.DisplayName : "J2";
            HudKit.Text(p, "Rounds", nameA + "   " + roundsA + "  -  " + roundsB + "   " + nameB, 54, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 100f), new Vector2(1600f, 70f), new Color(1f, 0.95f, 0.85f), true);

            FighterController me = _match != null ? _match.Get(local) : null;
            FighterModel mm = me != null ? me.Model : null;
            string combo = mm != null && mm.BestComboHits >= 2
                ? "Meilleur combo : " + mm.BestComboHits + " coups  —  rang " + FighterPanel.RankText(mm.BestComboRank)
                : "Meilleur combo : —";
            HudKit.Text(p, "Combo", combo, 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1600f, 56f), null, true);
            if (mm != null)
            {
                string stats = "Coups portés " + mm.HitsLanded + "   ·   reçus " + mm.HitsTaken + "   ·   gardes parfaites " + mm.PerfectGuards;
                HudKit.Text(p, "Stats", stats, 32, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1700f, 46f), new Color(1f, 1f, 1f, 0.8f), true);
            }

            HudKit.Button(p, "Replay", "REJOUER", 46, new Vector2(0.5f, 0.5f), new Vector2(-300f, -200f), new Vector2(480f, 130f),
                new Color(0.95f, 0.35f, 0.15f, 0.95f), () => { if (_match != null) _match.Restart(); });
            HudKit.Button(p, "Menu", "MENU", 46, new Vector2(0.5f, 0.5f), new Vector2(300f, -200f), new Vector2(480f, 130f),
                new Color(0.25f, 0.3f, 0.4f, 0.95f), () =>
                {
                    if (_match == null) return;
                    GameSession.LastOutcome = _match.IsFinished ? _match.Outcome : _match.BuildOutcome();
                    _match.GoToMenu();
                });
            _resultPanel.transform.SetAsLastSibling();
        }
    }
}
