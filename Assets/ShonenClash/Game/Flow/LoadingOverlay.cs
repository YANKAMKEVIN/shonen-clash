using System.Collections;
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
            Image bg = UiKit.Fill(root, "Black", new Color(0.015f, 0.012f, 0.035f, 1f), raycast: true);

            // Halo violet derrière l'étoile, puis l'étoile elle-même.
            RectTransform halo = UiKit.Place(root, "Halo", new Vector2(0.5f, 0.54f), Vector2.zero, new Vector2(620f, 620f));
            _haloImage = halo.gameObject.AddComponent<Image>();
            _haloImage.sprite = UiKit.Soft;
            _haloImage.raycastTarget = false;
            _haloImage.color = new Color(0.55f, 0.30f, 1f, 0.45f);
            _halo = halo;

            RectTransform star = UiKit.Place(root, "Star", new Vector2(0.5f, 0.54f), Vector2.zero, new Vector2(240f, 240f));
            _starImage = star.gameObject.AddComponent<Image>();
            _starImage.sprite = BrandStar.MakeSprite(128);
            _starImage.raycastTarget = false;
            _starImage.color = new Color(0.86f, 0.74f, 1f, 1f);
            _star = star;

            _label = UiKit.Title(root, "Label", "Chargement…", 44, UiKit.TextDim, TextAnchor.MiddleCenter);
            RectTransform lr = _label.rectTransform;
            lr.anchorMin = new Vector2(0.2f, 0.18f); lr.anchorMax = new Vector2(0.8f, 0.28f);
            lr.offsetMin = Vector2.zero; lr.offsetMax = Vector2.zero;

            Apply();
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
            _halo.localScale = new Vector3(0.9f + 0.25f * pulse, 0.9f + 0.25f * pulse, 1f);
            _haloImage.color = new Color(0.55f, 0.30f, 1f, 0.30f + 0.25f * pulse);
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
