using ShonenClash.Core;
using ShonenClash.Core.Modes;
using ShonenClash.Core.Progression;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Modes
{
    /// <summary>
    /// Écran « ARCADE » du menu : choix du combattant (grille), puis « TOUR DES MONDES » (8 combats) ou « SURVIE »
    /// (adversaires sans fin). Affiche le record Arcade du personnage choisi et le record de Survie.
    /// </summary>
    public static class ArcadePanel
    {
        static CharacterGrid _grid;
        static Text _name, _arcadeRecord, _survivalRecord;
        static Image _disc;
        static string _characterId;

        public static GameObject Build(RectTransform container)
        {
            RectTransform root = UiKit.Stretch(container, "Arcade");
            if (string.IsNullOrEmpty(_characterId)) _characterId = MenuPrefs.LastP1;

            Text title = UiKit.Title(root, "Title", "ARCADE", 70, UiKit.TextMain, TextAnchor.MiddleLeft);
            title.rectTransform.anchorMin = new Vector2(0f, 1f); title.rectTransform.anchorMax = new Vector2(0.6f, 1f);
            title.rectTransform.offsetMin = new Vector2(340f, -128f); title.rectTransform.offsetMax = new Vector2(0f, -20f);

            RectTransform gridArea = UiKit.Anchored(root, "Grid", new Vector2(0f, 0f), new Vector2(0.60f, 1f), 10f, 10f, 8f, 136f);
            _grid = CharacterGrid.Build(gridArea, _characterId, OnPicked);

            RectTransform side = UiKit.Anchored(root, "Side", new Vector2(0.61f, 0f), new Vector2(1f, 1f), 6f, 10f, 4f, 20f);

            // Carte du combattant choisi et records.
            Image card = UiKit.Panel9(side, "Card", UiKit.Panel, true, UiKit.Gold);
            RectTransform c = card.rectTransform;
            c.anchorMin = new Vector2(0f, 1f); c.anchorMax = new Vector2(1f, 1f); c.pivot = new Vector2(0.5f, 1f);
            c.offsetMin = new Vector2(0f, -330f); c.offsetMax = Vector2.zero;
            _disc = UiKit.Disc(c, "Disc", Color.gray, 110f);
            _disc.rectTransform.anchorMin = new Vector2(0f, 1f); _disc.rectTransform.anchorMax = new Vector2(0f, 1f);
            _disc.rectTransform.pivot = new Vector2(0f, 1f); _disc.rectTransform.anchoredPosition = new Vector2(24f, -22f);
            _name = UiKit.Label(c, "Name", string.Empty, 46, TextAnchor.UpperLeft, UiKit.TextMain, FontStyle.BoldAndItalic);
            _name.rectTransform.offsetMin = new Vector2(156f, 0f); _name.rectTransform.offsetMax = new Vector2(-16f, -38f);
            _arcadeRecord = UiKit.Label(c, "ArcadeRecord", string.Empty, 32, TextAnchor.UpperLeft, UiKit.Gold, FontStyle.Bold);
            _arcadeRecord.rectTransform.offsetMin = new Vector2(28f, 0f); _arcadeRecord.rectTransform.offsetMax = new Vector2(-16f, -150f);
            _arcadeRecord.lineSpacing = 1.15f;
            _survivalRecord = UiKit.Label(c, "SurvivalRecord", string.Empty, 28, TextAnchor.LowerLeft, UiKit.Cyan, FontStyle.Bold);
            _survivalRecord.rectTransform.offsetMin = new Vector2(28f, 18f); _survivalRecord.rectTransform.offsetMax = new Vector2(-16f, 0f);

            // Boutons de lancement.
            UiButton tour = UiKit.Button(side, "Tour", "TOUR DES MONDES", UiKit.Accent, StartArcade, 50, SfxId.UiConfirm);
            Row(tour.Rect, 350f, 150f);
            Text tourSub = UiKit.Label(tour.Rect, "Sub", "8 combats  ·  5 arènes  ·  1 continue", 24, TextAnchor.LowerCenter, UiKit.Ink, FontStyle.Bold);
            tourSub.rectTransform.offsetMin = new Vector2(0f, 10f);
            tour.Label.rectTransform.offsetMin = new Vector2(12f, 30f);

            UiButton survival = UiKit.Button(side, "Survival", "SURVIE", new Color(0.12f, 0.50f, 0.78f, 1f), StartSurvival, 46, SfxId.UiConfirm);
            Row(survival.Rect, 518f, 130f);
            Text survSub = UiKit.Label(survival.Rect, "Sub", "une barre de vie  ·  adversaires sans fin", 24, TextAnchor.LowerCenter, UiKit.Ink, FontStyle.Bold);
            survSub.rectTransform.offsetMin = new Vector2(0f, 8f);
            survival.Label.rectTransform.offsetMin = new Vector2(12f, 26f);

            Refresh();
            return root.gameObject;
        }

        static void Row(RectTransform rt, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(0f, -(top + height)); rt.offsetMax = new Vector2(0f, -top);
        }

        static void OnPicked(CharacterData c)
        {
            _characterId = c.Id;
            Refresh();
        }

        /// <summary>Appelé à chaque affichage (records à jour après une tournée).</summary>
        public static void Refresh()
        {
            if (_grid == null || _name == null) return;
            CharacterData c = _grid.Selected;
            _characterId = c.Id;
            _disc.color = UiKit.PanelFill(UiKit.ToColor(c.EnergyColor));
            _name.text = c.DisplayName.ToUpperInvariant() + "\n<size=26>" + SelectPanel.UniverseName(c.Universe) + "  ·  " + SelectPanel.ArchetypeName(c.Archetype) + "</size>";
            _name.supportRichText = true;
            ModeRecords m = MenuBootstrap.Profile.Modes;
            int best = m.ArcadeBestFor(c.Id);
            _arcadeRecord.text = "Record Arcade : " + (best > 0 ? best.ToString() : "-") + "\nTournées terminées : " + m.ArcadeClears;
            _survivalRecord.text = m.SurvivalBestWins > 0 || m.SurvivalBestDamage > 0
                ? "Survie : " + m.SurvivalBestWins + " victoire(s), " + m.SurvivalBestDamage + " dégâts (" + ModeSession.Name(m.SurvivalBestCharacter) + ")"
                : "Survie : aucun record";
            MenuBootstrap.SetBackgroundAccent(UiKit.ToColor(c.EnergyColor));
        }

        static void StartArcade() => ModeSession.StartArcade(_characterId ?? Roster.Kevin);
        static void StartSurvival() => ModeSession.StartSurvival(_characterId ?? Roster.Kevin);
    }
}
