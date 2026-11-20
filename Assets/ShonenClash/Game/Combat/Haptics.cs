using ShonenClash.Core.Ux;
using UnityEngine;

namespace ShonenClash.Game.Combat
{
    /// <summary>
    /// Vibrations courtes (GDD 3.2 : coup touché, garde brisée, ultime), graduées en durée et en amplitude par
    /// <see cref="HapticPatterns"/>. Sur Android, appelle directement le service Vibrator : <c>VibrationEffect.createOneShot</c>
    /// (durée + amplitude, Android 8 et plus), sinon <c>vibrate(durée)</c> à pleine puissance ; repli sur Handheld.Vibrate
    /// (~0,5 s, trop long). Sans effet hors mobile. Limité à une impulsion toutes les 60 ms.
    /// </summary>
    public static class Haptics
    {
        /// <summary>Option « Vibrations » (à relier au menu d'options).</summary>
        public static bool Enabled = true;

        const float MinInterval = 0.06f;
        static float _last = -10f;

#if UNITY_ANDROID && !UNITY_EDITOR
        const int AmplitudeApiLevel = 26;   // Android 8.0 : VibrationEffect
        static AndroidJavaObject _vibrator;
        static AndroidJavaClass _effectClass;
        static bool _vibratorTried;
        static bool _effectsUsable;
#endif

        /// <summary>Vibration d'un événement de combat, selon la table <see cref="HapticPatterns"/>.</summary>
        public static void Play(HapticEvent e)
        {
            HapticPulse p = HapticPatterns.For(e);
            Pulse(p.Milliseconds, p.Amplitude);
        }

        /// <summary>Impulsion de <paramref name="milliseconds"/> ms (20 à 150 en pratique) à l'amplitude donnée (1 à 255).</summary>
        public static void Pulse(int milliseconds, int amplitude = HapticPatterns.MaxAmplitude)
        {
            if (!Enabled) return;
            float now = Time.unscaledTime;
            if (now - _last < MinInterval) return;
            _last = now;
            Vibrate(milliseconds, amplitude);
        }

        /// <summary>
        /// Tic très court d'un appui sur un bouton tactile. Ne prend pas la place d'une impulsion de combat : il est ignoré
        /// juste après l'une d'elles et ne retarde pas la suivante (une nouvelle vibration remplace celle en cours).
        /// </summary>
        public static void Tap(int milliseconds)
        {
            if (!Enabled) return;
            if (Time.unscaledTime - _last < MinInterval) return;
            Vibrate(milliseconds, HapticPatterns.For(HapticEvent.ButtonTap).Amplitude);
        }

        /// <summary>
        /// Bouton TESTER des options : trois impulsions croissantes (coup léger donné, coup lourd reçu, ultime) pour sentir
        /// la gradation. Sans amplitude réglable (Android 7 et moins, iOS), une seule impulsion.
        /// </summary>
        public static void Test()
        {
            if (!Enabled) return;
            _last = Time.unscaledTime;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (EnsureVibrator() && _effectsUsable)
            {
                try
                {
                    HapticPatterns.TestWaveform(out long[] timings, out int[] amplitudes);
                    using (AndroidJavaObject effect = _effectClass.CallStatic<AndroidJavaObject>("createWaveform", new object[] { timings, amplitudes, -1 }))
                        _vibrator.Call("vibrate", effect);
                    return;
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[ShonenClash] Forme d'onde de test indisponible : " + e.Message);
                }
            }
#endif
            HapticPulse p = HapticPatterns.For(HapticEvent.HeavyHitTaken);
            Vibrate(p.Milliseconds, p.Amplitude);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>Récupère une fois le service Vibrator et, sur Android 8 et plus, la classe VibrationEffect.</summary>
        static bool EnsureVibrator()
        {
            if (_vibratorTried) return _vibrator != null;
            _vibratorTried = true;
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ShonenClash] Vibreur indisponible : " + e.Message);
                _vibrator = null;
            }
            if (_vibrator == null) return false;
            try
            {
                int sdk;
                using (var version = new AndroidJavaClass("android.os.Build$VERSION")) sdk = version.GetStatic<int>("SDK_INT");
                if (sdk >= AmplitudeApiLevel)
                {
                    _effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                    _effectsUsable = true;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ShonenClash] Amplitude de vibration indisponible : " + e.Message);
                _effectsUsable = false;
            }
            return true;
        }
#endif

        static void Vibrate(int milliseconds, int amplitude)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (EnsureVibrator())
            {
                if (_effectsUsable)
                {
                    try
                    {
                        int a = Mathf.Clamp(amplitude, 1, HapticPatterns.MaxAmplitude);
                        using (AndroidJavaObject effect = _effectClass.CallStatic<AndroidJavaObject>("createOneShot", new object[] { (long)milliseconds, a }))
                            _vibrator.Call("vibrate", effect);
                        return;
                    }
                    catch (System.Exception e)
                    {
                        // On n'y revient plus : la suite du combat vibre à l'ancienne, en durée seule.
                        Debug.LogWarning("[ShonenClash] Amplitude de vibration abandonnée : " + e.Message);
                        _effectsUsable = false;
                    }
                }
                try
                {
                    _vibrator.Call("vibrate", (long)milliseconds);
                    return;
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[ShonenClash] Vibreur indisponible : " + e.Message);
                    _vibrator = null;
                }
            }
            Handheld.Vibrate();
#elif UNITY_ANDROID || UNITY_IOS
            // iOS (et Android dans l'éditeur) : seule API disponible sans plugin natif.
            Handheld.Vibrate();
#endif
        }
    }
}
