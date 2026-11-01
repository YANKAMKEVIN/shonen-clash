using UnityEngine;

namespace ShonenClash.Game
{
    /// <summary>Mesure les images par seconde et les écrit dans le log toutes les 5 s (lisible via adb logcat).</summary>
    public sealed class PerfLogger : MonoBehaviour
    {
        public float CurrentFps { get; private set; }
        public float WindowAverage { get; private set; }
        public float WindowMin { get; private set; } = float.MaxValue;

        float _accum;
        int _frames;
        float _smoothed;
        float _min = float.MaxValue;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            float fps = 1f / dt;
            _smoothed = _smoothed <= 0f ? fps : Mathf.Lerp(_smoothed, fps, 0.1f);
            CurrentFps = _smoothed;
            _accum += dt;
            _frames++;
            if (fps < _min) _min = fps;
            if (_accum >= 5f)
            {
                WindowAverage = _frames / _accum;
                WindowMin = _min;
                Debug.Log($"[ShonenClash] fps moy {WindowAverage:0.0} min {_min:0.0} sur {_accum:0.0} s");
                _accum = 0f;
                _frames = 0;
                _min = float.MaxValue;
            }
        }
    }
}
