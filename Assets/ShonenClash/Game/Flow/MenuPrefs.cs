using System.Globalization;
using ShonenClash.Core;
using ShonenClash.Core.Progression;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Réglages du menu qui n'ont pas de champ dans <c>PlayerProfile.Options</c> : derniers choix de la sélection
    /// et affichage des fps. Stockés dans une clé à part (<see cref="Key"/>) du même <c>ISaveStore</c> que le profil,
    /// en texte simple séparé par « | » (lecture tolérante : une valeur illisible garde le défaut).
    /// </summary>
    public static class MenuPrefs
    {
        public const string Key = "menu_prefs_v1";

        // Derniers choix de la sélection (index dans Roster.Playable, ids d'arène : voir SelectPanel).
        public static string LastP1 = Roster.Kevin;
        public static string LastP2 = Roster.Sora;
        public static AiLevel LastAi = AiLevel.Normal;
        public static int LastArenaIndex = -1;       // -1 = aléatoire
        public static int LastRoundsToWin = 2;
        public static float LastSeconds = 90f;

        static bool _loaded;

        /// <summary>Charge une seule fois par processus (les champs statiques survivent aux rechargements de scène).</summary>
        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            var store = MenuBootstrap.Store;
            string text = store != null && store.Has(Key) ? store.Load(Key) : null;
            if (string.IsNullOrEmpty(text)) return;
            string[] f = text.Split('|');
            if (f.Length > 0) GameSession.ShowFps = f[0] == "1";
            for (int i = 1; i < f.Length && i <= 2; i++) f[i] = LegacyIds.Upgrade(f[i]);   // anciens ids sous licence
            if (f.Length > 1 && Roster.TryGet(f[1], out var a) && !a.IsBoss) LastP1 = f[1];
            if (f.Length > 2 && Roster.TryGet(f[2], out var b) && !b.IsBoss) LastP2 = f[2];
            if (f.Length > 3 && int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int ai) && ai >= 0 && ai <= 2) LastAi = (AiLevel)ai;
            if (f.Length > 4 && int.TryParse(f[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int arena)) LastArenaIndex = arena;
            if (f.Length > 5 && int.TryParse(f[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out int rounds) && (rounds == 1 || rounds == 2)) LastRoundsToWin = rounds;
            if (f.Length > 6 && int.TryParse(f[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int secs) && (secs == 60 || secs == 90)) LastSeconds = secs;
        }

        public static void Save()
        {
            var store = MenuBootstrap.Store;
            if (store == null) return;
            string text = (GameSession.ShowFps ? "1" : "0") + "|" + LastP1 + "|" + LastP2 + "|" + ((int)LastAi).ToString(CultureInfo.InvariantCulture)
                + "|" + LastArenaIndex.ToString(CultureInfo.InvariantCulture) + "|" + LastRoundsToWin.ToString(CultureInfo.InvariantCulture)
                + "|" + ((int)LastSeconds).ToString(CultureInfo.InvariantCulture);
            store.Save(Key, text);
        }
    }
}
