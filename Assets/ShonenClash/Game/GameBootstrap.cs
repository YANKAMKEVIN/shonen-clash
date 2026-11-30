using System;
using ShonenClash.Core;
using ShonenClash.Game.Art;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Combat;
using ShonenClash.Game.Flow;
using UnityEngine;

namespace ShonenClash.Game
{
    /// <summary>
    /// Seul composant présent dans la scène Arena : lit <see cref="GameSession"/> (ou les options de lancement), construit
    /// l'arène thématisée, les deux combattants du roster, la caméra, les effets, le HUD, puis lance le set.
    /// Tout est fait par code pour rester pilotable sans l'éditeur.
    ///
    /// Sans configuration (<c>GameSession.IsConfigured</c> faux) : combat rapide kevin contre sora, IA Normal,
    /// modifiable par <c>-shonen-ai</c>, <c>-shonen-p1</c>, <c>-shonen-p2</c>, <c>-shonen-arena</c>.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        /// <summary>
        /// Fabrique d'IA (perso, niveau, graine). Défaut : <see cref="SimpleAi"/>. L'IA par archétype (Core/Ai) se branche ici
        /// à la fusion, sans toucher au bootstrap.
        /// </summary>
        public static Func<CharacterData, AiLevel, int, IIntentSource> AiFactory = (data, level, seed) => new ShonenClash.Core.Ai.ArchetypeAi(data, level, seed);

        /// <summary>
        /// Appelé une fois le match construit, avant le premier tick (histoire : indices et règles ; réseau : sources
        /// d'intentions, <c>SimulationEnabled</c>, <c>LocalSlot</c>). Champ statique : se désabonner en quittant le mode.
        /// </summary>
        public static Action<MatchManager> OnMatchCreated;

        [Tooltip("Matériau URP Lit de référence, garanti présent dans le build ; les couleurs en sont dérivées.")]
        public Material BaseMaterial;
        public float RoundSeconds = 90f;
        public float ArenaHalfSize = 12f;

        public MatchManager Match { get; private set; }
        public ArenaRoot Arena { get; private set; }

        static readonly Vector3 SpawnA = new Vector3(0f, 0f, -3f);
        static readonly Vector3 SpawnB = new Vector3(0f, 0f, 3f);

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Time.fixedDeltaTime = MatchModel.FixedStep;
            Time.timeScale = 1f;
            ToonMaterials.DefaultFallbackLit = BaseMaterial;

            if (PreviewRunner.TryGetOutputDir(out string previewDir))
            {
                PreviewRunner.Run(gameObject, previewDir, BaseMaterial, ArenaHalfSize);
                Debug.Log("[ShonenClash] Mode aperçu : " + previewDir);
                LoadingOverlay.Hide();
                return;
            }

            // Mode endurance (soak) : prioritaire sur l'autotest simple et sur la configuration du menu.
            SoakSession soak = SoakSession.Current;
            string autotestDir = null;
            bool autotest = soak == null && AutotestRunner.TryGetOutputDir(out autotestDir);
            AudioDirector.Warmup();

            // --- Configuration ------------------------------------------------------
            Visual.CharacterVisualFactory.ParseModelOverrides(Arg("-shonen-model"));
            if (soak != null) Visual.CharacterVisualFactory.ParseModelOverrides(soak.ModelOverrides);
            bool configured = GameSession.IsConfigured && soak == null;
            string p1Id = configured ? GameSession.P1CharacterId : Arg("-shonen-p1") ?? Roster.Kevin;
            string p2Id = configured ? GameSession.P2CharacterId : Arg("-shonen-p2") ?? Roster.Sora;
            string arenaId = configured ? GameSession.ArenaId : Arg("-shonen-arena") ?? ArenaTheme.NoyauId;
            AiLevel level = configured ? GameSession.AiLevel : ReadAiLevel();
            if (soak != null)
            {
                p1Id = SoakSession.P1For(soak.Index).Id;
                p2Id = SoakSession.P2For(soak.Index).Id;
                arenaId = SoakSession.ArenaFor(soak.Index);
                level = soak.Level;
            }
            CharacterData d1 = ResolveCharacter(p1Id, Roster.Kevin);
            CharacterData d2 = ResolveCharacter(p2Id, Roster.Sora);
            string name1 = configured ? GameSession.P1DisplayName : null;
            string name2 = configured ? GameSession.P2DisplayName : null;

            // --- Arène ------------------------------------------------------------------
            Arena = ArenaBuilder.Build(ArenaTheme.ForId(arenaId), ArenaHalfSize, BaseMaterial);
            MusicDirector.Play((GameSession.Mode == GameMode.Story && GameSession.StoryChapterId == "final") || arenaId == "noyau_final" ? MusicThemes.Final : arenaId, 1f);

            // --- Combattants --------------------------------------------------------------
            FighterModel m1 = d1.CreateFighter(FighterController.ToPlanar(SpawnA));
            FighterModel m2 = d2.CreateFighter(FighterController.ToPlanar(SpawnB));
            if (configured)
            {
                FighterSetup.EquipTechniques(m1, d1, GameSession.HeroEquippedTechniqueIds);
                FighterSetup.ApplyHpFactor(m2, GameSession.OpponentHpFactor);
                FighterSetup.ApplyDamageFactor(m2, GameSession.OpponentDamageFactor);
            }

