using ShonenClash.Core;
using ShonenClash.Core.Progression;
using ShonenClash.Game.Art;
using ShonenClash.Game.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ShonenClash.Game.Flow
{
    /// <summary>Écran d'accueil : titre, boutons des modes (dont Arcade et Entraînement côte à côte), carte du profil, version et mention « fan game ».</summary>
    public static class HomePanel
    {
        static Text _profileText;

        public static GameObject Build(RectTransform container)
        {
            RectTransform root = UiKit.Stretch(container, "Home");

            // Titre à gauche : SHONEN (blanc) au-dessus de CLASH (orange, plus grand).
            Text shonen = UiKit.Title(root, "TitleShonen", "SHONEN", 150, UiKit.TextMain, TextAnchor.MiddleLeft);
            SetAnchors(shonen.rectTransform, 0.03f, 0.69f, 0.56f, 0.88f);
            Text clash = UiKit.Title(root, "TitleClash", "CLASH", 200, UiKit.Accent, TextAnchor.MiddleLeft);
            SetAnchors(clash.rectTransform, 0.05f, 0.44f, 0.56f, 0.72f);
            Text sub = UiKit.Label(root, "Subtitle", "COMBATS D'ARÈNE ENTRE HÉROS DE MANGA", 34, TextAnchor.MiddleLeft, UiKit.Gold, FontStyle.BoldAndItalic);
            SetAnchors(sub.rectTransform, 0.05f, 0.36f, 0.56f, 0.44f);

            // Carte du profil, bas gauche.
            Image card = UiKit.Panel9(root, "ProfileCard", UiKit.Panel, true, UiKit.Cyan);
            SetAnchors(card.rectTransform, 0.03f, 0.10f, 0.42f, 0.32f);
            _profileText = UiKit.Label(card.transform, "ProfileText", string.Empty, 34, TextAnchor.MiddleLeft, UiKit.TextMain, FontStyle.Bold);
            _profileText.rectTransform.offsetMin = new Vector2(30f, 10f); _profileText.rectTransform.offsetMax = new Vector2(-20f, -10f);
            _profileText.lineSpacing = 1.15f;

            // Colonne de boutons, à droite.
            RectTransform col = UiKit.Anchored(root, "Buttons", new Vector2(0.58f, 0.08f), new Vector2(0.97f, 0.94f));
            float y = 0f;
            y = AddButton(col, "QuickFight", "COMBAT RAPIDE", UiKit.Accent, 54, 140f, y, QuickFight, SfxId.UiConfirm);
            y = AddButton(col, "VersusAi", "VERSUS IA", UiKit.Neutral, 44, 112f, y, () => MenuShell.ShowPanel(MenuShell.Select), SfxId.UiConfirm);
            y = AddButton(col, "Story", "HISTOIRE", new Color(0.55f, 0.28f, 0.85f, 1f), 44, 112f, y, () => MenuShell.ShowPanel(MenuShell.Story), SfxId.UiConfirm);
            // Modes Arcade (Tour des mondes, Survie) et Entraînement, côte à côte (Game/Modes).
            AddButton(col, "Arcade", "ARCADE", new Color(0.80f, 0.22f, 0.30f, 1f), 40, 112f, y, () => MenuShell.ShowPanel(Modes.ModeSession.ArcadePanelId), SfxId.UiConfirm, 0f, 0.5f);
            y = AddButton(col, "Training", "ENTRAÎNEMENT", new Color(0.18f, 0.55f, 0.42f, 1f), 36, 112f, y, () => MenuShell.ShowPanel(Modes.ModeSession.TrainingPanelId), SfxId.UiConfirm, 0.5f, 1f);
            y = AddButton(col, "LocalPvp", "PVP LOCAL", new Color(0.12f, 0.50f, 0.78f, 1f), 44, 112f, y, () => MenuShell.ShowPanel(MenuShell.LocalPvp), SfxId.UiConfirm);
            AddButton(col, "Options", "OPTIONS", UiKit.Neutral, 40, 104f, y, () => MenuShell.ShowPanel(MenuShell.Options), SfxId.UiTap);

            // Pied de page : version et mention.
            Text version = UiKit.Label(root, "Version", "v" + Application.version, 26, TextAnchor.LowerLeft, UiKit.TextDim);
            SetAnchors(version.rectTransform, 0.03f, 0.0f, 0.2f, 0.06f);
            Text fan = UiKit.Label(root, "FanNote", "Fan game personnel, non distribué.", 26, TextAnchor.LowerRight, new Color(UiKit.TextDim.r, UiKit.TextDim.g, UiKit.TextDim.b, 0.7f));
            SetAnchors(fan.rectTransform, 0.4f, 0.0f, 0.97f, 0.06f);

            Refresh();
            return root.gameObject;
        }

        /// <summary>Bouton sur une ligne de la colonne ; <paramref name="xMin"/>/<paramref name="xMax"/> : part de la largeur (deux boutons par ligne).</summary>
        static float AddButton(RectTransform col, string name, string text, Color color, int font, float height, float y, System.Action onClick, SfxId sfx,
            float xMin = 0f, float xMax = 1f)
        {
            UiButton b = UiKit.Button(col, name, text, color, onClick, font, sfx);
            RectTransform rt = b.Rect;
            rt.anchorMin = new Vector2(xMin, 1f); rt.anchorMax = new Vector2(xMax, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(xMin > 0f ? 9f : 0f, -(y + height)); rt.offsetMax = new Vector2(xMax < 1f ? -9f : 0f, -y);
            return y + height + 18f;
        }

        static void SetAnchors(RectTransform rt, float xMin, float yMin, float xMax, float yMax)
        {
            rt.anchorMin = new Vector2(xMin, yMin); rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        /// <summary>Met à jour la carte du profil (appelé à chaque retour sur l'accueil).</summary>
        public static void Refresh()
        {
            if (_profileText == null) return;
            PlayerProfile p = MenuBootstrap.Profile;
            string xp = p.Level >= XpCurve.MaxLevel ? "niveau maximal" : "XP " + p.CurrentXp + " / " + p.XpToNextLevel;
            _profileText.text = "HÉROS  -  NIVEAU " + p.Level + "\n" + xp + "\nCombats : " + p.Stats.BattlesPlayed + "   Victoires : " + p.Stats.BattlesWon;
            MenuBootstrap.SetBackgroundAccent(UiKit.Accent);
        }

        /// <summary>Combat rapide : Kevin contre un adversaire aléatoire, IA Normal, arène aléatoire, 2 manches.</summary>
        static void QuickFight()
        {
            var opponents = new System.Collections.Generic.List<string>();
            foreach (CharacterData c in Roster.Playable) if (c.Id != Roster.Kevin) opponents.Add(c.Id);

            GameSession.ResetToQuick();
            GameSession.Mode = GameMode.Quick;
            GameSession.P1CharacterId = Roster.Kevin;
            GameSession.P2CharacterId = opponents[Random.Range(0, opponents.Count)];
            GameSession.AiLevel = AiLevel.Normal;
            GameSession.ArenaId = ArenaTheme.Ids[Random.Range(0, ArenaTheme.Ids.Length)];
            GameSession.RoundsToWin = 2;
            GameSession.RoundSeconds = 90f;
            GameSession.LastOutcome = default;
            GameSession.IsConfigured = true;
            SceneManager.LoadScene(GameSession.ArenaScene);
        }
    }
}
