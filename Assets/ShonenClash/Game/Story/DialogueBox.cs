using System;
using System.Collections.Generic;
using ShonenClash.Core.Story;
using ShonenClash.Game.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Story
{
    /// <summary>
    /// Boîte de dialogue façon anime : portrait (pastille de couleur du personnage avec son initiale) à gauche ou à
    /// droite, nom du locuteur, texte en machine à écrire (bip <see cref="SfxId.DialogueBlip"/> toutes les 2 lettres),
    /// cadre coloré selon l'émotion (secousse pour la colère, petit rebond pour la surprise). Toucher l'écran termine
    /// la ligne en cours, puis passe à la suivante ; « Passer » saute tout le dialogue. Temps non mis à l'échelle.
    /// </summary>
    public sealed class DialogueBox : MonoBehaviour
    {
        public const float CharsPerSecond = 42f;
        const float BoxWidth = 1500f;
        const float BoxHeight = 270f;

        IReadOnlyList<DialogueLine> _lines;
        Action _onFinished;
        int _index = -1;
        float _visible;
        int _shown;
        int _lettersSinceBlip;
        bool _finished;
        float _effectTime;
        DialogueEmotion _emotion;

        RectTransform _box, _portrait, _namePlate;
        Image _frame, _portraitImage, _namePlateImage;
        Text _initial, _name, _body, _hint, _counter;
        string _fullText = "";

        /// <summary>Affiche un dialogue dans <paramref name="parent"/> (plein écran) ; <paramref name="onFinished"/> à la fin.</summary>
        public static DialogueBox Show(RectTransform parent, IReadOnlyList<DialogueLine> lines, Action onFinished)
        {
            RectTransform root = StoryUi.Stretch(StoryUi.Rect(parent, "Dialogue"));
            var box = root.gameObject.AddComponent<DialogueBox>();
            box._lines = lines ?? Array.Empty<DialogueLine>();
            box._onFinished = onFinished;
            box.Build(root);
            Current = box;
            box.NextLine();
            return box;
        }

        /// <summary>Boîte affichée (null sinon) ; sert à l'autotest d'histoire.</summary>
        public static DialogueBox Current { get; private set; }

        /// <summary>Index de la réplique affichée (0…), et nombre de répliques.</summary>
        public int LineIndex => _index;
        public int LineCount => _lines != null ? _lines.Count : 0;
        public DialogueLine CurrentLine => _lines != null && _index >= 0 && _index < _lines.Count ? _lines[_index] : null;
        public bool IsFinished => _finished;

        /// <summary>Passe directement à la réplique suivante (ou termine le dialogue), sans attendre la machine à écrire.</summary>
        public void AdvanceLine()
        {
            if (_finished) return;
            NextLine();
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        void Build(RectTransform root)
        {
            // Zone de toucher plein écran, fond opaque à 85 % : seule la scène reste lisible (l'écran Histoire disparaît).
            Image catcher = StoryUi.FullImage(root, "Toucher", new Color(0.02f, 0.015f, 0.05f, 0.85f));
            var tap = catcher.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(OnTap);

            // Cadre (couleur d'émotion) puis boîte.
            _frame = StoryUi.Image(root, "Cadre", Color.white, new Vector2(0.5f, 0f), new Vector2(0f, 34f),
                new Vector2(BoxWidth + 8f, BoxHeight + 8f));
            _frame.raycastTarget = false;
            _box = _frame.rectTransform;
            Image inner = StoryUi.Image(_box, "Boite", new Color(0.05f, 0.04f, 0.1f, 0.96f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(BoxWidth, BoxHeight));
            inner.raycastTarget = false;

            _body = StoryUi.Text(inner.transform, "Texte", "", 42, TextAnchor.UpperLeft, new Vector2(0f, 1f),
                new Vector2(260f, -48f), new Vector2(BoxWidth - 520f, BoxHeight - 70f), wrap: true);
            _hint = StoryUi.Text(inner.transform, "Suite", "Touchez pour continuer", 24, TextAnchor.LowerRight,
                new Vector2(1f, 0f), new Vector2(-30f, 18f), new Vector2(420f, 34f));
            _hint.color = StoryUi.TextDim;
            _counter = StoryUi.Text(inner.transform, "Compteur", "", 22, TextAnchor.LowerLeft, new Vector2(0f, 0f),
                new Vector2(30f, 18f), new Vector2(200f, 30f));
            _counter.color = StoryUi.TextDim;

            // Portrait : pastille de couleur + initiale, à cheval sur le bord de la boîte.
            _portraitImage = StoryUi.Image(_box, "Portrait", Color.white, new Vector2(0f, 0.5f), new Vector2(20f, 20f),
                new Vector2(210f, 210f));
            _portraitImage.sprite = StoryUi.Circle;
            _portraitImage.raycastTarget = false;
            _portrait = _portraitImage.rectTransform;
            _initial = StoryUi.Text(_portrait, "Initiale", "", 110, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(210f, 210f));
            _initial.fontStyle = FontStyle.Bold;

            // Plaque du nom au-dessus de la boîte.
            _namePlateImage = StoryUi.Image(_box, "Nom", new Color(0.12f, 0.09f, 0.2f, 1f), new Vector2(0f, 1f),
                new Vector2(250f, 54f), new Vector2(480f, 64f));
            _namePlateImage.raycastTarget = false;
            _namePlate = _namePlateImage.rectTransform;
            _name = StoryUi.Text(_namePlate, "Texte", "", 36, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(480f, 64f));
            _name.fontStyle = FontStyle.Bold;

            // Au-dessus du coin droit de la boîte, loin de l'en-tête de l'écran Histoire (barre d'XP).
            StoryUi.Button(root, "Passer", "PASSER  >>", 30, new Vector2(1f, 0f), new Vector2(-40f, 34f + BoxHeight + 8f + 24f),
                new Vector2(260f, 84f), new Color(0.12f, 0.1f, 0.2f, 0.95f), Finish);
        }

        void OnTap()
        {
            if (_finished) return;
            if (_shown < _fullText.Length)
            {
                _visible = _fullText.Length;
                _shown = _fullText.Length;
                _body.text = _fullText;
                return;
            }
            NextLine();
        }

        void NextLine()
        {
            _index++;
            if (_index >= _lines.Count)
            {
                Finish();
                return;
            }

            DialogueLine line = _lines[_index];
            _fullText = line.Text ?? "";
            _visible = 0f;
            _shown = 0;
            _lettersSinceBlip = 0;
            _body.text = "";
            _emotion = line.Emotion;
            _effectTime = 0f;
            _counter.text = (_index + 1) + "/" + _lines.Count;

            bool narration = line.SpeakerId == StorySpeakers.Narrator;
            bool right = line.Side == DialogueSide.Right;
            Color speaker = StoryUi.SpeakerColor(line.SpeakerId);
            Color emotion = StoryUi.EmotionColor(line.Emotion);

            _frame.color = narration ? new Color(0.5f, 0.5f, 0.56f, 1f) : emotion;
            _portrait.gameObject.SetActive(!narration);
            _namePlate.gameObject.SetActive(!narration);
            _body.fontStyle = narration ? FontStyle.Italic : FontStyle.Normal;
            _body.alignment = narration ? TextAnchor.MiddleCenter : TextAnchor.UpperLeft;

            RectTransform bodyRt = _body.rectTransform;
            if (narration)
            {
                StoryUi.Place(bodyRt, new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(BoxWidth - 160f, BoxHeight - 70f));
            }
            else if (right)
            {
                StoryUi.Place(bodyRt, new Vector2(0f, 1f), new Vector2(60f, -48f), new Vector2(BoxWidth - 340f, BoxHeight - 70f));
                StoryUi.Place(_portrait, new Vector2(1f, 0.5f), new Vector2(-20f, 20f), new Vector2(210f, 210f));
                StoryUi.Place(_namePlate, new Vector2(1f, 1f), new Vector2(-250f, 54f), new Vector2(480f, 64f));
            }
            else
            {
                StoryUi.Place(bodyRt, new Vector2(0f, 1f), new Vector2(260f, -48f), new Vector2(BoxWidth - 340f, BoxHeight - 70f));
                StoryUi.Place(_portrait, new Vector2(0f, 0.5f), new Vector2(20f, 20f), new Vector2(210f, 210f));
                StoryUi.Place(_namePlate, new Vector2(0f, 1f), new Vector2(250f, 54f), new Vector2(480f, 64f));
            }

            _portraitImage.color = speaker;
            _initial.text = StoryUi.Initial(line.DisplayName);
            _initial.color = speaker.grayscale > 0.6f ? new Color(0.1f, 0.08f, 0.15f) : Color.white;
            _name.text = line.DisplayName;
            _name.color = Color.Lerp(speaker, Color.white, 0.35f);
            _namePlateImage.color = Color.Lerp(new Color(0.08f, 0.06f, 0.14f, 1f), emotion, 0.25f);
            _hint.enabled = false;
        }

        void Update()
        {
            if (_finished) return;
            float dt = Time.unscaledDeltaTime;
            _effectTime += dt;
            ApplyEmotionEffect();

            if (_shown < _fullText.Length)
            {
                _visible += CharsPerSecond * dt;
                int target = Mathf.Min(_fullText.Length, Mathf.FloorToInt(_visible));
                while (_shown < target)
                {
                    char c = _fullText[_shown++];
                    if (char.IsLetterOrDigit(c) && ++_lettersSinceBlip >= 2)
                    {
                        _lettersSinceBlip = 0;
                        AudioDirector.Sfx(SfxId.DialogueBlip, 0.55f, 0.12f);
                    }
                }
                _body.text = _fullText.Substring(0, _shown);
            }

            bool done = _shown >= _fullText.Length;
            _hint.enabled = done;
            if (done) _hint.color = new Color(StoryUi.TextDim.r, StoryUi.TextDim.g, StoryUi.TextDim.b, 0.55f + 0.45f * Mathf.PingPong(Time.unscaledTime * 1.6f, 1f));
        }

        void ApplyEmotionEffect()
        {
            Vector2 basePos = new Vector2(0f, 34f);
            if (_emotion == DialogueEmotion.Anger && _effectTime < 0.3f)
            {
                float k = 1f - _effectTime / 0.3f;
                _box.anchoredPosition = basePos + new Vector2(Mathf.Sin(_effectTime * 90f) * 12f * k, 0f);
            }
            else
            {
                _box.anchoredPosition = basePos;
            }

            float scale = 1f;
            if (_emotion == DialogueEmotion.Surprise && _effectTime < 0.25f)
                scale = 1f + 0.12f * Mathf.Sin(_effectTime / 0.25f * Mathf.PI);
            _portrait.localScale = new Vector3(scale, scale, 1f);
        }

        void Finish()
        {
            if (_finished) return;
            _finished = true;
            Action done = _onFinished;
            _onFinished = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
            done?.Invoke();
        }
    }
}
