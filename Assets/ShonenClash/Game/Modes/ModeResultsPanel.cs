using ShonenClash.Game.Audio;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Modes
{
    /// <summary>
    /// Écran de résultats des modes Arcade et Survie, affiché au retour au menu (<see cref="ModeSession.PendingResult"/>) :
    /// titre, combattant, score, temps total, record, détail des combats ; « REJOUER » (même mode, même combattant) et « MENU ».
    /// </summary>
    public static class ModeResultsPanel
    {
        static Text _title, _who, _score, _time, _record;
        static UiList _list;

        public static GameObject Build(RectTransform container)
        {
            RectTransform root = UiKit.Stretch(container, "ModeResults");

            _title = UiKit.Title(root, "Title", string.Empty, 72, UiKit.Gold, TextAnchor.MiddleLeft);
            _title.rectTransform.anchorMin = new Vector2(0f, 1f); _title.rectTransform.anchorMax = new Vector2(1f, 1f);
            _title.rectTransform.offsetMin = new Vector2(340f, -128f); _title.rectTransform.offsetMax = new Vector2(-20f, -20f);

            // Colonne gauche : score et record.
            Image card = UiKit.Panel9(root, "Card", UiKit.Panel, true, UiKit.Gold);
            RectTransform c = card.rectTransform;
            c.anchorMin = new Vector2(0.02f, 0.2f); c.anchorMax = new Vector2(0.46f, 1f);
            c.offsetMin = Vector2.zero; c.offsetMax = new Vector2(0f, -150f);
            _who = UiKit.Label(c, "Who", string.Empty, 36, TextAnchor.UpperLeft, UiKit.TextDim, FontStyle.Bold);
            _who.rectTransform.offsetMin = new Vector2(30f, 0f); _who.rectTransform.offsetMax = new Vector2(-20f, -24f);
            _score = UiKit.Title(c, "Score", string.Empty, 110, UiKit.TextMain, TextAnchor.MiddleLeft);
            _score.rectTransform.anchorMin = new Vector2(0f, 0.42f); _score.rectTransform.anchorMax = new Vector2(1f, 0.82f);
            _score.rectTransform.offsetMin = new Vector2(30f, 0f); _score.rectTransform.offsetMax = new Vector2(-20f, 0f);
            _time = UiKit.Label(c, "Time", string.Empty, 34, TextAnchor.MiddleLeft, UiKit.TextMain, FontStyle.Bold);
            _time.rectTransform.anchorMin = new Vector2(0f, 0.28f); _time.rectTransform.anchorMax = new Vector2(1f, 0.42f);
            _time.rectTransform.offsetMin = new Vector2(30f, 0f); _time.rectTransform.offsetMax = new Vector2(-20f, 0f);
            _record = UiKit.Label(c, "Record", string.Empty, 32, TextAnchor.UpperLeft, UiKit.Gold, FontStyle.BoldAndItalic);
            _record.rectTransform.anchorMin = new Vector2(0f, 0f); _record.rectTransform.anchorMax = new Vector2(1f, 0.28f);
            _record.rectTransform.offsetMin = new Vector2(30f, 16f); _record.rectTransform.offsetMax = new Vector2(-20f, 0f);

            // Colonne droite : détail des combats.
            RectTransform listArea = UiKit.Anchored(root, "Details", new Vector2(0.48f, 0.2f), new Vector2(0.98f, 1f), 0f, 0f, 0f, 150f);
            Image listBg = UiKit.Panel9(listArea, "Bg", new Color(0.06f, 0.07f, 0.14f, 0.9f), true, UiKit.Neutral);
            listBg.rectTransform.anchorMin = Vector2.zero; listBg.rectTransform.anchorMax = Vector2.one;
            listBg.rectTransform.offsetMin = Vector2.zero; listBg.rectTransform.offsetMax = Vector2.zero;
            _list = UiKit.ScrollList(listArea, "List", 4f, 18f);

            // Boutons.
            UiButton menu = UiKit.Button(root, "Menu", "MENU", UiKit.Neutral, () => MenuShell.ShowPanel(MenuShell.Home), 44, SfxId.UiBack);
            Bottom(menu.Rect, 0.02f, 0.46f);
            UiButton replay = UiKit.Button(root, "Replay", "REJOUER", UiKit.Accent, Replay, 48, SfxId.UiConfirm);
            Bottom(replay.Rect, 0.48f, 0.98f);

            // Contenu rempli par OnShown, appelé par la coquille juste après la construction puis à chaque affichage.
            return root.gameObject;
        }

        static void Bottom(RectTransform rt, float xMin, float xMax)
        {
            rt.anchorMin = new Vector2(xMin, 0f); rt.anchorMax = new Vector2(xMax, 0f); rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(0f, 20f); rt.offsetMax = new Vector2(0f, 160f);
        }

        /// <summary>Remplit l'écran avec <see cref="ModeSession.LastResult"/> (à chaque affichage).</summary>
        public static void OnShown()
        {
            if (_title == null) return;
            ModeResult r = ModeSession.LastResult;
            if (r == null)
            {
                _title.text = "RÉSULTATS";
                _who.text = _score.text = _time.text = _record.text = string.Empty;
                ClearList();
                return;
            }
            _title.text = r.Title;
            _title.color = r.TitleColor;
            _who.text = (r.Mode == GameMode.Arcade ? "ARCADE  ·  " : "SURVIE  ·  ") + ModeSession.Name(r.CharacterId).ToUpperInvariant();
            _score.text = r.Score + "  <size=46>" + r.ScoreLabel + "</size>";
            _score.supportRichText = true;
            _time.text = "Temps total : " + ModeSession.FormatTime(r.TotalSeconds);
            _record.text = r.RecordLine ?? string.Empty;
            _record.color = r.NewRecord ? UiKit.Gold : UiKit.TextDim;

            ClearList();
            foreach (string line in r.Lines)
            {
                RectTransform item = _list.AddItem("Line", 54f);
                UiKit.Label(item, "Text", line, 30, TextAnchor.MiddleLeft, UiKit.TextMain);
            }
            _list.ScrollToTop();
            MenuBootstrap.SetBackgroundAccent(r.TitleColor);
            if (r.NewRecord) AudioDirector.Sfx(SfxId.LevelUp, 1f, 0f);
        }

        static void ClearList()
        {
            if (_list == null) return;
            for (int i = _list.Content.childCount - 1; i >= 0; i--) Object.Destroy(_list.Content.GetChild(i).gameObject);
        }

        static void Replay()
        {
            ModeResult r = ModeSession.LastResult;
            if (r == null) { MenuShell.ShowPanel(MenuShell.Home); return; }
            if (r.Mode == GameMode.Survival) ModeSession.StartSurvival(r.CharacterId);
            else ModeSession.StartArcade(r.CharacterId);
        }
    }
}
