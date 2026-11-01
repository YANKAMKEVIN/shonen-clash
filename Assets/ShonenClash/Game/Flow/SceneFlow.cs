using System.Collections;
using UnityEngine;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Point unique de chargement de scène avec fondu : <see cref="LoadingOverlay"/> en fondu, chargement asynchrone
    /// de la scène, puis fondu inverse. Utilisé par le menu pour aller vers l'arène ; les autres modules peuvent
    /// continuer d'appeler <c>SceneManager</c> directement (et, au besoin, <see cref="LoadingOverlay.Show"/> avant).
    /// </summary>
    public static class SceneFlow
    {
        /// <summary>Vrai pendant un chargement lancé par <see cref="Load"/> (les appels répétés sont ignorés).</summary>
        public static bool IsLoading { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { IsLoading = false; }

        /// <summary>Fondu vers l'écran de chargement, chargement asynchrone de <paramref name="sceneName"/>, fondu inverse.</summary>
        public static void Load(string sceneName)
        {
            if (IsLoading) return;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError("[ShonenClash] Scène introuvable dans le build : " + sceneName);
                return;
            }
            IsLoading = true;
            LoadingOverlay.Show();
            LoadingOverlay.Host.StartCoroutine(Run(sceneName));
        }

        static IEnumerator Run(string sceneName)
        {
            // Attend que l'écran couvre tout (avec une sécurité si l'application est suspendue).
            float guard = 0f;
            while (!LoadingOverlay.IsOpaque && guard < 2f) { guard += Time.unscaledDeltaTime; yield return null; }

            AsyncOperation op = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(sceneName);
            if (op == null)
            {
                Debug.LogError("[ShonenClash] Chargement impossible : " + sceneName);
                LoadingOverlay.Hide();
                IsLoading = false;
                yield break;
            }
            while (!op.isDone) yield return null;

            // L'arène masque elle-même l'écran à la fin de son Awake ; ceci couvre les scènes qui ne le font pas.
            yield return null;
            LoadingOverlay.Hide();
            IsLoading = false;
        }
    }
}
