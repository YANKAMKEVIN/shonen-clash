using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Theme
{
    /// <summary>
    /// Mouvement signature au repos de l'écran titre : les traits de concentration frémissent (trois tirages alternés à
    /// 8 images par seconde, comme une planche animée image par image) et les onomatopées « GO » tremblent de quelques
    /// pixels. Coût par image : un changement de texture et trois positions au plus, 8 fois par seconde ; rien d'autre.
    /// </summary>
    public sealed class MangaIdleMotion : MonoBehaviour
    {
        const float Step = 1f / 8f;

        RawImage _lines;
        RectTransform[] _shakers;
        Vector2[] _home;
        float _clock;
        int _frame;
        uint _seed = 2463534242u;

        /// <summary>Attache le mouvement : <paramref name="lines"/> alterne les traits, <paramref name="shakers"/> tremblent.</summary>
        public static MangaIdleMotion Attach(GameObject host, RawImage lines, params RectTransform[] shakers)
        {
            var m = host.AddComponent<MangaIdleMotion>();
            m._lines = lines;
            m._shakers = shakers ?? new RectTransform[0];
            m._home = new Vector2[m._shakers.Length];
            for (int i = 0; i < m._shakers.Length; i++) m._home[i] = m._shakers[i] != null ? m._shakers[i].anchoredPosition : Vector2.zero;
            if (lines != null) lines.texture = MangaTheme.FocusLines(0);
            return m;
        }

        void Update()
        {
            _clock += Time.unscaledDeltaTime;
            if (_clock < Step) return;
            _clock -= Step;
            if (_clock > Step) _clock = 0f;
            _frame = (_frame + 1) % 3;
            if (_lines != null) _lines.texture = MangaTheme.FocusLines(_frame);
            for (int i = 0; i < _shakers.Length; i++)
            {
                if (_shakers[i] == null) continue;
                _shakers[i].anchoredPosition = _home[i] + new Vector2(Jitter(), Jitter());
            }
        }

        /// <summary>Décalage pseudo-aléatoire de −4 à +4 px (xorshift, sans allocation).</summary>
        float Jitter()
        {
            _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5;
            return (_seed % 9u) - 4f;
        }
    }
}
