using System;

namespace ShonenClash.Core
{
    /// <summary>
    /// Simulation pure d'un combattant : machine à états, timers, vie, endurance.
    /// Pas de UnityEngine : le contrôleur Unity applique <see cref="Velocity"/> et renvoie la position réelle.
    /// </summary>
    public sealed class FighterModel
    {
        public FighterStats Stats { get; }
        public string Name { get; }

        public Planar Position { get; private set; }
        /// <summary>Direction du lock (vers la cible), unitaire.</summary>
        public Planar Facing { get; private set; } = new Planar(0f, 1f);
        public FighterState State { get; private set; } = FighterState.Neutral;
        public AttackPhase Phase { get; private set; } = AttackPhase.None;
        public int ComboIndex { get; private set; } = -1;
        public float Hp { get; private set; }
        public float Stamina { get; private set; }
        /// <summary>Vitesse planaire voulue pour ce tick (m/s), hors gravité.</summary>
        public Planar Velocity { get; private set; }
        /// <summary>Vrai uniquement pendant le tick où la fenêtre active d'un coup s'ouvre.</summary>
        public bool HitWindowOpened { get; private set; }
        /// <summary>Temps passé dans l'état courant.</summary>
        public float StateTime { get; private set; }

        public int HitsLanded { get; private set; }
        public int HitsBlocked { get; private set; }
        public int HitsTaken { get; private set; }
        public float DamageDealt { get; private set; }

        float _dashCooldownLeft;
        Planar _dashDir;
        float _bufferedAttack = -1f;
        float _bufferedDash = -1f;
        bool _nextAttackQueued;
        Planar _knockback;

        public FighterModel(FighterStats stats, string name, Planar position)
        {
            Stats = stats ?? throw new ArgumentNullException(nameof(stats));
            Name = name;
            Position = position;
            Hp = stats.MaxHp;
            Stamina = stats.StaminaMax;
        }

        public bool IsAlive => State != FighterState.Dead;
        public bool CanDash => Stamina >= Stats.DashStaminaCost && _dashCooldownLeft <= 0f;
        public AttackStep CurrentStep => ComboIndex >= 0 && ComboIndex < Stats.LightChain.Length
            ? Stats.LightChain[ComboIndex]
            : default;

        public FighterView View => new FighterView(Position, Facing, State, Phase, Hp, Stats.MaxHp,
            Stamina, Stats.StaminaMax, Stats.Radius, Stats.AttackReach);

        /// <summary>Le propriétaire (contrôleur Unity) renvoie la position réellement atteinte après collisions.</summary>
        public void SetPosition(Planar position) => Position = position;

        /// <summary>Intégration simple pour les simulations sans moteur physique (tests, autotest).</summary>
        public void Integrate(float dt) => Position += Velocity * dt;

        public void Tick(in FighterIntent intent, Planar toTargetDir, float dt)
        {
            HitWindowOpened = false;
            Velocity = Planar.Zero;
            if (toTargetDir.Magnitude > 1e-4f) Facing = toTargetDir.Normalized;

            if (State != FighterState.Dash)
                Stamina = Math.Min(Stats.StaminaMax, Stamina + Stats.StaminaRegenPerSecond * dt);
            _dashCooldownLeft -= dt;

            if (intent.AttackPressed) _bufferedAttack = Stats.InputBufferSeconds; else _bufferedAttack -= dt;
            if (intent.DashPressed) _bufferedDash = Stats.InputBufferSeconds; else _bufferedDash -= dt;

            // Recul imposé par un coup reçu : s'amortit, s'applique dans tous les états.
            float decay = Math.Max(0f, 1f - Stats.KnockbackDecay * dt);
            _knockback = _knockback * decay;
            if (_knockback.Magnitude < 0.05f) _knockback = Planar.Zero;
            Velocity += _knockback;

            Planar move = Facing * intent.MoveY + Facing.Right * intent.MoveX;
            if (move.Magnitude > 1f) move = move.Normalized;

            StateTime += dt;
            switch (State)
            {
                case FighterState.Dead:
                    break;

                case FighterState.Hitstun:
                    if (StateTime >= Stats.HitstunDuration) Enter(FighterState.Neutral);
                    break;

                case FighterState.Dash:
                    Velocity += _dashDir * Stats.DashSpeed;
                    if (_bufferedAttack > 0f && StateTime >= Stats.DashDuration * 0.5f)
                    {
                        _dashCooldownLeft = Stats.DashCooldown;
                        StartAttack(0);
                    }
                    else if (StateTime >= Stats.DashDuration)
                    {
                        _dashCooldownLeft = Stats.DashCooldown;
                        Enter(FighterState.Neutral);
                    }
                    break;

                case FighterState.Attack:
                    TickAttack(move);
                    break;

                case FighterState.Guard:
                    if (_bufferedDash > 0f && CanDash) StartDash(move);
                    else if (_bufferedAttack > 0f) StartAttack(0);
                    else if (!intent.GuardHeld) Enter(FighterState.Neutral);
                    else Velocity += move * (Stats.MoveSpeed * Stats.GuardMoveFactor);
                    break;

                case FighterState.Neutral:
                    if (_bufferedDash > 0f && CanDash) StartDash(move);
                    else if (_bufferedAttack > 0f) StartAttack(0);
                    else if (intent.GuardHeld) Enter(FighterState.Guard);
                    else Velocity += move * Stats.MoveSpeed;
                    break;
            }
        }

