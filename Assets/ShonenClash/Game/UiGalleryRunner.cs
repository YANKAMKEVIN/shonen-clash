using System;
using System.Collections;
using System.IO;
using ShonenClash.Core;
using ShonenClash.Game.Flow;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ShonenClash.Game
{
    /// <summary>
    /// Galerie de l'interface (outil de développement) : <c>-shonen-ui-gallery &lt;dossier&gt;</c> parcourt l'écran titre, les
    /// écrans du menu, une fenêtre modale, puis un combat rapide (HUD, pause, résultat) et capture chaque écran en PNG
    /// (<c>01-titre.png</c> … <c>09-resultat.png</c>), puis quitte. Sert aux captures avant/après d'une refonte visuelle :
    /// même parcours, même format. Aucun effet sans l'argument.
    /// </summary>
    public sealed class UiGalleryRunner : MonoBehaviour
    {
        const string Arg = "-shonen-ui-gallery";
        string _dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string dir = ArgValue(Arg);
            if (string.IsNullOrEmpty(dir)) return;
            var go = new GameObject("UiGalleryRunner");
            DontDestroyOnLoad(go);
            go.AddComponent<UiGalleryRunner>()._dir = dir;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(_dir);
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Shot("01-titre.png");

            yield return Panel(MenuShell.Select, "02-selection.png");
            yield return Panel(MenuShell.Options, "03-options.png");
            yield return Panel(MenuShell.Story, "04-histoire.png");
            yield return Panel(Modes.ModeSession.ArcadePanelId, "05-arcade.png");

            MenuShell.ShowPanel(MenuShell.Home);
            yield return new WaitForSecondsRealtime(0.6f);
            if (MenuBootstrap.OverlayRoot != null)
            {
                UiModal.Show(MenuBootstrap.OverlayRoot, "QUITTER ?", "La progression est sauvegardée.\nÀ bientôt dans l'arène.", UiKit.Accent,
                    new UiModalButton("NON", UiKit.Neutral, null), new UiModalButton("OUI", UiKit.Accent, null));
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot("06-fenetre.png");
                UiModal.CloseTop();
            }

            // Combat rapide déterministe : Kevin contre Sora, IA normale, première arène.
            GameSession.ResetToQuick();
            GameSession.Mode = GameMode.Quick;
            GameSession.P1CharacterId = Roster.Kevin;
            GameSession.P2CharacterId = Roster.Sora;
            GameSession.AiLevel = AiLevel.Normal;
            GameSession.ArenaId = Art.ArenaTheme.Ids[0];
            GameSession.RoundsToWin = 2;
            GameSession.RoundSeconds = 90f;
            GameSession.LastOutcome = default;
            GameSession.IsConfigured = true;
            SceneManager.LoadScene(GameSession.ArenaScene);
            yield return new WaitForSecondsRealtime(7f);
            yield return Shot("07-combat.png");

            HudController hud = FindAnyObjectByType<HudController>();
            Transform pause = hud != null ? hud.transform.Find("Top/Pause") : null;
            Button pauseButton = pause != null ? pause.GetComponent<Button>() : null;
            if (pauseButton != null)
            {
                pauseButton.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Shot("08-pause.png");
                pauseButton.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.3f);
            }
            if (hud != null)
            {
                hud.ShowResult(new MatchOutcomeSummary
                {
                    Valid = true, P1Won = true, P1Rounds = 2, P2Rounds = 1, P1HpRatioEnd = 0.42f, P1MaxCombo = 14, P1ComboGrade = 3,
                    HitsLanded = 48, HitsTaken = 31, DurationSeconds = 151f,
                });
                yield return new WaitForSecondsRealtime(5f);
                yield return Shot("09-resultat.png");
            }
            Debug.Log("[ShonenClash] Galerie UI terminée : " + _dir);
            Application.Quit(0);
        }

        IEnumerator Panel(string id, string file)
        {
            MenuShell.ShowPanel(id);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot(file);
        }

        IEnumerator Shot(string file)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, file), 2);
            yield return new WaitForSecondsRealtime(0.4f);
        }

        static string ArgValue(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
