using System.Collections;
using ShonenClash.Game.Theme;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Forme de l'étoile à quatre branches du Noyau (identité visuelle du jeu). Une seule définition, partagée par
    /// l'écran de chargement (runtime) et le générateur d'icône (éditeur) : <c>|x|^p + |y|^p = 1</c>, avec p &lt; 1,
    /// ce qui donne quatre pointes effilées aux flancs creusés.
    /// </summary>
    public static class BrandStar
    {
        /// <summary>Exposant de la courbe (plus petit = pointes plus fines).</summary>
        public const float Exponent = 0.55f;

        /// <summary>Champ de l'étoile en coordonnées normalisées (rayon 1 = pointe) : 1 sur le contour, &lt; 1 dedans, &gt; 1 dehors.</summary>
        public static float Field(float nx, float ny)
        {
            return Mathf.Pow(Mathf.Abs(nx), Exponent) + Mathf.Pow(Mathf.Abs(ny), Exponent);
        }

        /// <summary>Couverture antialiasée (0 à 1) ; <paramref name="soft"/> = largeur de la transition dans l'unité du champ.</summary>
        public static float Coverage(float nx, float ny, float soft = 0.05f)
        {
            return Mathf.Clamp01((1f - Field(nx, ny)) / soft + 0.5f);
        }

        /// <summary>Sprite blanc de l'étoile (alpha = couverture), à teinter par Image.color. Généré par code, aucun import.</summary>
        public static Sprite MakeSprite(int size = 128)
        {
            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - half) / (half - 1f);
                    float ny = (y + 0.5f - half) / (half - 1f);
                    // Doux au centre, net sur les bords : le contour est resserré en fonction de la définition.
                    float a = Coverage(nx, ny, 8f / size);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "BrandStar" };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    /// <summary>
    /// Écran de chargement : Canvas noir à fondu (0,25 s) portant l'étoile du Noyau qui pulse et le texte
    /// « Chargement… ». Il survit aux changements de scène (DontDestroyOnLoad) et se pilote par deux appels
    /// statiques, utilisables par tous les modules : <see cref="Show"/> avant de charger une scène, <see cref="Hide"/>
    /// une fois la nouvelle scène prête. <see cref="Hide"/> ne crée jamais l'écran (inoffensif s'il n'a pas servi).
    /// Pour charger une scène avec fondu, voir <see cref="SceneFlow"/>.
    /// Avant un combat, <see cref="SetPoster"/> ajoute l'affiche : les deux noms aux couleurs d'énergie de part et d'autre
    /// de l'étoile (« VS »), le nom de l'arène et une astuce de jeu ; <see cref="ClearPoster"/> revient à l'écran simple.
    /// </summary>
    public sealed class LoadingOverlay : MonoBehaviour
    {
        /// <summary>Durée d'un fondu (entrée ou sortie), en secondes réelles.</summary>
        public const float FadeSeconds = 0.25f;

        static LoadingOverlay _instance;

        CanvasGroup _group;
        RectTransform _star, _halo;
        Image _starImage, _haloImage;
        Text _label;
        GameObject _posterGlows, _posterTexts;   // halos sous l'étoile, textes par-dessus
        Text _posterLeft, _posterRight, _posterArena, _posterTip;
        Image _posterGlowLeft, _posterGlowRight;
        float _alpha;
        float _target;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _instance = null; }

        /// <summary>Vrai tant que l'écran est visible ou en train de s'afficher (fondu d'entrée inclus).</summary>
        public static bool IsShown => _instance != null && _instance._target > 0.5f;

        /// <summary>Vrai quand l'écran couvre entièrement l'image : on peut alors charger sans que le joueur voie le saut.</summary>
        public static bool IsOpaque => _instance != null && _instance._alpha >= 0.999f;

        /// <summary>Affiche l'écran en fondu (ou d'un coup avec <paramref name="instant"/>, pour couvrir une image déjà prête).</summary>
        public static void Show(bool instant = false)
        {
            LoadingOverlay o = Instance;
            o._target = 1f;
            if (instant) o._alpha = 1f;
            o.Apply();
            o.enabled = true;
        }

        /// <summary>
        /// Affiche du prochain combat (à appeler avant <see cref="Show"/>) : noms déjà en capitales, couleurs d'énergie,
        /// nom de l'arène et astuce. Reste en place jusqu'à <see cref="ClearPoster"/>.
        /// </summary>
        public static void SetPoster(string leftName, Color leftColor, string rightName, Color rightColor, string arenaName, string tip)
        {
            LoadingOverlay o = Instance;
            o._posterLeft.text = leftName;
            o._posterLeft.color = MangaTheme.Ink;
            o._posterLeft.fontSize = ShonenClash.Core.Ux.FightPoster.NameFontSize(leftName);
            o._posterRight.text = rightName;
            o._posterRight.color = MangaTheme.Ink;
            o._posterRight.fontSize = ShonenClash.Core.Ux.FightPoster.NameFontSize(rightName);
            // Planche manga : une bulle par combattant, à sa couleur de côté (rouge à gauche, jaune à droite).
            o._posterGlowLeft.color = MangaTheme.FighterColor(0);
            o._posterGlowRight.color = MangaTheme.FighterColor(1);
            o._posterArena.text = string.IsNullOrEmpty(arenaName) ? string.Empty : "ARÈNE  ·  " + arenaName.ToUpperInvariant();
            o._posterTip.text = string.IsNullOrEmpty(tip) ? string.Empty : "Astuce : " + tip;
            o._posterGlows.SetActive(true);
            o._posterTexts.SetActive(true);
        }

        /// <summary>Retire l'affiche (chargement d'une scène qui n'est pas un combat). Sans effet si l'écran n'existe pas.</summary>
        public static void ClearPoster()
        {
            if (_instance == null || _instance._posterGlows == null) return;
            _instance._posterGlows.SetActive(false);
            _instance._posterTexts.SetActive(false);
        }

        /// <summary>Masque l'écran en fondu. Sans effet si l'écran n'a jamais été affiché.</summary>
        public static void Hide()
        {
            if (_instance == null) return;
            _instance._target = 0f;
        }

        /// <summary>Hôte de coroutines qui survit aux scènes (utilisé par <see cref="SceneFlow"/>).</summary>
        internal static MonoBehaviour Host => Instance;

        static LoadingOverlay Instance
        {
            get
            {
                if (_instance != null) return _instance;
                var go = new GameObject("LoadingOverlay");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<LoadingOverlay>();
                _instance.Build();
                return _instance;
            }
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = short.MaxValue;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = MenuShell.ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;

            var root = (RectTransform)transform;
            // Page de manga : papier, traits de concentration vers l'étoile.
            UiKit.Fill(root, "Paper", MangaTheme.Paper, raycast: true);
            RectTransform focus = UiKit.Place(root, "FocusLines", new Vector2(0.5f, 0.54f), Vector2.zero, new Vector2(2400f, 2400f));
            focus.pivot = new Vector2(0.5f, 0.5f);
            var focusRaw = focus.gameObject.AddComponent<RawImage>();
            focusRaw.texture = MangaTheme.FocusLines(0); focusRaw.color = MangaTheme.Ink; focusRaw.raycastTarget = false;

            // Affiche du combat (masquée par défaut) : halos aux couleurs d'énergie sous l'étoile, textes au-dessus d'elle.
            _posterGlows = UiKit.Stretch(root, "PosterGlows").gameObject;
            _posterGlowLeft = PosterGlow(_posterGlows.transform, "GlowLeft", 0.24f);
            _posterGlowRight = PosterGlow(_posterGlows.transform, "GlowRight", 0.76f);
            _posterGlows.SetActive(false);

            // Halo violet derrière l'étoile, puis l'étoile elle-même.
            RectTransform halo = UiKit.Place(root, "Halo", new Vector2(0.5f, 0.54f), Vector2.zero, new Vector2(620f, 620f));
            _haloImage = halo.gameObject.AddComponent<Image>();
            _haloImage.sprite = MangaTheme.Burst;
            _haloImage.raycastTarget = false;
            _haloImage.color = MangaTheme.Yellow;
            _halo = halo;

            RectTransform star = UiKit.Place(root, "Star", new Vector2(0.5f, 0.54f), Vector2.zero, new Vector2(240f, 240f));
            _starImage = star.gameObject.AddComponent<Image>();
            _starImage.sprite = BrandStar.MakeSprite(128);
            _starImage.raycastTarget = false;
            _starImage.color = MangaTheme.Ink;
            _star = star;

            _label = UiKit.Title(root, "Label", "Chargement…", 44, UiKit.TextDim, TextAnchor.MiddleCenter);
            RectTransform lr = _label.rectTransform;
            lr.anchorMin = new Vector2(0.2f, 0.18f); lr.anchorMax = new Vector2(0.8f, 0.28f);
            lr.offsetMin = Vector2.zero; lr.offsetMax = Vector2.zero;

            // Textes de l'affiche, dans un second conteneur créé après l'étoile (donc dessiné par-dessus).
            RectTransform texts = UiKit.Stretch(root, "PosterTexts");
            _posterLeft = PosterText(texts, "Left", 0.03f, 0.43f, 0.41f, 0.65f, 120, TextAnchor.MiddleRight, true);
            _posterRight = PosterText(texts, "Right", 0.59f, 0.43f, 0.97f, 0.65f, 120, TextAnchor.MiddleLeft, true);
            Text vs = PosterText(texts, "Vs", 0.42f, 0.46f, 0.58f, 0.62f, 84, TextAnchor.MiddleCenter, true);
            vs.text = "VS";
            _posterArena = PosterText(texts, "Arena", 0.1f, 0.30f, 0.9f, 0.37f, 38, TextAnchor.MiddleCenter, false);
            _posterArena.color = MangaTheme.InkSoft;
            _posterArena.fontStyle = FontStyle.BoldAndItalic;
            _posterTip = PosterText(texts, "Tip", 0.08f, 0.07f, 0.92f, 0.16f, 32, TextAnchor.MiddleCenter, false);
            _posterTip.color = UiKit.TextMain;
            _posterTexts = texts.gameObject;
            _posterTexts.SetActive(false);

            Apply();
        }

        static Image PosterGlow(Transform parent, string name, float x)
        {
            RectTransform rt = UiKit.Place(parent, name, new Vector2(x, 0.54f), Vector2.zero, new Vector2(900f, 560f));
            rt.pivot = new Vector2(0.5f, 0.5f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = MangaTheme.Burst;
            img.raycastTarget = false;
            rt.sizeDelta = new Vector2(620f, 620f);
            return img;
        }

        static Text PosterText(Transform parent, string name, float xMin, float yMin, float xMax, float yMax, int size, TextAnchor align, bool title)
        {
            Text t = title ? UiKit.Title(parent, name, string.Empty, size, UiKit.TextMain, align) : UiKit.Label(parent, name, string.Empty, size, align, UiKit.TextMain);
            RectTransform rt = t.rectTransform;
            rt.anchorMin = new Vector2(xMin, yMin); rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return t;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.1f) dt = 0.1f;   // une image longue (chargement) ne doit pas avaler le fondu
            if (!Mathf.Approximately(_alpha, _target))
                _alpha = Mathf.MoveTowards(_alpha, _target, dt / FadeSeconds);

            if (_alpha <= 0f && _target <= 0f)
            {
                Apply();
                enabled = false;   // plus rien à animer ; Show() le réactive
                return;
            }

            // Pulsation de l'étoile : échelle, luminosité du halo, clignotement doux du texte.
            float t = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 4.2f);
            float s = 0.88f + 0.22f * pulse;
            _star.localScale = new Vector3(s, s, 1f);
            _star.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.3f) * 4f);
            _halo.localScale = new Vector3(0.9f + 0.12f * pulse, 0.9f + 0.12f * pulse, 1f);
            Color lc = _label.color;
            lc.a = 0.65f + 0.35f * (0.5f + 0.5f * Mathf.Sin(t * 2.6f));
            _label.color = lc;
            Apply();
        }

        void Apply()
        {
            if (_group == null) return;
            _group.alpha = _alpha;
            _group.blocksRaycasts = _alpha > 0.01f;   // pendant le fondu, les touches ne traversent pas
        }
    }
}
