using System.Collections;
using ShonenClash.Core.Ux;
using ShonenClash.Game.Art;
using ShonenClash.Game.Combat;
using UnityEngine;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Point unique de chargement de scène avec fondu : <see cref="LoadingOverlay"/> en fondu, chargement asynchrone
    /// de la scène, puis fondu inverse. Utilisé par le menu pour aller vers l'arène ; les autres modules peuvent
    /// continuer d'appeler <c>SceneManager</c> directement (et, au besoin, <see cref="LoadingOverlay.Show"/> avant).
    /// Vers l'arène, l'écran de chargement porte l'affiche du combat configuré dans <see cref="GameSession"/>
    /// (<see cref="FightPoster"/>) : en combat rapide, l'adversaire et l'arène tirés au sort s'annoncent avant le « PRÊT ? ».
    /// </summary>
    public static class SceneFlow
    {
        /// <summary>Vrai pendant un chargement lancé par <see cref="Load"/> (les appels répétés sont ignorés).</summary>
        public static bool IsLoading { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { IsLoading = false; }

        static int _tipIndex = -1;

        /// <summary>Prépare l'affiche du combat décrit par <see cref="GameSession"/> ; l'astuce avance d'une à chaque chargement.</summary>
        static void PreparePoster()
        {
            if (_tipIndex < 0) _tipIndex = Random.Range(0, FightPoster.TipCount);   // première astuce au hasard à chaque lancement
            else _tipIndex++;
            PosterSide left = FightPoster.Side(GameSession.P1CharacterId, GameSession.P1DisplayName);
            PosterSide right = FightPoster.Side(GameSession.P2CharacterId, GameSession.P2DisplayName);
            ArenaTheme theme = ArenaTheme.ForId(GameSession.ArenaId);
            LoadingOverlay.SetPoster(left.Name, Tint(left), right.Name, Tint(right), theme != null ? theme.DisplayName : null, FightPoster.Tip(_tipIndex));
        }

        static Color Tint(PosterSide side) => CombatPalette.UiTint(new Color(side.Color.R, side.Color.G, side.Color.B, 1f));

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
            if (sceneName == GameSession.ArenaScene && GameSession.IsConfigured) PreparePoster();
            else LoadingOverlay.ClearPoster();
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
