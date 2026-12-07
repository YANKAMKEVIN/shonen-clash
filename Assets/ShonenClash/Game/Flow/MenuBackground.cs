using ShonenClash.Game.Theme;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Fond du menu : une page de manga. Papier blanc, trame en dégradé au pied de la page et en haut à droite, filet
    /// d'encre de marge. Fond statique (aucune mise à jour par image) : le mouvement au repos est porté par l'écran titre
    /// (traits de concentration, onomatopée qui vibre). Canvas imbriqué derrière le reste.
    /// </summary>
    public sealed class MenuBackground : MonoBehaviour
    {
        Color _accent = MangaTheme.Red;

        public static MenuBackground Create(Transform canvas)
        {
            RectTransform root = UiKit.Stretch(canvas, "Background");
            root.SetAsFirstSibling();
            var nested = root.gameObject.AddComponent<Canvas>();
            nested.overrideSorting = true;
            nested.sortingOrder = -10;
            var bg = root.gameObject.AddComponent<MenuBackground>();
            bg.Build(root);
            return bg;
        }

        /// <summary>Couleur d'accent de l'écran courant (gardée pour l'API ; la page reste en noir et blanc).</summary>
        public void SetAccent(Color c) { _accent = c; }

        /// <summary>Dernier accent demandé.</summary>
        public Color Accent => _accent;

        void Build(RectTransform root)
        {
            UiKit.Fill(root, "Paper", MangaTheme.Paper);
            Color tone = new Color(MangaTheme.Ink.r, MangaTheme.Ink.g, MangaTheme.Ink.b, 0.16f);

            // Trame en dégradé au pied de la page.
            RectTransform foot = UiKit.Anchored(root, "FootTone", new Vector2(0f, 0f), new Vector2(1f, 0.22f));
            var footRaw = foot.gameObject.AddComponent<RawImage>();
            footRaw.texture = MangaTheme.HalftoneRamp; footRaw.color = tone; footRaw.raycastTarget = false;
            footRaw.uvRect = new Rect(0f, 0f, 1920f / 32f, 1f);

            // Trame en haut à droite, retournée (pleine en haut).
            RectTransform corner = UiKit.Anchored(root, "CornerTone", new Vector2(0.55f, 0.82f), new Vector2(1f, 1f));
            var cornerRaw = corner.gameObject.AddComponent<RawImage>();
            cornerRaw.texture = MangaTheme.HalftoneRamp; cornerRaw.color = new Color(tone.r, tone.g, tone.b, 0.10f); cornerRaw.raycastTarget = false;
            cornerRaw.uvRect = new Rect(0f, 1f, 864f / 32f, -1f);
        }
    }
}
