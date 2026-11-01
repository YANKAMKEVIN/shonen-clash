using ShonenClash.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ShonenClash.Game
{
    /// <summary>HUD de P0 construit par code : barres, timer, bannières, résultat et contrôles tactiles.</summary>
    public sealed class HudController : MonoBehaviour
    {
        MatchManager _match;
        PerfLogger _perf;
        Image _hpA, _hpB, _staA, _staB;
        Text _timer, _center, _nameA, _nameB, _fps, _resultText;
        GameObject _resultPanel;
        Font _font;
        float _fpsRefresh;

        public static HudController Create(MatchManager match, PerfLogger perf, bool showTouchControls)
        {
            var go = new GameObject("HUD");
            var hud = go.AddComponent<HudController>();
            hud._match = match;
            hud._perf = perf;
            hud.Build(showTouchControls);
            return hud;
        }

        void Build(bool showTouchControls)
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            var root = transform;

            Color colA = _match.A.Def.Color, colB = _match.B.Def.Color;

            // Barres de vie : haut gauche / haut droite, se vident vers le centre.
            _hpA = MakeBar(root, "HP_A", new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(720f, 34f), colA, Image.OriginHorizontal.Right);
            _hpB = MakeBar(root, "HP_B", new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(720f, 34f), colB, Image.OriginHorizontal.Left);
            _staA = MakeBar(root, "STA_A", new Vector2(0f, 1f), new Vector2(40f, -84f), new Vector2(360f, 12f), new Color(1f, 0.85f, 0.2f), Image.OriginHorizontal.Right);
            _staB = MakeBar(root, "STA_B", new Vector2(1f, 1f), new Vector2(-40f, -84f), new Vector2(360f, 12f), new Color(1f, 0.85f, 0.2f), Image.OriginHorizontal.Left);
            _nameA = MakeText(root, "Name_A", _match.A.Def.DisplayName, 30, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(44f, -104f), new Vector2(600f, 40f));
            _nameB = MakeText(root, "Name_B", _match.B.Def.DisplayName, 30, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(-44f, -104f), new Vector2(600f, 40f));

            _timer = MakeText(root, "Timer", "90", 64, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(300f, 80f));
            _center = MakeText(root, "Center", "", 110, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1600f, 160f));
            _center.fontStyle = FontStyle.Bold;
            _fps = MakeText(root, "Fps", "", 24, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(300f, 30f));
            _fps.color = new Color(1f, 1f, 1f, 0.6f);

            MakeButton(root, "Restart", "↻", 36, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(64f, 64f), new Color(0f, 0f, 0f, 0.35f), () => _match.Restart());

            // Panneau de résultat.
            _resultPanel = new GameObject("Result");
            _resultPanel.transform.SetParent(root, false);
            var rp = _resultPanel.AddComponent<RectTransform>();
            rp.anchorMin = Vector2.zero; rp.anchorMax = Vector2.one; rp.offsetMin = Vector2.zero; rp.offsetMax = Vector2.zero;
            var dim = _resultPanel.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.55f);
            _resultText = MakeText(rp, "ResultText", "", 80, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(1700f, 200f));
            _resultText.fontStyle = FontStyle.Bold;
            MakeButton(rp, "Replay", "REJOUER", 44, new Vector2(0.5f, 0.5f), new Vector2(0f, -100f), new Vector2(420f, 120f), new Color(0.95f, 0.35f, 0.15f, 0.95f), () => _match.Restart());
            _resultPanel.SetActive(false);

            if (showTouchControls) BuildTouchControls(root);
        }

        void BuildTouchControls(Transform root)
        {
            var touch = new GameObject("Touch");
            touch.transform.SetParent(root, false);
            var tr = touch.AddComponent<RectTransform>();
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = Vector2.zero; tr.offsetMax = Vector2.zero;
            tr.SetAsFirstSibling();

            Sprite circle = CircleSprite(128);

            // Stick virtuel, bas gauche.
            var stickBg = MakeImage(touch.transform, "StickBg", new Color(1f, 1f, 1f, 0.18f), new Vector2(0f, 0f), new Vector2(230f, 230f), new Vector2(300f, 300f));
            stickBg.sprite = circle;
            var handle = MakeImage(stickBg.transform, "Stick", new Color(1f, 1f, 1f, 0.55f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130f, 130f));
            handle.sprite = circle;
            var stick = handle.gameObject.AddComponent<OnScreenStick>();
            stick.movementRange = 95f;
            stick.controlPath = PlayerIntentSource.StickPath;

            // Boutons, bas droite : ATK gros, DASH et GARDE à gauche.
            MakeTouchButton(touch.transform, "ATK", PlayerIntentSource.AttackPath, new Vector2(-170f, 300f), 240f, new Color(0.95f, 0.3f, 0.2f, 0.75f), circle);
            MakeTouchButton(touch.transform, "DASH", PlayerIntentSource.DashPath, new Vector2(-420f, 150f), 180f, new Color(0.25f, 0.6f, 1f, 0.75f), circle);
            MakeTouchButton(touch.transform, "GARDE", PlayerIntentSource.GuardPath, new Vector2(-660f, 130f), 180f, new Color(0.3f, 0.9f, 0.9f, 0.75f), circle);
        }

        void MakeTouchButton(Transform parent, string label, string controlPath, Vector2 pos, float size, Color color, Sprite sprite)
        {
            var img = MakeImage(parent, label, color, new Vector2(1f, 0f), pos, new Vector2(size, size));
            img.sprite = sprite;
            var btn = img.gameObject.AddComponent<OnScreenButton>();
            btn.controlPath = controlPath;
            var t = MakeText(img.transform, "Label", label, label.Length > 3 ? 34 : 44, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            t.fontStyle = FontStyle.Bold;
            t.raycastTarget = false;
        }

        static Sprite _white;
        static Sprite WhiteSprite => _white ??= Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);

        Image MakeBar(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Image.OriginHorizontal origin)
        {
            var bg = MakeImage(parent, name + "_bg", new Color(0f, 0f, 0f, 0.6f), anchor, pos, size);
            var fill = MakeImage(bg.transform, name, color, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(6f, 6f));
            // Sans sprite, Image ignore le mode Filled : on lui donne un sprite blanc.
            fill.sprite = WhiteSprite;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)origin;
            fill.fillAmount = 1f;
            return fill;
        }

        Image MakeImage(Transform parent, string name, Color color, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = color;
            return img;
        }

        Text MakeText(Transform parent, string name, string text, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.alignment = align;
            t.text = text;
            t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        void MakeButton(Transform parent, string name, string label, int fontSize, Vector2 anchor, Vector2 pos, Vector2 size, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var img = MakeImage(parent, name, color, anchor, pos, size);
            var b = img.gameObject.AddComponent<Button>();
            b.onClick.AddListener(onClick);
            var t = MakeText(img.transform, "Label", label, fontSize, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            t.raycastTarget = false;
        }

        static Sprite CircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f - 1f, c = size * 0.5f - 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        void Update()
        {
            var m = _match.Match;
            if (m == null) return;
            _hpA.fillAmount = m.A.View.HpRatio;
            _hpB.fillAmount = m.B.View.HpRatio;
            _staA.fillAmount = m.A.Stamina / m.A.Stats.StaminaMax;
            _staB.fillAmount = m.B.Stamina / m.B.Stats.StaminaMax;
            _timer.text = Mathf.CeilToInt(m.TimeLeft).ToString();

            if (m.Phase == MatchPhase.Intro) _center.text = "PRÊT ?";
            else if (_match.FightBannerLeft > 0f) _center.text = "COMBAT !";
            else _center.text = string.Empty;

            if (m.Phase == MatchPhase.Finished && !_resultPanel.activeSelf)
            {
                _resultPanel.SetActive(true);
                _resultText.text = _match.Describe();
            }

            _fpsRefresh -= Time.unscaledDeltaTime;
            if (_perf != null && _fpsRefresh <= 0f)
            {
                _fpsRefresh = 0.5f;
                _fps.text = $"{_perf.CurrentFps:0} fps";
            }
        }
    }
}
