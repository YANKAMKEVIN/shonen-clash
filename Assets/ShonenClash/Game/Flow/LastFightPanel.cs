using ShonenClash.Game.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Petit panneau « Dernier combat » affiché au retour de l'arène (modes Combat rapide et Versus IA) :
    /// résultat, manches, rang de combo, avec Rejouer (même configuration) et OK.
    /// </summary>
    public static class LastFightPanel
    {
        const string Ranks = "DCBAS";

        public static void Show(RectTransform overlay, MatchOutcomeSummary o)
        {
            string title; Color color; SfxId sound;
            if (o.Disconnected) { title = "ADVERSAIRE PARTI"; color = UiKit.Gold; sound = SfxId.UiBack; }
            else if (o.Draw) { title = "ÉGALITÉ"; color = UiKit.Gold; sound = SfxId.UiConfirm; }
            else if (o.P1Won) { title = "VICTOIRE"; color = UiKit.Good; sound = SfxId.Victory; }
            else { title = "DÉFAITE"; color = UiKit.Danger; sound = SfxId.Defeat; }

            int grade = Mathf.Clamp(o.P1ComboGrade, 0, Ranks.Length - 1);
            int seconds = Mathf.RoundToInt(o.DurationSeconds);
            string body = "Manches : " + o.P1Rounds + " - " + o.P2Rounds
                + "\nRang de combo : " + Ranks[grade] + "   (combo max : " + o.P1MaxCombo + ")"
                + "\nDurée : " + (seconds / 60) + ":" + (seconds % 60).ToString("00");

            AudioDirector.Sfx(sound, 1f, 0f);
            UiModal.Show(overlay, "DERNIER COMBAT : " + title, body, color,
                new UiModalButton("OK", UiKit.Neutral, null),
                new UiModalButton("REJOUER", UiKit.Accent, Replay));
        }

        /// <summary>Relance l'arène avec la configuration conservée dans <see cref="GameSession"/>.</summary>
        static void Replay()
        {
            GameSession.LastOutcome = default;
            GameSession.IsConfigured = true;
            SceneManager.LoadScene(GameSession.ArenaScene);
        }
    }
}
