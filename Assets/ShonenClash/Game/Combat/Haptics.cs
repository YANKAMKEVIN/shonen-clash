using UnityEngine;

namespace ShonenClash.Game.Combat
{
    /// <summary>
    /// Vibrations courtes (GDD 3.2 : coup touché, garde brisée, ultime). Sur Android, appelle directement le service
    /// Vibrator pour une durée en millisecondes (Handheld.Vibrate dure ~0,5 s, trop long) ; repli sur Handheld.Vibrate.
    /// Sans effet hors mobile. Limité à une impulsion toutes les 60 ms.
    /// </summary>
    public static class Haptics
    {
        /// <summary>Option « Vibrations » (à relier au menu d'options).</summary>
        public static bool Enabled = true;

        const float MinInterval = 0.06f;
        static float _last = -10f;

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject _vibrator;
        static bool _vibratorTried;
#endif

        /// <summary>Impulsion de <paramref name="milliseconds"/> ms (20 à 150 en pratique).</summary>
        public static void Pulse(int milliseconds)
        {
            if (!Enabled) return;
            float now = Time.unscaledTime;
            if (now - _last < MinInterval) return;
            _last = now;
            Vibrate(milliseconds);
        }

        /// <summary>
        /// Tic très court d'un appui sur un bouton tactile. Ne prend pas la place d'une impulsion de combat : il est ignoré
        /// juste après l'une d'elles et ne retarde pas la suivante (une nouvelle vibration remplace celle en cours).
        /// </summary>
        public static void Tap(int milliseconds)
        {
            if (!Enabled) return;
            if (Time.unscaledTime - _last < MinInterval) return;
            Vibrate(milliseconds);
        }

        static void Vibrate(int milliseconds)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!_vibratorTried)
                {
                    _vibratorTried = true;
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                if (_vibrator != null) { _vibrator.Call("vibrate", (long)milliseconds); return; }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ShonenClash] Vibreur indisponible : " + e.Message);
                _vibrator = null;
            }
            Handheld.Vibrate();
#elif UNITY_ANDROID || UNITY_IOS
            // iOS (et Android dans l'éditeur) : seule API disponible sans plugin natif.
            Handheld.Vibrate();
#endif
        }
    }
}
