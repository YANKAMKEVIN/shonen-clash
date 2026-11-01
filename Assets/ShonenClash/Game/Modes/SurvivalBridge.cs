using System.Text;
using ShonenClash.Core;
using ShonenClash.Core.Modes;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Flow;
using UnityEngine;

namespace ShonenClash.Game.Modes
{
    /// <summary>
    /// Pont du mode Survie dans l'arène : une seule barre de PV pour la série (PV de départ = PV restants + 15 % par victoire),
    /// bandeau « ADVERSAIRE n · VICTOIRES », écran entre deux combats (dégâts, PV, adversaire suivant), fin de série au
    /// premier combat perdu (retour au menu sur l'écran de résultats, record sauvegardé).
    /// </summary>
    public sealed class SurvivalBridge : ModeBridge
    {
        SurvivalRun _run;

        protected override string QuitTitle => "ARRÊTER LA SURVIE ?";
        protected override string QuitBody => "La série s'arrête ici :\ntes victoires et tes dégâts sont comptés.";

        protected override void OnInit()
        {
            _run = ModeSession.Survival;
            ApplyStartHp();
            SurvivalFight f = _run.Current;
            AddInfoBanner("SURVIE   ·   ADVERSAIRE " + (f.Wave + 1) + "   ·   " + _run.Wins + (_run.Wins > 1 ? " VICTOIRES" : " VICTOIRE"));
        }

        float DamageThisFight => Match.P1 != null && Match.P1.Model != null ? Match.P1.Model.DamageDealt : 0f;

        protected override void OnFinished(MatchOutcomeSummary o)
        {
            if (_run == null || _run.IsOver) return;
            if (o.P1Won && !o.Draw)
            {
                _run.RecordVictory(o.P1HpRatioEnd, DamageThisFight, o.DurationSeconds);
                ShowAfterDelay(ShowVictory);
            }
            else
            {
                _run.RecordDefeat(DamageThisFight, o.DurationSeconds);
                ShowAfterDelay(ShowDefeat);
            }
        }

        void ShowVictory()
        {
            SurvivalFight next = _run.Current;
            var sb = new StringBuilder();
            sb.Append("Victoires  :  ").Append(_run.Wins).Append('\n');
            sb.Append("Dégâts infligés  :  ").Append(_run.DamageScore).Append('\n');
            sb.Append("Tes PV  :  ").Append(Mathf.RoundToInt(_run.HpRatio * 100f)).Append(" %  (+15 % de soin)\n\n");
            sb.Append("Prochain : ").Append(ModeSession.Name(next.OpponentId)).Append("  -  IA ").Append(ModeSession.AiLabel(next.Level));
            if (next.HpFactor > 1.001f) sb.Append("  (renforcé)");
            AudioDirector.Sfx(SfxId.UiConfirm, 1f, 0f);
            ShowScreen("VICTOIRE N°" + _run.Wins, UiKit.Good, sb.ToString(),
                new UiModalButton("ARRÊTER", UiKit.Neutral, ModeSession.FinishSurvival),
                new UiModalButton("ADVERSAIRE SUIVANT", UiKit.Accent, ModeSession.LaunchSurvivalFight));
        }

        void ShowDefeat()
        {
            int best = MenuBootstrap.Profile.Modes.SurvivalBestWins;
            string body = "Victoires  :  " + _run.Wins + "\nDégâts infligés  :  " + _run.DamageScore
                          + "\n\nRecord actuel  :  " + best + (best > 1 ? " victoires" : " victoire");
            ShowScreen("FIN DE LA SURVIE", UiKit.Danger, body,
                new UiModalButton("VOIR LE RÉSULTAT", UiKit.Accent, ModeSession.FinishSurvival));
        }

        protected override void OnQuitConfirmed()
        {
            if (_run != null && !_run.IsOver)
                _run.Stop(DamageThisFight, Match.Model != null ? Match.Model.Elapsed : 0f);
            ModeSession.FinishSurvival();
        }
    }
}
