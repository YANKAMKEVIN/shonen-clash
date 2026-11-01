using System.Collections.Generic;
using ShonenClash.Core;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Modes
{
    /// <summary>
    /// Écran « ENTRAÎNEMENT » du menu : choix du combattant (grille) et du personnage du mannequin, puis lancement dans
    /// l'arène du Noyau. Le comportement du mannequin se règle ensuite dans l'arène (panneau dépliable en haut).
    /// </summary>
    public static class TrainingPanel
    {
        static CharacterGrid _grid;
        static Text _dummyName;
        static int _dummy;
        static IReadOnlyList<CharacterData> _roster;

        public static GameObject Build(RectTransform container)
        {
            _roster = Roster.Playable;
            RectTransform root = UiKit.Stretch(container, "Training");

            Text title = UiKit.Title(root, "Title", "ENTRAÎNEMENT", 70, UiKit.TextMain, TextAnchor.MiddleLeft);
            title.rectTransform.anchorMin = new Vector2(0f, 1f); title.rectTransform.anchorMax = new Vector2(0.6f, 1f);
            title.rectTransform.offsetMin = new Vector2(340f, -128f); title.rectTransform.offsetMax = new Vector2(0f, -20f);

            RectTransform gridArea = UiKit.Anchored(root, "Grid", new Vector2(0f, 0f), new Vector2(0.60f, 1f), 10f, 10f, 8f, 136f);
            _grid = CharacterGrid.Build(gridArea, ModeSession.TrainingCharacterId, c => MenuBootstrap.SetBackgroundAccent(UiKit.ToColor(c.EnergyColor)));

            RectTransform side = UiKit.Anchored(root, "Side", new Vector2(0.61f, 0f), new Vector2(1f, 1f), 6f, 10f, 4f, 20f);

            Image info = UiKit.Panel9(side, "Info", UiKit.Panel, true, UiKit.Cyan);
            Row(info.rectTransform, 0f, 330f);
            Text text = UiKit.Label(info.transform, "Text",
                "Arène du Noyau, sans chrono.\nPV infinis, énergie infinie,\njauge d'ultime pleine.\n\nRègle le mannequin dans l'arène\n(panneau en haut de l'écran).",
                30, TextAnchor.MiddleLeft, UiKit.TextMain);
            text.rectTransform.offsetMin = new Vector2(28f, 10f); text.rectTransform.offsetMax = new Vector2(-16f, -10f);

            // Personnage du mannequin : < NOM >
            Text cap = UiKit.Label(side, "DummyCaption", "MANNEQUIN", 26, TextAnchor.LowerLeft, UiKit.TextDim, FontStyle.Bold);
            Row(cap.rectTransform, 344f, 40f);
            cap.rectTransform.offsetMin = new Vector2(8f, cap.rectTransform.offsetMin.y);
            RectTransform row = UiKit.NewRect(side, "Dummy");
            Row(row, 390f, UiKit.MinTouch);
            UiButton prev = UiKit.Button(row, "Prev", "<", UiKit.Neutral, () => Cycle(-1), 44);
            prev.Rect.anchorMin = new Vector2(0f, 0f); prev.Rect.anchorMax = new Vector2(0f, 1f); prev.Rect.pivot = new Vector2(0f, 0.5f);
            prev.Rect.offsetMin = Vector2.zero; prev.Rect.offsetMax = new Vector2(UiKit.MinTouch, 0f);
            UiButton next = UiKit.Button(row, "Next", ">", UiKit.Neutral, () => Cycle(1), 44);
            next.Rect.anchorMin = new Vector2(1f, 0f); next.Rect.anchorMax = new Vector2(1f, 1f); next.Rect.pivot = new Vector2(1f, 0.5f);
            next.Rect.offsetMin = new Vector2(-UiKit.MinTouch, 0f); next.Rect.offsetMax = Vector2.zero;
            Image mid = UiKit.Panel9(row, "Name", UiKit.PanelLight, true, UiKit.Cyan);
            mid.rectTransform.anchorMin = Vector2.zero; mid.rectTransform.anchorMax = Vector2.one;
            mid.rectTransform.offsetMin = new Vector2(UiKit.MinTouch + 6f, 0f); mid.rectTransform.offsetMax = new Vector2(-(UiKit.MinTouch + 6f), 0f);
            _dummyName = UiKit.Label(mid.transform, "Text", string.Empty, 32, TextAnchor.MiddleCenter, UiKit.TextMain, FontStyle.BoldAndItalic);

            UiButton go = UiKit.Button(side, "Go", "S'ENTRAÎNER", UiKit.Accent, Start, 60, SfxId.UiConfirm);
            RectTransform g = go.Rect;
            g.anchorMin = new Vector2(0f, 0f); g.anchorMax = new Vector2(1f, 0f); g.pivot = new Vector2(0.5f, 0f);
            g.offsetMin = Vector2.zero; g.offsetMax = new Vector2(0f, 140f);

            _dummy = IndexOf(ModeSession.TrainingDummyId);
            Refresh();
            return root.gameObject;
        }

        static void Row(RectTransform rt, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(0f, -(top + height)); rt.offsetMax = new Vector2(0f, -top);
        }

        static int IndexOf(string id)
        {
            for (int i = 0; i < _roster.Count; i++) if (_roster[i].Id == id) return i;
            return 0;
        }

        static void Cycle(int delta)
        {
            _dummy = (_dummy + delta + _roster.Count) % _roster.Count;
            Refresh();
        }

        public static void Refresh()
        {
            if (_dummyName == null) return;
            _dummyName.text = _roster[_dummy].DisplayName.ToUpperInvariant();
            if (_grid != null) MenuBootstrap.SetBackgroundAccent(UiKit.ToColor(_grid.Selected.EnergyColor));
        }

        static void Start() => ModeSession.StartTraining(_grid.Selected.Id, _roster[_dummy].Id);
    }
}
