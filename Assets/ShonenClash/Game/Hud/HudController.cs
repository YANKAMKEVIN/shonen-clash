using ShonenClash.Core;
using ShonenClash.Core.Ux;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Combat;
using ShonenClash.Game.Flow;
using ShonenClash.Game.Theme;
using ShonenClash.Game.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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
    ///
    /// Pause : bouton sous le chrono (objet « Top/Pause », que les modes et le PvP détournent), mais aussi mise en arrière-plan
    /// de l'application et touche Retour d'Android, selon <see cref="PauseRules"/> (jamais en réseau ni en autotest).
    /// </summary>
    public sealed class HudController : MonoBehaviour
    {
        /// <summary>Taille des boutons tactiles (option du menu), 1 = taille du GDD. Lue à la création du HUD.</summary>
        public static float ButtonScale = 1f;
        /// <summary>Disposition pour gaucher (option du menu) : boutons à gauche, stick à droite. Lue à la création du HUD.</summary>
        public static bool ButtonsOnLeft;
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
        float _timerBeat = -1f;        // temps écoulé depuis le dernier rebond du chrono (< 0 : au repos)
        int _fpsShown = -1;
        float _fpsRefresh;

        // Bannière centrale (style anime : bandeau taillé, bandes diagonales, « slam »). Canvas imbriqué : son animation
        // ne reconstruit pas le reste du HUD.
        RectTransform _banner, _bannerGroup;
        Image _bannerAccent, _bannerBand, _bannerFrame, _bannerFlash, _bannerLineTop, _bannerLineBottom;
        RawImage _bannerStripes;
        Text _bannerText;
        float _bannerLeft, _bannerTotal;
        bool _bannerSlam;
        Vector2 _bannerStripeTiles;

        // Bandeau d'ultime plein écran (voile, traits de vitesse animés, bandeau au nom de l'ultime).
        RectTransform _ultiBanner, _ultiGroup;
        Image _ultiDim, _ultiAccent, _ultiBand, _ultiFrame;
        RawImage _ultiLines, _ultiLinesFar, _ultiStripes;
        Text _ultiName, _ultiOwner;
        float _ultiLeft, _ultiTotal;
        Vector2 _ultiLinesTiles, _ultiLinesFarTiles;

        const float BannerY = 120f;
        const float UltiBandY = -230f;
        const float BannerTilt = -4f;
        const float UltiTilt = 4f;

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
        Button _pauseButton;

        // Écran de résultat mis en scène (ResultTimeline).
        Text _resTitle, _resComboText, _resStatsText, _resStamp;
        readonly Text[] _resLines = new Text[4];
        readonly Vector2[] _resLineHome = new Vector2[4];
        int _resLineCount, _resComboLine, _resStatsLine = -1;
        int _resCombo, _resHits, _resTaken, _resGuards;
        int _resComboShown = -1;
        long _resStatsShown = -1;
        Button _resReplay, _resMenu;
        float _resTime;
        bool _resRunning, _resStaged, _resStamped;

        // PV critiques du joueur local : voile rouge sur les bords de l'écran et battement de cœur (LowHealth).
        Image _lowHpVeil;
        bool _lowHp;
        float _lowHpPhase;
        float _lowHpAlpha = -1f;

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

            // Voile des PV critiques : tout au fond du HUD (sous les contrôles et les barres), éteint tant qu'il ne sert pas.
            _lowHpVeil = HudKit.StretchImage(_root, "LowHpVeil", new Color(0.92f, 0.04f, 0.05f, 1f));
            _lowHpVeil.sprite = HudKit.Vignette;
            _lowHpVeil.gameObject.SetActive(false);

            // Contrôles tactiles en premier (dessous), dans un canvas imbriqué : leurs rares changements
            // ne reconstruisent pas les barres.
            if (showTouchControls && _match != null)
            {
                var touchHolder = HudKit.Stretch(_root, "TouchLayer");
                _touchHolder = touchHolder;
                touchHolder.gameObject.AddComponent<Canvas>();
                touchHolder.gameObject.AddComponent<GraphicRaycaster>();
                _touchGroup = touchHolder.gameObject.AddComponent<CanvasGroup>();
                _touch = TouchControls.Build(touchHolder, _match.LocalFighter, ButtonScale, ButtonsOnLeft);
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
            // Chrono dans une case de papier à bord d'encre, légèrement penchée, comme une case de manga.
            Image timerCase = HudKit.Image(_top, "TimerCase", MangaTheme.Paper, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(176f, 104f), MangaTheme.Frame, new Vector2(0.5f, 1f));
            timerCase.type = Image.Type.Sliced; timerCase.pixelsPerUnitMultiplier = 1.1f;
            MangaTheme.Tilt(timerCase.rectTransform, -2f);
            MangaTheme.HardShadow(timerCase.rectTransform, new Vector2(7f, -7f));
            _timer = HudKit.Text(_top, "Timer", "90", 72, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(300f, 90f), MangaTheme.Ink, false);
            HudKit.Display(_timer, FontStyle.Bold);
            // Compteur de fps à droite du bouton pause (le bouton occupe désormais toute la place sous le chrono).
            _fps = HudKit.Text(_top, "Fps", "", 22, TextAnchor.UpperLeft, new Vector2(0.5f, 1f), new Vector2(142f, -152f), new Vector2(160f, 28f), new Color(1f, 1f, 1f, 0.55f));
            // Bouton pause : 96 px (taille tactile minimale du menu, UiKit.MinTouch), deux barres dessinées.
            _pauseButton = HudKit.Button(_top, "Pause", string.Empty, 34, new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(96f, 96f),
                MangaTheme.Paper, OnPausePressed);
            MangaTheme.Tilt((RectTransform)_pauseButton.transform, 3f);
            for (int i = 0; i < 2; i++)
                HudKit.Image(_pauseButton.transform, "Bar" + i, MangaTheme.Ink, new Vector2(0.5f, 0.5f),
                    new Vector2(i == 0 ? -11f : 11f, 0f), new Vector2(12f, 38f));

            // Messages courts sous le bloc de chaque combattant (côté réglé par PlaceCallouts selon le miroir).
            for (int i = 0; i < 2; i++)
            {
                _callouts[i] = HudKit.Text(_top, "Callout" + i, "", 38, TextAnchor.UpperLeft, new Vector2(0f, 1f),
                    new Vector2(140f, -160f), new Vector2(600f, 44f), MangaTheme.Yellow, true);
                HudKit.Display(_callouts[i], FontStyle.Bold);
                _callouts[i].canvasRenderer.SetAlpha(0f);
            }
            PlaceCallouts();

            // Indice de tutoriel : en haut au centre sous le chrono (en bas il passait sous les boutons GARDE / DASH).
            // Indice en récitatif de manga : encadré de papier à trait fin, texte à l'encre.
            _hintBg = HudKit.Image(_top, "Hint", MangaTheme.Paper, new Vector2(0.5f, 1f), new Vector2(0f, -236f), new Vector2(1000f, 100f), MangaTheme.Caption, new Vector2(0.5f, 1f));
            _hintBg.type = Image.Type.Sliced;
            _hint = HudKit.Text(_hintBg.transform, "Text", "", 36, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 90f), MangaTheme.Ink, false);
            _hint.fontStyle = FontStyle.Bold;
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
            // --- Bannière centrale : bandeau taillé incliné, bande d'accent décalée, bandes diagonales, cadre, filets ---
            _banner = HudKit.Rect(_root, "Banner", new Vector2(0.5f, 0.5f), new Vector2(0f, BannerY), new Vector2(1700f, 240f), new Vector2(0.5f, 0.5f));
            _banner.gameObject.AddComponent<Canvas>();
            _bannerGroup = HudKit.Rect(_banner, "Group", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1700f, 240f), new Vector2(0.5f, 0.5f));
            _bannerGroup.localRotation = Quaternion.Euler(0f, 0f, BannerTilt);
            _bannerLineTop = HudKit.Image(_bannerGroup, "LineTop", Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, 128f), new Vector2(2800f, 6f), null, new Vector2(0.5f, 0.5f));
            _bannerLineBottom = HudKit.Image(_bannerGroup, "LineBottom", Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, -128f), new Vector2(2800f, 6f), null, new Vector2(0.5f, 0.5f));
            _bannerAccent = HudKit.CutImage(_bannerGroup, "Accent", Color.white, new Vector2(18f, -14f), new Vector2(1600f, 200f));
            _bannerBand = HudKit.CutImage(_bannerGroup, "Band", MangaTheme.Ink, Vector2.zero, new Vector2(1600f, 190f));
            _bannerStripeTiles = new Vector2(1560f / 56f, 150f / 56f);
            _bannerStripes = HudKit.Tiled(_bannerGroup, "Stripes", MangaTheme.Halftone, new Color(1f, 1f, 1f, 0.16f), Vector2.zero, new Vector2(1540f, 150f), _bannerStripeTiles);
            _bannerFrame = HudKit.CutImage(_bannerGroup, "Frame", Color.white, Vector2.zero, new Vector2(1600f, 190f), true);
            _bannerFlash = HudKit.CutImage(_bannerGroup, "Flash", Color.white, Vector2.zero, new Vector2(1600f, 190f));
            _bannerFlash.canvasRenderer.SetAlpha(0f);
            _bannerText = HudKit.Text(_banner, "Text", "", 110, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 190f), null, true);
            HudKit.Display(_bannerText);
            _bannerText.alignByGeometry = true;
            AddOutline(_bannerText, 4f);
            _banner.gameObject.SetActive(false);

            // --- Bandeau d'ultime plein écran : voile, deux couches de traits de vitesse, bandeau taillé au nom de l'ultime ---
            _ultiBanner = HudKit.Stretch(_root, "UltimateBanner");
            _ultiBanner.gameObject.AddComponent<Canvas>();
            _ultiDim = HudKit.StretchImage(_ultiBanner, "Dim", new Color(0f, 0f, 0f, 0.32f));
            _ultiLinesFarTiles = new Vector2(3200f / 700f, 1500f / 150f);
            _ultiLinesFar = HudKit.Tiled(_ultiBanner, "SpeedLinesFar", HudKit.SpeedLines, new Color(1f, 1f, 1f, 0.22f), Vector2.zero, new Vector2(3200f, 1500f), _ultiLinesFarTiles);
            _ultiLinesFar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, UltiTilt);
            _ultiLinesTiles = new Vector2(3200f / 1100f, 1500f / 260f);
            _ultiLines = HudKit.Tiled(_ultiBanner, "SpeedLines", HudKit.SpeedLines, new Color(1f, 1f, 1f, 0.5f), Vector2.zero, new Vector2(3200f, 1500f), _ultiLinesTiles);
            _ultiLines.rectTransform.localRotation = Quaternion.Euler(0f, 0f, UltiTilt);
            _ultiGroup = HudKit.Rect(_ultiBanner, "Group", new Vector2(0.5f, 0.5f), new Vector2(0f, UltiBandY), new Vector2(2000f, 240f), new Vector2(0.5f, 0.5f));
            _ultiGroup.localRotation = Quaternion.Euler(0f, 0f, UltiTilt);
            _ultiAccent = HudKit.CutImage(_ultiGroup, "Accent", Color.white, new Vector2(-20f, 16f), new Vector2(1900f, 196f));
            _ultiBand = HudKit.CutImage(_ultiGroup, "Band", MangaTheme.Ink, Vector2.zero, new Vector2(1860f, 180f));
            _ultiStripes = HudKit.Tiled(_ultiGroup, "Stripes", MangaTheme.Halftone, new Color(1f, 1f, 1f, 0.14f), Vector2.zero, new Vector2(1800f, 140f), new Vector2(1800f / 56f, 140f / 56f));
            _ultiFrame = HudKit.CutImage(_ultiGroup, "Frame", Color.white, Vector2.zero, new Vector2(1860f, 180f), true);
            _ultiName = HudKit.Text(_ultiGroup, "Name", "", 96, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(1800f, 120f), null, true);
            HudKit.Display(_ultiName);
            AddOutline(_ultiName, 4f);
            _ultiOwner = HudKit.Text(_ultiGroup, "Owner", "", 36, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1200f, 44f), new Color(1f, 1f, 1f, 0.92f), true);
            _ultiOwner.fontStyle = FontStyle.BoldAndItalic;
            _ultiBanner.gameObject.SetActive(false);
        }

        static void AddOutline(Text t, float distance)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = MangaTheme.Ink;
            o.effectDistance = new Vector2(distance, -distance);
        }

        /// <summary>Couleur d'accent et force du « slam » d'une bannière selon son texte (comparaisons sans allocation).</summary>
        static void BannerStyle(string text, out Color accent, out bool slam)
        {
            slam = true;
            // Planche manga : bandeau d'encre, accent rouge pour l'impact, jaune pour les annonces, papier sinon.
            if (text.StartsWith("K.O.", System.StringComparison.Ordinal)) accent = MangaTheme.Red;
            else if (text.StartsWith("COMBAT", System.StringComparison.Ordinal)) accent = MangaTheme.Red;
            else if (text.StartsWith("MORT SUBITE", System.StringComparison.Ordinal)) accent = MangaTheme.Red;
            else if (text.StartsWith("PHASE", System.StringComparison.Ordinal)) accent = MangaTheme.Yellow;
            else if (text.StartsWith("MANCHE", System.StringComparison.Ordinal)) accent = MangaTheme.Yellow;
            else if (text == TimerPulse.AnnounceText)
            {
                // Annonce en plein échange : rouge du chrono, simple « pop » sans secousse.
                slam = false;
                accent = MangaTheme.Red;
            }
            else
            {
                slam = false;
                accent = text.StartsWith("TEMPS", System.StringComparison.Ordinal) || text.StartsWith("ÉGALITÉ", System.StringComparison.Ordinal)
                    ? MangaTheme.Paper : MangaTheme.Yellow;
            }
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
            if (text == null) text = string.Empty;
            _bannerText.text = text;
            _bannerTotal = Mathf.Max(0.2f, seconds);
            _bannerLeft = _bannerTotal;

            // Style (une fois par bannière : couleurs, taille du bandeau selon le texte).
            BannerStyle(text, out Color accent, out _bannerSlam);
            _bannerAccent.color = accent;
            _bannerFrame.color = MangaTheme.Paper;
            Color line = new Color(accent.r, accent.g, accent.b, 0.85f);
            _bannerLineTop.color = line;
            _bannerLineBottom.color = line;
            bool twoLines = text.IndexOf('\n') >= 0;
            float h = twoLines ? 236f : 190f;
            float w = Mathf.Clamp(_bannerText.preferredWidth + 260f, 900f, 2400f);
            _bannerBand.rectTransform.sizeDelta = new Vector2(w, h);
            _bannerFrame.rectTransform.sizeDelta = new Vector2(w, h);
            _bannerFlash.rectTransform.sizeDelta = new Vector2(w, h);
            _bannerAccent.rectTransform.sizeDelta = new Vector2(w, h + 10f);
            _bannerStripeTiles = new Vector2((w - 60f) / 56f, (h - 40f) / 56f);
            _bannerStripes.rectTransform.sizeDelta = new Vector2(w - 60f, h - 40f);
            _bannerStripes.uvRect = new Rect(0f, 0f, _bannerStripeTiles.x, _bannerStripeTiles.y);
            ((RectTransform)_bannerText.transform).sizeDelta = new Vector2(w, h);
            _bannerLineTop.rectTransform.anchoredPosition = new Vector2(0f, h * 0.5f + 32f);
            _bannerLineBottom.rectTransform.anchoredPosition = new Vector2(0f, -h * 0.5f - 32f);

            _banner.gameObject.SetActive(true);
            ApplyBanner(0f);
        }

        /// <summary>
        /// Bandeau d'ouverture d'ultime : nom de l'ultime + nom du lanceur, aux couleurs de son énergie. Lanceur en forme finale
        /// du Noyau : bandeau « ÉCLAT DE NOYAU — FORME FINALE » en violet clair (<see cref="Visual.CharacterLook.HeroForms"/>).
        /// </summary>
        public void ShowUltimateBanner(string ultimateName, string ownerName, Color color, float seconds)
        {
            if (_ultiName == null) return;
            FighterController owner = UltimateOwner(ownerName);
            bool final = owner != null && owner.HasFinalForm;
            if (final)
            {
                ultimateName = Visual.CharacterLook.HeroForms.FinalUltimateTitle;
                color = Visual.CharacterLook.HeroForms.FinalAura;
            }
            _ultiName.fontSize = ultimateName != null && ultimateName.Length > 22 ? 76 : 96;
            _ultiName.text = ultimateName;
            _ultiOwner.text = ownerName;
            // Une seule couleur par combattant : celle de son côté ; bandeau d'encre, traits de vitesse de papier.
            Color side = owner != null ? MangaTheme.FighterColor(owner.Slot) : MangaTheme.Red;
            _ultiAccent.color = final ? MangaTheme.Paper : side;
            _ultiBand.color = MangaTheme.Ink;
            _ultiFrame.color = MangaTheme.Paper;
            _ultiLines.color = new Color(1f, 1f, 1f, 0.55f);
            _ultiLinesFar.color = new Color(1f, 1f, 1f, 0.25f);
            _ultiTotal = Mathf.Max(0.3f, seconds);
            _ultiLeft = _ultiTotal;
            _ultiBanner.gameObject.SetActive(true);
            ApplyUltimateBanner(0f);
        }

        /// <summary>
        /// Lanceur d'un ultime d'après le nom passé au bandeau (même chaîne que <see cref="FighterController.DisplayName"/>) ;
        /// en miroir (deux fois le même personnage), celui qui est en état d'ultime.
        /// </summary>
        FighterController UltimateOwner(string ownerName)
        {
            if (_match == null || string.IsNullOrEmpty(ownerName)) return null;
            FighterController a = _match.P1, b = _match.P2;
            bool isA = a != null && string.Equals(a.DisplayName, ownerName, System.StringComparison.Ordinal);
            bool isB = b != null && string.Equals(b.DisplayName, ownerName, System.StringComparison.Ordinal);
            if (isA && isB) return b.State == FighterState.Ultimate && a.State != FighterState.Ultimate ? b : a;
            return isA ? a : isB ? b : null;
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
            UpdateLowHealth(dt);
            ApplySafeArea();
            UpdateBackKey();
            UpdateFps(dt);
            UpdateBanner(dt);
            UpdateCallouts(dt);
            UpdateFlash(dt);
            UpdateCinematic(dt);
            UpdateResult(dt);
        }

        void UpdateTimer(float timeLeft, bool live, bool suddenDeath)
        {
            int secs = Mathf.CeilToInt(Mathf.Max(0f, timeLeft));
            if (secs != _timerShown)
            {
                // Dix dernières secondes : tic sonore et rebond du chiffre à chaque seconde, bandeau au passage des 10 s.
                if (TimerPulse.ShouldBeat(_timerShown, secs, live))
                {
                    AudioDirector.Sfx(SfxId.TimerTick, 0.5f, 0f);
                    if (FeelSettings.MotionAllowed) _timerBeat = 0f;
                }
                if (TimerPulse.ShouldAnnounce(_timerShown, secs, live)) ShowBanner(TimerPulse.AnnounceText, TimerPulse.AnnounceSeconds);
                _timerShown = secs;
                _timer.text = HudKit.Number(secs);
            }
            if (_timerBeat >= 0f)
            {
                _timerBeat += Time.unscaledDeltaTime;
                float scale = TimerPulse.Scale(_timerBeat);
                _timer.rectTransform.localScale = new Vector3(scale, scale, 1f);
                if (_timerBeat >= TimerPulse.BounceSeconds) _timerBeat = -1f;
            }
            bool red = suddenDeath || (live && secs <= 10);
            if (red != _timerRed)
            {
                _timerRed = red;
                _timer.color = red ? MangaTheme.Red : MangaTheme.Ink;
            }
        }

        /// <summary>
        /// PV critiques du joueur local : voile rouge sur les bords, qui s'épaissit quand la vie baisse et bat avec le cœur
        /// (fixe en mouvements réduits), et battement sonore discret. Coupé en pause, en cinématique et une fois le set terminé.
        /// </summary>
        void UpdateLowHealth(float dt)
        {
            FighterController me = _match != null ? _match.LocalFighter : null;
            float hp = me != null ? me.HpRatio : 1f;
            bool critical = me != null && !_match.IsFinished && !_cinematic && LowHealth.IsCritical(_lowHp, hp);
            if (critical != _lowHp)
            {
                _lowHp = critical;
                _lowHpPhase = 0f;
                _lowHpAlpha = -1f;
                _lowHpVeil.gameObject.SetActive(critical);
                if (critical) AudioDirector.Sfx(SfxId.Heartbeat, 0.5f, 0f);
            }
            if (!critical) return;

            if (!_match.IsPaused)
            {
                _lowHpPhase += dt / LowHealth.BeatPeriod(hp);
                if (_lowHpPhase >= 1f)
                {
                    _lowHpPhase -= Mathf.Floor(_lowHpPhase);
                    AudioDirector.Sfx(SfxId.Heartbeat, 0.5f, 0f);
                }
            }
            float alpha = LowHealth.VeilAlpha(hp, FeelSettings.MotionAllowed ? LowHealth.BeatShape(_lowHpPhase) : 0f);
            if (Mathf.Abs(alpha - _lowHpAlpha) > 0.004f)
            {
                _lowHpAlpha = alpha;
                _lowHpVeil.canvasRenderer.SetAlpha(alpha);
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
                if (_bannerLeft <= 0f) _banner.gameObject.SetActive(false);
                else ApplyBanner(_bannerTotal - _bannerLeft);
            }
            if (_ultiLeft > 0f)
            {
                _ultiLeft -= dt;
                if (_ultiLeft <= 0f) _ultiBanner.gameObject.SetActive(false);
                else ApplyUltimateBanner(_ultiTotal - _ultiLeft);
            }
        }

        /// <summary>
        /// « Slam » : le bandeau s'écrase de <see cref="FeelSettings.SlamScale"/> à 1 en accélérant, flash blanc à l'impact,
        /// secousse amortie, bandes qui défilent ; sortie en glissant vers la droite avec un fondu.
        /// Bannières secondaires (PRÊT ?, TEMPS ÉCOULÉ…) : simple « pop ». Sans ressenti ou en mouvements réduits : pas de secousse.
        /// </summary>
        void ApplyBanner(float t)
        {
            bool motion = FeelSettings.MotionAllowed;
            bool slam = _bannerSlam && FeelSettings.Active;
            float slamT = Mathf.Max(0.01f, FeelSettings.SlamSeconds);
            float scale;
            if (slam)
            {
                float u = Mathf.Clamp01(t / slamT);
                scale = Mathf.Lerp(FeelSettings.SlamScale, 1f, u * u);     // accélère jusqu'à l'impact
            }
            else scale = t < 0.12f ? Mathf.Lerp(1.35f, 1f, t / 0.12f) : 1f;
            _banner.localScale = new Vector3(scale, scale, 1f);

            Vector2 offset = Vector2.zero;
            if (slam && motion && t > slamT)
            {
                float k = (t - slamT) / Mathf.Max(0.01f, FeelSettings.SlamShakeSeconds);
                if (k < 1f)
                {
                    float amp = FeelSettings.SlamShakePixels * (1f - k) * (1f - k);
                    offset = new Vector2(Mathf.Sin(t * 91f) * amp, Mathf.Sin(t * 73f + 1.7f) * amp * 0.6f);
                }
            }
            float a = Mathf.Clamp01(_bannerLeft / 0.2f);
            offset.x += (1f - a) * 260f;                                     // sortie vers la droite
            _banner.anchoredPosition = new Vector2(offset.x, BannerY + offset.y);

            float flash = slam ? Mathf.Clamp01(1f - (t - slamT * 0.6f) / 0.14f) : 0f;
            if (t < slamT * 0.6f) flash = 0f;
            _bannerFlash.canvasRenderer.SetAlpha(flash * 0.85f * a);
            if (motion) _bannerStripes.uvRect = new Rect(-t * FeelSettings.StripeScroll, 0f, _bannerStripeTiles.x, _bannerStripeTiles.y);

            _bannerText.canvasRenderer.SetAlpha(a);
            _bannerBand.canvasRenderer.SetAlpha(a);
            _bannerAccent.canvasRenderer.SetAlpha(a);
            _bannerFrame.canvasRenderer.SetAlpha(a);
            _bannerStripes.canvasRenderer.SetAlpha(a);
            _bannerLineTop.canvasRenderer.SetAlpha(a);
            _bannerLineBottom.canvasRenderer.SetAlpha(a);
        }

        /// <summary>Bandeau d'ultime : entrée glissée et écrasée, traits de vitesse qui défilent, fondu de sortie.</summary>
        void ApplyUltimateBanner(float t)
        {
            bool motion = FeelSettings.MotionAllowed;
            const float enter = 0.15f;
            float u = Mathf.Clamp01(t / enter);
            float slide = Mathf.Lerp(-1600f, 0f, 1f - (1f - u) * (1f - u));
            float scale = FeelSettings.Active ? Mathf.Lerp(1.25f, 1f, u * u) : 1f;
            Vector2 shake = Vector2.zero;
            if (motion && t > enter && t < enter + FeelSettings.SlamShakeSeconds)
            {
                float k = (t - enter) / FeelSettings.SlamShakeSeconds;
                float amp = FeelSettings.SlamShakePixels * 0.8f * (1f - k) * (1f - k);
                shake = new Vector2(Mathf.Sin(t * 87f) * amp, Mathf.Sin(t * 69f + 0.9f) * amp * 0.6f);
            }
            _ultiGroup.anchoredPosition = new Vector2(slide + shake.x, UltiBandY + shake.y);
            _ultiGroup.localScale = new Vector3(scale, scale, 1f);

            if (motion)
            {
                float s = FeelSettings.SpeedLineScroll;
                _ultiLines.uvRect = new Rect(-t * s, 0f, _ultiLinesTiles.x, _ultiLinesTiles.y);
                _ultiLinesFar.uvRect = new Rect(-t * s * 0.55f, 0.37f, _ultiLinesFarTiles.x, _ultiLinesFarTiles.y);
            }

            float a = Mathf.Clamp01(_ultiLeft / 0.25f) * Mathf.Clamp01(t / 0.08f);
            _ultiDim.canvasRenderer.SetAlpha(a);
            _ultiLines.canvasRenderer.SetAlpha(a);
            _ultiLinesFar.canvasRenderer.SetAlpha(a);
            _ultiAccent.canvasRenderer.SetAlpha(a);
            _ultiBand.canvasRenderer.SetAlpha(a);
            _ultiStripes.canvasRenderer.SetAlpha(a);
            _ultiFrame.canvasRenderer.SetAlpha(a);
            _ultiName.canvasRenderer.SetAlpha(a);
            _ultiOwner.canvasRenderer.SetAlpha(a);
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

        void ResumeFromPause()
        {
            CloseCommands();
            if (_pausePanel != null) _pausePanel.SetActive(false);
            if (_match != null) _match.Pause(false);
        }

        // Un appel, une notification ou le bouton Accueil ne doivent pas coûter le combat. Hors mobile, perdre le focus de la
        // fenêtre ne met pas en pause (travail dans l'éditeur, autotest lancé en arrière-plan).
        void OnApplicationPause(bool paused) { if (paused) HandlePauseTrigger(PauseTrigger.Background); }
        void OnApplicationFocus(bool focused) { if (!focused && Application.isMobilePlatform) HandlePauseTrigger(PauseTrigger.Background); }

        /// <summary>Touche Retour d'Android (Échap) : ouvre la pause, ferme la confirmation du dessus, ou reprend le combat.</summary>
        void UpdateBackKey()
        {
            // Les modes Arcade, Survie et Entraînement gèrent eux-mêmes cette touche avec leur propre pause (ModeBridge).
            if (Modes.ModeBridge.Current != null) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) HandlePauseTrigger(PauseTrigger.BackKey);
        }

        void HandlePauseTrigger(PauseTrigger trigger)
        {
            if (_match == null || _pauseButton == null) return;
            // L'aide-mémoire est au-dessus de la pause : Retour le ferme d'abord.
            if (trigger == PauseTrigger.BackKey && CommandsOpen) { CloseCommands(); return; }
            bool networked = !_match.SimulationEnabled || GameSession.Mode == GameMode.LocalPvpHost || GameSession.Mode == GameMode.LocalPvpClient;
            FighterController local = _match.LocalFighter;
            bool human = local != null && local.Source is PlayerIntentSource;
            switch (PauseRules.Decide(trigger, networked, human, _match.IsFinished, _match.IsPaused, UiModal.HasOpen))
            {
                case PauseAction.Open:
                    // Par le bouton lui-même : la pause propre à un mode (bouton détourné) s'ouvre comme sur un appui.
                    _pauseButton.onClick.Invoke();
                    break;
                case PauseAction.Resume:
                    // Seulement la pause du HUD : celle d'un mode se ferme par ses propres boutons.
                    if (_pausePanel != null && _pausePanel.activeSelf) ResumeFromPause();
                    break;
                case PauseAction.CloseModal:
                    UiModal.CloseTop();
                    break;
            }
        }

        void BuildPausePanel()
        {
            Image dim = HudKit.StretchImage(_root, "Pause", new Color(MangaTheme.Ink.r, MangaTheme.Ink.g, MangaTheme.Ink.b, 0.5f));
            dim.raycastTarget = true;
            _pausePanel = dim.gameObject;
            Transform p = dim.transform;
            MangaTheme.ToneFill(p, "Tone", new Color(MangaTheme.Ink.r, MangaTheme.Ink.g, MangaTheme.Ink.b, 0.5f), 14f, new Vector2(2400f, 1080f));
            PageCase(p, new Vector2(0f, -6f), new Vector2(880f, 690f), -1.2f);
            Text title = MangaTheme.Sfx(HudKit.Rect(p, "TitleBox", new Vector2(0.5f, 0.5f), new Vector2(0f, 232f), new Vector2(1000f, 150f)), "Title",
                MangaVocabulary.Pause, 116, MangaTheme.Ink, MangaTheme.Paper);
            MangaTheme.Tilt(title.rectTransform, 3f);
            // REPRENDRE, grand et seul ; les deux actions qui abandonnent le combat sont plus petites, à l'écart, et
            // demandent confirmation (un pouce qui glisse ne coûte pas le combat).
            HudKit.Button(p, "Resume", MangaVocabulary.Resume, 52, new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(620f, 136f),
                MangaTheme.Red, ResumeFromPause);
            HudKit.Button(p, "Commands", "COMMANDES", 38, new Vector2(0.5f, 0.5f), new Vector2(0f, -72f), new Vector2(620f, 100f),
                new Color(0.16f, 0.5f, 0.62f, 0.95f), ShowCommands);
            HudKit.Button(p, "Replay", "REJOUER", 36, new Vector2(0.5f, 0.5f), new Vector2(-165f, -236f), new Vector2(300f, 104f),
                new Color(0.2f, 0.3f, 0.5f, 0.95f), () => AskQuit(QuitAction.Restart));
            HudKit.Button(p, "Menu", "MENU", 36, new Vector2(0.5f, 0.5f), new Vector2(165f, -236f), new Vector2(300f, 104f),
                new Color(0.25f, 0.25f, 0.3f, 0.95f), () => AskQuit(QuitAction.Menu));
            _pausePanel.transform.SetAsLastSibling();
        }

        /// <summary>Grande case de papier à bord d'encre, penchée, avec son ombre franche (pause, résultat).</summary>
        static Image PageCase(Transform parent, Vector2 pos, Vector2 size, float tilt)
        {
            Image c = HudKit.Image(parent, "Case", MangaTheme.Paper, new Vector2(0.5f, 0.5f), pos, size, MangaTheme.Frame, new Vector2(0.5f, 0.5f));
            c.type = Image.Type.Sliced; c.pixelsPerUnitMultiplier = 0.75f;
            MangaTheme.Tilt(c.rectTransform, tilt);
            MangaTheme.HardShadow(c.rectTransform, new Vector2(18f, -18f));
            return c;
        }

        // ------------------------------------------------------------------ aide-mémoire des commandes

        GameObject _commandsPanel;

        /// <summary>Vrai tant que l'aide-mémoire ouvert par <see cref="ShowCommands"/> est affiché.</summary>
        public bool CommandsOpen => _commandsPanel != null;

        /// <summary>Ouvre l'aide-mémoire des commandes du joueur local par-dessus la pause du HUD.</summary>
        public void ShowCommands()
        {
            CloseCommands();
            _commandsPanel = BuildCommandsPanel(_root, _match != null ? _match.LocalFighter : null, CloseCommands);
        }

        public void CloseCommands()
        {
            if (_commandsPanel != null) Destroy(_commandsPanel);
            _commandsPanel = null;
        }

        /// <summary>
        /// Aide-mémoire (<see cref="CommandSheet"/>) : gestes communs puis les trois techniques équipées de
        /// <paramref name="fighter"/> avec leur coût. Construit sous <paramref name="parent"/> (plein écran) : la pause d'un mode
        /// l'affiche dans sa propre superposition. Reconstruit à chaque ouverture (les techniques changent avec les formes).
        /// </summary>
        public static GameObject BuildCommandsPanel(RectTransform parent, FighterController fighter, UnityEngine.Events.UnityAction onClose)
        {
            Image dim = HudKit.StretchImage(parent, "Commands", new Color(0.02f, 0.02f, 0.06f, 0.92f));
            dim.raycastTarget = true;
            Transform p = dim.transform;
            var center = new Vector2(0.5f, 0.5f);
            Text title = HudKit.Text(p, "Title", "COMMANDES", 76, TextAnchor.MiddleCenter, center, new Vector2(0f, 430f), new Vector2(1200f, 100f), null, true);
            HudKit.Display(title);

            float substitute = fighter != null && fighter.Model != null ? fighter.Model.Stats.SubstituteEnergyCost : new FighterStats().SubstituteEnergyCost;
            CommandEntry[] gestures = CommandSheet.Gestures(substitute);
            const float step = 58f;
            float y = 318f;
            for (int i = 0; i < gestures.Length; i++, y -= step) AddCommandRow(p, i, gestures[i], y, Color.white);

            Color energy = fighter != null ? Color.Lerp(fighter.UiColor, Color.white, 0.35f) : new Color(0.6f, 0.9f, 1f);
            HudKit.Text(p, "TechHeader", "TECHNIQUES ÉQUIPÉES", 26, TextAnchor.MiddleLeft, center, new Vector2(150f, y), new Vector2(880f, 50f), new Color(1f, 1f, 1f, 0.55f), true);
            y -= step;
            for (int slot = 0; slot < 3; slot++, y -= step)
            {
                TechniqueDef def = fighter != null ? fighter.GetTechnique(slot) : null;
                float cost = fighter != null ? fighter.TechniqueCost(slot) : 0f;
                AddCommandRow(p, 10 + slot, CommandSheet.Technique(slot, def, cost), y, energy);
            }

            HudKit.Button(p, "Close", "FERMER", 40, center, new Vector2(0f, -436f), new Vector2(460f, 100f), new Color(0.95f, 0.35f, 0.15f, 0.95f), onClose);
            dim.transform.SetAsLastSibling();
            return dim.gameObject;
        }

        /// <summary>Une ligne de l'aide-mémoire : geste à droite d'une colonne dorée, effet à sa suite.</summary>
        static void AddCommandRow(Transform parent, int index, CommandEntry entry, float y, Color effectColor)
        {
            var center = new Vector2(0.5f, 0.5f);
            HudKit.Text(parent, "Input" + index, entry.Input, 30, TextAnchor.MiddleRight, center, new Vector2(-520f, y), new Vector2(420f, 50f), new Color(1f, 0.82f, 0.25f), true);
            HudKit.Text(parent, "Effect" + index, entry.Effect, 30, TextAnchor.MiddleLeft, center, new Vector2(150f, y), new Vector2(880f, 50f), effectColor, false);
        }

        /// <summary>Confirmation avant de rejouer ou de quitter depuis la pause : rappelle le score de manches perdu.</summary>
        void AskQuit(QuitAction action)
        {
            if (_match == null) return;
            int won = 0, lost = 0;
            if (_match.Set != null)
            {
                bool second = _match.LocalSlot == 1;
                won = second ? _match.Set.WinsB : _match.Set.WinsA;
                lost = second ? _match.Set.WinsA : _match.Set.WinsB;
            }
            ConfirmText text = QuitConfirm.ForFight(action, won, lost);
            UiModal.Show(_root, text.Title, text.Body, UiKit.Gold,
                new UiModalButton("ANNULER", UiKit.Neutral, null),
                new UiModalButton(text.ConfirmLabel, UiKit.Danger, () =>
                {
                    if (_match == null) return;
                    if (action == QuitAction.Restart) _match.Restart();
                    else _match.GoToMenu();
                }));
        }

        // ------------------------------------------------------------------ résultat

        /// <summary>
        /// Écran de résultat du set, mis en scène (<see cref="ResultTimeline"/>) : le titre tombe, les lignes (vainqueur, manches,
        /// combo, statistiques) se déroulent une à une avec leurs compteurs, le rang de combo est tamponné, puis REJOUER / MENU
        /// s'activent. Voile chaud en victoire, froid en défaite. Sans ressenti ou en mouvements réduits : tout s'affiche d'un
        /// coup, les boutons gardent leur délai.
        /// </summary>
        public void ShowResult(MatchOutcomeSummary o)
        {
            if (_resultPanel != null) { _resultPanel.SetActive(true); return; }
            SetCinematicMode(false);
            _controlsVisible = false;
            if (_pausePanel != null) _pausePanel.SetActive(false);

            int local = _match != null ? _match.LocalSlot : 0;
            int winner = MatchManager.WinnerOf(o);
            bool won = winner >= 0 && winner == local;
            Color veil = new Color(MangaTheme.Ink.r, MangaTheme.Ink.g, MangaTheme.Ink.b, won ? 0.45f : 0.6f);
            Image dim = HudKit.StretchImage(_root, "Result", veil);
            dim.raycastTarget = true;
            _resultPanel = dim.gameObject;
            Transform p = dim.transform;
            MangaTheme.ToneFill(p, "Tone", new Color(MangaTheme.Ink.r, MangaTheme.Ink.g, MangaTheme.Ink.b, 0.5f), 14f, new Vector2(2400f, 1080f));
            PageCase(p, new Vector2(0f, 30f), new Vector2(1760f, 720f), 0.8f);

            FighterController w = _match != null ? _match.Get(winner) : null;
            if (won)
            {
                // Bulle rouge derrière le titre de victoire : la couleur du vainqueur sur la planche.
                Image burst = HudKit.Image(p, "Burst", MangaTheme.FighterColor(w != null ? w.Slot : 0), new Vector2(0.5f, 0.5f), new Vector2(0f, 310f), new Vector2(820f, 230f), MangaTheme.Burst, new Vector2(0.5f, 0.5f));
                MangaTheme.Tilt(burst.rectTransform, -4f);
            }
            string title = winner < 0 ? "ÉGALITÉ" : won ? "VICTOIRE !" : "DÉFAITE";
            Color titleColor = won ? MangaTheme.Paper : MangaTheme.Ink;
            _resTitle = HudKit.Text(p, "Title", title, 130, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(1600f, 170f), titleColor, true);
            HudKit.Display(_resTitle);
            AddOutline(_resTitle, 4f);

            _resLineCount = 0;
            string sub = w != null ? w.DisplayName + " remporte le combat" : "Aucun vainqueur";
            AddResultLine(HudKit.Text(p, "Winner", sub.ToUpperInvariant(), 46, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 160f), new Vector2(1600f, 60f), MangaTheme.Ink, false, false));

            int roundsA = o.P1Rounds, roundsB = o.P2Rounds;
            string nameA = _match != null && _match.P1 != null ? _match.P1.DisplayName : "J1";
            string nameB = _match != null && _match.P2 != null ? _match.P2.DisplayName : "J2";
            AddResultLine(HudKit.Text(p, "Rounds", nameA + "   " + roundsA + "  -  " + roundsB + "   " + nameB, 54, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 84f), new Vector2(1600f, 70f), MangaTheme.Ink, false, false));

            FighterController me = _match != null ? _match.Get(local) : null;
            FighterModel mm = me != null ? me.Model : null;
            _resCombo = mm != null && mm.BestComboHits >= 2 ? mm.BestComboHits : 0;
            _resHits = mm != null ? mm.HitsLanded : 0;
            _resTaken = mm != null ? mm.HitsTaken : 0;
            _resGuards = mm != null ? mm.PerfectGuards : 0;
            _resComboShown = -1;
            _resStatsShown = -1;

            _resComboLine = _resLineCount;
            _resComboText = HudKit.Text(p, "Combo", "Meilleur combo : -", 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(1600f, 56f), MangaTheme.Ink, false, false);
            AddResultLine(_resComboText);
            string rank = _resCombo > 0 ? FighterPanel.RankText(mm.BestComboRank) : string.Empty;
            _resStamp = null;
            if (rank.Length > 0)
            {
                // Rang tamponné à droite du combo, légèrement de travers.
                _resStamp = HudKit.Text(p, "Rank", rank, 112, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(400f, 24f), new Vector2(160f, 130f),
                    FighterPanel.RankColor(mm.BestComboRank), true);
                HudKit.Display(_resStamp);
                _resStamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -9f);
                AddOutline(_resStamp, 4f);
            }
            _resStatsText = null;
            _resStatsLine = -1;
            if (mm != null)
            {
                _resStatsLine = _resLineCount;
                _resStatsText = HudKit.Text(p, "Stats", string.Empty, 32, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1700f, 46f), MangaTheme.InkSoft, false, false);
                AddResultLine(_resStatsText);
            }

            _resReplay = HudKit.Button(p, "Replay", "REJOUER", 46, new Vector2(0.5f, 0.5f), new Vector2(-300f, -200f), new Vector2(480f, 130f),
                MangaTheme.Red, () => { if (_match != null) _match.Restart(); });
            _resMenu = HudKit.Button(p, "Menu", "MENU", 46, new Vector2(0.5f, 0.5f), new Vector2(300f, -200f), new Vector2(480f, 130f),
                new Color(0.25f, 0.3f, 0.4f, 0.95f), () =>
                {
                    if (_match == null) return;
                    GameSession.LastOutcome = _match.IsFinished ? _match.Outcome : _match.BuildOutcome();
                    _match.GoToMenu();
                });
            // Inactifs tant que la mise en scène n'est pas finie : un appui en cours ne tombe pas sur REJOUER.
            _resReplay.interactable = false;
            _resMenu.interactable = false;
            _resultPanel.transform.SetAsLastSibling();

            _resStaged = FeelSettings.MotionAllowed;
            _resTime = 0f;
            _resRunning = true;
            _resStamped = false;
            ApplyResult();
        }

        void AddResultLine(Text line)
        {
            if (_resLineCount >= _resLines.Length) return;
            _resLines[_resLineCount] = line;
            _resLineHome[_resLineCount] = line.rectTransform.anchoredPosition;
            _resLineCount++;
        }

        void UpdateResult(float dt)
        {
            if (!_resRunning || _resultPanel == null || !_resultPanel.activeSelf) return;
            _resTime += dt;
            ApplyResult();
        }

        /// <summary>Applique la mise en scène à l'instant <c>_resTime</c> ; s'arrête d'elle-même une fois les boutons actifs.</summary>
        void ApplyResult()
        {
            float t = _resStaged ? _resTime : ResultTimeline.RevealEnd(_resLineCount);
            float ts = ResultTimeline.TitleScale(t);
            _resTitle.rectTransform.localScale = new Vector3(ts, ts, 1f);

            for (int i = 0; i < _resLineCount; i++)
            {
                Text line = _resLines[i];
                line.canvasRenderer.SetAlpha(ResultTimeline.LineAlpha(i, t));
                line.rectTransform.anchoredPosition = new Vector2(_resLineHome[i].x + ResultTimeline.LineOffset(i, t), _resLineHome[i].y);
            }

            // Compteurs : le texte n'est réécrit que lorsque la valeur affichée change.
            int combo = ResultTimeline.Count(_resCombo, t - ResultTimeline.LineStart(_resComboLine));
            if (combo != _resComboShown)
            {
                _resComboShown = combo;
                _resComboText.text = _resCombo > 0 ? "Meilleur combo : " + combo + " coups" : "Meilleur combo : -";
            }
            if (_resStatsText != null)
            {
                float since = t - ResultTimeline.LineStart(_resStatsLine);
                int hits = ResultTimeline.Count(_resHits, since), taken = ResultTimeline.Count(_resTaken, since), guards = ResultTimeline.Count(_resGuards, since);
                long key = ((long)hits << 40) | ((long)taken << 20) | (long)guards;
                if (key != _resStatsShown)
                {
                    _resStatsShown = key;
                    _resStatsText.text = "Coups portés " + hits + "   ·   reçus " + taken + "   ·   gardes parfaites " + guards;
                }
            }

            if (_resStamp != null)
            {
                float ss = ResultTimeline.StampScale(_resComboLine, t);
                _resStamp.canvasRenderer.SetAlpha(ss > 0f ? 1f : 0f);
                if (ss > 0f)
                {
                    _resStamp.rectTransform.localScale = new Vector3(ss, ss, 1f);
                    if (!_resStamped)
                    {
                        _resStamped = true;
                        if (_resStaged) AudioDirector.Sfx(SfxId.LightHit3, 0.6f, 0f);
                    }
                }
            }

            if (ResultTimeline.ButtonsEnabled(_resTime, _resLineCount, _resStaged))
            {
                _resReplay.interactable = true;
                _resMenu.interactable = true;
                _resRunning = false;
            }
        }
    }
}
