using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ShonenClash.Core;
using ShonenClash.Game.Art;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace ShonenClash.Game
{
    /// <summary>
    /// État du mode endurance (« soak ») : N sets IA contre IA enchaînés en rechargeant la scène Arena.
    /// Statique : survit aux rechargements de scène. Activation :
    /// - Android : fichier <c>persistentDataPath/autotest.txt</c> (une ligne, mots séparés par des espaces) :
    ///   <c>soak fights:20 ai:normal out:&lt;dossier&gt; speed:1</c> ; le fichier est supprimé après lecture ;
    /// - Mac : <c>-shonen-autotest-soak -shonen-fights N -shonen-autotest &lt;dossier&gt;</c> (+ <c>-shonen-ai</c>, <c>-shonen-speed</c>).
    /// Résultat : <c>&lt;dossier&gt;/soak-results.json</c> et captures <c>soak-set-XX.png</c> (sets 1, 10 et N).
    /// </summary>
    public sealed class SoakSession
    {
        public const string FileName = "autotest.txt";
        public const string ResultsName = "soak-results.json";

        public int Fights = 20;
        public AiLevel Level = AiLevel.Normal;
        public string OutputDir;
        public float Speed = 1f;
        /// <summary>Substitutions de modèle « a=b,c=d » (clé <c>model:</c>), voir <c>CharacterVisualFactory.ModelOverrides</c>.</summary>
        public string ModelOverrides;
        /// <summary>Index du set en cours (0-based).</summary>
        public int Index;
        public bool Finished;
        public float StartRealtime;
        public readonly List<SoakSetRecord> Sets = new List<SoakSetRecord>();
        public int TotalErrors;
        public int SetErrors;
        public long MaxMemory;
        public double FpsTime;
        public long FpsFrames;
        public float FpsMin = float.MaxValue;

        static SoakSession _current;
        static bool _argsChecked;
        static bool _logHooked;

        /// <summary>Session en cours (non terminée), sinon null. Lit les arguments (une fois) puis le fichier de commande.</summary>
        public static SoakSession Current
        {
            get
            {
                if (_current != null && !_current.Finished) return _current;
                SoakSession s = null;
                if (!_argsChecked)
                {
                    _argsChecked = true;
                    s = FromArgs();
                }
                if (s == null) s = FromFile();
                if (s != null)
                {
                    _current = s;
                    s.StartRealtime = Time.realtimeSinceStartup;
                    if (!_logHooked) { _logHooked = true; Application.logMessageReceived += OnLog; }
                    Directory.CreateDirectory(s.OutputDir);
                    Debug.Log($"[ShonenClash][Soak] Début : {s.Fights} sets, IA {s.Level}, vitesse ×{s.Speed:0}, sortie {s.OutputDir}");
                }
                return s;
            }
        }

        /// <summary>Vrai si un soak est demandé ou en cours (détection pour la scène Menu).</summary>
        public static bool Requested => Current != null;

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (_current == null || _current.Finished) return;
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            {
                _current.TotalErrors++;
                _current.SetErrors++;
            }
        }

        static SoakSession FromArgs()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool soak = false;
            for (int i = 0; i < args.Length; i++) if (args[i] == "-shonen-autotest-soak") soak = true;
            if (!soak) return null;
            var s = new SoakSession { Speed = Application.isMobilePlatform ? 1f : 3f };
            for (int i = 0; i < args.Length - 1; i++)
            {
                string v = args[i + 1];
                if (args[i] == "-shonen-fights" && int.TryParse(v, out int n)) s.Fights = Mathf.Max(1, n);
                else if (args[i] == "-shonen-ai" && Enum.TryParse(v, true, out AiLevel l)) s.Level = l;
                else if (args[i] == "-shonen-speed" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float sp)) s.Speed = Mathf.Clamp(sp, 1f, 3f);
                else if (args[i] == "-shonen-autotest" && !v.StartsWith("-")) s.OutputDir = v;
            }
            if (string.IsNullOrEmpty(s.OutputDir)) s.OutputDir = Path.Combine(Application.persistentDataPath, "autotest-soak");
            return s;
        }

        static SoakSession FromFile()
        {
            string path = Path.Combine(Application.persistentDataPath, FileName);
            string line;
            try
            {
                if (!File.Exists(path)) return null;
                line = File.ReadAllText(path);
                File.Delete(path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ShonenClash][Soak] Fichier de commande illisible : " + e.Message);
                return null;
            }
            string[] words = line.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            bool soak = false;
            var s = new SoakSession { Speed = 1f };
            foreach (string w in words)
            {
                int c = w.IndexOf(':');
                string key = (c < 0 ? w : w.Substring(0, c)).ToLowerInvariant();
                string v = c < 0 ? string.Empty : w.Substring(c + 1);
                switch (key)
                {
                    case "soak": soak = true; break;
                    case "fights": if (int.TryParse(v, out int n)) s.Fights = Mathf.Max(1, n); break;
                    case "ai": if (Enum.TryParse(v, true, out AiLevel l)) s.Level = l; break;
                    case "out": if (v.Length > 0) s.OutputDir = v; break;
                    case "model": if (v.Length > 0) s.ModelOverrides = v; break;
                    case "speed": if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float sp)) s.Speed = Mathf.Clamp(sp, 1f, 3f); break;
                }
            }
            if (!soak)
            {
                Debug.LogWarning("[ShonenClash][Soak] " + FileName + " sans le mot « soak » : ignoré.");
                return null;
            }
            if (string.IsNullOrEmpty(s.OutputDir)) s.OutputDir = Path.Combine(Application.persistentDataPath, "autotest-soak");
            return s;
        }

        // ------------------------------------------------------------------ tirage déterministe des sets

        /// <summary>Perso de P1 du set : parcourt les 9 persos jouables dans l'ordre.</summary>
        public static CharacterData P1For(int index)
        {
            var list = Roster.Playable;
            return list[index % list.Count];
        }

        /// <summary>Perso de P2 du set : décalage 1..8 qui tourne d'un cran tous les 9 sets (jamais le miroir).</summary>
        public static CharacterData P2For(int index)
        {
            var list = Roster.Playable;
            int n = list.Count;
            int offset = 1 + (index / n) % (n - 1);
            return list[(index + offset) % n];
        }

        /// <summary>Arène du set : parcourt les 5 arènes dans l'ordre.</summary>
        public static string ArenaFor(int index) => ArenaTheme.Ids[index % ArenaTheme.Ids.Length];

        public static SetRules Rules => new SetRules { RoundsToWin = 1, RoundSeconds = 60f, MaxRounds = 3 };
    }

    /// <summary>Mesures d'un set du soak.</summary>
    public struct SoakSetRecord
    {
        public int Index;
        public string P1, P2, Arena;
        public int Winner;
        public bool Finished;
        public int Rounds;
        public float SimSeconds, RealSeconds;
        public float FpsAvg, FpsMin;
        public long MemoryPeak;
        public int Errors;
        public int Techniques, Ultimates;
    }

    /// <summary>
    /// Pilote d'un set du soak (un par chargement de la scène Arena) : mesure fps (hors 2 premières secondes), mémoire,
    /// erreurs ; capture aux sets 1, 10 et N ; recharge l'arène pour le set suivant ou écrit <c>soak-results.json</c>.
    /// </summary>
    public sealed class SoakRunner : MonoBehaviour
    {
        /// <summary>Durée réelle maximale d'un set (à vitesse ×1) avant de l'abandonner comme non terminé.</summary>
        public const float SetTimeoutSeconds = 420f;

        SoakSession _s;
        MatchManager _match;
        float _setStart;
        double _fpsTime;
        long _fpsFrames;
        float _fpsMin = float.MaxValue;
        long _memPeak;
        float _memSample;
        bool _captured;
        bool _ending;

        public static SoakRunner Begin(GameObject host, SoakSession session, MatchManager match)
        {
            var r = host.AddComponent<SoakRunner>();
            r._s = session;
            r._match = match;
            r._setStart = Time.realtimeSinceStartup;
            Application.runInBackground = true;
            Time.timeScale = session.Speed;
            return r;
        }

        void Update()
        {
            if (_s == null || _match == null || _ending) return;
            float since = Time.realtimeSinceStartup - _setStart;
            float dt = Time.unscaledDeltaTime;
            if (since > 2f && dt > 0f)
            {
                _fpsTime += dt;
                _fpsFrames++;
                float fps = 1f / dt;
                if (fps < _fpsMin) _fpsMin = fps;
            }
            _memSample -= dt;
            if (_memSample <= 0f)
            {
                _memSample = 0.5f;
                long mem = Profiler.GetTotalAllocatedMemoryLong();
                if (mem > _memPeak) _memPeak = mem;
            }

            int n = _s.Index + 1;
            if (!_captured && since > 4f && (n == 1 || n == 10 || n == _s.Fights))
            {
                _captured = true;
                ScreenCapture.CaptureScreenshot(Path.Combine(_s.OutputDir, $"soak-set-{n:00}.png"));
            }

            bool timeout = since > SetTimeoutSeconds / Mathf.Max(1f, _s.Speed);
            if (_match.IsFinished || timeout) StartCoroutine(EndSet(_match.IsFinished));
        }

        IEnumerator EndSet(bool finished)
        {
            _ending = true;
            yield return new WaitForSecondsRealtime(1.0f);

            SetModel set = _match.Set;
            var router = _match.Router;
            var rec = new SoakSetRecord
            {
                Index = _s.Index + 1,
                P1 = set.Match.A.CharacterId,
                P2 = set.Match.B.CharacterId,
                Arena = SoakSession.ArenaFor(_s.Index),
                Winner = finished ? set.SetWinner : -2,
                Finished = finished,
                Rounds = set.Results.Count,
                RealSeconds = Time.realtimeSinceStartup - _setStart,
                FpsAvg = _fpsTime > 0 ? (float)(_fpsFrames / _fpsTime) : 0f,
                FpsMin = _fpsMin == float.MaxValue ? 0f : _fpsMin,
                MemoryPeak = _memPeak,
                Errors = _s.SetErrors,
                Techniques = router != null ? router.TechniquesStarted : 0,
                Ultimates = router != null ? router.UltimatesLanded : 0,
            };
            for (int i = 0; i < set.Results.Count; i++) rec.SimSeconds += set.Results[i].Elapsed;
            _s.Sets.Add(rec);
            _s.SetErrors = 0;   // les erreurs du rechargement suivant compteront pour le set suivant
            _s.FpsTime += _fpsTime;
            _s.FpsFrames += _fpsFrames;
            if (rec.FpsMin > 0f && rec.FpsMin < _s.FpsMin) _s.FpsMin = rec.FpsMin;
            if (_memPeak > _s.MaxMemory) _s.MaxMemory = _memPeak;

            string winner = rec.Winner >= 0 ? (rec.Winner == 0 ? rec.P1 : rec.P2) : rec.Winner == -1 ? "nul" : "non terminé";
            Debug.Log($"[ShonenClash][Soak] set {rec.Index}/{_s.Fights} : {rec.P1} contre {rec.P2} ({rec.Arena}) -> {winner}, " +
                      $"{rec.Rounds} manche(s), {rec.SimSeconds:0.0} s simulées / {rec.RealSeconds:0.0} s réelles, " +
                      $"fps moy {rec.FpsAvg:0.0} min {rec.FpsMin:0.0}, mémoire {rec.MemoryPeak / (1024f * 1024f):0} Mo, erreurs {rec.Errors}");

            _s.Index++;
            Time.timeScale = 1f;
            if (_s.Index < _s.Fights)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                yield break;
            }
            Finish();
        }

        void Finish()
        {
            bool ok = WriteResults();
            _s.Finished = true;
            Flow.GameSession.LastOutcome = default;
            Debug.Log($"[ShonenClash][Soak] Fin : {(ok ? "OK" : "ÉCHEC")} ({_s.Sets.Count} sets, {_s.TotalErrors} erreurs) -> {Path.Combine(_s.OutputDir, SoakSession.ResultsName)}");
            if (Application.isMobilePlatform) _match.GoToMenu();
            else Application.Quit(ok ? 0 : 1);
        }

        bool WriteResults()
        {
            var inv = CultureInfo.InvariantCulture;
            int finished = 0;
            foreach (var r in _s.Sets) if (r.Finished) finished++;
            float fps = _s.FpsTime > 0 ? (float)(_s.FpsFrames / _s.FpsTime) : 0f;
            bool mobile = Application.isMobilePlatform;
            bool ok = _s.TotalErrors == 0 && finished == _s.Fights && (!mobile || fps >= 50f);

            var sb = new StringBuilder(4096);
            sb.Append("{\n");
            sb.Append("  \"ok\": ").Append(ok ? "true" : "false").Append(",\n");
            sb.Append("  \"device\": \"").Append(Escape(SystemInfo.deviceModel)).Append("\",\n");
            sb.Append("  \"platform\": \"").Append(Application.platform).Append("\",\n");
            sb.Append("  \"fightsRequested\": ").Append(_s.Fights).Append(",\n");
            sb.Append("  \"fightsFinished\": ").Append(finished).Append(",\n");
            sb.Append("  \"ai\": \"").Append(_s.Level).Append("\",\n");
            sb.Append("  \"speed\": ").Append(_s.Speed.ToString("0", inv)).Append(",\n");
            sb.Append("  \"errors\": ").Append(_s.TotalErrors).Append(",\n");
            sb.Append("  \"fpsAverage\": ").Append(fps.ToString("0.0", inv)).Append(",\n");
            sb.Append("  \"fpsMin\": ").Append((_s.FpsMin == float.MaxValue ? 0f : _s.FpsMin).ToString("0.0", inv)).Append(",\n");
            sb.Append("  \"memoryMaxMB\": ").Append((_s.MaxMemory / (1024.0 * 1024.0)).ToString("0.0", inv)).Append(",\n");
            sb.Append("  \"totalSeconds\": ").Append((Time.realtimeSinceStartup - _s.StartRealtime).ToString("0.0", inv)).Append(",\n");
            sb.Append("  \"sets\": [\n");
            for (int i = 0; i < _s.Sets.Count; i++)
            {
                SoakSetRecord r = _s.Sets[i];
                sb.Append("    {\"index\": ").Append(r.Index)
                  .Append(", \"p1\": \"").Append(r.P1).Append("\", \"p2\": \"").Append(r.P2)
                  .Append("\", \"arena\": \"").Append(r.Arena)
                  .Append("\", \"winner\": ").Append(r.Winner)
                  .Append(", \"finished\": ").Append(r.Finished ? "true" : "false")
                  .Append(", \"rounds\": ").Append(r.Rounds)
                  .Append(", \"simSeconds\": ").Append(r.SimSeconds.ToString("0.0", inv))
                  .Append(", \"realSeconds\": ").Append(r.RealSeconds.ToString("0.0", inv))
                  .Append(", \"fpsAvg\": ").Append(r.FpsAvg.ToString("0.0", inv))
                  .Append(", \"fpsMin\": ").Append(r.FpsMin.ToString("0.0", inv))
                  .Append(", \"memoryMB\": ").Append((r.MemoryPeak / (1024.0 * 1024.0)).ToString("0.0", inv))
                  .Append(", \"errors\": ").Append(r.Errors)
                  .Append(", \"techniques\": ").Append(r.Techniques)
                  .Append(", \"ultimates\": ").Append(r.Ultimates)
                  .Append(i + 1 < _s.Sets.Count ? "},\n" : "}\n");
            }
            sb.Append("  ]\n}\n");
            try { File.WriteAllText(Path.Combine(_s.OutputDir, SoakSession.ResultsName), sb.ToString()); }
            catch (Exception e) { Debug.LogWarning("[ShonenClash][Soak] Écriture impossible : " + e.Message); }
            return ok;
        }

        static string Escape(string s) => string.IsNullOrEmpty(s) ? string.Empty : s.Replace("\\", "\\\\").Replace("\"", "\\\"");

        void OnDestroy()
        {
            // Sécurité : jamais de ralenti/accéléré résiduel après un rechargement.
            if (_s != null && !_ending) Time.timeScale = 1f;
        }
    }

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
