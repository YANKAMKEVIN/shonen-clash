using ShonenClash.Core;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Ux;
using ShonenClash.Game.Art;
using ShonenClash.Game.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Écran d'accueil : titre, boutons des modes (dont Arcade et Entraînement côte à côte), carte du profil, version et mention « fan game ».
    /// Guidage (<see cref="HomeGuide"/>) : tant qu'aucun combat n'a été joué, HISTOIRE (qui commence par le tutoriel) passe en
    /// tête avec l'étiquette « COMMENCER ICI » ; ensuite l'étiquette rappelle le chapitre en cours.
    /// Carte du profil (<see cref="ProfileCard"/>) : niveau dans un médaillon, barre d'XP qui se remplit en animation au
    /// retour d'un combat, taux de victoire en petit.
    /// </summary>
    public static class HomePanel
    {
        static Text _levelText, _xpText, _recordText;
        static XpBarFill _xpFill;
        // Dernier état affiché de la barre : survit aux rechargements de la scène Menu (départ de l'animation au retour d'un combat).
        static int _shownLevel = -1;
        static float _shownRatio;
        static UiButton _quick, _versus, _story, _arcade, _training, _pvp, _options;
        static Image _storyTag;
        static Text _storyTagText;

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
            BuildProfileCard(card.transform);

            // Colonne de boutons, à droite.
            RectTransform col = UiKit.Anchored(root, "Buttons", new Vector2(0.58f, 0.08f), new Vector2(0.97f, 0.94f));
            _quick = UiKit.Button(col, "QuickFight", "COMBAT RAPIDE", UiKit.Accent, QuickFight, 54, SfxId.UiConfirm);
            _versus = UiKit.Button(col, "VersusAi", "VERSUS IA", UiKit.Neutral, () => MenuShell.ShowPanel(MenuShell.Select), 44, SfxId.UiConfirm);
            _story = UiKit.Button(col, "Story", "HISTOIRE", new Color(0.55f, 0.28f, 0.85f, 1f), () => MenuShell.ShowPanel(MenuShell.Story), 44, SfxId.UiConfirm);
            // Modes Arcade (Tour des mondes, Survie) et Entraînement, côte à côte (Game/Modes).
            _arcade = UiKit.Button(col, "Arcade", "ARCADE", new Color(0.80f, 0.22f, 0.30f, 1f), () => MenuShell.ShowPanel(Modes.ModeSession.ArcadePanelId), 40, SfxId.UiConfirm);
            _training = UiKit.Button(col, "Training", "ENTRAÎNEMENT", new Color(0.18f, 0.55f, 0.42f, 1f), () => MenuShell.ShowPanel(Modes.ModeSession.TrainingPanelId), 36, SfxId.UiConfirm);
            _pvp = UiKit.Button(col, "LocalPvp", "PVP LOCAL", new Color(0.12f, 0.50f, 0.78f, 1f), () => MenuShell.ShowPanel(MenuShell.LocalPvp), 44, SfxId.UiConfirm);
            _options = UiKit.Button(col, "Options", "OPTIONS", UiKit.Neutral, () => MenuShell.ShowPanel(MenuShell.Options), 40, SfxId.UiTap);

            // Étiquette du bouton HISTOIRE, à cheval sur son bord haut (texte et visibilité réglés par Refresh).
            _storyTag = UiKit.Panel9(_story.transform, "Tag", UiKit.Gold, false);
            RectTransform tag = _storyTag.rectTransform;
            tag.anchorMin = new Vector2(1f, 1f); tag.anchorMax = new Vector2(1f, 1f); tag.pivot = new Vector2(1f, 0.5f);
            tag.anchoredPosition = new Vector2(-16f, -2f); tag.sizeDelta = new Vector2(340f, 42f);
            _storyTagText = UiKit.Label(tag, "Text", string.Empty, 24, TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold);
            Shadow tagShadow = _storyTagText.GetComponent<Shadow>();
            if (tagShadow != null) tagShadow.enabled = false;   // texte sombre sur fond doré : pas d'ombre

            // Pied de page : version et mention.
            Text version = UiKit.Label(root, "Version", "v" + Application.version, 26, TextAnchor.LowerLeft, UiKit.TextDim);
            SetAnchors(version.rectTransform, 0.03f, 0.0f, 0.2f, 0.06f);
            Text fan = UiKit.Label(root, "FanNote", "Fan game personnel, non distribué.", 26, TextAnchor.LowerRight, new Color(UiKit.TextDim.r, UiKit.TextDim.g, UiKit.TextDim.b, 0.7f));
            SetAnchors(fan.rectTransform, 0.4f, 0.0f, 0.97f, 0.06f);

            Refresh();
            return root.gameObject;
        }

        /// <summary>Médaillon du niveau à gauche ; à droite le nom, le texte d'XP, la barre et le bilan des combats.</summary>
        static void BuildProfileCard(Transform card)
        {
            Image ring = UiKit.Disc(card, "LevelRing", UiKit.Gold, 156f);
            ring.rectTransform.anchorMin = new Vector2(0f, 0.5f); ring.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            ring.rectTransform.pivot = new Vector2(0f, 0.5f); ring.rectTransform.anchoredPosition = new Vector2(24f, 0f);
            Image disc = UiKit.Disc(ring.transform, "Level", new Color(0.10f, 0.11f, 0.22f, 1f), 144f);
            disc.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); disc.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            Text cap = UiKit.Label(disc.transform, "Caption", "NIVEAU", 20, TextAnchor.UpperCenter, UiKit.TextDim, FontStyle.Bold);
            cap.rectTransform.offsetMax = new Vector2(0f, -22f);
            _levelText = UiKit.Title(disc.transform, "Value", "1", 74, UiKit.Gold, TextAnchor.MiddleCenter);
            _levelText.rectTransform.offsetMin = new Vector2(0f, -14f); _levelText.rectTransform.offsetMax = new Vector2(0f, -14f);

            const float left = 204f, right = 24f;
            RectTransform top = UiKit.Anchored(card, "Top", new Vector2(0f, 0.60f), new Vector2(1f, 0.94f), left, 0f, right, 0f);
            UiKit.Label(top, "Name", "HÉROS", 36, TextAnchor.MiddleLeft, UiKit.TextMain, FontStyle.Bold);
            _xpText = UiKit.Label(top, "Xp", string.Empty, 28, TextAnchor.MiddleRight, UiKit.Gold, FontStyle.Bold);

            // Barre d'XP : piste sombre, remplissage dont la largeur suit l'ancre droite (les coins taillés restent nets).
            RectTransform track = UiKit.Anchored(card, "XpBar", new Vector2(0f, 0.42f), new Vector2(1f, 0.58f), left, 0f, right, 0f);
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.sprite = UiKit.CutFill; trackImg.type = Image.Type.Sliced; trackImg.color = new Color(0.02f, 0.03f, 0.08f, 0.9f); trackImg.raycastTarget = false;
            RectTransform fill = UiKit.NewRect(track, "Fill");
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f); fill.offsetMin = Vector2.zero; fill.offsetMax = Vector2.zero;
            var fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.sprite = UiKit.CutFill; fillImg.type = Image.Type.Sliced; fillImg.color = UiKit.Cyan; fillImg.raycastTarget = false;
            _xpFill = fill.gameObject.AddComponent<XpBarFill>();

            RectTransform bottom = UiKit.Anchored(card, "Bottom", new Vector2(0f, 0.08f), new Vector2(1f, 0.38f), left, 0f, right, 0f);
            _recordText = UiKit.Label(bottom, "Record", string.Empty, 26, TextAnchor.MiddleLeft, UiKit.TextDim);
        }

        /// <summary>
        /// Range la colonne des modes. Le premier bouton est le plus grand : COMBAT RAPIDE d'ordinaire, HISTOIRE pour un
        /// nouveau joueur (<paramref name="storyFirst"/>), les deux échangeant alors leur place et leur taille.
        /// </summary>
        static void LayoutButtons(bool storyFirst)
        {
            if (_quick == null) return;
            UiButton first = storyFirst ? _story : _quick;
            UiButton third = storyFirst ? _quick : _story;
            first.Label.fontSize = 54;
            third.Label.fontSize = 44;
            float y = 0f;
            y = PlaceButton(first, 140f, y);
            y = PlaceButton(_versus, 112f, y);
            y = PlaceButton(third, 112f, y);
            PlaceButton(_arcade, 112f, y, 0f, 0.5f);
            y = PlaceButton(_training, 112f, y, 0.5f, 1f);
            y = PlaceButton(_pvp, 112f, y);
            PlaceButton(_options, 104f, y);
        }

        /// <summary>Place un bouton sur une ligne de la colonne ; <paramref name="xMin"/>/<paramref name="xMax"/> : part de la largeur (deux boutons par ligne).</summary>
        static float PlaceButton(UiButton b, float height, float y, float xMin = 0f, float xMax = 1f)
        {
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
            if (_levelText == null) return;
            PlayerProfile p = MenuBootstrap.Profile;
            _levelText.text = p.Level.ToString();
            _xpText.text = ProfileCard.XpText(p.Level, p.CurrentXp, p.XpToNextLevel);
            _recordText.text = ProfileCard.RecordText(p.Stats.BattlesPlayed, p.Stats.BattlesWon);
            // La barre repart du dernier remplissage affiché (ou de zéro après un niveau gagné) et se remplit jusqu'au nouveau.
            float ratio = ProfileCard.XpRatio(p);
            _xpFill.Play(ProfileCard.StartRatio(_shownLevel, _shownRatio, p.Level, ratio), ratio);
            _shownLevel = p.Level;
            _shownRatio = ratio;

            // Guidage : relu à chaque retour (premier combat joué, chapitre terminé, progression réinitialisée).
            HomeGuideInfo guide = HomeGuide.For(p);
            LayoutButtons(guide.StoryFirst);
            if (_storyTag != null)
            {
                bool tagged = guide.StoryTag.Length > 0;
                _storyTag.gameObject.SetActive(tagged);
                if (tagged)
                {
                    _storyTagText.text = guide.StoryTag;
                    _storyTag.color = guide.StoryTag == HomeGuide.StartHere ? UiKit.Gold : UiKit.Cyan;
                }
            }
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
            SceneFlow.Load(GameSession.ArenaScene);
        }
    }

    /// <summary>Remplissage animé de la barre d'XP de l'accueil : largeur donnée par l'ancre droite, courbe de <see cref="ProfileCard"/>.</summary>
    public sealed class XpBarFill : MonoBehaviour
    {
        RectTransform _rt;
        Graphic _graphic;
        float _from, _to, _elapsed;

        /// <summary>Anime de <paramref name="from"/> à <paramref name="to"/> (0 à 1) ; valeurs égales = affichage direct.</summary>
        public void Play(float from, float to)
        {
            _from = Mathf.Clamp01(from);
            _to = Mathf.Clamp01(to);
            _elapsed = Mathf.Approximately(_from, _to) ? ProfileCard.FillSeconds : 0f;
            Apply();
            enabled = _elapsed < ProfileCard.FillSeconds;
        }

        void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            Apply();
            if (_elapsed >= ProfileCard.FillSeconds) enabled = false;
        }

        void Apply()
        {
            if (_rt == null) { _rt = (RectTransform)transform; _graphic = GetComponent<Graphic>(); }
            float r = ProfileCard.AnimatedRatio(_from, _to, _elapsed);
            _rt.anchorMax = new Vector2(r, 1f);
            // Sous quelques pourcents, les coins taillés se chevaucheraient : la barre reste vide.
            if (_graphic != null) _graphic.enabled = r > 0.03f;
        }
    }
}
