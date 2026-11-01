using System.Collections.Generic;
using ShonenClash.Core;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Story;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Story
{
    /// <summary>
    /// Écran « Mode histoire » du menu (<see cref="MenuShell.Story"/>), construit en uGUI brut dans le conteneur que
    /// la coquille lui passe. Trois onglets : carte des chapitres (état, univers, progression, « Continuer »), arbre de
    /// compétences (nœuds par arc, coût, prérequis, points, déblocage) et équipement des techniques (3 emplacements,
    /// T3 verrouillé avant l'arc 2). Se rafraîchit sur <see cref="StoryRunner.Changed"/>.
    /// </summary>
    public sealed class StoryPanel : MonoBehaviour
    {
        enum Tab { Chapters, Skills, Techniques }

        static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        static readonly Vector2 TopRight = new Vector2(1f, 1f);
        static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
        static readonly Vector2 BottomRight = new Vector2(1f, 0f);

        StoryRunner _runner;
        RectTransform _root, _header, _content;
        readonly List<Button> _tabButtons = new List<Button>();
        Tab _tab = Tab.Chapters;
        string _selectedChapterId;
        string _selectedSkillId;
        int _selectedSlot;
        string _message = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            MenuShell.RegisterPanel(MenuShell.Story, Build);
        }

        /// <summary>Constructeur enregistré auprès de <see cref="MenuShell"/>.</summary>
        public static GameObject Build(RectTransform container)
        {
            RectTransform root = StoryUi.Stretch(StoryUi.Rect(container, "Histoire"));
            var panel = root.gameObject.AddComponent<StoryPanel>();
            panel.Init(root);
            return root.gameObject;
        }

        void Init(RectTransform root)
        {
            _root = root;
            _runner = StoryRunner.Ensure();
            StoryUi.FullImage(root, "Fond", StoryUi.Background);

            _header = StoryUi.Stretch(StoryUi.Rect(root, "Entete"));
            _content = StoryUi.Stretch(StoryUi.Rect(root, "Contenu"), 40f, 230f, 40f, 30f);

            _selectedChapterId = _runner.Session.CurrentChapterId;
            RefreshAll();
        }

        /// <summary>Sélection de la carte « prochain chapitre, bientôt » (chapitre absent du catalogue).</summary>
        const string NextKey = "__suite";
        string _builtForChapter;
        bool _builtFinished;

        static StoryPanel _shown;

        /// <summary>Vrai si un écran Histoire est actif dans la scène courante.</summary>
        public static bool IsShown => _shown != null && _shown.isActiveAndEnabled;

        void OnEnable()
        {
            _shown = this;
            if (_runner != null)
            {
                _runner.Changed -= RefreshAll;
                _runner.Changed += RefreshAll;
                RefreshAll();
            }
        }

        void Start()
        {
            if (_runner != null)
            {
                _runner.Changed -= RefreshAll;
                _runner.Changed += RefreshAll;
            }
        }

        void OnDisable()
        {
            if (_shown == this) _shown = null;
            if (_runner != null) _runner.Changed -= RefreshAll;
        }

        void RefreshAll()
        {
            if (_root == null) return;
            BuildHeader();
            BuildContent();
        }

        // ---------- En-tête et onglets ----------

        void BuildHeader()
        {
            StoryUi.Clear(_header);
            _tabButtons.Clear();
            PlayerProfile p = _runner.Profile;

            // Le bouton « < RETOUR » est celui de la coquille du menu (coin haut gauche, 280 × 96).
            Text title = StoryUi.Text(_header, "Titre", "MODE HISTOIRE", 64, TextAnchor.MiddleLeft, TopLeft, new Vector2(330f, -30f), new Vector2(800f, 80f));
            title.fontStyle = FontStyle.Bold;

            LevelSnapshot level = LevelSnapshot.Of(p);
            Text lvl = StoryUi.Text(_header, "Niveau", "Niveau " + level.Level, 36, TextAnchor.MiddleRight, TopRight,
                new Vector2(-520f, -28f), new Vector2(260f, 50f));
            lvl.fontStyle = FontStyle.Bold;
            StoryUi.Bar(_header, "Xp", TopRight, new Vector2(-40f, -38f), new Vector2(460f, 30f), StoryUi.Accent, level.Ratio);
            string xp = level.XpToNext <= 0 ? "Niveau maximal"
                : level.Capped ? "Plafond du chapitre atteint"
                : level.XpInLevel + " / " + level.XpToNext + " XP";
            Text xpText = StoryUi.Text(_header, "XpTexte", xp, 24, TextAnchor.MiddleRight, TopRight, new Vector2(-40f, -74f), new Vector2(460f, 34f));
            xpText.color = StoryUi.TextDim;
            int points = p.SkillPointsAvailable;
            Text pts = StoryUi.Text(_header, "Points", points + (points > 1 ? " points" : " point") + " de compétence", 26,
                TextAnchor.MiddleRight, TopRight, new Vector2(-40f, -112f), new Vector2(460f, 34f));
            pts.color = points > 0 ? StoryUi.Gold : StoryUi.TextDim;

            AddTab("Chapitres", Tab.Chapters, 40f);
            AddTab("Compétences" + (SkillTree.GetPurchasable(p).Count > 0 ? "  (!)" : ""), Tab.Skills, 400f);
            AddTab("Techniques", Tab.Techniques, 760f);
        }

        void AddTab(string label, Tab tab, float x)
        {
            Button b = StoryUi.Button(_header, "Onglet_" + tab, label, 32, TopLeft, new Vector2(x, -136f), new Vector2(340f, 76f),
                tab == _tab ? StoryUi.Accent : StoryUi.PanelLight, () =>
                {
                    _tab = tab;
                    _message = "";
                    RefreshAll();
                });
            _tabButtons.Add(b);
        }

        void BuildContent()
        {
            StoryUi.Clear(_content);
            switch (_tab)
            {
                case Tab.Chapters: BuildChapters(); break;
                case Tab.Skills: BuildSkills(); break;
                case Tab.Techniques: BuildTechniques(); break;
            }
        }

        // ---------- Chapitres ----------

        void BuildChapters()
        {
            StorySession session = _runner.Session;
            List<ChapterStatus> statuses = session.GetAllStatuses();
            bool beyondCatalog = session.IsWaitingForContent || session.IsStoryFinished;

            // Le chapitre courant a changé (fin de chapitre, profil rechargé) : on le resélectionne.
            if (session.CurrentChapterId != _builtForChapter)
            {
                _builtForChapter = session.CurrentChapterId;
                _selectedChapterId = session.CurrentChapterId;
            }
            // L'histoire vient de se terminer (le chapitre courant reste « final ») : carte « Histoire terminée ».
            if (session.IsStoryFinished != _builtFinished)
            {
                _builtFinished = session.IsStoryFinished;
                if (_builtFinished) _selectedChapterId = NextKey;
            }
            if (StoryCatalog.GetChapter(_selectedChapterId) == null)
                _selectedChapterId = beyondCatalog ? NextKey : statuses.Count > 0 ? statuses[0].Chapter.Id : null;

            // Six chapitres (prologue → final) + éventuellement une carte « bientôt » ou « Histoire terminée » :
            // cartes compactes (104 px) pour tenir dans la hauteur de référence.
            bool extra = session.IsWaitingForContent || session.IsStoryFinished;
            _cardSlots = Mathf.Max(MinCardSlots, statuses.Count + (extra ? 1 : 0));
            int index = 0;
            foreach (ChapterStatus status in statuses) ChapterCard(status, index++);
            if (session.IsWaitingForContent) ComingSoonCard(session, index);
            else if (session.IsStoryFinished) StoryFinishedCard(index);

            RectTransform detail = StoryUi.Rect(_content, "Detail");
            detail.anchorMin = Vector2.zero;
            detail.anchorMax = Vector2.one;
            detail.offsetMin = new Vector2(880f, 0f);
            detail.offsetMax = Vector2.zero;
            detail.gameObject.AddComponent<Image>().color = StoryUi.Panel;
            BuildChapterDetail(detail, session);
        }

        /// <summary>La liste se partage la hauteur disponible (variable selon l'écran) en au moins 7 rangées.</summary>
        const int MinCardSlots = 7;
        const float CardGap = 8f;
        int _cardSlots = MinCardSlots;

        Button CardShell(string name, int index, bool selected, System.Action onClick, Color stripeColor, out Transform t)
        {
            Button card = StoryUi.Button(_content, name, "", 10, TopLeft, Vector2.zero, Vector2.zero,
                selected ? StoryUi.PanelLight : StoryUi.Panel, onClick);
            var rt = (RectTransform)card.transform;
            float f = 1f / _cardSlots;
            rt.anchorMin = new Vector2(0f, 1f - (index + 1) * f);
            rt.anchorMax = new Vector2(0f, 1f - index * f);
            rt.pivot = new Vector2(0f, 1f);
            rt.offsetMin = new Vector2(0f, CardGap * 0.5f);
            rt.offsetMax = new Vector2(820f, -CardGap * 0.5f);
            t = rt;
            Image stripe = StoryUi.Image(t, "Univers", stripeColor, BottomLeft, Vector2.zero, Vector2.zero);
            RectTransform srt = stripe.rectTransform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = new Vector2(0f, 1f);
            srt.pivot = new Vector2(0f, 0.5f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = new Vector2(14f, 0f);
            stripe.raycastTarget = false;
            if (selected)
            {
                var outline = card.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(StoryUi.Gold.r, StoryUi.Gold.g, StoryUi.Gold.b, 0.8f);
                outline.effectDistance = new Vector2(3f, -3f);
            }
            return card;
        }

        void ChapterCard(ChapterStatus status, int index)
        {
            Chapter chapter = status.Chapter;
            bool locked = status.State == ChapterState.Locked;
            Color universeColor = StoryUi.UniverseColor(chapter.Universe);
            CardShell("Chapitre_" + chapter.Id, index, chapter.Id == _selectedChapterId, () =>
            {
                _selectedChapterId = chapter.Id;
                _message = "";
                RefreshAll();
            }, locked ? StoryUi.Locked : universeColor, out Transform t);

            Text title = StoryUi.Text(t, "Titre", chapter.Title, 30, TextAnchor.UpperLeft, TopLeft, new Vector2(34f, -10f), new Vector2(560f, 38f));
            title.fontStyle = FontStyle.Bold;
            if (locked) title.color = StoryUi.TextDim;
            Text universe = StoryUi.Text(t, "Monde", StoryUi.UniverseName(chapter.Universe) + "  ·  niv. max " + chapter.LevelCap, 22,
                TextAnchor.UpperLeft, TopLeft, new Vector2(34f, -46f), new Vector2(480f, 28f));
            universe.color = locked ? StoryUi.Locked : Color.Lerp(universeColor, StoryUi.TextDim, 0.4f);

            string state; Color stateColor;
            switch (status.State)
            {
                case ChapterState.Completed: state = "TERMINÉ"; stateColor = StoryUi.Success; break;
                case ChapterState.InProgress: state = "EN COURS"; stateColor = StoryUi.Gold; break;
                default: state = "VERROUILLÉ"; stateColor = StoryUi.Locked; break;
            }
            Text stateText = StoryUi.Text(t, "Etat", state, 24, TextAnchor.UpperRight, TopRight, new Vector2(-20f, -12f), new Vector2(220f, 32f));
            stateText.color = stateColor;
            stateText.fontStyle = FontStyle.Bold;
            if (status.State == ChapterState.Completed)
            {
                // Coche : pastille verte (la police intégrée n'a pas de glyphe ✓).
                Image tick = StoryUi.Image(t, "Coche", StoryUi.Success, TopRight, new Vector2(-150f, -10f), new Vector2(34f, 34f));
                tick.sprite = StoryUi.Circle;
                tick.raycastTarget = false;
                Text v = StoryUi.Text(tick.transform, "V", "OK", 14, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f));
                v.fontStyle = FontStyle.Bold;
            }

            Text battles = StoryUi.Text(t, "Combats", "Combats " + status.BattlesCleared + "/" + status.BattleCount, 22,
                TextAnchor.UpperRight, TopRight, new Vector2(-20f, -46f), new Vector2(260f, 28f));
            battles.color = StoryUi.TextDim;
            float ratio = status.NodeCount == 0 ? 0f : status.NodeIndex / (float)status.NodeCount;
            StoryUi.Bar(t, "Progression", BottomLeft, new Vector2(34f, 6f), new Vector2(766f, 10f), locked ? StoryUi.Locked : universeColor, ratio);
        }

        /// <summary>Carte verrouillée d'un chapitre suivant pas encore écrit (« Arc 2 : bientôt »).</summary>
        void ComingSoonCard(StorySession session, int index)
        {
            CardShell("Chapitre_suite", index, _selectedChapterId == NextKey, () =>
            {
                _selectedChapterId = NextKey;
                RefreshAll();
            }, StoryUi.Locked, out Transform t);
            Text title = StoryUi.Text(t, "Titre", ComingSoonTitle(session), 30, TextAnchor.UpperLeft, TopLeft, new Vector2(34f, -10f), new Vector2(560f, 38f));
            title.fontStyle = FontStyle.Bold;
            title.color = StoryUi.TextDim;
            Text sub = StoryUi.Text(t, "Monde", "Suite du voyage à venir", 22, TextAnchor.UpperLeft, TopLeft, new Vector2(34f, -46f), new Vector2(560f, 28f));
            sub.color = StoryUi.TextDim;
            Text state = StoryUi.Text(t, "Etat", "VERROUILLÉ", 24, TextAnchor.UpperRight, TopRight, new Vector2(-20f, -12f), new Vector2(220f, 32f));
            state.color = StoryUi.Locked;
            state.fontStyle = FontStyle.Bold;
        }

        /// <summary>Carte « Histoire terminée » après <c>final_end</c>.</summary>
        void StoryFinishedCard(int index)
        {
            CardShell("Chapitre_fin", index, _selectedChapterId == NextKey, () =>
            {
                _selectedChapterId = NextKey;
                RefreshAll();
            }, StoryUi.Gold, out Transform t);
            Text title = StoryUi.Text(t, "Titre", "Histoire terminée", 30, TextAnchor.UpperLeft, TopLeft, new Vector2(34f, -10f), new Vector2(560f, 38f));
            title.fontStyle = FontStyle.Bold;
            title.color = StoryUi.Gold;
            Text sub = StoryUi.Text(t, "Monde", "Fin de l'histoire V1 : chaque chapitre peut être rejoué", 22, TextAnchor.UpperLeft, TopLeft,
                new Vector2(34f, -46f), new Vector2(760f, 28f));
            sub.color = StoryUi.TextDim;
        }

        static string ComingSoonTitle(StorySession session) => ChapterLabel(session.CurrentChapterId) + " : bientôt";

        void BuildChapterDetail(RectTransform detail, StorySession session)
        {
            Chapter chapter = StoryCatalog.GetChapter(_selectedChapterId);
            if (chapter == null)
            {
                if (session.IsStoryFinished) BuildFinishedDetail(detail, session);
                else BuildComingSoonDetail(detail, session);
                return;
            }

            ChapterStatus status = session.GetStatus(chapter);
            Text title = StoryUi.Text(detail, "Titre", chapter.Title, 46, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -30f), new Vector2(900f, 60f));
            title.fontStyle = FontStyle.Bold;
            Text world = StoryUi.Text(detail, "Monde", StoryUi.UniverseName(chapter.Universe) + "  ·  niveau max " + chapter.LevelCap,
                28, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -96f), new Vector2(900f, 40f));
            world.color = StoryUi.UniverseColor(chapter.Universe);
            Text synopsis = StoryUi.Text(detail, "Resume", chapter.Synopsis, 32, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -160f),
                new Vector2(860f, 120f), wrap: true);
            synopsis.color = StoryUi.TextDim;
            StoryUi.Text(detail, "Combats", "Combats gagnés : " + status.BattlesCleared + " / " + status.BattleCount, 30,
                TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -300f), new Vector2(860f, 40f));

            if (status.State == ChapterState.Locked)
            {
                Text locked = StoryUi.Text(detail, "Verrou", "Verrouillé : termine d'abord le chapitre précédent.", 32,
                    TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -360f), new Vector2(860f, 50f));
                locked.color = StoryUi.TextDim;
                return;
            }

            if (status.State == ChapterState.Completed)
            {
                Text done = StoryUi.Text(detail, "Fini", "Chapitre terminé.", 36, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -360f), new Vector2(860f, 50f));
                done.color = StoryUi.Success;
                Text rule = StoryUi.Text(detail, "Regle", "Rejouer : les combats seulement, sans XP ni récompense ; ta progression ne change pas.",
                    24, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -420f), new Vector2(860f, 70f), wrap: true);
                rule.color = StoryUi.TextDim;
                Button replay = StoryUi.Button(detail, "Rejouer", "REJOUER LE CHAPITRE", 38, BottomLeft, new Vector2(40f, 40f), new Vector2(560f, 120f),
                    StoryUi.AccentDim, () => _runner.StartReplay(chapter.Id));
                replay.interactable = _runner.CanReplay(chapter.Id);
                return;
            }

            StoryNode next = session.CurrentNode;
            Text step = StoryUi.Text(detail, "Etape", "Prochaine étape : " + StorySession.Describe(next), 32, TextAnchor.UpperLeft, TopLeft,
                new Vector2(40f, -360f), new Vector2(860f, 50f));
            step.color = StoryUi.Gold;

            string label = session.CurrentNodeIndex == 0 && session.CurrentChapterId == StoryCatalog.FirstChapterId ? "COMMENCER" : "CONTINUER";
            Button go = StoryUi.Button(detail, "Continuer", label, 44, BottomLeft, new Vector2(40f, 40f), new Vector2(520f, 120f), StoryUi.Accent,
                () => _runner.Continue());
            go.interactable = session.CanContinue;
        }

        void BuildComingSoonDetail(RectTransform detail, StorySession session)
        {
            Text head = StoryUi.Text(detail, "Titre", ComingSoonTitle(session), 46, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -30f), new Vector2(900f, 60f));
            head.fontStyle = FontStyle.Bold;
            Text body = StoryUi.Text(detail, "Attente",
                "Suite du voyage à venir.\nTu as terminé tous les chapitres écrits : la fissure suivante s'ouvrira bientôt.",
                34, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -120f), new Vector2(860f, 200f), wrap: true);
            body.color = StoryUi.TextDim;
            Button wait = StoryUi.Button(detail, "Continuer", "CONTINUER", 44, BottomLeft, new Vector2(40f, 40f), new Vector2(520f, 120f),
                StoryUi.Accent, () => _runner.Continue());
            wait.interactable = false;
        }

        void BuildFinishedDetail(RectTransform detail, StorySession session)
        {
            PlayerProfile p = _runner.Profile;
            Text head = StoryUi.Text(detail, "Titre", "Histoire terminée", 46, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -30f), new Vector2(900f, 60f));
            head.fontStyle = FontStyle.Bold;
            head.color = StoryUi.Gold;
            int battles = 0;
            foreach (Chapter c in StoryCatalog.Chapters) battles += StoryCatalog.CountBattles(c.Id);
            Text recap = StoryUi.Text(detail, "Recap",
                "Niveau " + p.Level + "  ·  combats gagnés " + p.Story.ClearedBattleCount + " / " + battles + "  ·  meilleur combo " + p.Stats.BestCombo,
                30, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -110f), new Vector2(860f, 40f));
            recap.color = Color.white;
            Text body = StoryUi.Text(detail, "Texte",
                "Merci d'avoir joué !\nRejouer un chapitre : choisis-le dans la liste. On rejoue ses combats seulement, " +
                "sans XP ni récompense ; ton niveau et tes compétences ne changent pas.",
                28, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -170f), new Vector2(860f, 200f), wrap: true);
            body.color = StoryUi.TextDim;
            if (_message.Length > 0)
            {
                Text msg = StoryUi.Text(detail, "Message", _message, 28, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -380f), new Vector2(860f, 40f));
                msg.color = StoryUi.Gold;
            }
            StoryUi.Button(detail, "RejouerUn", "REJOUER UN CHAPITRE", 38, BottomLeft, new Vector2(40f, 40f), new Vector2(560f, 120f),
                StoryUi.Accent, () =>
                {
                    _selectedChapterId = StoryCatalog.FirstChapterId;
                    _message = "";
                    RefreshAll();
                });
        }

        static string ChapterLabel(string chapterId)
        {
            switch (chapterId)
            {
                case ChapterIds.Prologue: return "Prologue";
                case ChapterIds.Arc1Dragonball: return "Arc 1";
                case ChapterIds.Arc2Naruto: return "Arc 2";
                case ChapterIds.Arc3Bleach: return "Arc 3";
                case ChapterIds.Arc4Onepiece: return "Arc 4";
                case ChapterIds.Final: return "Chapitre final";
                default: return chapterId;
            }
        }

        static string ColumnLabel(string chapterId)
        {
            switch (chapterId)
            {
                case ChapterIds.Prologue: return "Prologue · Noyau";
                case ChapterIds.Arc1Dragonball: return "Arc 1 · Ki";
                case ChapterIds.Arc2Naruto: return "Arc 2 · Ninjutsu";
                case ChapterIds.Arc3Bleach: return "Arc 3 · Zanpakuto";
                case ChapterIds.Arc4Onepiece: return "Arc 4 · Haki";
                case ChapterIds.Final: return "Final · Forme";
                default: return chapterId;
            }
        }

        // ---------- Arbre de compétences ----------

        void BuildSkills()
        {
            PlayerProfile p = _runner.Profile;
            const float detailHeight = 230f;
            RectTransform grid = StoryUi.Stretch(StoryUi.Rect(_content, "Arbre"), 0f, 0f, 0f, detailHeight + 20f);

            for (int c = 0; c < ChapterIds.Count; c++)
            {
                string chapterId = ChapterIds.At(c);
                RectTransform column = StoryUi.Rect(grid, "Colonne_" + chapterId);
                column.anchorMin = new Vector2(c / (float)ChapterIds.Count, 0f);
                column.anchorMax = new Vector2((c + 1) / (float)ChapterIds.Count, 1f);
                column.offsetMin = new Vector2(6f, 0f);
                column.offsetMax = new Vector2(-6f, 0f);
                bool arcReached = ChapterIds.IndexOf(p.Story.CurrentChapter) >= c;

                Text header = TopRowText(column, ColumnLabel(chapterId), 26, 0f, 40f);
                header.color = arcReached ? StoryUi.Gold : StoryUi.TextDim;
                header.fontStyle = FontStyle.Bold;

                float y = -52f;
                foreach (SkillNode skill in SkillTree.All)
                {
                    if (skill.UnlockChapter != chapterId) continue;
                    SkillCard(column, skill, p, y);
                    y -= 112f;
                }
            }

            BuildSkillDetail(p, detailHeight);
        }

        void SkillCard(RectTransform column, SkillNode skill, PlayerProfile p, float y)
        {
            SkillUnlockStatus status = SkillTree.Evaluate(p, skill.Id);
            Color color;
            switch (status)
            {
                case SkillUnlockStatus.AlreadyUnlocked: color = new Color(0.16f, 0.42f, 0.27f, 1f); break;
                case SkillUnlockStatus.Ok: color = StoryUi.Accent; break;
                case SkillUnlockStatus.NotEnoughPoints: color = StoryUi.AccentDim; break;
                default: color = new Color(0.18f, 0.18f, 0.22f, 1f); break;
            }
            bool selected = skill.Id == _selectedSkillId;
            Button b = StoryUi.Button(column, "Competence_" + skill.Id, "", 10, TopLeft, Vector2.zero, Vector2.zero, color, () =>
            {
                _selectedSkillId = skill.Id;
                _message = "";
                RefreshAll();
            });
            RectTransform rt = (RectTransform)b.transform;
            TopRow(rt, y, 100f);
            if (selected)
            {
                var outline = b.gameObject.AddComponent<Outline>();
                outline.effectColor = StoryUi.Gold;
                outline.effectDistance = new Vector2(4f, -4f);
            }

            Text name = StoryUi.Text(rt, "Nom", skill.Name, 26, TextAnchor.UpperLeft, TopLeft, new Vector2(14f, -10f), new Vector2(280f, 34f));
            name.fontStyle = FontStyle.Bold;
            if (status == SkillUnlockStatus.ArcNotReached || status == SkillUnlockStatus.PrerequisiteMissing) name.color = StoryUi.TextDim;
            string kind = skill.IsTechnique ? "Technique" : skill.Branch == SkillBranch.Stats ? "Stat" : "Passif";
            string sub = status == SkillUnlockStatus.AlreadyUnlocked ? kind + " · acquise" : kind + " · " + skill.Cost + (skill.Cost > 1 ? " pts" : " pt");
            Text subText = StoryUi.Text(rt, "Info", sub, 22, TextAnchor.LowerLeft, BottomLeft, new Vector2(14f, 10f), new Vector2(280f, 30f));
            subText.color = StoryUi.TextDim;
        }

        void BuildSkillDetail(PlayerProfile p, float height)
        {
            Image bar = StoryUi.Image(_content, "DetailCompetence", StoryUi.Panel, BottomLeft, Vector2.zero, Vector2.zero);
            RectTransform rt = bar.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = new Vector2(0f, height);

            SkillNode skill = SkillTree.Get(_selectedSkillId);
            if (skill == null)
            {
                Text hint = StoryUi.Text(rt, "Aide", "Touchez une compétence pour voir ses détails. Points disponibles : " + p.SkillPointsAvailable,
                    30, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(1400f, 60f));
                hint.color = StoryUi.TextDim;
                return;
            }

            SkillUnlockStatus status = SkillTree.Evaluate(p, skill.Id);
            Text name = StoryUi.Text(rt, "Nom", skill.Name, 40, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -20f), new Vector2(1100f, 50f));
            name.fontStyle = FontStyle.Bold;
            StoryUi.Text(rt, "Description", skill.Description, 28, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -76f),
                new Vector2(1150f, 70f), wrap: true).color = StoryUi.TextDim;

            string prereq = skill.Prerequisites.Count == 0 ? "Aucun prérequis" : "Prérequis : " + PrerequisiteNames(skill, p);
            StoryUi.Text(rt, "Prerequis", prereq, 26, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -150f), new Vector2(1150f, 34f));

            string statusText = _message.Length > 0 ? _message : StatusLabel(status, skill);
            Text st = StoryUi.Text(rt, "Etat", statusText, 28, TextAnchor.UpperRight, TopRight, new Vector2(-40f, -26f), new Vector2(560f, 40f));
            st.color = status == SkillUnlockStatus.AlreadyUnlocked ? StoryUi.Success : status == SkillUnlockStatus.Ok ? StoryUi.Gold : StoryUi.TextDim;

            if (status != SkillUnlockStatus.AlreadyUnlocked)
            {
                Button unlock = StoryUi.Button(rt, "Debloquer", "DÉBLOQUER  (" + skill.Cost + (skill.Cost > 1 ? " pts)" : " pt)"), 32,
                    BottomRight, new Vector2(-40f, 30f), new Vector2(460f, 96f), StoryUi.Accent, () => UnlockSkill(skill));
                unlock.interactable = status == SkillUnlockStatus.Ok;
            }
        }

        void UnlockSkill(SkillNode skill)
        {
            PlayerProfile p = _runner.Profile;
            SkillUnlockStatus status = p.TryUnlockSkill(skill.Id);
            if (status == SkillUnlockStatus.Ok)
            {
                AudioDirector.Sfx(SfxId.UiConfirm, 1f, 0f);
                _message = skill.Name + " débloquée !";
                _runner.SaveAndNotify();
            }
            else
            {
                _message = StatusLabel(status, skill);
                RefreshAll();
            }
        }

        static string PrerequisiteNames(SkillNode skill, PlayerProfile p)
        {
            var parts = new List<string>();
            foreach (string id in skill.Prerequisites)
            {
                SkillNode pre = SkillTree.Get(id);
                string name = pre != null ? pre.Name : id;
                parts.Add(p.IsSkillUnlocked(id) ? name + " (ok)" : name);
            }
            return string.Join(", ", parts);
        }

        static string StatusLabel(SkillUnlockStatus status, SkillNode skill)
        {
            switch (status)
            {
                case SkillUnlockStatus.AlreadyUnlocked: return "Acquise";
                case SkillUnlockStatus.Ok: return "Disponible";
                case SkillUnlockStatus.NotEnoughPoints: return "Points insuffisants";
                case SkillUnlockStatus.PrerequisiteMissing: return "Prérequis manquant";
                case SkillUnlockStatus.ArcNotReached: return "S'ouvre : " + ChapterLabel(skill.UnlockChapter);
                default: return "Inconnue";
            }
        }

        // ---------- Techniques équipées ----------

        void BuildTechniques()
        {
            PlayerProfile p = _runner.Profile;
            if (_selectedSlot < 0 || _selectedSlot >= PlayerProfile.SlotCount) _selectedSlot = 0;

            for (int slot = 0; slot < PlayerProfile.SlotCount; slot++) SlotCard(p, slot);

            Button remove = StoryUi.Button(_content, "Retirer", "RETIRER", 30, TopLeft, new Vector2(1380f, -40f), new Vector2(260f, 90f),
                StoryUi.Locked, () =>
                {
                    if (_runner.Profile.UnequipTechnique(_selectedSlot))
                    {
                        _message = "T" + (_selectedSlot + 1) + " vidé.";
                        _runner.SaveAndNotify();
                    }
                });
            remove.interactable = !string.IsNullOrEmpty(p.GetEquippedTechnique(_selectedSlot));

            Text label = StoryUi.Text(_content, "Liste", "Techniques débloquées : touchez-en une pour l'équiper en T" + (_selectedSlot + 1), 30,
                TextAnchor.UpperLeft, TopLeft, new Vector2(0f, -210f), new Vector2(1500f, 40f));
            label.color = StoryUi.TextDim;

            int index = 0;
            foreach (TechniqueDef def in HeroTechniques.All)
            {
                if (!p.IsSkillUnlocked(def.Id)) continue;
                float x = (index % 4) * 420f;
                float y = -270f - (index / 4) * 170f;
                TechniqueCard(p, def, x, y);
                index++;
            }
            if (index == 0)
                StoryUi.Text(_content, "Aucune", "Aucune technique débloquée.", 30, TextAnchor.UpperLeft, TopLeft, new Vector2(0f, -270f), new Vector2(800f, 40f));

            if (_message.Length > 0)
            {
                Text msg = StoryUi.Text(_content, "Message", _message, 30, TextAnchor.LowerLeft, BottomLeft, new Vector2(0f, 10f), new Vector2(1500f, 40f));
                msg.color = StoryUi.Gold;
            }
        }

        void SlotCard(PlayerProfile p, int slot)
        {
            bool unlocked = p.IsSlotUnlocked(slot);
            bool selected = slot == _selectedSlot;
            string id = p.GetEquippedTechnique(slot);
            TechniqueDef def = HeroTechniques.Get(id);
            Color bg = !unlocked ? new Color(0.14f, 0.14f, 0.17f, 1f) : selected ? StoryUi.PanelLight : StoryUi.Panel;
            int captured = slot;
            Button b = StoryUi.Button(_content, "Emplacement_" + slot, "", 10, TopLeft, new Vector2(slot * 450f, 0f), new Vector2(420f, 170f), bg, () =>
            {
                _selectedSlot = captured;
                _message = unlocked ? "" : "T3 s'ouvre à l'arc 2, ou avec les Clones de l'ombre.";
                RefreshAll();
            });
            if (selected)
            {
                var outline = b.gameObject.AddComponent<Outline>();
                outline.effectColor = StoryUi.Gold;
                outline.effectDistance = new Vector2(4f, -4f);
            }
            Transform t = b.transform;
            Text key = StoryUi.Text(t, "Touche", "T" + (slot + 1), 44, TextAnchor.UpperLeft, TopLeft, new Vector2(20f, -14f), new Vector2(100f, 56f));
            key.fontStyle = FontStyle.Bold;
            key.color = unlocked ? StoryUi.Gold : StoryUi.TextDim;

            string name = !unlocked ? "Verrouillé" : def != null ? def.DisplayName : "Vide";
            Text n = StoryUi.Text(t, "Nom", name, 30, TextAnchor.UpperLeft, TopLeft, new Vector2(20f, -76f), new Vector2(380f, 40f));
            if (!unlocked || def == null) n.color = StoryUi.TextDim;
            if (def != null && unlocked)
            {
                Text info = StoryUi.Text(t, "Info", StoryUi.KindLabel(def) + " · " + Mathf.RoundToInt(def.EnergyCost) + " énergie", 22,
                    TextAnchor.LowerLeft, BottomLeft, new Vector2(20f, 12f), new Vector2(380f, 30f));
                info.color = StoryUi.TextDim;
            }
            else if (!unlocked)
            {
                Text info = StoryUi.Text(t, "Info", "S'ouvre à l'arc 2", 22, TextAnchor.LowerLeft, BottomLeft, new Vector2(20f, 12f), new Vector2(380f, 30f));
                info.color = StoryUi.TextDim;
            }
        }

        void TechniqueCard(PlayerProfile p, TechniqueDef def, float x, float y)
        {
            int equippedSlot = -1;
            for (int s = 0; s < PlayerProfile.SlotCount; s++) if (p.GetEquippedTechnique(s) == def.Id) equippedSlot = s;
            Color bg = equippedSlot >= 0 ? StoryUi.AccentDim : StoryUi.Panel;
            Button b = StoryUi.Button(_content, "Technique_" + def.Id, "", 10, TopLeft, new Vector2(x, y), new Vector2(400f, 150f), bg, () => Equip(def));
            Transform t = b.transform;
            Text name = StoryUi.Text(t, "Nom", def.DisplayName, 28, TextAnchor.UpperLeft, TopLeft, new Vector2(18f, -14f), new Vector2(370f, 38f));
            name.fontStyle = FontStyle.Bold;
            Text info = StoryUi.Text(t, "Info", StoryUi.KindLabel(def) + " · " + Mathf.RoundToInt(def.EnergyCost) + " énergie · "
                + Mathf.RoundToInt(def.Damage) + " dégâts", 22, TextAnchor.UpperLeft, TopLeft, new Vector2(18f, -62f), new Vector2(370f, 30f));
            info.color = StoryUi.TextDim;
            if (equippedSlot >= 0)
            {
                Text eq = StoryUi.Text(t, "Equipee", "Équipée en T" + (equippedSlot + 1), 22, TextAnchor.LowerLeft, BottomLeft,
                    new Vector2(18f, 12f), new Vector2(370f, 30f));
                eq.color = StoryUi.Gold;
            }
        }

        void Equip(TechniqueDef def)
        {
            EquipResult result = _runner.Profile.EquipTechnique(_selectedSlot, def.Id);
            switch (result)
            {
                case EquipResult.Ok:
                    AudioDirector.Sfx(SfxId.UiConfirm, 1f, 0f);
                    _message = def.DisplayName + " équipée en T" + (_selectedSlot + 1) + ".";
                    _runner.SaveAndNotify();
                    return;
                case EquipResult.SlotLocked: _message = "T3 s'ouvre à l'arc 2, ou avec les Clones de l'ombre."; break;
                case EquipResult.SkillNotUnlocked: _message = "Technique pas encore débloquée."; break;
                default: _message = "Impossible d'équiper cette technique ici."; break;
            }
            RefreshAll();
        }

        // ---------- Mise en page ----------

        /// <summary>Ligne étirée en largeur, ancrée en haut du parent (y négatif vers le bas).</summary>
        static void TopRow(RectTransform rt, float y, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(0f, height);
        }

        static Text TopRowText(RectTransform parent, string text, int size, float y, float height)
        {
            Text t = StoryUi.Text(parent, "Entete", text, size, TextAnchor.MiddleCenter, TopLeft, Vector2.zero, Vector2.zero);
            TopRow(t.rectTransform, y, height);
            return t;
        }
    }
}
