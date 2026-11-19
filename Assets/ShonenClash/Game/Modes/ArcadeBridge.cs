using System.Text;
using ShonenClash.Core;
using ShonenClash.Core.Ai;
using ShonenClash.Core.Modes;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Flow;
using UnityEngine;

namespace ShonenClash.Game.Modes
{
    /// <summary>
    /// Pont du mode Arcade « Tour des mondes » dans l'arène : PV conservés, boss à deux phases au 8e combat, bandeau
    /// « COMBAT n/8 · SCORE », puis à la fin du combat l'écran intermédiaire (détail du score, prochain adversaire, PV soignés),
    /// l'écran de défaite (« continue ») ou la fin de tournée (retour au menu sur l'écran de résultats).
    /// </summary>
    public sealed class ArcadeBridge : ModeBridge
    {
        ArcadeRun _run;
        ArcadeFight _fight;

        protected override string QuitTitle => "QUITTER LA TOURNÉE ?";
        protected override string QuitBody => ShonenClash.Core.Ux.QuitConfirm.ArcadeBody(_run != null ? _run.Wins : 0, _run != null ? _run.TotalScore : 0);

        protected override void OnInit()
        {
            _run = ModeSession.Arcade;
            _fight = _run.Current;
            ApplyStartHp();
            // Boss : le Gardien a déjà deux phases dans le roster ; son IA passe en mode boss (comme en histoire).
            if (_fight != null && _fight.IsBoss && Match.P2 != null && Match.P2.Source is ArchetypeAi ai) ai.BossMode = true;
            int n = _fight != null ? _fight.Index + 1 : 0;
            string label = (_fight != null && _fight.IsBoss ? "COMBAT FINAL" : "COMBAT " + n + " / " + ArcadeLadder.FightCount)
                           + "   ·   SCORE " + _run.TotalScore;
            AddInfoBanner(label);
        }

        protected override void OnEvent(in MatchEvent e)
        {
            if (e.Type == MatchEventType.PhaseTwo && e.Fighter == 1 && Match.Hud != null) Match.Hud.ShowBanner("PHASE 2", 1.6f);
        }

        protected override void OnFinished(MatchOutcomeSummary o)
        {
            if (_run == null || _run.State != ArcadeRunState.InProgress) return;
            if (o.P1Won && !o.Draw)
            {
                ArcadeFightScore s = _run.RecordVictory(o.P1HpRatioEnd, o.DurationSeconds, o.P1ComboGrade);
                if (_run.State == ArcadeRunState.Cleared) ShowAfterDelay(() => ShowCleared(s));
                else ShowAfterDelay(() => ShowVictory(s, o));
            }
            else
            {
                bool canContinue = _run.RecordDefeat(o.DurationSeconds);
                ShowAfterDelay(() => ShowDefeat(canContinue));
            }
        }

        static string Breakdown(ArcadeFightScore s, float hpRatio)
        {
            var sb = new StringBuilder();
            sb.Append("PV restants ").Append(Mathf.RoundToInt(Mathf.Clamp01(hpRatio) * 100f)).Append(" %  x").Append(s.LevelMultiplier.ToString("0.#"))
              .Append("  :  ").Append(s.HpPoints).Append('\n');
            sb.Append("Bonus de temps  :  ").Append(s.TimeBonus).Append('\n');
            sb.Append("Bonus de rang  :  ").Append(s.RankBonus).Append('\n');
            sb.Append("Combat  :  +").Append(s.Total);
            return sb.ToString();
        }

