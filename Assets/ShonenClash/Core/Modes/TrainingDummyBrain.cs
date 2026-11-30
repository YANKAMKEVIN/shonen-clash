using System;
using ShonenClash.Core.Story;

namespace ShonenClash.Core.Modes
{
    /// <summary>Comportement du mannequin d'entraînement (ordre = ordre des boutons du panneau).</summary>
    public enum DummyBehavior
    {
        /// <summary>Ne fait rien.</summary>
        Idle,
        /// <summary>Garde tenue en permanence.</summary>
        Guard,
        /// <summary>Garde tenue, réappuyée juste avant chaque impact au corps à corps : garde parfaite.</summary>
        PerfectGuard,
        /// <summary>S'approche et attaque toutes les N secondes (<see cref="TrainingDummyIntent"/>).</summary>
        AttackEvery,
        /// <summary>IA par archétype (branchée côté Unity à la place du mannequin).</summary>
        AiEasy,
        AiNormal,
        AiHard,
        /// <summary>Le joueur pilote le mannequin (jusqu'à <see cref="TrainingDummyBrain.MaxRecordSeconds"/>) ; ses intentions sont enregistrées.</summary>
        Record,
        /// <summary>Le mannequin rejoue la séquence enregistrée (en boucle par défaut), pour travailler une parade.</summary>
        Playback,
    }

    /// <summary>
    /// Pilote du mannequin du mode Entraînement pour les comportements simples (immobile, garde, garde parfaite, attaque
    /// périodique). Les comportements IA sont signalés par <see cref="IsAi"/> : le pont Unity remplace alors la source
    /// d'intentions du mannequin par une <c>ArchetypeAi</c>.
    /// </summary>
    public sealed class TrainingDummyBrain : IIntentSource
    {
        public const float DefaultInterval = 2f;
        /// <summary>Durée maximale d'un enregistrement du mannequin.</summary>
        public const float MaxRecordSeconds = 10f;
        /// <summary>Pause neutre entre deux lectures en boucle.</summary>
        public const float PlaybackGapSeconds = 1f;
        /// <summary>Garde parfaite : relâche puis réappuie quand l'impact estimé est à moins de ce délai (fenêtre 0,12 s).</summary>
        public const float PressLead = 0.09f;
        const float DefaultLightStartup = 0.12f;
        const float DefaultHeavyStartup = 0.32f;
        const float DefaultTechniqueStartup = 0.3f;

        DummyBehavior _behavior;
        readonly System.Collections.Generic.List<FighterIntent> _recording = new System.Collections.Generic.List<FighterIntent>();
        FighterIntent _pilot;
        int _playIndex;
        float _gapLeft;
        float _recordedSeconds;
        TrainingDummyIntent _attacker;
        float _interval = DefaultInterval;
        float _lightStartup = DefaultLightStartup, _heavyStartup = DefaultHeavyStartup;

        // Garde parfaite : suivi de la menace en cours.
        bool _pressNext;
        bool _handled;
        FighterState _threatState;
        float _threatTime = float.MaxValue;

        public TrainingDummyBrain(DummyBehavior behavior = DummyBehavior.Idle, float attackInterval = DefaultInterval)
        {
            _interval = Math.Max(0.3f, attackInterval);
            Behavior = behavior;
        }

        public DummyBehavior Behavior
        {
            get => _behavior;
            set
            {
                _behavior = value;
                _pressNext = false;
                _handled = false;
                _threatTime = float.MaxValue;
                _attacker = value == DummyBehavior.AttackEvery ? new TrainingDummyIntent(_interval) { Attacking = true } : null;
                _pilot = default;
                _playIndex = 0;
                _gapLeft = 0f;
                if (value == DummyBehavior.Record)
                {
                    _recording.Clear();
                    _recordedSeconds = 0f;
                }
            }
        }

        /// <summary>Lecture en boucle (vrai par défaut) ; sinon le mannequin s'arrête à la fin de la séquence.</summary>
        public bool Loop { get; set; } = true;
        /// <summary>Ticks enregistrés.</summary>
        public int RecordedTicks => _recording.Count;
        public bool HasRecording => _recording.Count > 0;
        /// <summary>Secondes enregistrées (pour la jauge « 3,2 / 10 s »).</summary>
        public float RecordedSeconds => _recordedSeconds;
        /// <summary>L'enregistrement a atteint <see cref="MaxRecordSeconds"/> : le pont peut passer en lecture.</summary>
        public bool RecordingFull => _recordedSeconds >= MaxRecordSeconds - 1e-4f;
        /// <summary>Lecture : position dans la séquence (0 à <see cref="RecordedTicks"/>).</summary>
        public int PlaybackIndex => _playIndex;

