using System;
using System.Threading.Tasks;
using UnityEngine;

namespace ShonenClash.Game.Audio
{
    /// <summary>
    /// Lecteur d'effets sonores (singleton créé par code). Génère la <see cref="SfxBank"/> en tâche de fond au premier
    /// accès, puis joue les effets via un pool de 8 voix. Aucune allocation par frame après l'initialisation.
    ///
    /// Règles de lecture :
    /// - un même id ne rejoue pas avant 40 ms ;
    /// - quand les 8 voix sont occupées, un effet plus prioritaire coupe la voix la moins prioritaire (la plus ancienne) ;
    ///   l'ultime et le K.O. (priorité 3) coupent donc les impacts légers (priorité 1) ;
    /// - le volume global <see cref="SfxVolume"/> (0–1) est relié aux options par l'orchestrateur ;
    /// - mode silencieux <see cref="Muted"/> : actif par défaut en batchmode et avec <c>-shonen-autotest</c>
    ///   (la banque n'est alors même pas générée).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioDirector : MonoBehaviour
    {
        /// <summary>Nombre de voix simultanées.</summary>
        public const int VoiceCount = 8;

        /// <summary>Délai minimal entre deux lectures du même id (secondes).</summary>
        public const float MinRepeatInterval = 0.04f;

        /// <summary>Nombre de clips créés par frame au chargement (étale le coût de <c>SetData</c>).</summary>
        private const int ClipsPerFrame = 6;

        private struct Voice
        {
            public AudioSource Source;
            public SfxId Id;
            public int Priority;
            public float StartTime;
            public float BaseVolume;
        }

        private static AudioDirector instance;
        private static bool quitting;
        private static bool? muted;
        private static float sfxVolume = 1f;

        private readonly Voice[] voices = new Voice[VoiceCount];
        private readonly float[] lastPlay = new float[SfxBank.Count];
        private SfxBank bank;
        private Task<SfxData> loadTask;
        private SfxData loadedData;
        private int nextClip;
        private bool ready;
        private uint rng = 0x2545F491u;

        // ------------------------------------------------------------------ API statique

        /// <summary>Réinitialise les statiques (le rechargement de domaine peut être désactivé dans l'éditeur).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            quitting = false;
            muted = null;
        }

        /// <summary>Instance unique, créée au premier accès (DontDestroyOnLoad). Null pendant la fermeture de l'application.</summary>
        public static AudioDirector Instance
        {
            get
            {
                if (instance == null && !quitting)
                {
                    var go = new GameObject("AudioDirector");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<AudioDirector>();
                }
                return instance;
            }
        }

        /// <summary>
        /// Mode silencieux : aucun son joué, banque non générée. Par défaut vrai en batchmode ou avec l'argument
        /// <c>-shonen-autotest</c> ; l'orchestrateur peut le forcer.
        /// </summary>
        public static bool Muted
        {
            get
            {
                if (!muted.HasValue) muted = Application.isBatchMode || HasAutotestArgument();
                return muted.Value;
            }
            set
            {
                muted = value;
                if (instance != null && !value) instance.StartLoading();
                if (instance != null && value) instance.StopAll();
            }
        }

        /// <summary>Volume global des effets, 0–1 (à relier à l'option « Effets sonores »).</summary>
        public static float SfxVolume
        {
            get => sfxVolume;
            set
            {
                sfxVolume = Mathf.Clamp01(value);
                if (instance != null) instance.ApplyVolumeToVoices();
            }
        }

        /// <summary>Raccourci sûr pour le code de jeu : ne fait rien en mode silencieux, crée le directeur au besoin.</summary>
        public static void Sfx(SfxId id, float volume = 1f, float pitchJitter = 0.05f)
        {
            if (Muted) return;
            AudioDirector d = Instance;
            if (d != null) d.Play(id, volume, pitchJitter);
        }

        /// <summary>Lance la génération de la banque sans rien jouer (à appeler au démarrage pour que tout soit prêt au premier combat).</summary>
        public static void Warmup()
        {
            if (Muted) return;
            AudioDirector d = Instance;
            if (d != null) d.StartLoading();
        }

        // ------------------------------------------------------------------ état

        /// <summary>Vrai quand tous les clips sont créés et que les effets peuvent être joués.</summary>
        public bool IsReady => ready;

        /// <summary>Statistiques de génération (null tant que le calcul n'est pas terminé).</summary>
        public SfxData LoadStats => loadedData;

        /// <summary>Durée en secondes de l'effet (0 si la banque n'est pas prête).</summary>
        public float GetLength(SfxId id)
        {
            if (!ready) return 0f;
            AudioClip c = bank.Get(id);
            return c != null ? c.length : 0f;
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

            for (int i = 0; i < VoiceCount; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.ignoreListenerPause = true;
                voices[i].Source = src;
                voices[i].Id = SfxId.UiTap;
            }

            for (int i = 0; i < lastPlay.Length; i++) lastPlay[i] = -10f;

            // Graine du jitter de hauteur : fixe pour rester reproductible d'un lancement à l'autre.
            rng = 0x2545F491u;

            enabled = false; // Update ne tourne que pendant le chargement
            if (!Muted) StartLoading();
        }