        void ShowVictory(ArcadeFightScore s, MatchOutcomeSummary o)
        {
            ArcadeFight next = _run.Current;
            var sb = new StringBuilder(Breakdown(s, o.P1HpRatioEnd));
            sb.Append("\nSCORE TOTAL  :  ").Append(_run.TotalScore).Append('\n');
            if (next != null)
            {
                sb.Append('\n').Append(next.IsBoss ? "COMBAT FINAL : " : "Prochain : ").Append(ModeSession.Name(next.OpponentId))
                  .Append("  -  ").Append(ModeSession.ArenaName(next.ArenaId)).Append("  -  IA ").Append(ModeSession.AiLabel(next.Level));
                sb.Append("\nTes PV : ").Append(Mathf.RoundToInt(_run.StartHpRatio * 100f)).Append(" %  (+30 % de soin)");
            }
            AudioDirector.Sfx(SfxId.UiConfirm, 1f, 0f);
            ShowScreen("VICTOIRE  -  " + (_fight.Index + 1) + " / " + ArcadeLadder.FightCount, UiKit.Good, sb.ToString(),
                new UiModalButton("QUITTER", UiKit.Neutral, ConfirmQuitBetweenFights),
                new UiModalButton(next != null && next.IsBoss ? "COMBAT FINAL" : "COMBAT SUIVANT", UiKit.Accent, ModeSession.LaunchArcadeFight));
        }

        void ConfirmQuitBetweenFights()
        {
            UiModal.Show(Overlay, QuitTitle, QuitBody, UiKit.Gold,
                new UiModalButton("ANNULER", UiKit.Neutral, () => ShowVictoryAgain()),
                new UiModalButton("QUITTER", UiKit.Danger, ModeSession.FinishArcade));
        }

        // La fenêtre de victoire s'est fermée au clic : on la rouvre si le joueur annule.
        void ShowVictoryAgain()
        {
            ArcadeFight next = _run.Current;
            string body = "SCORE TOTAL  :  " + _run.TotalScore
                          + (next != null ? "\nProchain : " + ModeSession.Name(next.OpponentId) + "  -  IA " + ModeSession.AiLabel(next.Level)
                                            + "\nTes PV : " + Mathf.RoundToInt(_run.StartHpRatio * 100f) + " %" : string.Empty);
            ShowScreen("TOUR DES MONDES", UiKit.Good, body,
                new UiModalButton("QUITTER", UiKit.Neutral, ConfirmQuitBetweenFights),
                new UiModalButton("COMBAT SUIVANT", UiKit.Accent, ModeSession.LaunchArcadeFight));
        }

        void ShowCleared(ArcadeFightScore last)
        {
            AudioDirector.Sfx(SfxId.LevelUp, 1f, 0f);
            string body = "Le Gardien du Noyau est tombé !\n\nDernier combat  :  +" + last.Total
                          + "\nSCORE FINAL  :  " + _run.TotalScore
                          + "\nTemps total  :  " + ModeSession.FormatTime(_run.TotalSeconds)
                          + (_run.ContinuesUsed > 0 ? "\nContinue utilisé" : "\nSans continue !");
            ShowScreen("TOUR DES MONDES TERMINÉ !", UiKit.Gold, body,
                new UiModalButton("VOIR LE SCORE", UiKit.Accent, ModeSession.FinishArcade));
        }

        void ShowDefeat(bool canContinue)
        {
            if (canContinue)
            {
                string body = "Il te reste 1 continue : le combat recommence\navec tes PV du début du combat ("
                              + Mathf.RoundToInt(_run.StartHpRatio * 100f) + " %).\n\nScore actuel  :  " + _run.TotalScore;
                ShowScreen("DÉFAITE", UiKit.Danger, body,
                    new UiModalButton("TERMINER", UiKit.Neutral, ModeSession.FinishArcade),
                    new UiModalButton("CONTINUER", UiKit.Accent, () =>
                    {
                        if (_run.UseContinue()) ModeSession.LaunchArcadeFight();
                        else ModeSession.FinishArcade();
                    }));
            }
            else
            {
                string body = "Plus de continue.\n\nCombats gagnés  :  " + _run.Wins + " / " + ArcadeLadder.FightCount
                              + "\nSCORE FINAL  :  " + _run.TotalScore;
                ShowScreen("FIN DE LA TOURNÉE", UiKit.Danger, body,
                    new UiModalButton("VOIR LE SCORE", UiKit.Accent, ModeSession.FinishArcade));
            }
        }

        protected override void OnQuitConfirmed() => ModeSession.FinishArcade();
    }
}
