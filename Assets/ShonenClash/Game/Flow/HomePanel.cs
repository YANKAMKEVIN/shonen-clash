using ShonenClash.Core;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Ux;
using ShonenClash.Game.Art;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Theme;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Écran titre, mis en page comme une planche de manga (direction « planche de manga », voir <see cref="MangaTheme"/>) :
    /// - grande case de gauche : Kevin Hoshino encré (<see cref="MangaHeroPortrait"/>) sur une bulle rouge et des traits de
    ///   concentration qui frémissent, titre lettré SHONEN / CLASH, accroche en récitatif, onomatopée « GO » qui tremble,
    ///   et la carte du profil en récitatif (niveau, barre d'XP, bilan) ;
    /// - case rouge en haut à droite : le verbe <see cref="MangaVocabulary.FightVerb"/> (combat rapide) ;
    /// - sommaire : six cases inclinées pour les modes, puis version et mention en pied de page.
    /// Guidage (<see cref="HomeGuide"/>) : tant qu'aucun combat n'a été joué, L'HISTOIRE prend la grande case rouge et
    /// le combat rapide passe dans le sommaire ; l'étiquette jaune rappelle « COMMENCER ICI » ou le chapitre en cours.
    /// </summary>
    public static class HomePanel
    {
        static Text _levelText, _xpText, _recordText;
        static XpBarFill _xpFill;
        // Dernier état affiché de la barre : survit aux rechargements de la scène Menu (départ de l'animation au retour d'un combat).
        static int _shownLevel = -1;
        static float _shownRatio;
        static UiButton _primary, _storySlot, _versus, _arcade, _training, _pvp, _options;
        static Text _primarySfx, _primarySub;
        static Image _storyTag;
        static Text _storyTagText;
        static RawImage _hero;

        const float Gutter = 18f, Margin = 26f;

        public static GameObject Build(RectTransform container)
        {
            RectTransform root = UiKit.Stretch(container, "Home");
            RectTransform heroCase = BuildHeroCase(root);
            BuildContents(root);

            // Pied de page : version et mention, dans la marge basse de la page.
            Text version = UiKit.Label(root, "Version", "v" + Application.version, 22, TextAnchor.LowerLeft, UiKit.TextDim);
            SetAnchors(version.rectTransform, 0.012f, 0f, 0.2f, 0.03f);
            Text fan = UiKit.Label(root, "FanNote", "Fan game personnel, non distribué.", 22, TextAnchor.LowerRight, UiKit.TextDim);
            SetAnchors(fan.rectTransform, 0.4f, 0f, 0.988f, 0.03f);

            // Mouvement au repos (traits de concentration, onomatopées) et portrait encré, porté par la case du héros.
            MangaHeroPortrait.Request(heroCase.GetComponent<MangaIdleMotion>(), Roster.Kevin, ShowHero);
            Refresh();
            return root.gameObject;
        }

        // ------------------------------------------------------------------ grande case du héros

        static RectTransform BuildHeroCase(RectTransform root)
        {
            Image frame = MangaTheme.FrameImage(root, "HeroCase", MangaTheme.Paper);
            frame.pixelsPerUnitMultiplier = 0.85f;
            RectTransform rt = frame.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(0.55f, 1f);
            rt.offsetMin = new Vector2(Margin, Margin + 20f); rt.offsetMax = new Vector2(-Gutter * 0.5f, -Margin);

            RectTransform art = UiKit.Stretch(rt, "Art", 11f, 11f, 11f, 11f);
            art.gameObject.AddComponent<RectMask2D>();

            // Traits de concentration autour du héros, bulle rouge (sa seule couleur) derrière lui.
            RectTransform linesRt = UiKit.Place(art, "FocusLines", new Vector2(0.62f, 0.56f), Vector2.zero, new Vector2(1700f, 1700f));
            linesRt.anchorMin = linesRt.anchorMax = new Vector2(0.72f, 0.62f); linesRt.pivot = new Vector2(0.5f, 0.5f);
            var lines = linesRt.gameObject.AddComponent<RawImage>();
            lines.color = MangaTheme.Ink; lines.raycastTarget = false;

            RectTransform burstRt = UiKit.Place(art, "Burst", new Vector2(0.64f, 0.5f), Vector2.zero, new Vector2(760f, 760f));
            burstRt.anchorMin = burstRt.anchorMax = burstRt.pivot = new Vector2(0.73f, 0.55f);
            var burst = burstRt.gameObject.AddComponent<Image>();
            burst.sprite = MangaTheme.Burst; burst.color = MangaTheme.Red; burst.raycastTarget = false;
            MangaTheme.Tilt(burstRt, 8f);

            // Héros encré, pieds hors cadre comme dans une case de manga.
            RectTransform heroRt = UiKit.NewRect(art, "Hero");
            heroRt.anchorMin = heroRt.anchorMax = heroRt.pivot = Vector2.zero;
            _hero = heroRt.gameObject.AddComponent<RawImage>();
            _hero.raycastTarget = false;
            ShowHero(MangaHeroPortrait.Cached);

            // Titre lettré : SHONEN à l'encre, CLASH en rouge, légèrement penchés.
            RectTransform title = UiKit.Anchored(art, "Title", new Vector2(0f, 0.62f), new Vector2(0.75f, 1f), 34f, 0f, 0f, 10f);
            MangaTheme.Tilt(title, 4f);
            Text shonen = MangaTheme.Sfx(title, "TitleTop", MangaVocabulary.TitleTop, 128, MangaTheme.Ink, MangaTheme.Paper, TextAnchor.UpperLeft);
            shonen.rectTransform.offsetMax = new Vector2(0f, -6f);
            Text clash = MangaTheme.Sfx(title, "TitleBottom", MangaVocabulary.TitleBottom, 196, MangaTheme.Red, MangaTheme.Ink, TextAnchor.UpperLeft);
            clash.rectTransform.offsetMin = new Vector2(30f, 0f); clash.rectTransform.offsetMax = new Vector2(0f, -118f);

            // Récitatif de l'accroche.
            Image caption = CaptionBox(art, "Tagline", new Vector2(0f, 1f), new Vector2(40f, -392f), new Vector2(720f, 58f));
            Text tag = UiKit.Label(caption.transform, "Text", MangaVocabulary.Tagline, 24, TextAnchor.MiddleCenter, UiKit.TextMain, FontStyle.Bold);
            tag.rectTransform.offsetMin = new Vector2(14f, 0f); tag.rectTransform.offsetMax = new Vector2(-14f, 0f);

            // Onomatopées « GO » qui tremblent au repos, le long du bord droit.
            RectTransform go1 = Go(art, new Vector2(0.91f, 0.50f), 96, -12f);
            RectTransform go2 = Go(art, new Vector2(0.86f, 0.37f), 78, -6f);
            RectTransform go3 = Go(art, new Vector2(0.92f, 0.25f), 62, -16f);

            Image profile = CaptionBox(art, "ProfileCard", new Vector2(0f, 0f), new Vector2(26f, 26f), new Vector2(560f, 170f));
            BuildProfileCard(profile.transform);

            MangaIdleMotion.Attach(rt.gameObject, lines, go1, go2, go3);
            return rt;
        }

        /// <summary>
        /// Pose le portrait encré dans sa case : tête sous le bord haut, silhouette plus haute que la case (les jambes sortent
        /// du cadre, comme un plan serré de manga), centrée un peu à droite derrière le titre.
        /// </summary>
        static void ShowHero(Texture2D tex)
        {
            if (_hero == null) return;
            _hero.texture = tex;
            _hero.enabled = tex != null;
            if (tex == null) return;
            var art = (RectTransform)_hero.rectTransform.parent;
            Canvas.ForceUpdateCanvases();
            float artW = art.rect.width > 1f ? art.rect.width : 1030f, artH = art.rect.height > 1f ? art.rect.height : 990f;
            RectInt fig = MangaHeroPortrait.Figure;
            if (fig.height <= 0) fig = new RectInt(0, 0, MangaHeroPortrait.Width, MangaHeroPortrait.Height);
            float scale = artH * HeroHeightInCase / fig.height;
            RectTransform rt = _hero.rectTransform;
            rt.sizeDelta = new Vector2(MangaHeroPortrait.Width * scale, MangaHeroPortrait.Height * scale);
            float headTop = artH - HeroHeadMargin;
            rt.anchoredPosition = new Vector2(artW * 0.75f - (fig.x + fig.width * 0.5f) * scale, headTop - (fig.y + fig.height) * scale);
        }

        /// <summary>Hauteur de la silhouette rapportée à la case : au-delà de 1, les pieds sortent par le bas.</summary>
        const float HeroHeightInCase = 1.35f;
        /// <summary>Marge entre le haut de la tête (ou du poing levé) et le bord haut de la case.</summary>
        const float HeroHeadMargin = 60f;

        static RectTransform Go(RectTransform parent, Vector2 anchor, int size, float tilt)
        {
            RectTransform rt = UiKit.Place(parent, "Go", anchor, Vector2.zero, new Vector2(size * 1.6f, size * 1.2f));
            rt.pivot = new Vector2(0.5f, 0.5f);
            MangaTheme.Sfx(rt, "Text", "GO", size, MangaTheme.Paper, MangaTheme.Ink);
            MangaTheme.Tilt(rt, tilt);
            return rt;
        }

        /// <summary>Encadré de récitatif (papier, trait fin) avec son ombre franche.</summary>
        static Image CaptionBox(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            RectTransform rt = UiKit.Place(parent, name, anchor, pos, size);
            MangaTheme.HardShadow(rt, new Vector2(8f, -8f));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = MangaTheme.Caption; img.type = Image.Type.Sliced; img.color = MangaTheme.Paper; img.raycastTarget = false;
            return img;
        }

        /// <summary>Case du niveau (encre, chiffres en papier) à gauche ; nom, XP, barre et bilan à droite.</summary>
        static void BuildProfileCard(Transform card)
        {
            RectTransform badge = UiKit.Place(card, "Level", new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(130f, 130f));
            badge.pivot = new Vector2(0f, 0.5f);
            var badgeImg = badge.gameObject.AddComponent<Image>();
            badgeImg.sprite = MangaTheme.Solid; badgeImg.color = MangaTheme.Ink; badgeImg.raycastTarget = false;
            Text cap = UiKit.Label(badge, "Caption", "NIVEAU", 20, TextAnchor.UpperCenter, UiKit.TextMain, FontStyle.Bold);
            cap.color = MangaTheme.Paper;
            cap.rectTransform.offsetMax = new Vector2(0f, -10f);
            _levelText = MangaTheme.Sfx(badge, "Value", "1", 70, MangaTheme.Yellow, MangaTheme.Ink);
            _levelText.rectTransform.offsetMin = new Vector2(0f, -12f); _levelText.rectTransform.offsetMax = new Vector2(0f, -12f);

            const float left = 166f, right = 18f;
            RectTransform top = UiKit.Anchored(card, "Top", new Vector2(0f, 0.60f), new Vector2(1f, 0.94f), left, 0f, right, 0f);
            Text name = UiKit.Label(top, "Name", "KEVIN HOSHINO", 32, TextAnchor.MiddleLeft, UiKit.TextMain, FontStyle.Bold);
            UiKit.Display(name, FontStyle.Bold);
            _xpText = UiKit.Label(top, "Xp", string.Empty, 24, TextAnchor.MiddleRight, UiKit.TextMain, FontStyle.Bold);

            // Barre d'XP : piste en trame claire, remplissage rouge, bord d'encre.
            RectTransform track = UiKit.Anchored(card, "XpBar", new Vector2(0f, 0.40f), new Vector2(1f, 0.58f), left, 0f, right, 0f);
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.sprite = MangaTheme.FrameThin; trackImg.type = Image.Type.Sliced; trackImg.pixelsPerUnitMultiplier = 2f;
            trackImg.color = MangaTheme.ToneLight; trackImg.raycastTarget = false;
            RectTransform fill = UiKit.NewRect(track, "Fill");
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f); fill.offsetMin = Vector2.zero; fill.offsetMax = Vector2.zero;
            var fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.sprite = MangaTheme.FrameThin; fillImg.type = Image.Type.Sliced; fillImg.pixelsPerUnitMultiplier = 2f;
            fillImg.color = MangaTheme.Red; fillImg.raycastTarget = false;
            _xpFill = fill.gameObject.AddComponent<XpBarFill>();

            RectTransform bottom = UiKit.Anchored(card, "Bottom", new Vector2(0f, 0.06f), new Vector2(1f, 0.36f), left, 0f, right, 0f);
            _recordText = UiKit.Label(bottom, "Record", string.Empty, 22, TextAnchor.MiddleLeft, UiKit.TextDim);
        }

        // ------------------------------------------------------------------ colonne de droite : verbe et sommaire

        static void BuildContents(RectTransform root)
        {
            RectTransform col = UiKit.Anchored(root, "Contents", new Vector2(0.55f, 0f), new Vector2(1f, 1f), Gutter * 0.5f, Margin + 20f, Margin, Margin);

            // Case rouge : le verbe de l'action principale, lettré comme une onomatopée.
            _primary = UiKit.Button(col, "Primary", MangaVocabulary.FightVerb, UiKit.Accent, QuickFight, 92, SfxId.UiConfirm, false);
            RectTransform pr = _primary.Rect;
            pr.anchorMin = new Vector2(0f, 0.63f); pr.anchorMax = new Vector2(1f, 1f); pr.offsetMin = new Vector2(10f, 0f); pr.offsetMax = new Vector2(-14f, -8f);
            MangaTheme.Tilt(pr, -1.6f);
            _primary.Label.resizeTextForBestFit = false;
            _primary.Label.rectTransform.offsetMin = new Vector2(30f, 56f);
            _primary.Label.rectTransform.offsetMax = new Vector2(-170f, 0f);
            // Sous-titre : où mène le verbe (combat rapide, ou premier chapitre pour un nouveau joueur).
            _primarySub = UiKit.Label(_primary.Label.transform.parent, "Sub", MangaVocabulary.QuickFight, 34, TextAnchor.LowerCenter, UiKit.Ink, FontStyle.Bold);
            UiKit.Display(_primarySub, FontStyle.Bold);
            _primarySub.color = MangaTheme.TextOn(MangaRole.Red);
            _primarySub.rectTransform.offsetMin = new Vector2(30f, 34f); _primarySub.rectTransform.offsetMax = new Vector2(-170f, 0f);
            var labelOutline = _primary.Label.gameObject.AddComponent<Outline>();
            labelOutline.effectColor = MangaTheme.Paper; labelOutline.effectDistance = new Vector2(4f, -4f);
            var labelShadow = _primary.Label.gameObject.AddComponent<Shadow>();
            labelShadow.effectColor = MangaTheme.Ink; labelShadow.effectDistance = new Vector2(7f, -8f);

            // Bulle « DOKA » qui déborde du coin de la case.
            RectTransform sfx = UiKit.Place(_primary.Rect, "SfxBurst", new Vector2(1f, 1f), new Vector2(40f, 48f), new Vector2(220f, 220f));
            sfx.pivot = new Vector2(1f, 1f);
            var sfxImg = sfx.gameObject.AddComponent<Image>();
            sfxImg.sprite = MangaTheme.Burst; sfxImg.color = MangaTheme.Yellow; sfxImg.raycastTarget = false;
            _primarySfx = MangaTheme.Sfx(sfx, "Text", MangaVocabulary.FightSfx, 50, MangaTheme.Ink, MangaTheme.Paper);
            MangaTheme.Tilt(_primarySfx.rectTransform, 12f);

            // Bandeau du sommaire.
            RectTransform band = UiKit.Anchored(col, "ContentsBand", new Vector2(0f, 0.55f), new Vector2(1f, 0.605f), 10f, 0f, 14f, 0f);
            var bandImg = band.gameObject.AddComponent<Image>();
            bandImg.sprite = MangaTheme.Solid; bandImg.color = MangaTheme.Ink; bandImg.raycastTarget = false;
            Text bandText = UiKit.Label(band, "Text", MangaVocabulary.Contents, 30, TextAnchor.MiddleLeft, UiKit.TextMain, FontStyle.Bold);
            UiKit.Display(bandText, FontStyle.Bold);
            bandText.color = MangaTheme.Paper;
            bandText.rectTransform.offsetMin = new Vector2(22f, 0f);

            RectTransform grid = UiKit.Anchored(col, "Grid", new Vector2(0f, 0f), new Vector2(1f, 0.53f), 10f, 0f, 14f, 0f);
            _storySlot = UiKit.Button(grid, "Story", MangaVocabulary.Story, UiKit.Neutral, () => MenuShell.ShowPanel(MenuShell.Story), 40, SfxId.UiConfirm);
            _versus = UiKit.Button(grid, "VersusAi", MangaVocabulary.Versus, UiKit.Neutral, () => MenuShell.ShowPanel(MenuShell.Select), 36, SfxId.UiConfirm);
            _arcade = UiKit.Button(grid, "Arcade", MangaVocabulary.Arcade, UiKit.Neutral, () => MenuShell.ShowPanel(Modes.ModeSession.ArcadePanelId), 40, SfxId.UiConfirm);
            _training = UiKit.Button(grid, "Training", MangaVocabulary.Training, UiKit.Neutral, () => MenuShell.ShowPanel(Modes.ModeSession.TrainingPanelId), 36, SfxId.UiConfirm);
            _pvp = UiKit.Button(grid, "LocalPvp", MangaVocabulary.LocalPvp, UiKit.Neutral, () => MenuShell.ShowPanel(MenuShell.LocalPvp), 40, SfxId.UiConfirm);
            _options = UiKit.Button(grid, "Options", MangaVocabulary.Options, UiKit.Neutral, () => MenuShell.ShowPanel(MenuShell.Options), 40, SfxId.UiTap);
            UiButton[] cells = { _storySlot, _versus, _arcade, _training, _pvp, _options };
            for (int i = 0; i < cells.Length; i++)
            {
                int c = i % 2, r = i / 2;
                RectTransform b = cells[i].Rect;
                b.anchorMin = new Vector2(c * 0.5f, 1f - (r + 1) / 3f); b.anchorMax = new Vector2((c + 1) * 0.5f, 1f - r / 3f);
                b.offsetMin = new Vector2(c == 0 ? 0f : Gutter * 0.5f, Gutter * 0.5f + 8f);
                b.offsetMax = new Vector2(c == 0 ? -Gutter * 0.5f : 0f, -Gutter * 0.5f);
            }

            // Étiquette jaune, à cheval sur le bord haut de la case qui porte l'histoire (texte et place réglés par Refresh).
            _storyTag = UiKit.Panel9(col, "Tag", UiKit.Gold, false);
            RectTransform tag = _storyTag.rectTransform;
            tag.sizeDelta = new Vector2(330f, 46f);
            _storyTagText = UiKit.Label(tag, "Text", string.Empty, 24, TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold);
            UiKit.Display(_storyTagText, FontStyle.Bold);
            MangaTheme.Tilt(tag, 3f);
        }

        /// <summary>
        /// Distribue les rôles : la grande case rouge porte toujours le verbe ; d'ordinaire elle lance un combat rapide et le
        /// sommaire ouvre l'histoire, pour un nouveau joueur (<paramref name="storyFirst"/>) elle ouvre le premier chapitre
        /// et le sommaire propose le combat rapide.
        /// </summary>
        static void AssignPrimary(bool storyFirst)
        {
            if (_primary == null) return;
            // Le verbe reste sur la grande case dans tous les cas ; seul son sous-titre (et sa destination) change.
            _primary.SetText(MangaVocabulary.FightVerb);
            _primarySub.text = storyFirst ? MangaVocabulary.StoryStart : MangaVocabulary.QuickFight;
            _primary.OnClick = storyFirst ? (System.Action)(() => MenuShell.ShowPanel(MenuShell.Story)) : QuickFight;
            _storySlot.SetText(storyFirst ? MangaVocabulary.QuickFight : MangaVocabulary.Story);
            _storySlot.OnClick = storyFirst ? QuickFight : (System.Action)(() => MenuShell.ShowPanel(MenuShell.Story));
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
            AssignPrimary(guide.StoryFirst);
            if (_storyTag != null)
            {
                bool tagged = guide.StoryTag.Length > 0;
                _storyTag.gameObject.SetActive(tagged);
                if (tagged)
                {
                    _storyTagText.text = guide.StoryTag;
                    // L'étiquette se pose sur le coin haut droit de la case qui porte l'histoire.
                    RectTransform host = guide.StoryFirst ? _primary.Rect : _storySlot.Rect;
                    RectTransform tag = _storyTag.rectTransform;
                    tag.SetParent(host, false);
                    tag.anchorMin = tag.anchorMax = new Vector2(1f, 1f); tag.pivot = new Vector2(1f, 0.5f);
                    tag.anchoredPosition = new Vector2(-12f, 0f);
                    tag.SetAsLastSibling();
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
