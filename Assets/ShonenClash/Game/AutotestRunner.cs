using System;
using System.Collections;
using System.Globalization;
using System.IO;
using ShonenClash.Core;
using UnityEngine;

namespace ShonenClash.Game
{
    /// <summary>
    /// Mode autotest (build Mac) : deux IA du roster s'affrontent sur un set complet (manches, techniques, ultimes),
    /// captures d'écran (intro, combat, technique, cinématique d'ultime si elle survient, résultat), résultat en JSON,
    /// code de sortie 0/1.
    ///   ShonenClash.app/Contents/MacOS/ShonenClash -shonen-autotest &lt;dossier&gt; -logFile &lt;dossier&gt;.log
    /// Options utiles : -shonen-p1 / -shonen-p2 &lt;id&gt;, -shonen-arena &lt;id&gt;, -shonen-ai &lt;niveau de P2&gt;.
    /// </summary>
    public sealed class AutotestRunner : MonoBehaviour
    {
        /// <summary>Durée réelle maximale du set accéléré avant abandon.</summary>
        public const float TimeoutSeconds = 300f;

        public string OutputDir;
        MatchManager _match;
        int _errors;
        float _minFps = float.MaxValue;
        bool _fightStarted;
        bool _techniqueCaptured, _cinematicCaptured;

        public static bool TryGetOutputDir(out string dir)
        {
            dir = null;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (args[i] == "-shonen-autotest")
                {
                    dir = i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : Path.Combine(Application.persistentDataPath, "autotest");
                    return true;
                }
            return false;
        }

        public void Begin(MatchManager match)
        {
            _match = match;
            Directory.CreateDirectory(OutputDir);
            Application.runInBackground = true;
            Application.logMessageReceived += OnLog;
            StartCoroutine(Run());
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
        }

        void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) _errors++;
        }

        void Update()
        {
            if (_fightStarted && Time.unscaledDeltaTime > 0f) _minFps = Mathf.Min(_minFps, 1f / Time.unscaledDeltaTime);
        }

        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Capture("01-intro.png");

            while (_match.Model != null && _match.Model.Phase == MatchPhase.Intro) yield return null;
            _fightStarted = true;
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Capture("02-combat.png");

            Time.timeScale = 3f;
            float start = Time.realtimeSinceStartup;
            while (!_match.IsFinished && Time.realtimeSinceStartup - start < TimeoutSeconds)
            {
                MatchModel m = _match.Model;
                if (!_techniqueCaptured && _match.Projectiles != null && _match.Projectiles.AnyInFlight)
                {
                    _techniqueCaptured = true;
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutputDir, "03-technique.png"));
                }
                if (!_cinematicCaptured && m != null && m.CinematicActive && m.CinematicProgress >= 0.62f)
                {
                    _cinematicCaptured = true;
                    ScreenCapture.CaptureScreenshot(Path.Combine(OutputDir, "04-ultime.png"));
                }
                yield return null;
            }
            Time.timeScale = 1f;
            // L'écran de résultat apparaît 1,6 s après la fin du set.
            yield return new WaitForSecondsRealtime(2.2f);
            yield return Capture("05-resultat.png");

            WriteResults();
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit(LastOk ? 0 : 1);
        }

        bool LastOk { get; set; }

        void WriteResults()
        {
            SetModel set = _match.Set;
            MatchModel m = _match.Model;
            FighterModel a = m.A, b = m.B;
            bool finished = _match.IsFinished;
            bool ok = finished && _errors == 0 && a.HitsLanded > 0 && b.HitsLanded > 0;
            LastOk = ok;
            float elapsed = 0f;
            for (int i = 0; i < set.Results.Count; i++) elapsed += set.Results[i].Elapsed;
            var router = _match.Router;
            var perf = GetComponent<PerfLogger>();
            var inv = CultureInfo.InvariantCulture;

            string json = "{\n" +
                $"  \"ok\": {B(ok)},\n" +
                $"  \"finished\": {B(finished)},\n" +
                $"  \"errors\": {_errors},\n" +
                $"  \"p1\": \"{a.CharacterId}\", \"p2\": \"{b.CharacterId}\",\n" +
                $"  \"winner\": {set.SetWinner},\n" +
                $"  \"draw\": {B(set.IsSetDraw || set.SetWinner < 0)},\n" +
                $"  \"result\": \"{_match.Describe()}\",\n" +
                $"  \"roundsA\": {set.WinsA}, \"roundsB\": {set.WinsB}, \"roundsPlayed\": {set.Results.Count},\n" +
                $"  \"hpA\": {a.Hp.ToString("0", inv)}, \"hpB\": {b.Hp.ToString("0", inv)},\n" +
                $"  \"hitsA\": {a.HitsLanded}, \"hitsB\": {b.HitsLanded},\n" +
                $"  \"blockedA\": {a.HitsBlocked}, \"blockedB\": {b.HitsBlocked},\n" +
                $"  \"perfectGuardsA\": {a.PerfectGuards}, \"perfectGuardsB\": {b.PerfectGuards},\n" +
                $"  \"techniquesA\": {a.TechniquesUsed}, \"techniquesB\": {b.TechniquesUsed},\n" +
                $"  \"techniquesStarted\": {(router != null ? router.TechniquesStarted : 0)},\n" +
                $"  \"projectiles\": {(router != null ? router.ProjectilesSpawned : 0)},\n" +
                $"  \"ultimatesStarted\": {(router != null ? router.UltimatesStarted : 0)},\n" +
                $"  \"ultimatesLanded\": {(router != null ? router.UltimatesLanded : 0)},\n" +
                $"  \"cinematicsPlayed\": {(_match.Ultimate != null ? _match.Ultimate.PlayedCount : 0)},\n" +
                $"  \"cinematicCaptured\": {B(_cinematicCaptured)},\n" +
                $"  \"bestComboA\": {a.BestComboHits}, \"bestComboB\": {b.BestComboHits},\n" +
                $"  \"elapsed\": {elapsed.ToString("0.0", inv)},\n" +
                $"  \"ticks\": {_match.TickCount},\n" +
                $"  \"minFps\": {(_minFps == float.MaxValue ? 0f : _minFps).ToString("0.0", inv)},\n" +
                $"  \"maxDrawCalls\": {(perf != null ? perf.MaxDrawCalls : 0)}\n" +
                "}\n";
            File.WriteAllText(Path.Combine(OutputDir, "results.json"), json);
            Debug.Log($"[ShonenClash] autotest {(ok ? "OK" : "ÉCHEC")} : {json.Replace("\n", " ")}");
        }

        static string B(bool v) => v ? "true" : "false";

        IEnumerator Capture(string file)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(OutputDir, file));
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(0.2f);
        }
    }
}
