using System;
using System.Collections.Generic;
using ShonenClash.Core;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Modes
{
    /// <summary>
    /// Grille de choix d'un combattant (roster jouable), réutilisable par les écrans des modes : carte à pastille d'énergie,
    /// nom, univers et archétype (même style que <see cref="SelectPanel"/>, sans le modifier), une seule sélection.
    /// </summary>
    public sealed class CharacterGrid
    {
        readonly List<UiButton> _cards = new List<UiButton>();
        readonly IReadOnlyList<CharacterData> _roster;
        readonly Action<CharacterData> _onSelected;

        public int SelectedIndex { get; private set; }
        public CharacterData Selected => _roster[SelectedIndex];

        CharacterGrid(IReadOnlyList<CharacterData> roster, Action<CharacterData> onSelected)
        {
            _roster = roster;
            _onSelected = onSelected;
        }

        /// <summary>Construit la grille dans <paramref name="area"/> (remplie entièrement) et sélectionne <paramref name="selectedId"/>.</summary>
        public static CharacterGrid Build(RectTransform area, string selectedId, Action<CharacterData> onSelected, int columns = 3)
        {
            var grid = new CharacterGrid(Roster.Playable, onSelected);
            int n = grid._roster.Count;
            int rows = Mathf.Max(1, (n + columns - 1) / columns);
            for (int i = 0; i < n; i++)
            {
                int index = i;
                int col = i % columns, row = i / columns;
                CharacterData c = grid._roster[i];
                Color energy = UiKit.ToColor(c.EnergyColor);

                UiButton b = UiKit.Button(area, "Card_" + c.Id, string.Empty, new Color(0.10f, 0.11f, 0.22f, 0.96f), () => grid.Select(index, true), 30);
                b.SetAccent(energy);
                RectTransform rt = b.Rect;
                rt.anchorMin = new Vector2(col / (float)columns, 1f - (row + 1) / (float)rows);
                rt.anchorMax = new Vector2((col + 1) / (float)columns, 1f - row / (float)rows);
                rt.offsetMin = new Vector2(7f, 7f); rt.offsetMax = new Vector2(-7f, -7f);

                Image disc = UiKit.Disc(rt, "Disc", energy, 96f);
                disc.rectTransform.anchorMin = new Vector2(0f, 0.5f); disc.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                disc.rectTransform.pivot = new Vector2(0f, 0.5f); disc.rectTransform.anchoredPosition = new Vector2(18f, 0f);
                Text initial = UiKit.Title(disc.transform, "Initial", Initial(c), 64, Color.white, TextAnchor.MiddleCenter);
                initial.rectTransform.offsetMin = new Vector2(0f, 4f);

                RectTransform texts = UiKit.Stretch(rt, "Texts", 126f, 8f, 8f, 8f);
                Text name = UiKit.Label(texts, "Name", c.DisplayName.ToUpperInvariant(), 32, TextAnchor.LowerLeft, UiKit.TextMain, FontStyle.BoldAndItalic);
                name.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                name.resizeTextForBestFit = true; name.resizeTextMinSize = 20; name.resizeTextMaxSize = 32;
                name.verticalOverflow = VerticalWrapMode.Truncate;
                Text sub = UiKit.Label(texts, "Sub", SelectPanel.UniverseName(c.Universe) + "  ·  " + SelectPanel.ArchetypeName(c.Archetype), 24,
                    TextAnchor.UpperLeft, UiKit.TextDim);
                sub.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                grid._cards.Add(b);
            }
            grid.Select(Mathf.Max(0, grid.IndexOf(selectedId)), false);
            return grid;
        }

        int IndexOf(string id)
        {
            for (int i = 0; i < _roster.Count; i++) if (_roster[i].Id == id) return i;
            return -1;
        }

        public void Select(string id) { int i = IndexOf(id); if (i >= 0) Select(i, false); }

        void Select(int index, bool notify)
        {
            SelectedIndex = Mathf.Clamp(index, 0, _roster.Count - 1);
            for (int i = 0; i < _cards.Count; i++) _cards[i].SetSelected(i == SelectedIndex);
            if (notify) _onSelected?.Invoke(Selected);
        }

        static string Initial(CharacterData c) => string.IsNullOrEmpty(c.DisplayName) ? "?" : c.DisplayName.Substring(0, 1).ToUpperInvariant();
    }
}