        private void OnApplicationQuit()
        {
            quitting = true;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void StartLoading()
        {
            if (loadTask != null || ready) return;
            bank = new SfxBank();
            loadTask = SfxBank.GenerateDataAsync(true);
            enabled = true;
        }

        private void Update()
        {
            // Phase de chargement uniquement : en régime normal le composant est désactivé (zéro coût par frame).
            if (loadTask == null)
            {
                enabled = false;
                return;
            }

            if (loadedData == null)
            {
                if (!loadTask.IsCompleted) return;
                if (loadTask.IsFaulted)
                {
                    Debug.LogError("[ShonenClash] Audio : échec de la génération des effets : " + loadTask.Exception);
                    enabled = false;
                    return;
                }
                loadedData = loadTask.Result;
            }

            // Création des AudioClip sur le thread principal, quelques-uns par frame.
            int end = Mathf.Min(nextClip + ClipsPerFrame, SfxBank.Count);
            for (; nextClip < end; nextClip++)
            {
                bank.Set((SfxId)nextClip, SfxBank.CreateClip((SfxId)nextClip, loadedData.Samples[nextClip]));
            }

            if (nextClip >= SfxBank.Count)
            {
                loadedData.Samples = null; // les clips possèdent maintenant les échantillons
                ready = true;
                enabled = false;
                Debug.Log($"[ShonenClash] Audio prêt : {SfxBank.Count} effets, {loadedData.AudioSeconds:F1} s d'audio, " +
                          $"génération {loadedData.WallMs:F0} ms (CPU cumulé {loadedData.CpuMs:F0} ms)");
            }
        }

        // ------------------------------------------------------------------ lecture

        /// <summary>
        /// Joue un effet. <paramref name="volume"/> : 0–1 relatif ; <paramref name="pitchJitter"/> : variation aléatoire de hauteur (± fraction).
        /// Ignoré en mode silencieux, tant que la banque n'est pas prête, ou si le même id a été joué il y a moins de 40 ms.
        /// </summary>
        public void Play(SfxId id, float volume = 1f, float pitchJitter = 0.05f)
        {
            if (Muted) return;
            if (!ready)
            {
                StartLoading();
                return;
            }

            float volumeTotal = volume * sfxVolume;
            if (volumeTotal <= 0.001f) return;

            int idx = (int)id;
            float now = Time.unscaledTime;
            if (now - lastPlay[idx] < MinRepeatInterval) return;

            AudioClip clip = bank.Get(id);
            if (clip == null) return;

            int priority = PriorityOf(id);
            int slot = FindVoice(priority);
            if (slot < 0) return;

            lastPlay[idx] = now;

            ref Voice v = ref voices[slot];
            AudioSource src = v.Source;
            if (src.isPlaying) src.Stop();
            src.clip = clip;
            src.volume = Mathf.Clamp01(volumeTotal);
            src.pitch = pitchJitter > 0f ? 1f + (NextFloat() * 2f - 1f) * pitchJitter : 1f;
            src.Play();

            v.Id = id;
            v.Priority = priority;
            v.StartTime = now;
            v.BaseVolume = volume;
        }

        /// <summary>Coupe immédiatement toutes les voix.</summary>
        public void StopAll()
        {
            for (int i = 0; i < VoiceCount; i++)
            {
                if (voices[i].Source != null && voices[i].Source.isPlaying) voices[i].Source.Stop();
            }
        }

        /// <summary>Trouve une voix libre, sinon vole la moins prioritaire (la plus ancienne) si elle l'est moins que la demande.</summary>
        private int FindVoice(int priority)
        {
            int victim = -1;
            for (int i = 0; i < VoiceCount; i++)
            {
                if (!voices[i].Source.isPlaying) return i;

                if (victim < 0
                    || voices[i].Priority < voices[victim].Priority
                    || (voices[i].Priority == voices[victim].Priority && voices[i].StartTime < voices[victim].StartTime))
                {
                    victim = i;
                }
            }

            return voices[victim].Priority <= priority ? victim : -1;
        }

        private void ApplyVolumeToVoices()
        {
            for (int i = 0; i < VoiceCount; i++)
            {
                if (voices[i].Source != null && voices[i].Source.isPlaying)
                {
                    voices[i].Source.volume = Mathf.Clamp01(voices[i].BaseVolume * sfxVolume);
                }
            }
        }

        private float NextFloat()
        {
            return SfxSynth.Random01(ref rng);
        }

        /// <summary>
        /// Priorité de voix : 0 interface, 1 coups légers et déplacements, 2 coups marquants et techniques,
        /// 3 événements majeurs (ultime, K.O., début de manche, fanfares).
        /// </summary>
        public static int PriorityOf(SfxId id)
        {
            switch (id)
            {
                case SfxId.UltimateStart:
                case SfxId.UltimateHit:
                case SfxId.Ko:
                case SfxId.RoundStart:
                case SfxId.LevelUp:
                case SfxId.Victory:
                case SfxId.Defeat:
                    return 3;
                case SfxId.HeavyHit:
                case SfxId.PerfectGuard:
                case SfxId.GuardBreak:
                case SfxId.ProjectileFire:
                case SfxId.ProjectileHit:
                case SfxId.EnergyCharge:
                    return 2;
                case SfxId.LightHit1:
                case SfxId.LightHit2:
                case SfxId.LightHit3:
                case SfxId.Blocked:
                case SfxId.Whoosh:
                case SfxId.Dash:
                case SfxId.Substitution:
                    return 1;
                default:
                    return 0;
            }
        }

        private static bool HasAutotestArgument()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-shonen-autotest") return true;
            }
            return false;
        }
    }
}