        /// <summary>Mode Enregistrement : intention du joueur qui pilote le mannequin pour le prochain tick.</summary>
        public void FeedPilotIntent(in FighterIntent intent) => _pilot = intent;

        /// <summary>Intervalle des attaques (s) du mode <see cref="DummyBehavior.AttackEvery"/>.</summary>
        public float AttackInterval
        {
            get => _interval;
            set
            {
                _interval = Math.Max(0.3f, value);
                if (_attacker != null) _attacker.AttackInterval = _interval;
            }
        }

        public bool IsAi => IsAiBehavior(_behavior);

        public static bool IsAiBehavior(DummyBehavior b) => b == DummyBehavior.AiEasy || b == DummyBehavior.AiNormal || b == DummyBehavior.AiHard;

        /// <summary>Niveau d'IA d'un comportement IA (Normal pour les autres).</summary>
        public static AiLevel AiLevelOf(DummyBehavior b) =>
            b == DummyBehavior.AiEasy ? AiLevel.Easy : b == DummyBehavior.AiHard ? AiLevel.Hard : AiLevel.Normal;

        /// <summary>Fiche de l'attaquant (le joueur) : sert à estimer le moment des impacts pour la garde parfaite.</summary>
        public void SetOpponentStats(FighterStats stats)
        {
            if (stats == null) return;
            float light = float.MaxValue;
            if (stats.LightChain != null)
                foreach (AttackStep s in stats.LightChain) if (s.Startup > 0f && s.Startup < light) light = s.Startup;
            _lightStartup = light < float.MaxValue ? light : DefaultLightStartup;
            _heavyStartup = stats.HeavyAttack.Startup > 0f ? stats.HeavyAttack.Startup : DefaultHeavyStartup;
        }

        public FighterIntent Sample(in FighterView self, in FighterView opponent, float dt)
        {
            switch (_behavior)
            {
                case DummyBehavior.Guard:
                    return new FighterIntent { GuardHeld = true };
                case DummyBehavior.PerfectGuard:
                    return SamplePerfectGuard(self, opponent);
                case DummyBehavior.AttackEvery:
                    return _attacker != null ? _attacker.Sample(self, opponent, dt) : default;
                case DummyBehavior.Record:
                    return SampleRecord(dt);
                case DummyBehavior.Playback:
                    return SamplePlayback(dt);
                default:
                    return default;
            }
        }

        FighterIntent SampleRecord(float dt)
        {
            if (RecordingFull) return default;
            FighterIntent i = _pilot;
            _pilot = default; // un appui ne compte qu'une fois si le pont n'en fournit pas de nouveau
            _recording.Add(i);
            _recordedSeconds += dt;
            return i;
        }

        FighterIntent SamplePlayback(float dt)
        {
            if (_recording.Count == 0) return default;
            if (_gapLeft > 0f)
            {
                _gapLeft -= dt;
                return default;
            }
            if (_playIndex >= _recording.Count)
            {
                if (!Loop) return default;
                _playIndex = 0;
                _gapLeft = PlaybackGapSeconds - dt;
                return default;
            }
            return _recording[_playIndex++];
        }

        FighterIntent SamplePerfectGuard(in FighterView self, in FighterView opponent)
        {
            var intent = new FighterIntent { GuardHeld = true };
            if (_pressNext)
            {
                // Front montant : ouvre la fenêtre de garde parfaite.
                _pressNext = false;
                return intent;
            }
            if (!opponent.IsWindingUp)
            {
                _handled = false;
                _threatTime = float.MaxValue;
                return intent;
            }

            // Nouvelle menace : changement d'état ou temps dans l'état revenu en arrière (coup suivant de la chaîne).
            if (opponent.State != _threatState || opponent.StateTime < _threatTime - 1e-4f) _handled = false;
            _threatState = opponent.State;
            _threatTime = opponent.StateTime;
            if (_handled) return intent;

            float startup;
            bool melee = true;
            switch (opponent.State)
            {
                case FighterState.Attack: startup = _lightStartup; break;
                case FighterState.HeavyAttack: startup = _heavyStartup; break;
                default:
                {
                    TechniqueDef def = Roster.FindTechnique(opponent.ActiveTechniqueId);
                    startup = def != null ? def.Startup : DefaultTechniqueStartup;
                    melee = false;
                    break;
                }
            }
            if (melee)
            {
                float reach = opponent.AttackReach + self.Radius + opponent.Radius + 2f;
                if (Planar.Distance(self.Position, opponent.Position) > reach) return intent;
            }

            float timeToImpact = startup - opponent.StateTime;
            if (timeToImpact > PressLead) return intent;
            // Relâche ce tick, réappuie au suivant.
            _handled = true;
            _pressNext = true;
            intent.GuardHeld = false;
            return intent;
        }
    }
}