            var p1 = FighterController.Create("P1", 0, d1, m1, name1, SpawnA, BaseMaterial);
            var p2 = FighterController.Create("P2", 1, d2, m2, name2, SpawnB, BaseMaterial);
            if (soak != null)
            {
                p1.Source = CreateAi(d1, level, 1000 + soak.Index * 2);
                p2.Source = CreateAi(d2, level, 1001 + soak.Index * 2);
            }
            else if (autotest)
            {
                p1.Source = CreateAi(d1, AiLevel.Hard, 11);
                p2.Source = CreateAi(d2, level, 23);
            }
            else
            {
                p1.Source = p1.gameObject.AddComponent<PlayerIntentSource>();
                p2.Source = CreateAi(d2, level, Environment.TickCount);
            }

            // --- Caméra et effets -----------------------------------------------------------
            ArenaCamera cam = ArenaCamera.Create(p1.transform, p2.transform);
            if (Arena != null && cam.Camera != null) Arena.ApplyToCamera(cam.Camera);
            HitVfx.Create(BaseMaterial, cam.Camera);

            // --- Set (manches) -----------------------------------------------------------------
            SetRules rules = soak != null ? SoakSession.Rules : BuildRules(configured);
            var set = new SetModel(m1, m2, rules);
            set.Match.ArenaHalfSize = ArenaHalfSize;

            Match = gameObject.AddComponent<MatchManager>();
            Match.Begin(p1, p2, set, cam, BaseMaterial);
            AttachAi(p1.Source, set.Match, 0);
            AttachAi(p2.Source, set.Match, 1);
            Match.EventRaised += e =>
            {
                // Nouvelle manche : l'IA par archétype repart de zéro (le SetModel ne le fait pas).
                if (e.Type != MatchEventType.RoundStarted) return;
                (p1.Source as ShonenClash.Core.Ai.ArchetypeAi)?.Reset();
                (p2.Source as ShonenClash.Core.Ai.ArchetypeAi)?.Reset();
            };

            var perf = gameObject.AddComponent<PerfLogger>();
            HudController.Create(Match, perf, showTouchControls: true);

            if (soak != null) SoakRunner.Begin(gameObject, soak, Match);
            else if (autotest)
            {
                var runner = gameObject.AddComponent<AutotestRunner>();
                runner.OutputDir = autotestDir;
                runner.Begin(Match);
            }

            Debug.Log($"[ShonenClash] Combat prêt : {d1.Id} contre {d2.Id}, arène {arenaId}, IA {level}, " +
                      $"{rules.RoundsToWin} manche(s) gagnante(s) de {rules.RoundSeconds:0} s, mode {(configured ? GameSession.Mode.ToString() : "rapide")}, " +
                      $"autotest {autotest}, soak {(soak != null ? (soak.Index + 1) + "/" + soak.Fights : "non")}, écran {Screen.width}x{Screen.height}");

            // Le soak reste un combat IA contre IA brut : pas de crochet histoire / réseau resté abonné.
            LoadingOverlay.Hide();   // l'arène est prête : fondu de sortie de l'écran de chargement
            if (soak != null) return;
            try { OnMatchCreated?.Invoke(Match); }
            catch (Exception e) { Debug.LogException(e); }
        }

        SetRules BuildRules(bool configured)
        {
            if (!configured) return new SetRules { RoundSeconds = RoundSeconds };
            SetRules r = GameSession.Mode == GameMode.Story ? SetRules.Story : SetRules.Versus;
            r.RoundsToWin = Mathf.Max(1, GameSession.RoundsToWin);
            if (GameSession.RoundSeconds > 1f) r.RoundSeconds = GameSession.RoundSeconds;
            return r;
        }

        /// <summary>Donne à l'IA par archétype l'accès au match (projectiles, fiche adverse).</summary>
        static void AttachAi(IIntentSource source, MatchModel match, int slot)
        {
            if (source is ShonenClash.Core.Ai.IMatchAware aware) aware.Attach(match, slot);
        }

        static IIntentSource CreateAi(CharacterData data, AiLevel level, int seed)
        {
            IIntentSource ai = null;
            try { ai = AiFactory != null ? AiFactory(data, level, seed) : null; }
            catch (Exception e) { Debug.LogException(e); }
            return ai ?? new SimpleAi(level, seed);
        }

        static CharacterData ResolveCharacter(string id, string fallbackId)
        {
            if (Roster.TryGet(id, out CharacterData data)) return data;
            Debug.LogWarning($"[ShonenClash] Personnage inconnu « {id} », remplacé par {fallbackId}.");
            return Roster.Get(fallbackId);
        }

        static AiLevel ReadAiLevel()
        {
            string v = Arg("-shonen-ai");
            return v != null && Enum.TryParse(v, true, out AiLevel l) ? l : AiLevel.Normal;
        }

        /// <summary>Valeur d'une option de lancement « -nom valeur », null si absente.</summary>
        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name && !args[i + 1].StartsWith("-")) return args[i + 1];
            return null;
        }
    }
}
