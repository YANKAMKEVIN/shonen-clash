using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Seul composant de la scène Menu. Les modes outillés (autotest, aperçu) sautent directement à l'arène ;
    /// sinon l'écran d'accueil est construit par code (agent p2-flow).
    /// </summary>
    public sealed class MenuBootstrap : MonoBehaviour
    {
        public Material BaseMaterial;

        void Awake()
        {
            if (HasArg("-shonen-autotest") || HasArg("-shonen-preview"))
            {
                SceneManager.LoadScene(GameSession.ArenaScene);
                return;
            }
            BuildMenu();
        }

        void BuildMenu()
        {
            // Rempli par l'agent p2-flow : écran d'accueil, sélection, options, histoire, PvP local.
            Debug.Log("[ShonenClash] Menu : écran d'accueil à construire");
        }

        static bool HasArg(string name)
        {
            foreach (string a in Environment.GetCommandLineArgs()) if (a == name) return true;
            return false;
        }
    }
}
