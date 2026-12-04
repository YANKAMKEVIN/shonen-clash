using System.Collections.Generic;
using ShonenClash.Core;
using ShonenClash.Game.Art;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Theme;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Écran de sélection du Versus IA : grille des 9 combattants (joueur puis adversaire), niveau d'IA, arène,
    /// manches, temps, bouton COMBAT !. Les derniers choix sont mémorisés dans <see cref="MenuPrefs"/>.
    /// </summary>
    public static class SelectPanel
    {
        const int Columns = 3;

        sealed class Card
        {
            public UiButton Button;
            public GameObject Tag1, Tag2;
        }

        static IReadOnlyList<CharacterData> _roster;
        static Card[] _cards;
        static UiButton _slot1, _slot2;
        static Image _disc1, _disc2;
        static Text _initial1, _initial2, _name1, _name2;
        static UiChoice _ai, _rounds, _seconds;
        static Text _arenaName;
        static string[] _arenaNames;     // 5 thèmes + « Aléatoire »
        static int _p1, _p2, _active;    // index dans le roster ; _active : 0 = joueur, 1 = adversaire
        static int _arena;               // 0..4 = thème, 5 = aléatoire

        public static string UniverseName(Universe u)
        {
            switch (u)
            {
                case Universe.Ambre: return "Cimes d'Ambre";
                case Universe.Lanternes: return "Val des Lanternes";
                case Universe.Cloches: return "Cité des Cloches";
                case Universe.Marees: return "Archipel des Marées";
                default: return "Original";
            }
        }

        public static string ArchetypeName(Archetype a)
        {
            switch (a)
            {
                case Archetype.Rapide: return "Rapide";
                case Archetype.Lourd: return "Lourd";
                case Archetype.Zoneur: return "Zoneur";
                case Archetype.Technique: return "Technique";
                default: return "Polyvalent";
            }
        }

        public static GameObject Build(RectTransform container)
        {
            _roster = Roster.Playable;
            RectTransform root = UiKit.Stretch(container, "Select");

            // Retrouve les derniers choix.
            _p1 = IndexOf(MenuPrefs.LastP1, 0);
            _p2 = IndexOf(MenuPrefs.LastP2, _roster.Count > 1 ? 1 : 0);
            _active = 0;
            _arenaNames = new string[ArenaTheme.Ids.Length + 1];
            for (int i = 0; i < ArenaTheme.Ids.Length; i++) _arenaNames[i] = ArenaTheme.ForId(ArenaTheme.Ids[i]).DisplayName.ToUpperInvariant();
            _arenaNames[ArenaTheme.Ids.Length] = "ALÉATOIRE";
            _arena = MenuPrefs.LastArenaIndex >= 0 && MenuPrefs.LastArenaIndex < ArenaTheme.Ids.Length ? MenuPrefs.LastArenaIndex : ArenaTheme.Ids.Length;

            // Titre, à droite du bouton Retour.
            Text title = UiKit.Title(root, "Title", "CHOISIS TES COMBATTANTS", 48, UiKit.TextMain, TextAnchor.MiddleLeft);
            title.rectTransform.anchorMin = new Vector2(0f, 1f); title.rectTransform.anchorMax = new Vector2(0.62f, 1f);
            title.rectTransform.offsetMin = new Vector2(340f, -128f); title.rectTransform.offsetMax = new Vector2(0f, -20f);

            BuildGrid(root);
            BuildRules(root);
            Refresh();
            return root.gameObject;
        }

        static int IndexOf(string id, int fallback)
        {
            for (int i = 0; i < _roster.Count; i++) if (_roster[i].Id == id) return i;
            return Mathf.Clamp(fallback, 0, _roster.Count - 1);
        }

        // ------------------------------------------------------------------ grille des combattants

        static void BuildGrid(RectTransform root)
        {
            RectTransform grid = UiKit.Anchored(root, "Grid", new Vector2(0f, 0f), new Vector2(0.60f, 1f), 10f, 10f, 8f, 136f);
            int n = _roster.Count;
            int rows = Mathf.Max(1, (n + Columns - 1) / Columns);
            _cards = new Card[n];
            for (int i = 0; i < n; i++)
            {
                int index = i;
                int col = i % Columns, row = i / Columns;
                CharacterData c = _roster[i];
                Color energy = UiKit.ToColor(c.EnergyColor);

                UiButton b = UiKit.Button(grid, "Card_" + c.Id, string.Empty, new Color(0.10f, 0.11f, 0.22f, 0.96f), () => OnCardTapped(index), 30);
                b.SetAccent(energy);
                RectTransform rt = b.Rect;
                rt.anchorMin = new Vector2(col / (float)Columns, 1f - (row + 1) / (float)rows);
                rt.anchorMax = new Vector2((col + 1) / (float)Columns, 1f - row / (float)rows);
                rt.offsetMin = new Vector2(7f, 7f); rt.offsetMax = new Vector2(-7f, -7f);

                // Pastille de couleur d'énergie avec l'initiale.
                Image disc = UiKit.Disc(rt, "Disc", energy, 104f);
                disc.rectTransform.anchorMin = new Vector2(0f, 0.5f); disc.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                disc.rectTransform.pivot = new Vector2(0f, 0.5f); disc.rectTransform.anchoredPosition = new Vector2(20f, 0f);
                Text initial = UiKit.Title(disc.transform, "Initial", Initial(c), 72, Color.white, TextAnchor.MiddleCenter);
                initial.rectTransform.offsetMin = new Vector2(0f, 4f);

                // Nom, univers, archétype.
                RectTransform texts = UiKit.Stretch(rt, "Texts", 136f, 8f, 8f, 8f);
                Text name = UiKit.Label(texts, "Name", c.DisplayName.ToUpperInvariant(), 34, TextAnchor.LowerLeft, UiKit.TextMain, FontStyle.BoldAndItalic);
                name.rectTransform.anchorMin = new Vector2(0f, 0.5f); FitText(name, 22, 34);
                Text uni = UiKit.Label(texts, "Universe", UniverseName(c.Universe), 26, TextAnchor.UpperLeft, UiKit.TextDim);
                uni.rectTransform.anchorMin = new Vector2(0f, 0.22f); uni.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                Text arch = UiKit.Label(texts, "Archetype", ArchetypeName(c.Archetype), 26, TextAnchor.UpperLeft, energy, FontStyle.Bold);
                arch.rectTransform.anchorMin = new Vector2(0f, 0f); arch.rectTransform.anchorMax = new Vector2(1f, 0.26f);

                var card = new Card { Button = b };
                card.Tag1 = MakeTag(rt, "J1", UiKit.Accent, new Vector2(-12f, -12f));
                card.Tag2 = MakeTag(rt, "J2", UiKit.Cyan, new Vector2(-92f, -12f));
                _cards[i] = card;
            }
        }

        static GameObject MakeTag(RectTransform card, string text, Color color, Vector2 pos)
        {
            RectTransform tag = UiKit.Place(card, "Tag" + text, new Vector2(1f, 1f), pos, new Vector2(72f, 44f));
            var img = tag.gameObject.AddComponent<Image>();
            img.sprite = UiKit.CutFill; img.type = Image.Type.Sliced; img.color = color; img.raycastTarget = false;
            Text t = UiKit.Label(tag, "Text", text, 28, TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold);
            t.color = MangaTheme.TextOn(MangaTheme.RoleOf(color));
            Shadow sh = t.GetComponent<Shadow>();
            if (sh != null) Object.Destroy(sh);
            tag.gameObject.SetActive(false);
            return tag.gameObject;
        }

        /// <summary>Réduit la police pour que le texte tienne dans son rectangle (noms longs).</summary>
        static void FitText(Text t, int min, int max)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min; t.resizeTextMaxSize = max;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        static string Initial(CharacterData c) => string.IsNullOrEmpty(c.DisplayName) ? "?" : c.DisplayName.Substring(0, 1).ToUpperInvariant();

        // ------------------------------------------------------------------ réglages

        static void BuildRules(RectTransform root)
        {
            RectTransform rules = UiKit.Anchored(root, "Rules", new Vector2(0.61f, 0f), new Vector2(1f, 1f), 6f, 10f, 4f, 20f);
            float y = 0f;

            // Deux emplacements : joueur et adversaire.
            RectTransform slots = UiKit.TopRow(rules, "Slots", 0f, 1f, y, 156f);
            _slot1 = MakeSlot(slots, "Slot1", "TOI", 0, 0f, 0.5f, UiKit.Gold, out _disc1, out _initial1, out _name1);
            _slot2 = MakeSlot(slots, "Slot2", "ADVERSAIRE", 1, 0.5f, 1f, UiKit.Cyan, out _disc2, out _initial2, out _name2);
            y += 156f + 16f;

            _ai = AddChoiceRow(rules, "IA", "NIVEAU IA", new[] { "FACILE", "NORMAL", "DIFFICILE" }, (int)MenuPrefs.LastAi, 26, ref y, i => { MenuPrefs.LastAi = (AiLevel)i; });
            AddArenaRow(rules, ref y);
            _rounds = AddChoiceRow(rules, "Rounds", "MANCHES", new[] { "1 MANCHE", "2 MANCHES" }, MenuPrefs.LastRoundsToWin - 1, 26, ref y, i => { MenuPrefs.LastRoundsToWin = i + 1; });
            _seconds = AddChoiceRow(rules, "Seconds", "TEMPS", new[] { "60 S", "90 S" }, MenuPrefs.LastSeconds <= 60f ? 0 : 1, 30, ref y, i => { MenuPrefs.LastSeconds = i == 0 ? 60f : 90f; });

            UiButton go = UiKit.Button(rules, "Go", "COMBAT !", UiKit.Accent, StartFight, 64, SfxId.UiConfirm);
            RectTransform g = go.Rect;
            g.anchorMin = new Vector2(0f, 0f); g.anchorMax = new Vector2(1f, 0f); g.pivot = new Vector2(0.5f, 0f);
            g.offsetMin = new Vector2(0f, 0f); g.offsetMax = new Vector2(0f, 140f);
        }

        static UiButton MakeSlot(RectTransform parent, string name, string caption, int slotIndex, float xMin, float xMax, Color accent, out Image disc, out Text initial, out Text nameText)
        {
            UiButton b = UiKit.Button(parent, name, string.Empty, new Color(0.10f, 0.11f, 0.22f, 0.96f), () => { _active = slotIndex; Refresh(); }, 30);
            b.SetAccent(accent);
            RectTransform rt = b.Rect;
            rt.anchorMin = new Vector2(xMin, 0f); rt.anchorMax = new Vector2(xMax, 1f);
            rt.offsetMin = new Vector2(xMin == 0f ? 0f : 6f, 0f); rt.offsetMax = new Vector2(xMax == 1f ? 0f : -6f, 0f);

            disc = UiKit.Disc(rt, "Disc", Color.gray, 84f);
            disc.rectTransform.anchorMin = new Vector2(0f, 0.5f); disc.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            disc.rectTransform.pivot = new Vector2(0f, 0.5f); disc.rectTransform.anchoredPosition = new Vector2(16f, -8f);
            initial = UiKit.Title(disc.transform, "Initial", "?", 56, Color.white, TextAnchor.MiddleCenter);
            initial.rectTransform.offsetMin = new Vector2(0f, 3f);

            Text cap = UiKit.Label(rt, "Caption", caption, 24, TextAnchor.UpperLeft, accent, FontStyle.Bold);
            cap.rectTransform.offsetMin = new Vector2(108f, 0f); cap.rectTransform.offsetMax = new Vector2(-6f, -10f);
            nameText = UiKit.Label(rt, "Name", string.Empty, 34, TextAnchor.MiddleLeft, UiKit.TextMain, FontStyle.BoldAndItalic);
            nameText.rectTransform.offsetMin = new Vector2(108f, 0f); nameText.rectTransform.offsetMax = new Vector2(-6f, -26f);
            FitText(nameText, 20, 34);
            return b;
        }

        static UiChoice AddChoiceRow(RectTransform rules, string name, string caption, string[] labels, int selected, int font, ref float y, System.Action<int> onChanged)
        {
            RectTransform row = UiKit.TopRow(rules, "Row_" + name, 0f, 1f, y, UiKit.MinTouch);
            RowCaption(row, caption);
            UiChoice c = UiKit.Choice(row, name, labels, Mathf.Clamp(selected, 0, labels.Length - 1), onChanged, font);
            RectTransform r = c.Rect;
            r.anchorMin = new Vector2(0.27f, 0f); r.anchorMax = new Vector2(1f, 1f);
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
            y += UiKit.MinTouch + 14f;
            return c;
        }

        static void RowCaption(RectTransform row, string caption)
        {
            Text t = UiKit.Label(row, "Caption", caption, 26, TextAnchor.MiddleLeft, UiKit.TextDim, FontStyle.Bold);
            t.rectTransform.anchorMin = new Vector2(0f, 0f); t.rectTransform.anchorMax = new Vector2(0.27f, 1f);
            t.rectTransform.offsetMin = new Vector2(6f, 0f); t.rectTransform.offsetMax = Vector2.zero;
        }

        static void AddArenaRow(RectTransform rules, ref float y)
        {
            RectTransform row = UiKit.TopRow(rules, "Row_Arena", 0f, 1f, y, UiKit.MinTouch);
            RowCaption(row, "ARÈNE");
            RectTransform box = UiKit.Anchored(row, "Arena", new Vector2(0.27f, 0f), new Vector2(1f, 1f));
            UiButton left = UiKit.Button(box, "Prev", "<", UiKit.Neutral, () => CycleArena(-1), 44);
            left.Rect.anchorMin = new Vector2(0f, 0f); left.Rect.anchorMax = new Vector2(0f, 1f); left.Rect.pivot = new Vector2(0f, 0.5f);
            left.Rect.offsetMin = Vector2.zero; left.Rect.offsetMax = new Vector2(UiKit.MinTouch, 0f);
            UiButton right = UiKit.Button(box, "Next", ">", UiKit.Neutral, () => CycleArena(1), 44);
            right.Rect.anchorMin = new Vector2(1f, 0f); right.Rect.anchorMax = new Vector2(1f, 1f); right.Rect.pivot = new Vector2(1f, 0.5f);
            right.Rect.offsetMin = new Vector2(-UiKit.MinTouch, 0f); right.Rect.offsetMax = Vector2.zero;
            Image mid = UiKit.Panel9(box, "Name", UiKit.PanelLight, true, UiKit.Cyan);
            mid.rectTransform.anchorMin = Vector2.zero; mid.rectTransform.anchorMax = Vector2.one;
            mid.rectTransform.offsetMin = new Vector2(UiKit.MinTouch + 6f, 0f); mid.rectTransform.offsetMax = new Vector2(-(UiKit.MinTouch + 6f), 0f);
            _arenaName = UiKit.Label(mid.transform, "Text", string.Empty, 28, TextAnchor.MiddleCenter, UiKit.TextMain, FontStyle.BoldAndItalic);
            y += UiKit.MinTouch + 14f;
        }

        static void CycleArena(int delta)
        {
            int n = _arenaNames.Length;
            _arena = (_arena + delta + n) % n;
            MenuPrefs.LastArenaIndex = _arena < ArenaTheme.Ids.Length ? _arena : -1;
            Refresh();
        }

        // ------------------------------------------------------------------ interaction

        static void OnCardTapped(int index)
        {
            if (_active == 0) { _p1 = index; _active = 1; }
            else _p2 = index;
            Refresh();
        }

        /// <summary>Appelé à chaque affichage de l'écran.</summary>
        public static void OnShown() { Refresh(); }

        static void Refresh()
        {
            if (_cards == null) return;
            for (int i = 0; i < _cards.Length; i++)
            {
                if (_cards[i].Button == null) continue;
                _cards[i].Button.SetSelected(i == _p1 || i == _p2);
                _cards[i].Tag1.SetActive(i == _p1);
                _cards[i].Tag2.SetActive(i == _p2);
            }
            ApplySlot(_slot1, _disc1, _initial1, _name1, _p1, _active == 0);
            ApplySlot(_slot2, _disc2, _initial2, _name2, _p2, _active == 1);
            _arenaName.text = _arenaNames[_arena];
            MenuBootstrap.SetBackgroundAccent(UiKit.ToColor(_roster[_active == 0 ? _p1 : _p2].EnergyColor));
        }

        static void ApplySlot(UiButton slot, Image disc, Text initial, Text name, int index, bool active)
        {
            CharacterData c = _roster[index];
            disc.color = UiKit.PanelFill(UiKit.ToColor(c.EnergyColor));
            initial.text = Initial(c);
            name.text = c.DisplayName.ToUpperInvariant();
            slot.SetSelected(active);
        }

        static void StartFight()
        {
            MenuPrefs.LastP1 = _roster[_p1].Id;
            MenuPrefs.LastP2 = _roster[_p2].Id;
            MenuPrefs.LastArenaIndex = _arena < ArenaTheme.Ids.Length ? _arena : -1;
            MenuPrefs.Save();

            GameSession.ResetToQuick();
            GameSession.Mode = GameMode.Versus;
            GameSession.P1CharacterId = _roster[_p1].Id;
            GameSession.P2CharacterId = _roster[_p2].Id;
            GameSession.AiLevel = MenuPrefs.LastAi;
            GameSession.ArenaId = _arena < ArenaTheme.Ids.Length ? ArenaTheme.Ids[_arena] : ArenaTheme.Ids[Random.Range(0, ArenaTheme.Ids.Length)];
            GameSession.RoundsToWin = MenuPrefs.LastRoundsToWin;
            GameSession.RoundSeconds = MenuPrefs.LastSeconds;
            GameSession.LastOutcome = default;
            GameSession.IsConfigured = true;
            SceneFlow.Load(GameSession.ArenaScene);
        }
    }
}