        void TickAttack(Planar move)
        {
            AttackStep step = CurrentStep;
            AttackPhase previous = Phase;
            float t = StateTime;
            if (t < step.Startup) Phase = AttackPhase.Startup;
            else if (t < step.Startup + step.Active) Phase = AttackPhase.Active;
            else Phase = AttackPhase.Recovery;

            if (previous == AttackPhase.Startup && Phase == AttackPhase.Active) HitWindowOpened = true;

            if (Phase != AttackPhase.Recovery) Velocity += Facing * step.Lunge;

            bool canChain = ComboIndex + 1 < Stats.LightChain.Length;
            if (_bufferedAttack > 0f && canChain && Phase != AttackPhase.Startup)
            {
                _nextAttackQueued = true;
                _bufferedAttack = -1f;
            }

            if (Phase == AttackPhase.Recovery && previous == AttackPhase.Active && _nextAttackQueued)
            {
                StartAttack(ComboIndex + 1);
                return;
            }

            if (t >= step.Total)
            {
                if (_nextAttackQueued && canChain) StartAttack(ComboIndex + 1);
                else Enter(FighterState.Neutral);
            }
        }

        void StartDash(Planar move)
        {
            Stamina -= Stats.DashStaminaCost;
            _dashDir = move.Magnitude > 0.2f ? move.Normalized : Facing;
            _bufferedDash = -1f;
            Enter(FighterState.Dash);
            // Le dash part dès le tick de l'appui, pas au suivant.
            Velocity += _dashDir * Stats.DashSpeed;
        }

        void StartAttack(int index)
        {
            ComboIndex = index;
            _nextAttackQueued = false;
            _bufferedAttack = -1f;
            Enter(FighterState.Attack);
            Phase = AttackPhase.Startup;
            Velocity += Facing * CurrentStep.Lunge;
        }

        void Enter(FighterState state)
        {
            State = state;
            StateTime = 0f;
            if (state != FighterState.Attack)
            {
                Phase = AttackPhase.None;
                ComboIndex = -1;
                _nextAttackQueued = false;
            }
        }

        /// <summary>Applique un coup reçu. <paramref name="fromAttackerDir"/> : direction unitaire attaquant → défenseur.</summary>
        public HitOutcome ReceiveHit(float damage, Planar fromAttackerDir, float knockbackSpeed)
        {
            if (!IsAlive) return HitOutcome.Miss;

            bool facingAttacker = Planar.Dot(Facing, -fromAttackerDir) > 0f;
            if (State == FighterState.Guard && facingAttacker)
            {
                Hp = Math.Max(0f, Hp - damage * Stats.GuardDamageFactor);
                _knockback = fromAttackerDir * Stats.GuardPushback;
                HitsBlocked++;
                if (Hp <= 0f) { Enter(FighterState.Dead); return HitOutcome.Killed; }
                return HitOutcome.Blocked;
            }

            Hp = Math.Max(0f, Hp - damage);
            _knockback = fromAttackerDir * knockbackSpeed;
            HitsTaken++;
            if (Hp <= 0f) { Enter(FighterState.Dead); return HitOutcome.Killed; }
            Enter(FighterState.Hitstun);
            return HitOutcome.Hit;
        }

        public void RegisterLanded(HitOutcome outcome, float damage)
        {
            if (outcome == HitOutcome.Miss) return;
            HitsLanded++;
            DamageDealt += outcome == HitOutcome.Blocked ? damage * Stats.GuardDamageFactor : damage;
        }
    }
}
