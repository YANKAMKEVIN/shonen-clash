using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace ShonenClash.Game.Audio
{
    /// <summary>
    /// Lecteur de musique de fond (singleton créé par code, <c>DontDestroyOnLoad</c>). Les morceaux sont synthétisés par
    /// <see cref="MusicSynth"/> au premier besoin (tâche de fond, un thème à la fois), puis transformés en <see cref="AudioClip"/>
    /// sur le thread principal. Deux « platines » (chacune : un <see cref="AudioSource"/> de base filtré passe-bas et un
    /// <see cref="AudioSource"/> de couche d'intensité, lus en synchronisation) permettent les fondus enchaînés entre thèmes.
    ///
    /// Usage : <c>MusicDirector.Play("menu")</c>, <c>MusicDirector.Play(arenaId)</c>, <c>MusicDirector.Stop()</c>,
    /// <c>MusicDirector.Duck(true/false)</c> pendant l'ultime, <c>MusicDirector.SetIntensity(0..1)</c> en combat.
    /// Désactivable : <see cref="Enabled"/> faux ne génère ni ne joue rien. Silencieux quand <see cref="AudioDirector.Muted"/>
    /// (batchmode, <c>-shonen-autotest</c>). Le composant se désactive dès que plus rien ne bouge (fondu, intensité, chargement) :
    /// zéro coût par frame en régime établi, et aucune allocation dans <c>Update</c>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MusicDirector : MonoBehaviour
    {
        /// <summary>Volume par défaut de la musique (0–1).</summary>
        public const float DefaultVolume = 0.5f;

        /// <summary>Gain appliqué pendant le « ducking » : −6 dB.</summary>
        public const float DuckGain = 0.501f;

        private const float DuckSeconds = 0.25f;
        private const float IntensityRiseSeconds = 0.5f;
        private const float IntensityFallSeconds = 2f;
        private const float CalmCutoff = 4500f;
        private const float OpenCutoff = 22000f;
        private const float DriveThreshold = 0.3f;
        private const int MaxCachedThemes = 4;
        private const double ScheduleDelay = 0.05;

        private sealed class Entry
        {
            public string Id;
            public AudioClip Base;
            public AudioClip Drive;
            public bool Loop;
            public float Seconds;
            public float LastUsed;
        }

        private sealed class Deck
        {
            public AudioSource Base;
            public AudioSource Drive;
            public AudioLowPassFilter Filter;
            public Entry Entry;
            public float Level;
            public float Target;
            public float Speed;
            public double EndDsp;
        }

        private static MusicDirector instance;
        private static bool quitting;
        private static bool enabledFlag = true;
        private static float volume = DefaultVolume;
        private static string wantedId;
        private static float wantedFade = 1.5f;
        private static float intensityTarget;
        private static bool duckOn;

        private readonly Deck[] decks = new Deck[2];
        private readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>();
        private readonly HashSet<string> failed = new HashSet<string>();
        private int active;
        private float intensity;
        private float duck = 1f;
        private Task<MusicData> loadTask;
        private string loadId;
        private string prepareId;

        // ------------------------------------------------------------------ API statique

        /// <summary>Réinitialise les statiques (le rechargement de domaine peut être désactivé dans l'éditeur).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            quitting = false;
            enabledFlag = true;
            volume = DefaultVolume;
            wantedId = null;
            wantedFade = 1.5f;
            intensityTarget = 0f;
            duckOn = false;
        }

        /// <summary>Instance unique, créée au premier accès. Null pendant la fermeture de l'application.</summary>
        public static MusicDirector Instance
        {
            get
            {
                if (instance == null && !quitting)
                {
                    var go = new GameObject("MusicDirector");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<MusicDirector>();
                }
                return instance;
            }
        }

        /// <summary>Volume de la musique, 0–1 (défaut 0,5). À relier à l'option « Musique ».</summary>
        public static float Volume
        {
            get => volume;
            set
            {
                volume = Mathf.Clamp01(value);
                if (instance != null) instance.OnVolumeChanged();
            }
        }

        /// <summary>
        /// Musique active (défaut vrai). Faux : plus rien n'est généré ni joué, la mémoire des morceaux est libérée ;
        /// le dernier thème demandé reprend quand on repasse à vrai.
        /// </summary>
        public static bool Enabled
        {
            get => enabledFlag;
            set
            {
                if (enabledFlag == value) return;
                enabledFlag = value;
                if (instance != null) instance.OnEnabledChanged();
                else if (value && wantedId != null && !AudioDirector.Muted)
                {
                    MusicDirector d = Instance;
                    if (d != null) d.Request();
                }
            }
        }

        /// <summary>Dernier thème demandé par <see cref="Play"/> (null après <see cref="Stop"/>).</summary>
        public static string CurrentTheme => wantedId;

        /// <summary>Vrai si un thème est en cours de lecture (ou en fondu d'entrée).</summary>
        public static bool IsPlaying
        {
            get
            {
                if (instance == null) return false;
                for (int i = 0; i < instance.decks.Length; i++)
                {
                    Deck d = instance.decks[i];
                    if (d != null && d.Entry != null && d.Target > 0f) return true;
                }
                return false;
            }
        }

        private static bool Usable => enabledFlag && !AudioDirector.Muted;

        /// <summary>
        /// Joue un thème (ids de <see cref="MusicThemes"/> : menu, noyau, cimes_ambre, val_lanternes, cite_cloches, archipel_marees,
        /// final, victoire, defaite) avec un fondu enchaîné depuis le thème en cours. Sans effet si ce thème joue déjà.
        /// Remet l'intensité à 0. Le thème démarre dès que la génération (quelques dizaines de ms en tâche de fond) est terminée.
        /// </summary>
        public static void Play(string themeId, float fadeSeconds = 1.5f)
        {
            wantedId = themeId;
            wantedFade = fadeSeconds;
            if (!Usable) return;
            MusicDirector d = Instance;
            if (d != null) d.Request();
        }

        /// <summary>Arrête la musique avec un fondu de sortie.</summary>
        public static void Stop(float fadeSeconds = 1f)
        {
            wantedId = null;
            if (instance != null) instance.FadeOutAll(fadeSeconds);
        }

        /// <summary>Baisse la musique de 6 dB (cinématique d'ultime) ou la remet à son niveau, avec une transition de 0,25 s.</summary>
        public static void Duck(bool on)
        {
            duckOn = on;
            if (instance != null) instance.enabled = true;
        }

        /// <summary>
        /// Intensité du combat, 0–1 : ouvre le filtre passe-bas (4,5 kHz → plein spectre) et, à partir de 0,3, fait monter
        /// la couche de percussions. Montée en 0,5 s, descente en 2 s. À appeler quand l'état change (PV bas, dernier souffle), pas à chaque frame.
        /// </summary>
        public static void SetIntensity(float value)
        {
            intensityTarget = Mathf.Clamp01(value);
            if (instance != null) instance.enabled = true;
        }

        /// <summary>Prépare un thème en tâche de fond sans le jouer (par exemple l'arène suivante pendant un écran de chargement).</summary>
        public static void Prepare(string themeId)
        {
            if (!Usable || !MusicThemes.Has(themeId)) return;
            MusicDirector d = Instance;
            if (d == null) return;
            d.prepareId = themeId;
            d.enabled = true;
        }

        // ------------------------------------------------------------------ cycle de vie

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;

            for (int i = 0; i < decks.Length; i++)
            {
                var go = new GameObject("Deck" + i);
                go.transform.SetParent(transform, false);
                var deck = new Deck();
                deck.Base = SetupSource(go.AddComponent<AudioSource>());
                deck.Filter = go.AddComponent<AudioLowPassFilter>();
                deck.Filter.enabled = false;
                deck.Filter.lowpassResonanceQ = 1f;

                var driveGo = new GameObject("Drive");
                driveGo.transform.SetParent(go.transform, false);
                deck.Drive = SetupSource(driveGo.AddComponent<AudioSource>());
                decks[i] = deck;
            }

            enabled = false; // Update ne tourne que quand quelque chose bouge
        }

        private static AudioSource SetupSource(AudioSource src)
        {
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true;
            src.priority = 32;
            src.volume = 0f;
            return src;
        }

        private void OnApplicationQuit()
        {
            quitting = true;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            DestroyCache();
        }

        // ------------------------------------------------------------------ demandes

        private void OnVolumeChanged()
        {
            if (volume > 0.001f && wantedId != null && Usable && !IsPlaying) Request();
            enabled = true; // réapplique les volumes puis se rendort
        }

        private void OnEnabledChanged()
        {
            if (!enabledFlag)
            {
                for (int i = 0; i < decks.Length; i++) Release(decks[i]);
                DestroyCache();
                enabled = true; // laisse Update jeter une génération en cours
            }
            else if (wantedId != null && Usable)
            {
                Request();
            }
        }

        /// <summary>Démarre (ou charge puis démarre) le thème demandé.</summary>
        private void Request()
        {
            if (wantedId == null) return;
            if (!MusicThemes.Has(wantedId))
            {
                Debug.LogWarning("[ShonenClash] Musique : thème inconnu « " + wantedId + " »");
                wantedId = null;
                return;
            }
            if (volume <= 0.001f) return; // rien à jouer : repris quand le volume remonte

            Deck current = decks[active];
            if (current.Entry != null && current.Entry.Id == wantedId && current.Target > 0f) return;

            intensity = 0f;
            intensityTarget = 0f;

            if (cache.TryGetValue(wantedId, out Entry entry)) StartDeck(entry, wantedFade);
            else if (loadTask == null && !failed.Contains(wantedId)) BeginLoad(wantedId);
            enabled = true;
        }

        private void FadeOutAll(float fadeSeconds)
        {
            float speed = 1f / Mathf.Max(0.02f, fadeSeconds);
            for (int i = 0; i < decks.Length; i++)
            {
                if (decks[i].Entry == null) continue;
                decks[i].Target = 0f;
                decks[i].Speed = speed;
            }
            enabled = true;
        }

        // ------------------------------------------------------------------ génération

        private void BeginLoad(string id)
        {
            MusicMotif motif = MusicThemes.Get(id);
            loadId = id;
            loadTask = Task.Run(() => MusicSynth.Render(motif));
            enabled = true;
        }

        private void FinishLoad()
        {
            Task<MusicData> task = loadTask;
            string id = loadId;
            loadTask = null;
            loadId = null;

            if (task.IsFaulted)
            {
                Debug.LogError("[ShonenClash] Musique : échec de la génération de « " + id + " » : " + task.Exception);
                failed.Add(id);
                return;
            }
            if (!Usable) return; // désactivée pendant la génération : on jette le résultat

            MusicData data = task.Result;
            var entry = new Entry
            {
                Id = id,
                Loop = data.Loop,
                Seconds = data.Seconds,
                LastUsed = Time.unscaledTime,
                Base = CreateClip("music_" + id, data.Base, data.SampleRate),
                Drive = data.Drive != null ? CreateClip("music_" + id + "_drive", data.Drive, data.SampleRate) : null
            };
            cache[id] = entry;
            EvictOldest();
            Debug.Log($"[ShonenClash] Musique « {id} » prête : {data.Seconds:F1} s, {data.Bpm:F0} BPM, génération {data.CpuMs:F0} ms de CPU");

            if (wantedId == id && volume > 0.001f)
            {
                Deck current = decks[active];
                if (current.Entry == null || current.Entry.Id != id || current.Target <= 0f) StartDeck(entry, wantedFade);
            }
        }

        private static AudioClip CreateClip(string name, float[] interleaved, int rate)
        {
            var clip = AudioClip.Create(name, interleaved.Length / 2, 2, rate, false);
            clip.SetData(interleaved, 0);
            return clip;
        }

        /// <summary>Garde au plus <see cref="MaxCachedThemes"/> thèmes en mémoire (jamais celui qui joue ni celui qui est demandé).</summary>
        private void EvictOldest()
        {
            while (cache.Count > MaxCachedThemes)
            {
                Entry victim = null;
                foreach (KeyValuePair<string, Entry> kv in cache)
                {
                    Entry e = kv.Value;
                    if (e.Id == wantedId || InUse(e)) continue;
                    if (victim == null || e.LastUsed < victim.LastUsed) victim = e;
                }
                if (victim == null) return;
                cache.Remove(victim.Id);
                Destroy(victim.Base);
                if (victim.Drive != null) Destroy(victim.Drive);
            }
        }

        private bool InUse(Entry e)
        {
            for (int i = 0; i < decks.Length; i++)
            {
                if (decks[i].Entry == e) return true;
            }
            return false;
        }

        private void DestroyCache()
        {
            foreach (KeyValuePair<string, Entry> kv in cache)
            {
                if (kv.Value.Base != null) Destroy(kv.Value.Base);
                if (kv.Value.Drive != null) Destroy(kv.Value.Drive);
            }
            cache.Clear();
        }

        // ------------------------------------------------------------------ platines

        private void StartDeck(Entry entry, float fadeSeconds)
        {
            int next = 1 - active;
            Deck n = decks[next];
            Deck o = decks[active];

            Release(n); // la platine cible peut encore finir un ancien fondu sortant

            float speed = 1f / Mathf.Max(0.02f, fadeSeconds);
            n.Entry = entry;
            n.Level = 0f;
            n.Target = 1f;
            n.Speed = speed;
            n.Base.clip = entry.Base;
            n.Base.loop = entry.Loop;
            n.Base.volume = 0f;
            n.Drive.clip = entry.Drive;
            n.Drive.loop = entry.Loop;
            n.Drive.volume = 0f;
            n.Filter.cutoffFrequency = CalmCutoff;
            n.Filter.enabled = true;

            // Démarrage planifié : base et couche d'intensité partent au même échantillon.
            double t = AudioSettings.dspTime + ScheduleDelay;
            n.Base.PlayScheduled(t);
            if (entry.Drive != null) n.Drive.PlayScheduled(t);
            n.EndDsp = entry.Loop ? double.MaxValue : t + entry.Seconds + 0.1;

            if (o.Entry != null)
            {
                o.Target = 0f;
                o.Speed = speed;
            }

            entry.LastUsed = Time.unscaledTime;
            active = next;
            enabled = true;
        }

        private static void Release(Deck d)
        {
            d.Base.Stop();
            d.Drive.Stop();
            d.Base.clip = null;
            d.Drive.clip = null;
            d.Filter.enabled = false;
            d.Entry = null;
            d.Level = 0f;
            d.Target = 0f;
        }

        // ------------------------------------------------------------------ mise à jour (seulement quand quelque chose bouge)

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool busy = false;

            // Génération
            if (loadTask != null && loadTask.IsCompleted) FinishLoad();
            if (loadTask == null && Usable)
            {
                string next = null;
                if (wantedId != null && volume > 0.001f && !cache.ContainsKey(wantedId) && !failed.Contains(wantedId)
                    && MusicThemes.Has(wantedId))
                {
                    next = wantedId;
                }
                else if (prepareId != null)
                {
                    if (!cache.ContainsKey(prepareId) && !failed.Contains(prepareId)) next = prepareId;
                    prepareId = null;
                }
                if (next != null) BeginLoad(next);
            }
            if (loadTask != null) busy = true;

            // Intensité (montée rapide, descente lente)
            if (intensity != intensityTarget)
            {
                float seconds = intensityTarget > intensity ? IntensityRiseSeconds : IntensityFallSeconds;
                intensity = Mathf.MoveTowards(intensity, intensityTarget, dt / seconds);
                if (intensity != intensityTarget) busy = true;
            }

            // Ducking
            float duckGoal = duckOn ? DuckGain : 1f;
            if (duck != duckGoal)
            {
                duck = Mathf.MoveTowards(duck, duckGoal, dt / DuckSeconds * (1f - DuckGain));
                if (duck != duckGoal) busy = true;
            }

            // Platines
            float driveGain = Mathf.Clamp01((intensity - DriveThreshold) / (1f - DriveThreshold));
            float cutoff = CalmCutoff * Mathf.Pow(OpenCutoff / CalmCutoff, intensity);
            double now = AudioSettings.dspTime;
            for (int i = 0; i < decks.Length; i++)
            {
                Deck d = decks[i];
                if (d.Entry == null) continue;

                d.Level = Mathf.MoveTowards(d.Level, d.Target, dt * d.Speed);
                if (!d.Entry.Loop && d.Target > 0f && now > d.EndDsp)
                {
                    Release(d); // jingle terminé
                    continue;
                }
                if (d.Target <= 0f && d.Level <= 0f)
                {
                    Release(d);
                    continue;
                }

                // Courbe en puissance constante pour le fondu enchaîné.
                float v = volume * duck * Mathf.Sin(d.Level * 1.5707964f);
                d.Base.volume = v;
                d.Drive.volume = v * driveGain;
                d.Filter.cutoffFrequency = cutoff;
                d.Filter.enabled = cutoff < OpenCutoff * 0.95f;

                if (d.Level != d.Target || !d.Entry.Loop) busy = true;
            }

            enabled = busy;
        }
    }
}
