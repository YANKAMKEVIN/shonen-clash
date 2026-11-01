using System;
using System.Collections;
using System.IO;
using ShonenClash.Core;
using UnityEngine;

namespace ShonenClash.Game
{
    /// <summary>
    /// Mode autotest (build Mac) : deux IA, captures d'écran, résultat en JSON, code de sortie.
    ///   ShonenClash.app/Contents/MacOS/ShonenClash -shonen-autotest &lt;dossier&gt; -logFile &lt;dossier&gt;.log
    /// </summary>
    public sealed class AutotestRunner : MonoBehaviour
    {
        public string OutputDir;
        MatchManager _match;
        int _errors;
        float _minFps = float.MaxValue;
        bool _fightStarted;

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

            while (_match.Match.Phase == MatchPhase.Intro) yield return null;
            _fightStarted = true;
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Capture("02-combat.png");

            Time.timeScale = 3f;
            float start = Time.realtimeSinceStartup;
            while (_match.Match.Phase != MatchPhase.Finished && Time.realtimeSinceStartup - start < 120f) yield return null;
            Time.timeScale = 1f;
            yield return null;
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Capture("03-resultat.png");

            var m = _match.Match;
            bool finished = m.Phase == MatchPhase.Finished;
            bool ok = finished && _errors == 0 && m.A.HitsLanded > 0 && m.B.HitsLanded > 0;
            string json = "{\n" +
                $"  \"ok\": {(ok ? "true" : "false")},\n" +
                $"  \"finished\": {(finished ? "true" : "false")},\n" +
                $"  \"errors\": {_errors},\n" +
                $"  \"winner\": {m.Winner},\n" +
                $"  \"draw\": {(m.IsDraw ? "true" : "false")},\n" +
                $"  \"result\": \"{_match.Describe()}\",\n" +
                $"  \"hpA\": {m.A.Hp:0}, \"hpB\": {m.B.Hp:0},\n" +
                $"  \"hitsA\": {m.A.HitsLanded}, \"hitsB\": {m.B.HitsLanded},\n" +
                $"  \"blockedA\": {m.A.HitsBlocked}, \"blockedB\": {m.B.HitsBlocked},\n" +
                $"  \"elapsed\": {m.Elapsed:0.0},\n" +
                $"  \"minFps\": {(_minFps == float.MaxValue ? 0f : _minFps):0.0}\n" +
                "}\n";
            File.WriteAllText(Path.Combine(OutputDir, "results.json"), json);
            Debug.Log($"[ShonenClash] autotest {(ok ? "OK" : "ÉCHEC")} : {json.Replace("\n", " ")}");
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit(ok ? 0 : 1);
        }

        IEnumerator Capture(string file)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(OutputDir, file));
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(0.2f);
        }
    }
}
