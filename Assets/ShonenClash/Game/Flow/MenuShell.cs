using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Registre des écrans du menu. Chaque module (sélection, options, histoire, PvP local) enregistre un
    /// constructeur de panneau ; la coquille du menu (agent p2-flow) les instancie à la demande dans son Canvas
    /// et gère la navigation (retour). Permet à plusieurs agents d'ajouter des écrans sans se toucher.
    /// </summary>
    public static class MenuShell
    {
        public const string Home = "accueil";
        public const string Select = "selection";
        public const string Options = "options";
        public const string Story = "histoire";
        public const string LocalPvp = "pvp_local";

        public static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

        static readonly Dictionary<string, Func<RectTransform, GameObject>> Builders = new Dictionary<string, Func<RectTransform, GameObject>>();

        /// <summary>Branché par la coquille du menu : affiche l'écran demandé (le construit au premier appel).</summary>
        public static Action<string> ShowPanelHandler;
        /// <summary>Branché par la coquille : revient à l'écran précédent (ou à l'accueil).</summary>
        public static Action BackHandler;

        /// <summary>Un module déclare son écran. Le constructeur reçoit le conteneur plein écran et renvoie la racine du panneau.</summary>
        public static void RegisterPanel(string id, Func<RectTransform, GameObject> builder) { Builders[id] = builder; }
        public static bool TryGetBuilder(string id, out Func<RectTransform, GameObject> builder) => Builders.TryGetValue(id, out builder);
        public static IEnumerable<string> RegisteredPanels => Builders.Keys;

        public static void ShowPanel(string id) { ShowPanelHandler?.Invoke(id); }
        public static void Back() { BackHandler?.Invoke(); }

        /// <summary>Police d'affichage (titres, bandeaux, chrono) : chemin sous un dossier Resources, sans extension.</summary>
        public const string DisplayFontResource = "Fonts/ReggaeOne-Regular";

        static Font _display;
        static bool _displayTried;

        /// <summary>
        /// Police d'affichage à gros traits pour les titres, les bandeaux et les chiffres du chrono (Reggae One, licence OFL,
        /// sous-ensemble latin, voir docs/tech/assets.md et la planche « manga » de Game/Theme). Si la ressource manque, renvoie <see cref="DefaultFont"/> : le texte s'affiche toujours.
        /// </summary>
        public static Font DisplayFont
        {
            get
            {
                if (!_displayTried)
                {
                    _displayTried = true;
                    _display = Resources.Load<Font>(DisplayFontResource);
                    if (_display == null) Debug.LogWarning("[ShonenClash] Police d'affichage introuvable (" + DisplayFontResource + ") : police par défaut.");
                }
                return _display != null ? _display : DefaultFont;
            }
        }

        /// <summary>Vrai si la police d'affichage est chargée (sinon les titres gardent le gras italique de la police par défaut).</summary>
        public static bool HasDisplayFont => DisplayFont != null && _display != null;

        static Font _font;
        /// <summary>Police sobre des textes courants (police intégrée d'Unity).</summary>
        public static Font DefaultFont
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }
    }
}
