using System;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Story;
using ShonenClash.Game.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Story
{
    /// <summary>
    /// Écrans plein écran du mode histoire, construits dans la surimpression du <see cref="StoryRunner"/> :
    /// récompense, résultat de combat, fin de chapitre. Chacun appelle son rappel puis se détruit.
    /// </summary>
    static class StoryScreens
    {
        static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        // ---------- Récompense ----------

        public static GameObject ShowReward(RectTransform parent, RewardOutcome o, Action onClose)
        {
            RectTransform card = Card(parent, "Recompense", out GameObject root, 1100f, 860f);
            Title(card, "RÉCOMPENSE", StoryUi.Gold, -40f);
            StoryUi.Text(card, "Nom", o.Node.Title, 54, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -130f),
                new Vector2(1000f, 70f)).fontStyle = FontStyle.Bold;
            Text body = StoryUi.Text(card, "Texte", o.Node.Text, 32, TextAnchor.UpperCenter, new Vector2(0.5f, 1f),
                new Vector2(0f, -215f), new Vector2(940f, 110f), wrap: true);
            body.color = StoryUi.TextDim;

            float y = -335f;
            if (o.Node.Xp > 0)
            {
                Line(card, "+" + o.Node.Xp + " XP", StoryUi.Gold, 40, y);
                y -= 60f;
            }
            if (o.GrantedSkillId.Length > 0)
            {
                SkillNode skill = SkillTree.Get(o.GrantedSkillId);
                Line(card, "Compétence débloquée : " + (skill != null ? skill.Name : o.GrantedSkillId), StoryUi.Success, 34, y);
                y -= 50f;
            }
            if (o.EquippedSlot >= 0)
            {
                SkillNode skill = SkillTree.Get(o.EquippedTechniqueId);
                Line(card, (skill != null ? skill.Name : o.EquippedTechniqueId) + " est équipée en T" + (o.EquippedSlot + 1), Color.white, 30, y);
                y -= 50f;
            }

            LevelBar.Create(card, new Vector2(0f, 200f), o.Before, o.After);
            Line(card, "Points de compétence : " + o.After.SkillPoints, StoryUi.TextDim, 28, 150f, bottomAnchored: true);

            StoryUi.Button(card, "Continuer", "CONTINUER", 38, new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(420f, 100f),
                StoryUi.Accent, () => Close(root, onClose, SfxId.UiConfirm));
            return root;
        }

        // ---------- Résultat de combat ----------

        public static GameObject ShowBattleResult(RectTransform parent, BattleOutcome o, Action onContinue, Action onRetry, Action onQuit)
        {
            RectTransform card = Card(parent, "Resultat", out GameObject root, 1100f, 940f);
            bool won = o.Won;
            AudioDirector.Sfx(won ? SfxId.Victory : SfxId.Defeat, 0.9f, 0f);

            Title(card, won ? "VICTOIRE !" : "DÉFAITE", won ? StoryUi.Gold : StoryUi.Danger, -36f);
            Text against = StoryUi.Text(card, "Adversaire", "contre " + o.Node.OpponentName, 32, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(1000f, 44f));
            against.color = StoryUi.TextDim;

            XpBreakdown xp = o.Report.Xp;
            float y = -200f;
            if (won)
            {
                y = XpLine(card, "Victoire", xp.Base, y);
                if (xp.RankBonus != 0) y = XpLine(card, "Rang de combo", xp.RankBonus, y);
                if (xp.HpBonus != 0) y = XpLine(card, "PV restants", xp.HpBonus, y);
            }
            else
            {
                y = XpLine(card, "Consolation", xp.Base, y);
            }
            if (xp.AiAdjustment != 0) y = XpLine(card, "Niveau de l'adversaire", xp.AiAdjustment, y);
            if (xp.FirstVictoryBonus != 0) y = XpLine(card, "Première victoire", xp.FirstVictoryBonus, y);
            Image sep = StoryUi.Image(card, "Separateur", new Color(1f, 1f, 1f, 0.25f), new Vector2(0.5f, 1f), new Vector2(0f, y - 4f), new Vector2(700f, 3f));
            sep.raycastTarget = false;
            y = XpLine(card, "Total", xp.Total, y - 14f, StoryUi.Gold, 38);

            if (o.Report.NewBestRank && won && !o.Report.FirstVictory)
            {
                Line(card, "Nouveau record de rang sur ce combat !", StoryUi.Success, 28, y - 6f);
                y -= 44f;
            }
            if (o.Report.LevelUp.LeveledUp)
            {
                int pts = o.Report.LevelUp.SkillPointsGained;
                Line(card, "+" + pts + (pts > 1 ? " points" : " point") + " de compétence", StoryUi.Success, 30, y - 6f);
                y -= 44f;
            }
            if (o.Report.LevelUp.CappedByChapter)
                Line(card, "Niveau maximal du chapitre : l'XP est conservée.", StoryUi.TextDim, 26, y - 6f);

            LevelBar.Create(card, new Vector2(0f, 160f), o.Before, o.After);

            if (won)
            {
                StoryUi.Button(card, "Continuer", "CONTINUER", 38, new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(420f, 100f),
                    StoryUi.Accent, () => Close(root, onContinue, SfxId.UiConfirm));
            }
            else
            {
                StoryUi.Button(card, "Reessayer", "RÉESSAYER", 36, new Vector2(0.5f, 0f), new Vector2(-230f, 36f), new Vector2(400f, 100f),
                    StoryUi.Accent, () => Close(root, onRetry, SfxId.UiConfirm));
                StoryUi.Button(card, "Quitter", "QUITTER", 36, new Vector2(0.5f, 0f), new Vector2(230f, 36f), new Vector2(400f, 100f),
                    StoryUi.Locked, () => Close(root, onQuit, SfxId.UiBack));
            }
            return root;
        }

        // ---------- Fin de chapitre ----------

        public static GameObject ShowChapterEnd(RectTransform parent, ChapterEndOutcome o, Action onNext, Action onClose)
        {
            RectTransform card = Card(parent, "FinChapitre", out GameObject root, 1200f, 720f);
            Title(card, o.Node.Title.ToUpperInvariant(), StoryUi.Gold, -40f);
            Text epilogue = StoryUi.Text(card, "Epilogue", o.Node.Epilogue, 34, TextAnchor.UpperCenter, new Vector2(0.5f, 1f),
                new Vector2(0f, -150f), new Vector2(1080f, 120f), wrap: true);
            epilogue.fontStyle = FontStyle.Italic;

            float y = -310f;
            if (o.Released.LeveledUp)
            {
                Line(card, "Le plafond de niveau s'ouvre : niveau " + o.Released.NewLevel + " !", StoryUi.Success, 34, y);
                AudioDirector.Sfx(SfxId.LevelUp, 1f, 0f);
                y -= 56f;
            }

            string next;
            bool canGoOn = o.NextChapter != null;
            if (o.StoryFinished) next = "Fin de l'histoire. Merci d'avoir joué !";
            else if (canGoOn) next = "Prochain chapitre : " + o.NextChapter.Title;
            else next = "La suite de l'histoire arrive bientôt.";
            Line(card, next, Color.white, 34, y);

            LevelBar.Create(card, new Vector2(0f, 170f), o.Before, o.After, animate: o.Released.LeveledUp);

            if (canGoOn)
            {
                StoryUi.Button(card, "Suivant", "CHAPITRE SUIVANT", 34, new Vector2(0.5f, 0f), new Vector2(-230f, 36f), new Vector2(420f, 100f),
                    StoryUi.Accent, () => Close(root, onNext, SfxId.UiConfirm));
                StoryUi.Button(card, "Fermer", "PLUS TARD", 34, new Vector2(0.5f, 0f), new Vector2(230f, 36f), new Vector2(380f, 100f),
                    StoryUi.Locked, () => Close(root, onClose, SfxId.UiBack));
            }
            else
            {
                StoryUi.Button(card, "Fermer", "CONTINUER", 38, new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(420f, 100f),
                    StoryUi.Accent, () => Close(root, onClose, SfxId.UiConfirm));
            }
            return root;
        }

        // ---------- Carte-titre de chapitre ----------

        /// <summary>Plein écran de 2 s à l'entrée d'un chapitre (« ARC 2 — LA FORÊT NINJA »), toucher pour passer.</summary>
        public static GameObject ShowChapterTitle(RectTransform parent, Chapter chapter, Action onDone)
        {
            RectTransform root = StoryUi.Stretch(StoryUi.Rect(parent, "CarteTitre"));
            var card = root.gameObject.AddComponent<ChapterTitleCard>();
            card.Build(root, chapter, onDone);
            return root.gameObject;
        }

        /// <summary>« ARC 2 — LA FORÊT NINJA » à partir de « Arc 2 : la forêt ninja ».</summary>
        public static string TitleCardText(Chapter chapter)
        {
            if (chapter == null) return "";
            string t = chapter.Title ?? chapter.Id;
            int sep = t.IndexOf(" : ", StringComparison.Ordinal);
            if (sep > 0) t = t.Substring(0, sep) + " — " + t.Substring(sep + 3);
            return t.ToUpperInvariant();
        }

        // ---------- Fin de l'histoire ----------

        /// <summary>
        /// Écran de fin après le dernier chapitre : ciel étoilé procédural, épilogue, « Fin de l'histoire V1 »,
        /// récapitulatif, crédits, « Retour au menu ».
        /// </summary>
        public static GameObject ShowStoryEnd(RectTransform parent, ChapterEndOutcome o, PlayerProfile profile, Action onClose)
        {
            RectTransform root = StoryUi.Stretch(StoryUi.Rect(parent, "FinHistoire"));
            Image block = StoryUi.FullImage(root, "Fond", new Color(0.01f, 0.01f, 0.03f, 1f));
            block.raycastTarget = true;
            RectTransform skyRt = StoryUi.Stretch(StoryUi.Rect(root, "Ciel"));
            var sky = skyRt.gameObject.AddComponent<RawImage>();
            sky.texture = StarfieldTexture(640, 360, 20261101);
            sky.raycastTarget = false;
            skyRt.gameObject.AddComponent<StarfieldDrift>();
            AudioDirector.Sfx(SfxId.Victory, 0.9f, 0f);

            Vector2 top = new Vector2(0.5f, 1f);
            Text title = StoryUi.Text(root, "Titre", (o?.Node?.Title ?? "Fin de l'histoire V1").ToUpperInvariant(), 88, TextAnchor.UpperCenter,
                top, new Vector2(0f, -70f), new Vector2(1700f, 110f));
            title.fontStyle = FontStyle.Bold;
            title.color = StoryUi.Gold;
            Text epilogue = StoryUi.Text(root, "Epilogue", o?.Node?.Epilogue ?? "", 36, TextAnchor.UpperCenter, top, new Vector2(0f, -200f),
                new Vector2(1500f, 120f), wrap: true);
            epilogue.fontStyle = FontStyle.Italic;

            int battles = 0;
            foreach (Chapter c in StoryCatalog.Chapters) battles += StoryCatalog.CountBattles(c.Id);
            ComboGrade? best = null;
            if (profile != null)
                foreach (var kv in profile.Story.BestRanks)
                    if (best == null || kv.Value > best.Value) best = kv.Value;
            string recap = profile == null ? "" :
                "Niveau " + profile.Level + "     ·     combats gagnés " + profile.Story.ClearedBattleCount + " / " + battles +
                "     ·     meilleur rang " + (best.HasValue ? best.Value.ToString() : "—") +
                "     ·     meilleur combo " + profile.Stats.BestCombo;
            Image band = StoryUi.Image(root, "Bande", new Color(0.62f, 0.35f, 1f, 0.28f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(2600f, 110f));
            band.raycastTarget = false;
            Text r = StoryUi.Text(root, "Recap", recap, 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1800f, 60f));
            r.fontStyle = FontStyle.Bold;

            Text credits = StoryUi.Text(root, "Credits",
                "Un fan game de Kevin Yankam — Dragon Ball, Naruto, Bleach et One Piece appartiennent à leurs auteurs.",
                26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 200f), new Vector2(1800f, 40f));
            credits.color = StoryUi.TextDim;

            StoryUi.Button(root, "RetourMenu", "RETOUR AU MENU", 38, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(520f, 110f),
                StoryUi.Accent, () => Close(root.gameObject, onClose, SfxId.UiConfirm));
            return root.gameObject;
        }

        /// <summary>Ciel étoilé déterministe : dégradé nocturne, étoiles de tailles et d'éclats variés, quelques teintes.</summary>
        public static Texture2D StarfieldTexture(int w, int h, int seed)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float t = y / (float)h;
                Color c = Color.Lerp(new Color(0.06f, 0.03f, 0.12f), new Color(0.01f, 0.01f, 0.04f), t);
                Color32 c32 = c;
                for (int x = 0; x < w; x++) px[y * w + x] = c32;
            }
            var rng = new System.Random(seed);
            int count = w * h / 260;
            for (int i = 0; i < count; i++)
            {
                int x = rng.Next(w), y = rng.Next(h);
                float b = (float)Math.Pow(rng.NextDouble(), 3.0);
                Color tint = rng.NextDouble() < 0.15 ? new Color(0.75f, 0.6f, 1f) : rng.NextDouble() < 0.1 ? new Color(1f, 0.85f, 0.6f) : Color.white;
                Color star = Color.Lerp(px[y * w + x], tint, 0.35f + 0.65f * b);
                px[y * w + x] = star;
                if (b > 0.55f)
                {
                    Color halo = Color.Lerp(px[y * w + x], tint, 0.25f);
                    if (x > 0) px[y * w + x - 1] = Color.Lerp(px[y * w + x - 1], halo, 0.6f);
                    if (x + 1 < w) px[y * w + x + 1] = Color.Lerp(px[y * w + x + 1], halo, 0.6f);
                    if (y > 0) px[(y - 1) * w + x] = Color.Lerp(px[(y - 1) * w + x], halo, 0.6f);
                    if (y + 1 < h) px[(y + 1) * w + x] = Color.Lerp(px[(y + 1) * w + x], halo, 0.6f);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        // ---------- Rejouer un chapitre ----------

        /// <summary>Résultat d'un combat rejoué (aucune XP) : combat suivant, réessayer ou quitter ; fin du rejeu.</summary>
        public static GameObject ShowReplayResult(RectTransform parent, bool won, string opponent, int done, int total, bool finished,
                                                  Action onNext, Action onRetry, Action onQuit)
        {
            RectTransform card = Card(parent, "Rejeu", out GameObject root, 1000f, 560f);
            Title(card, finished ? "CHAPITRE REJOUÉ" : won ? "VICTOIRE !" : "DÉFAITE", won ? StoryUi.Gold : StoryUi.Danger, -40f);
            Line(card, "contre " + opponent, StoryUi.TextDim, 32, -140f);
            Line(card, "Rejeu : combat " + done + " / " + total + "  (sans XP ni récompense)", Color.white, 32, -200f);
            if (finished)
            {
                StoryUi.Button(card, "Fermer", "TERMINER", 38, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(420f, 100f),
                    StoryUi.Accent, () => Close(root, onQuit, SfxId.UiConfirm));
            }
            else
            {
                StoryUi.Button(card, won ? "Suivant" : "Reessayer", won ? "COMBAT SUIVANT" : "RÉESSAYER", 34, new Vector2(0.5f, 0f),
                    new Vector2(-220f, 40f), new Vector2(400f, 100f), StoryUi.Accent, () => Close(root, won ? onNext : onRetry, SfxId.UiConfirm));
                StoryUi.Button(card, "Quitter", "QUITTER", 34, new Vector2(0.5f, 0f), new Vector2(220f, 40f), new Vector2(380f, 100f),
                    StoryUi.Locked, () => Close(root, onQuit, SfxId.UiBack));
            }
            return root;
        }

        // ---------- Briques ----------

        static RectTransform Card(RectTransform parent, string name, out GameObject root, float width, float height)
        {
            RectTransform r = StoryUi.Stretch(StoryUi.Rect(parent, name));
            root = r.gameObject;
            Image dim = StoryUi.FullImage(r, "Voile", StoryUi.Dim);
            dim.raycastTarget = true; // bloque les clics vers le menu
            Image frame = StoryUi.Image(r, "Cadre", StoryUi.Accent, Center, Vector2.zero, new Vector2(width + 8f, height + 8f));
            Image card = StoryUi.Image(frame.transform, "Carte", StoryUi.Panel, Center, Vector2.zero, new Vector2(width, height));
            return card.rectTransform;
        }

        static void Title(RectTransform card, string text, Color color, float y)
        {
            Text t = StoryUi.Text(card, "Titre", text, 72, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1000f, 90f));
            t.fontStyle = FontStyle.Bold;
            t.color = color;
        }

        static void Line(RectTransform card, string text, Color color, int size, float y, bool bottomAnchored = false)
        {
            Vector2 anchor = bottomAnchored ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 1f);
            Vector2 pos = new Vector2(0f, y);
            Text t = StoryUi.Text(card, "Ligne", text, size, TextAnchor.UpperCenter, anchor, pos, new Vector2(1000f, size + 14f));
            t.color = color;
        }

        static float XpLine(RectTransform card, string label, int value, float y, Color? color = null, int size = 32)
        {
            Color c = color ?? Color.white;
            Text l = StoryUi.Text(card, "XpLibelle", label, size, TextAnchor.UpperLeft, new Vector2(0.5f, 1f), new Vector2(-350f, y), new Vector2(500f, size + 10f));
            l.rectTransform.pivot = new Vector2(0f, 1f);
            l.color = c;
            Text v = StoryUi.Text(card, "XpValeur", (value >= 0 ? "+" : "−") + Math.Abs(value) + " XP", size, TextAnchor.UpperRight,
                new Vector2(0.5f, 1f), new Vector2(350f, y), new Vector2(300f, size + 10f));
            v.rectTransform.pivot = new Vector2(1f, 1f);
            v.color = c;
            return y - (size + 14f);
        }

        static void Close(GameObject root, Action then, SfxId sfx)
        {
            AudioDirector.Sfx(sfx, 0.9f, 0f);
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
            then?.Invoke();
        }
    }

    /// <summary>
    /// Barre de niveau animée : remplit de l'XP « avant » à l'XP « après », un tour complet par niveau gagné,
    /// avec le son <see cref="SfxId.LevelUp"/> et un rebond du libellé à chaque niveau.
    /// </summary>
    public sealed class LevelBar : MonoBehaviour
    {
        const float SegmentSeconds = 0.55f;
        const float StartDelay = 0.35f;

        Image _fill;
        Text _level, _xp, _levelUp;
        LevelSnapshot _before, _after;
        int _currentLevel;
        float _segmentTime = -StartDelay;
        float _segmentFrom;
        bool _done;
        float _pop;

        public static LevelBar Create(RectTransform card, Vector2 bottomPos, LevelSnapshot before, LevelSnapshot after, bool animate = true)
        {
            RectTransform rt = StoryUi.Place(StoryUi.Rect(card, "Niveau"), new Vector2(0.5f, 0f), bottomPos, new Vector2(900f, 110f));
            var bar = rt.gameObject.AddComponent<LevelBar>();
            bar._level = StoryUi.Text(rt, "Niveau", "", 36, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(300f, 50f));
            bar._level.fontStyle = FontStyle.Bold;
            bar._xp = StoryUi.Text(rt, "Xp", "", 26, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(500f, 50f));
            bar._xp.color = StoryUi.TextDim;
            bar._fill = StoryUi.Bar(rt, "Barre", new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(900f, 36f), StoryUi.Accent, before.Ratio);
            bar._levelUp = StoryUi.Text(rt, "NiveauPlus", "", 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, 6f), new Vector2(500f, 50f));
            bar._levelUp.color = StoryUi.Gold;
            bar._levelUp.fontStyle = FontStyle.Bold;
            bar._before = animate ? before : after;
            bar._after = after;
            bar._currentLevel = bar._before.Level;
            bar._segmentFrom = bar._before.Ratio;
            bar.Refresh(bar._before.Ratio);
            return bar;
        }

        void Update()
        {
            if (_done) { Pop(); return; }
            _segmentTime += Time.unscaledDeltaTime;
            if (_segmentTime < 0f) return;

            bool lastSegment = _currentLevel >= _after.Level;
            float to = lastSegment ? _after.Ratio : 1f;
            float k = Mathf.Clamp01(_segmentTime / SegmentSeconds);
            float ratio = Mathf.Lerp(_segmentFrom, to, 1f - (1f - k) * (1f - k));
            Refresh(ratio);

            if (k >= 1f)
            {
                if (lastSegment)
                {
                    _done = true;
                }
                else
                {
                    _currentLevel++;
                    _segmentFrom = 0f;
                    _segmentTime = 0f;
                    _levelUp.text = "NIVEAU " + _currentLevel + " !";
                    _pop = 0.35f;
                    AudioDirector.Sfx(SfxId.LevelUp, 1f, 0f);
                }
            }
            Pop();
        }

        void Pop()
        {
            if (_pop <= 0f) return;
            _pop -= Time.unscaledDeltaTime;
            float s = 1f + 0.25f * Mathf.Clamp01(_pop / 0.35f);
            _levelUp.rectTransform.localScale = new Vector3(s, s, 1f);
        }

        void Refresh(float ratio)
        {
            _fill.fillAmount = ratio;
            _level.text = "Niveau " + _currentLevel;
            bool final = _currentLevel >= _after.Level;
            if (final && _after.XpToNext <= 0) _xp.text = "Niveau maximal";
            else if (final && _after.Capped) _xp.text = "Plafond du chapitre";
            else
            {
                int toNext = final ? _after.XpToNext : XpCurve.XpToNext(_currentLevel);
                _xp.text = Mathf.RoundToInt(ratio * toNext) + " / " + toNext + " XP";
            }
        }
    }

    /// <summary>
    /// Carte-titre de chapitre, style bannière anime : fond sombre, bande inclinée à la couleur d'énergie de l'univers
    /// qui glisse depuis la gauche, titre et univers, fondu de sortie ; 2 s en temps réel, toucher pour passer.
    /// </summary>
    public sealed class ChapterTitleCard : MonoBehaviour
    {
        public const float Duration = 2f;
        const float SlideSeconds = 0.28f;
        const float FadeOutSeconds = 0.3f;

        RectTransform _band;
        CanvasGroup _group;
        Action _onDone;
        float _time;
        bool _done;

        public void Build(RectTransform root, Chapter chapter, Action onDone)
        {
            _onDone = onDone;
            _group = root.gameObject.AddComponent<CanvasGroup>();
            Image back = StoryUi.FullImage(root, "Toucher", new Color(0.02f, 0.015f, 0.05f, 0.94f));
            var tap = back.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(Finish);

            Color energy = StoryUi.UniverseColor(chapter != null ? chapter.Universe : StoryUniverse.Original);
            int index = chapter != null ? StoryCatalog.IndexOfChapter(chapter.Id) : -1;

            Image band = StoryUi.Image(root, "Bande", new Color(energy.r * 0.6f, energy.g * 0.6f, energy.b * 0.6f, 0.92f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2800f, 300f));
            band.raycastTarget = false;
            _band = band.rectTransform;
            _band.localRotation = Quaternion.Euler(0f, 0f, -4f);
            Image edge = StoryUi.Image(_band, "Liseré", energy, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(2800f, 10f));
            edge.raycastTarget = false;
            Image edge2 = StoryUi.Image(_band, "Liseré2", energy, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(2800f, 10f));
            edge2.raycastTarget = false;

            Text count = StoryUi.Text(_band, "Numero", index >= 0 ? "CHAPITRE " + (index + 1) + " / " + StoryCatalog.Chapters.Count : "", 30,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(1800f, 40f));
            count.color = new Color(1f, 1f, 1f, 0.8f);
            Text title = StoryUi.Text(_band, "Titre", StoryScreens.TitleCardText(chapter), 84, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(2400f, 110f));
            title.fontStyle = FontStyle.BoldAndItalic;
            var outline = title.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.7f);
            outline.effectDistance = new Vector2(3f, -3f);
            Text world = StoryUi.Text(_band, "Univers", chapter != null ? StoryUi.UniverseName(chapter.Universe) + "  ·  niveau max " + chapter.LevelCap : "",
                34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(1800f, 46f));
            world.color = Color.Lerp(energy, Color.white, 0.55f);

            AudioDirector.Sfx(SfxId.RoundStart, 0.8f, 0f);
            Apply(0f);
        }

        void Update()
        {
            if (_done) return;
            _time += Time.unscaledDeltaTime;
            Apply(_time);
            if (_time >= Duration) Finish();
        }

        void Apply(float t)
        {
            float k = Mathf.Clamp01(t / SlideSeconds);
            float ease = 1f - (1f - k) * (1f - k) * (1f - k);
            _band.anchoredPosition = new Vector2(Mathf.Lerp(-2400f, 0f, ease), 0f);
            float fade = t > Duration - FadeOutSeconds ? Mathf.Clamp01((Duration - t) / FadeOutSeconds) : 1f;
            _group.alpha = fade;
        }

        void Finish()
        {
            if (_done) return;
            _done = true;
            Action then = _onDone;
            _onDone = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
            then?.Invoke();
        }
    }

    /// <summary>Lente dérive du ciel étoilé de l'écran de fin (décalage d'UV, temps réel).</summary>
    public sealed class StarfieldDrift : MonoBehaviour
    {
        RawImage _image;

        void Awake() { _image = GetComponent<RawImage>(); }

        void Update()
        {
            if (_image == null) return;
            Rect r = _image.uvRect;
            r.x = Mathf.Repeat(r.x + Time.unscaledDeltaTime * 0.006f, 1f);
            _image.uvRect = r;
        }
    }
}
