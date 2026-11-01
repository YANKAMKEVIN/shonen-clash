using System;
using ShonenClash.Core;
using UnityEngine;

namespace ShonenClash.Game
{
    /// <summary>
    /// Seul composant présent dans la scène Arena : construit l'arène, les combattants, la caméra,
    /// le HUD et lance le round. Tout est fait par code pour rester pilotable sans l'éditeur.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Tooltip("Matériau URP Lit de référence, garanti présent dans le build ; les couleurs en sont dérivées.")]
        public Material BaseMaterial;
        public float RoundSeconds = 90f;
        public float ArenaHalfSize = 12f;

        public MatchManager Match { get; private set; }

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Time.fixedDeltaTime = MatchModel.FixedStep;
            Time.timeScale = 1f;

            if (PreviewRunner.TryGetOutputDir(out string previewDir))
            {
                PreviewRunner.Run(gameObject, previewDir, BaseMaterial, ArenaHalfSize);
                Debug.Log("[ShonenClash] Mode aperçu : " + previewDir);
                return;
            }

            bool autotest = AutotestRunner.TryGetOutputDir(out string autotestDir);
            AiLevel level = ReadAiLevel();

            BuildArena();

            var heroDef = CharacterDef.Create("Kevin Hoshino", new Color(0.2f, 0.5f, 1f));
            var foeDef = CharacterDef.Create("Adversaire", new Color(1f, 0.45f, 0.15f));

            var p1 = FighterController.Create("P1", heroDef, new Vector3(0f, 0f, -3f), BaseMaterial);
            var p2 = FighterController.Create("P2", foeDef, new Vector3(0f, 0f, 3f), BaseMaterial);

            if (autotest) p1.Source = new SimpleAi(AiLevel.Hard, 11);
            else p1.Source = p1.gameObject.AddComponent<PlayerIntentSource>();
            p2.Source = new SimpleAi(level, Environment.TickCount);

            ArenaCamera.Create(p1.transform, p2.transform);

            Match = gameObject.AddComponent<MatchManager>();
            Match.Begin(p1, p2, RoundSeconds);

            var perf = gameObject.AddComponent<PerfLogger>();
            HudController.Create(Match, perf, showTouchControls: true);

            if (autotest)
            {
                var runner = gameObject.AddComponent<AutotestRunner>();
                runner.OutputDir = autotestDir;
                runner.Begin(Match);
            }
            Debug.Log($"[ShonenClash] P0 prêt : IA {level}, autotest {autotest}, écran {Screen.width}x{Screen.height}");
        }

        static AiLevel ReadAiLevel()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-shonen-ai" && Enum.TryParse(args[i + 1], true, out AiLevel l)) return l;
            return AiLevel.Normal;
        }

        void BuildArena()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(ArenaHalfSize / 5f * 1.4f, 1f, ArenaHalfSize / 5f * 1.4f);
            ground.GetComponent<Renderer>().sharedMaterial = MaterialFactory.Colored(BaseMaterial, new Color(0.22f, 0.24f, 0.3f));

            // Anneau de combat : dalle centrale plus claire pour lire la distance.
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Ring";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.position = new Vector3(0f, 0.01f, 0f);
            ring.transform.localScale = new Vector3(ArenaHalfSize * 2f, 0.01f, ArenaHalfSize * 2f);
            ring.GetComponent<Renderer>().sharedMaterial = MaterialFactory.Colored(BaseMaterial, new Color(0.42f, 0.4f, 0.36f));

            // Murets de limite.
            float h = ArenaHalfSize;
            MakeWall("Wall_N", new Vector3(0f, 0.5f, h + 0.5f), new Vector3(h * 2f + 2f, 1f, 1f));
            MakeWall("Wall_S", new Vector3(0f, 0.5f, -h - 0.5f), new Vector3(h * 2f + 2f, 1f, 1f));
            MakeWall("Wall_E", new Vector3(h + 0.5f, 0.5f, 0f), new Vector3(1f, 1f, h * 2f + 2f));
            MakeWall("Wall_W", new Vector3(-h - 0.5f, 0.5f, 0f), new Vector3(1f, 1f, h * 2f + 2f));

            var lightGo = new GameObject("Sun");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.color = new Color(1f, 0.96f, 0.9f);
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.5f, 0.6f);
        }

        void MakeWall(string name, Vector3 pos, Vector3 scale)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.position = pos;
            wall.transform.localScale = scale;
            wall.GetComponent<Renderer>().sharedMaterial = MaterialFactory.Colored(BaseMaterial, new Color(0.6f, 0.2f, 0.25f));
        }
    }
}
