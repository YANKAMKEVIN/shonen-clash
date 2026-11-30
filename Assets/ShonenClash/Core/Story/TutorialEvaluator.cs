using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Évalue un tutoriel étape par étape, en C# pur. À appeler une fois par tick de simulation, juste après
    /// <c>SetModel.Tick</c> / <c>MatchModel.Tick</c>, avec la liste des événements du tick et la vue du héros.
    /// Conditions :
    /// <list type="bullet">
    /// <item><c>MoveFor(s)</c> : temps cumulé où le héros se déplace (vitesse mesurée ≥ <see cref="MoveSpeedThreshold"/>, au sol, hors coup).</item>
    /// <item><c>GuardHits(n)</c> : coups bloqués par le héros (<c>Blocked</c>, <c>PerfectGuard</c>, <c>GuardBroken</c> visant le héros).</item>
    /// <item><c>LandCombo(n)</c> : un combo du héros atteint n touches (meilleur combo de l'étape).</item>
    /// <item><c>UseTechnique(id)</c> : <c>TechniqueStarted</c> du héros avec cet id (id vide = n'importe laquelle).</item>
    /// <item><c>DashTimes(n)</c> : entrées du héros dans l'état <c>Dash</c>.</item>
    /// <item><c>PerfectGuard(n)</c> : gardes parfaites du héros.</item>
    /// <item><c>SubstituteTimes(n)</c> : substitutions du héros (<c>MatchEventType.Substitution</c>, l'énergie doit suffire).</item>
    /// <item><c>PerfectDodge(n)</c> : esquives parfaites du héros (dash latéral au bon timing, <c>MatchEventType.PerfectDodge</c>).</item>
    /// </list>
    /// Après chaque étape réussie, l'éloge (<see cref="TutorialStep.Praise"/>) reste affiché <see cref="PraiseSeconds"/>
    /// (rien n'est compté pendant ce temps), puis l'étape suivante commence. <see cref="Completed"/> passe à vrai à la fin
    /// de l'éloge de la dernière étape.
    /// </summary>
    public sealed class TutorialEvaluator
    {
        /// <summary>Vitesse au-dessus de laquelle le héros « se déplace » (m/s).</summary>
        public const float MoveSpeedThreshold = 0.6f;
        public const float DefaultPraiseSeconds = 1.6f;

        readonly IReadOnlyList<TutorialStep> _steps;
        readonly int _hero;
        bool _hasPrevious;
        Planar _previousPosition;
        FighterState _previousState;

        public TutorialEvaluator(TutorialNode node, int heroIndex = 0, float praiseSeconds = DefaultPraiseSeconds)
            : this(node?.Steps, heroIndex, praiseSeconds)
        {
        }

        public TutorialEvaluator(IReadOnlyList<TutorialStep> steps, int heroIndex = 0, float praiseSeconds = DefaultPraiseSeconds)
        {
            _steps = steps ?? Array.Empty<TutorialStep>();
            _hero = heroIndex;
            PraiseSeconds = Math.Max(0f, praiseSeconds);
            Completed = _steps.Count == 0;
        }

        /// <summary>Durée d'affichage de l'éloge entre deux étapes (0 = enchaînement immédiat).</summary>
        public float PraiseSeconds { get; }

        public int StepCount => _steps.Count;
        /// <summary>Index de l'étape en cours (ou de celle dont l'éloge s'affiche) ; vaut <see cref="StepCount"/> une fois terminé.</summary>
        public int StepIndex { get; private set; }
        /// <summary>Étape en cours (ou dont l'éloge s'affiche), null une fois le tutoriel terminé.</summary>
        public TutorialStep CurrentStep => StepIndex < _steps.Count ? _steps[StepIndex] : null;
        public bool Completed { get; private set; }

        /// <summary>Vrai pendant l'affichage de l'éloge d'une étape réussie.</summary>
        public bool IsPraising => PraiseTimeLeft > 0f;
        public float PraiseTimeLeft { get; private set; }
        /// <summary>Éloge à afficher (non vide pendant <see cref="IsPraising"/>).</summary>
        public string PraiseText => IsPraising && CurrentStep != null ? CurrentStep.Praise : "";

        /// <summary>Vrai pendant le seul tick où une étape vient d'être réussie (pour un son, une vibration).</summary>
        public bool StepJustCompleted { get; private set; }
        /// <summary>Vrai pendant le seul tick où une nouvelle étape commence (l'étape 0 compte au premier tick).</summary>
        public bool StepJustStarted { get; private set; }

        /// <summary>Progression brute de l'étape : secondes (MoveFor) ou répétitions.</summary>
        public float Progress { get; private set; }
        /// <summary>Objectif de l'étape (secondes ou répétitions), 0 une fois terminé.</summary>
        public float Target => CurrentStep != null ? CurrentStep.Condition.Amount : 0f;
        public float ProgressRatio => Target <= 0f ? 1f : Math.Min(1f, Progress / Target);

        /// <summary>Progression lisible : « 2/3 », « 1,5/3 s », « 0/1 ».</summary>
        public string ProgressLabel => FormatProgress(CurrentStep?.Condition, Progress);

        /// <summary>Le mannequin doit-il attaquer pendant l'étape en cours ? (faux pendant l'éloge et une fois terminé)</summary>
        public bool DummyShouldAttack => !Completed && !IsPraising && CurrentStep != null && CurrentStep.DummyAttacks;

        /// <summary>
        /// Le mannequin doit-il armer des coups lourds (plus lisibles) ? Vrai pour les étapes de garde parfaite.
        /// </summary>
        public bool DummyShouldUseHeavy => DummyShouldAttack && (CurrentStep.Condition.Kind == TutorialConditionKind.PerfectGuard
                                                                 || CurrentStep.Condition.Kind == TutorialConditionKind.PerfectDodge);

        bool _started;

        /// <summary>Avance d'un tick. <paramref name="events"/> peut être null (aucun événement).</summary>
        public void Tick(IReadOnlyList<MatchEvent> events, in FighterView hero, float dt)
        {
            StepJustCompleted = false;
            StepJustStarted = false;
            if (!_started)
            {
                _started = true;
                StepJustStarted = !Completed;
            }

            float speed = 0f;
            bool enteredDash = false;
            if (_hasPrevious && dt > 0f)
            {
                speed = Planar.Distance(_previousPosition, hero.Position) / dt;
                enteredDash = hero.State == FighterState.Dash && _previousState != FighterState.Dash;
            }
            _hasPrevious = true;
            _previousPosition = hero.Position;
            _previousState = hero.State;

            if (Completed) return;

            if (IsPraising)
            {
                PraiseTimeLeft -= dt;
                if (PraiseTimeLeft <= 0f) NextStep();
                return;
            }

            TutorialCondition condition = CurrentStep.Condition;
            switch (condition.Kind)
            {
                case TutorialConditionKind.MoveFor:
                    if (speed >= MoveSpeedThreshold && IsMovingState(hero.State)) Progress += dt;
                    break;
                case TutorialConditionKind.DashTimes:
                    if (enteredDash) Progress += 1f;
                    break;
                case TutorialConditionKind.LandCombo:
                    if (hero.ComboCount > Progress) Progress = hero.ComboCount;
                    CountEvents(condition, events);
                    break;
                default:
                    CountEvents(condition, events);
                    break;
            }

            if (Progress >= condition.Amount - 1e-4f) CompleteStep();
        }

        void CountEvents(TutorialCondition condition, IReadOnlyList<MatchEvent> events)
        {
            if (events == null) return;
            for (int i = 0; i < events.Count; i++)
            {
                MatchEvent e = events[i];
                switch (condition.Kind)
                {
                    case TutorialConditionKind.GuardHits:
                        if (e.Target == _hero && (e.Type == MatchEventType.Blocked || e.Type == MatchEventType.PerfectGuard
                                                  || e.Type == MatchEventType.GuardBroken))
                            Progress += 1f;
                        break;
                    case TutorialConditionKind.PerfectGuard:
                        if (e.Target == _hero && e.Type == MatchEventType.PerfectGuard) Progress += 1f;
                        break;
                    case TutorialConditionKind.SubstituteTimes:
                        if (e.Fighter == _hero && e.Type == MatchEventType.Substitution) Progress += 1f;
                        break;
                    case TutorialConditionKind.PerfectDodge:
                        if (e.Target == _hero && e.Type == MatchEventType.PerfectDodge) Progress += 1f;
                        break;
                    case TutorialConditionKind.UseTechnique:
                        if (e.Fighter == _hero && e.Type == MatchEventType.TechniqueStarted
                            && (string.IsNullOrEmpty(condition.TechniqueId) || e.TechniqueId == condition.TechniqueId))
                            Progress += 1f;
                        break;
                    case TutorialConditionKind.LandCombo:
                        if (e.Fighter == _hero && e.Type == MatchEventType.Hit && e.Hits > Progress) Progress = e.Hits;
                        break;
                }
            }
        }

        static bool IsMovingState(FighterState state) =>
            state == FighterState.Neutral || state == FighterState.Dash || state == FighterState.Guard;

        void CompleteStep()
        {
            Progress = Math.Min(Progress, Target);
            StepJustCompleted = true;
            if (PraiseSeconds > 0f) PraiseTimeLeft = PraiseSeconds;
            else NextStep();
        }

        void NextStep()
        {
            PraiseTimeLeft = 0f;
            Progress = 0f;
            StepIndex++;
            if (StepIndex >= _steps.Count)
            {
                StepIndex = _steps.Count;
                Completed = true;
            }
            else
            {
                StepJustStarted = true;
            }
        }

        /// <summary>Passe l'étape en cours (bouton « Passer » d'une étape bloquante) : elle compte comme réussie.</summary>
        public void SkipStep()
        {
            if (Completed) return;
            if (IsPraising) { NextStep(); return; }
            Progress = Target;
            StepJustCompleted = true;
            NextStep();
        }

        /// <summary>Termine tout le tutoriel d'un coup (bouton « Passer le tutoriel »).</summary>
        public void SkipAll()
        {
            while (!Completed) SkipStep();
        }

        /// <summary>« 2/3 », « 1,5/3 s » ; chaîne vide sans condition.</summary>
        public static string FormatProgress(TutorialCondition condition, float progress)
        {
            if (condition == null) return "";
            if (condition.Kind == TutorialConditionKind.MoveFor)
            {
                float shown = Math.Min(progress, condition.Amount);
                return Decimal1(shown) + "/" + Decimal1(condition.Amount) + " s";
            }
            int done = (int)Math.Min(Math.Floor(progress + 1e-4f), condition.Amount);
            return done + "/" + (int)Math.Round(condition.Amount);
        }

        static string Decimal1(float v)
        {
            // Une décimale, virgule française, sans dépendre de la culture courante.
            int tenths = (int)Math.Floor(v * 10f + 1e-3f);
            int whole = tenths / 10, frac = tenths % 10;
            return frac == 0 ? whole.ToString() : whole + "," + frac;
        }
    }

    /// <summary>
    /// Mannequin d'entraînement : source d'intentions scriptée et déterministe. Passif, il reste immobile ;
    /// en mode attaque, il s'approche à portée puis frappe un coup (léger, ou lourd s'il doit être lisible)
    /// toutes les <see cref="AttackInterval"/> secondes. Le pont d'arène règle <see cref="Attacking"/> et
    /// <see cref="UseHeavy"/> à chaque tick depuis <see cref="TutorialEvaluator.DummyShouldAttack"/> /
    /// <see cref="TutorialEvaluator.DummyShouldUseHeavy"/> (ou <see cref="ConfigureFor"/>).
    /// </summary>
    public sealed class TrainingDummyIntent : IIntentSource
    {
        public const float DefaultAttackInterval = 1.8f;
        /// <summary>Maintien d'ATK pour déclencher le coup lourd (au-dessus de <c>FighterStats.HeavyHoldSeconds</c> = 0,25 s).</summary>
        public const float HeavyHoldSeconds = 0.32f;

        float _cooldown;
        float _holdLeft;

        public TrainingDummyIntent(float attackInterval = DefaultAttackInterval, float firstAttackDelay = 1f)
        {
            AttackInterval = Math.Max(0.3f, attackInterval);
            FirstAttackDelay = Math.Max(0f, firstAttackDelay);
            _cooldown = FirstAttackDelay;
        }

        public float AttackInterval { get; set; }
        /// <summary>Délai avant le premier coup quand le mannequin passe en mode attaque.</summary>
        public float FirstAttackDelay { get; }

        bool _attacking;
        /// <summary>Le mannequin attaque-t-il ? Passer à vrai réarme le délai du premier coup.</summary>
        public bool Attacking
        {
            get => _attacking;
            set
            {
                if (value && !_attacking) _cooldown = FirstAttackDelay;
                if (!value) _holdLeft = 0f;
                _attacking = value;
            }
        }

        /// <summary>Coups lourds (startup long, plus faciles à lire pour une garde parfaite).</summary>
        public bool UseHeavy { get; set; }

        /// <summary>Nombre de coups lancés depuis la création (pour les tests et le débogage).</summary>
        public int AttacksLaunched { get; private set; }

        /// <summary>Règle le mannequin pour une étape de tutoriel (null = passif).</summary>
        public void ConfigureFor(TutorialStep step)
        {
            Attacking = step != null && step.DummyAttacks;
            UseHeavy = step != null && (step.Condition.Kind == TutorialConditionKind.PerfectGuard
                                        || step.Condition.Kind == TutorialConditionKind.PerfectDodge);
        }

        public FighterIntent Sample(in FighterView self, in FighterView opponent, float dt)
        {
            var intent = new FighterIntent();
            if (!_attacking || !self.IsAlive) return intent;

            if (_holdLeft > 0f)
            {
                // Coup lourd en cours d'armement : garder ATK enfoncé.
                _holdLeft -= dt;
                intent.AttackHeld = true;
                return intent;
            }

            float distance = Planar.Distance(self.Position, opponent.Position);
            float reach = self.AttackReach + self.Radius + opponent.Radius;
            if (distance > reach * 0.85f) intent.MoveY = 1f;

            _cooldown -= dt;
            bool free = self.State == FighterState.Neutral;
            if (_cooldown <= 0f && free && distance <= reach)
            {
                intent.AttackPressed = true;
                intent.AttackHeld = UseHeavy;
                if (UseHeavy) _holdLeft = HeavyHoldSeconds;
                _cooldown = AttackInterval;
                AttacksLaunched++;
            }
            return intent;
        }
    }
}
