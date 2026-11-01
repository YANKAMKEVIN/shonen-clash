using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Fond animé léger du menu : dégradé vertical, deux nappes de bandes diagonales qui défilent (textures répétées
    /// générées par code, aucun import) et halo de couleur d'accent. Une seule affectation de <c>uvRect</c>
    /// par nappe et par frame, aucune allocation.
    /// </summary>
    public sealed class MenuBackground : MonoBehaviour
    {
        RawImage _bandsWide, _bandsThin;
        Image _glow;
        Color _accent = new Color(0.97f, 0.36f, 0.14f, 1f);
        Color _accentTarget = new Color(0.97f, 0.36f, 0.14f, 1f);
        Rect _uvWide, _uvThin;

        public static MenuBackground Create(Transform canvas)
        {
            RectTransform root = UiKit.Stretch(canvas, "Background");
            root.SetAsFirstSibling();
            // Canvas imbriqué derrière le reste : l'animation du fond ne force pas la reconstruction des écrans.
            var nested = root.gameObject.AddComponent<Canvas>();
            nested.overrideSorting = true;
            nested.sortingOrder = -10;
            var bg = root.gameObject.AddComponent<MenuBackground>();
            bg.Build(root);
            return bg;
        }

        /// <summary>Couleur d'accent (halo et bandes fines) ; la transition est progressive.</summary>
        public void SetAccent(Color c) { _accentTarget = new Color(c.r, c.g, c.b, 1f); }

        void Build(RectTransform root)
        {
            // Dégradé vertical : bleu nuit en haut, violet profond en bas.
            var grad = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "MenuGradient" };
            var top = new Color(0.03f, 0.05f, 0.14f, 1f);
            var mid = new Color(0.10f, 0.07f, 0.24f, 1f);
            var bottom = new Color(0.20f, 0.07f, 0.20f, 1f);
            var px = new Color32[64];
            for (int i = 0; i < 64; i++)
            {
                float t = i / 63f;   // 0 = bas de la texture
                Color c = t > 0.5f ? Color.Lerp(mid, top, (t - 0.5f) * 2f) : Color.Lerp(bottom, mid, t * 2f);
                px[i] = c;
            }
            grad.SetPixels32(px);
            grad.Apply(false, true);
            var gradImg = UiKit.Fill(root, "Gradient", Color.white);
            gradImg.sprite = Sprite.Create(grad, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f), 100f);

            // Halo d'accent, à droite.
            RectTransform glowRt = UiKit.Place(root, "Glow", new Vector2(0.72f, 0.5f), Vector2.zero, new Vector2(1500f, 1500f));
            _glow = glowRt.gameObject.AddComponent<Image>();
            _glow.sprite = UiKit.Soft; _glow.raycastTarget = false;
            _glow.color = new Color(_accent.r, _accent.g, _accent.b, 0.38f);

            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            _bandsWide = MakeBands(root, "BandsWide", MakeStripeTexture(64, 22, 0.55f), new Color(1f, 1f, 1f, 0.05f), aspect, 1.7f);
            _bandsThin = MakeBands(root, "BandsThin", MakeStripeTexture(64, 6, 0.9f), new Color(_accent.r, _accent.g, _accent.b, 0.16f), aspect, 3.4f);
            _uvWide = _bandsWide.uvRect; _uvThin = _bandsThin.uvRect;
        }

        static RawImage MakeBands(RectTransform root, string name, Texture2D tex, Color color, float aspect, float tilesHigh)
        {
            RectTransform rt = UiKit.Stretch(root, name);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = tex; raw.color = color; raw.raycastTarget = false;
            raw.uvRect = new Rect(0f, 0f, tilesHigh * aspect, tilesHigh);
            return raw;
        }

        /// <summary>Texture répétable de bandes diagonales (période <paramref name="period"/> px sur x + y).</summary>
        static Texture2D MakeStripeTexture(int size, int bandWidth, float softness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "MenuStripes" };
            var px = new Color32[size * size];
            float period = size;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float p = (x + y) % period;                 // position dans la période
                    float edge = Mathf.Max(0.75f, bandWidth * softness * 0.5f);
                    float a = Mathf.Clamp01(Mathf.Min(p, bandWidth - p) / edge + 0.001f);
                    if (p >= bandWidth) a = 0f;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _uvWide.x += dt * 0.035f; _uvWide.y -= dt * 0.035f;
            if (_uvWide.x > 1000f) { _uvWide.x = 0f; _uvWide.y = 0f; }
            _uvThin.x -= dt * 0.06f; _uvThin.y += dt * 0.06f;
            if (_uvThin.x < -1000f) { _uvThin.x = 0f; _uvThin.y = 0f; }
            _bandsWide.uvRect = _uvWide;
            _bandsThin.uvRect = _uvThin;

            if (_accent != _accentTarget)
            {
                _accent = Color.Lerp(_accent, _accentTarget, Mathf.Min(1f, dt * 5f));
                if (Mathf.Abs(_accent.r - _accentTarget.r) + Mathf.Abs(_accent.g - _accentTarget.g) + Mathf.Abs(_accent.b - _accentTarget.b) < 0.004f) _accent = _accentTarget;
                _bandsThin.color = new Color(_accent.r, _accent.g, _accent.b, 0.16f);
            }
            float pulse = 0.34f + 0.06f * Mathf.Sin(Time.unscaledTime * 1.2f);
            _glow.color = new Color(_accent.r, _accent.g, _accent.b, pulse);
        }
    }
}
