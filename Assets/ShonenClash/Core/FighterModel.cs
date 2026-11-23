using System;
using System.Collections.Generic;

namespace ShonenClash.Core
{
    /// <summary>
    /// Simulation pure d'un combattant : machine à états, timers, vie, endurance, énergie, jauges d'ultime et de garde,
    /// combos. Pas de UnityEngine : le contrôleur Unity applique <see cref="Velocity"/> et renvoie la position réelle
    /// (sauf quand <see cref="TeleportedThisTick"/> est vrai : il doit alors placer le corps à <see cref="Position"/>).
    /// </summary>
    public sealed class FighterModel
    {
        public const int TechniqueSlots = 3;
        /// <summary>Emplacement conventionnel de l'ultime dans les événements (<see cref="MatchEvent.Slot"/>).</summary>
        public const int UltimateSlot = 3;
        public const float UltimateBarsMax = 3f;

        public FighterStats Stats { get; }
        public string Name { get; }
        /// <summary>Id du personnage (<see cref="Roster"/>), vide pour un combattant anonyme.</summary>
        public string CharacterId { get; }

        /// <summary>Techniques équipées (3 emplacements, null = vide). Remplaçables à tout moment (mode histoire).</summary>
        public TechniqueDef[] Equipped { get; } = new TechniqueDef[TechniqueSlots];
        /// <summary>Ultime équipé (null = aucun).</summary>
        public TechniqueDef Ultimate { get; set; }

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
        /// <summary>Vrai uniquement pendant le tick où la fenêtre active d'un coup (léger ou lourd) s'ouvre.</summary>
        public bool HitWindowOpened { get; private set; }
        /// <summary>Vrai uniquement pendant le tick où la fenêtre active d'une technique ou d'un ultime s'ouvre.</summary>
        public bool TechniqueWindowOpened { get; private set; }
        /// <summary>Vrai uniquement pendant le tick où la fenêtre active d'une saisie s'ouvre.</summary>
        public bool GrabWindowOpened { get; private set; }
        /// <summary>Vrai pendant le tick où le modèle a déplacé <see cref="Position"/> d'un coup (substitution, téléportation, reset de manche).</summary>
        public bool TeleportedThisTick { get; private set; }
        /// <summary>Temps passé dans l'état courant.</summary>
        public float StateTime { get; private set; }

        public float Energy { get; private set; }
        /// <summary>Jauge d'ultime en barres, de 0 à <see cref="UltimateBarsMax"/>.</summary>
        public float UltimateGauge { get; private set; }
        public int UltimateBars => (int)Math.Floor(UltimateGauge + 1e-4f);
        public float GuardGauge { get; private set; }
        /// <summary>Invulnérabilité temporisée (relevée, substitution). Voir aussi <see cref="IsInvulnerable"/>.</summary>
        public float InvulnerableTime { get; private set; }
        /// <summary>Technique ou ultime en cours (états Technique / Ultimate), sinon null.</summary>
        public TechniqueDef ActiveTechnique { get; private set; }
        /// <summary>Emplacement de la technique en cours (0 à 2), <see cref="UltimateSlot"/> pour l'ultime, -1 sinon.</summary>
        public int ActiveTechniqueSlot { get; private set; } = -1;
        /// <summary>Boss : vrai dès que les PV passent sous <see cref="FighterStats.PhaseTwoHpRatio"/>.</summary>
        public bool PhaseTwoReached { get; private set; }
        /// <summary>Gelé par une cinématique d'ultime (lanceur ou victime).</summary>
        public bool InCinematic { get; private set; }

        // --- Combos (vu de l'attaquant) ---
        /// <summary>Touches du combo en cours infligé par ce combattant (0 = aucun).</summary>
        public int ComboCount { get; private set; }
        public float ComboDamage { get; private set; }
        public ComboRank ComboRank => ComboRanks.Evaluate(ComboCount, ComboDamage);
        public int LastComboHits { get; private set; }
        public float LastComboDamage { get; private set; }
        public ComboRank LastComboRank { get; private set; }
        public int BestComboHits { get; private set; }
        public ComboRank BestComboRank { get; private set; }
        /// <summary>Touches encaissées dans le combo subi en cours (sert à la dégressivité). 0 = libre.</summary>
        public int ComboHitsTaken { get; private set; }
        /// <summary>Dégâts réellement appliqués par le dernier <see cref="ReceiveHit(in HitInfo, Planar)"/>.</summary>
        public float LastHitDamage { get; private set; }
        /// <summary>Rang de la dernière touche reçue dans son combo (1 = première).</summary>
        public int LastHitComboIndex { get; private set; }

        // --- Statistiques cumulées (XP, autotests) ---
        public int HitsLanded { get; private set; }
        public int HitsBlocked { get; private set; }
        public int HitsTaken { get; private set; }
        public float DamageDealt { get; private set; }
        public int PerfectGuards { get; private set; }
        public int PerfectDodges { get; private set; }
        public int GuardBreaksSuffered { get; private set; }
        public int TechniquesUsed { get; private set; }
        public int UltimatesLanded { get; private set; }
        public int Substitutions { get; private set; }
        public int Knockdowns { get; private set; }
        public int GrabsLanded { get; private set; }

        // --- Compétences du héros (posées par HeroSkillEffects.Apply ; neutres pour tout autre combattant) ---
        /// <summary>Multiplicateur de base des dégâts infligés (arbre : <c>degats_plus_N</c>). 1 par défaut.</summary>
        public float DamageMultiplier { get; internal set; } = 1f;
        /// <summary>Forme finale du Noyau acquise (passif + ultime étendu).</summary>
        public bool HasFinalForm { get; internal set; }
        /// <summary>Buff d'aura de ki actif (lancé par la technique <c>ki_aura</c> si la compétence est appliquée).</summary>
        public bool AuraActive => _auraTime > 0f;
        public float AuraTimeLeft => _auraTime;
        /// <summary>Forme libérée active (technique <c>zanpakuto_liberee</c> si la compétence est appliquée).</summary>
        public bool IsReleased => _releaseTime > 0f;
        public float ReleasedTimeLeft => _releaseTime;
        /// <summary>Multiplicateur total des dégâts infligés hors ultime : base × aura × forme libérée.</summary>
        public float OutgoingDamageScale
        {
            get
            {
                float s = DamageMultiplier;
                if (_auraTime > 0f) s *= 1f + HeroSkillEffects.AuraDamageBonus;
                if (_releaseTime > 0f) s *= 1f + HeroSkillEffects.ReleasedDamageBonus;
                return s;
            }
        }
        /// <summary>Multiplicateur de vitesse (déplacement et dash) : forme libérée.</summary>
        public float SpeedScale => _releaseTime > 0f ? 1f + HeroSkillEffects.ReleasedSpeedBonus : 1f;
        internal bool AuraBuffEnabled;
        internal bool BladeReleaseEnabled;
        /// <summary>Valeurs d'origine capturées au premier <c>HeroSkillEffects.Apply</c> (rend Apply idempotent).</summary>
        internal HeroSkillBaseline SkillBaseline;
        float _auraTime;
        float _releaseTime;

        /// <summary>Indice dans le match (0 = A, 1 = B), -1 hors match.</summary>
        internal int Slot = -1;
        /// <summary>Liste d'événements du match ; null hors match (les événements sont alors ignorés).</summary>
        internal List<MatchEvent> EventSink;

        float _dashCooldownLeft;
        Planar _dashDir;
        bool _dashLateral;
        float _bufferedAttack = -1f;
        float _bufferedDash = -1f;
        float _bufferedHeavy = -1f;
        float _bufferedUltimate = -1f;
        float _bufferedSubstitute = -1f;
        float _bufferedGrab = -1f;
        bool _grabConnected;
        readonly float[] _bufferedTechnique = { -1f, -1f, -1f };
        bool _nextAttackQueued;
        Planar _knockback;
        float _attackHoldTime;
        bool _heavyTriggered;
        bool _guardHeldPrev;
        float _guardPressedAgo = 999f;
        float _stunDuration;
        bool _targetKnown;
        float _targetDistance = float.PositiveInfinity;
        Planar _targetPos;
        AttackStep _strike;
        bool _rushArrived;
        float _rushTraveled;

        public FighterModel(FighterStats stats, string name, Planar position, string characterId = "")
        {
            Stats = stats ?? throw new ArgumentNullException(nameof(stats));
            Name = name;
            CharacterId = characterId ?? "";
            Position = position;
            Hp = stats.MaxHp;
            Stamina = stats.StaminaMax;
            Energy = Math.Min(stats.EnergyStart, stats.EnergyMax);
        }

        public bool IsAlive => State != FighterState.Dead;
        public bool IsInvulnerable => InvulnerableTime > 0f || State == FighterState.Knockdown || State == FighterState.Substitute;
        public bool CanDash => Stamina >= Stats.DashStaminaCost && _dashCooldownLeft <= 0f;
        public bool CanUseUltimate => Ultimate != null && UltimateGauge >= UltimateBarsMax - 1e-4f;
        public bool CanSubstitute => Energy >= Stats.SubstituteEnergyCost;
        /// <summary>
        /// Vrai pendant le début d'un dash latéral (<see cref="FighterStats.PerfectDodgeWindow"/>) : un coup reçu est
        /// esquivé. Ne protège pas des ultimes (cinématique garantie, GDD 3.6) ni des coups imblocables.
        /// </summary>
        public bool InPerfectDodgeWindow =>
            State == FighterState.Dash && _dashLateral && StateTime <= Stats.PerfectDodgeWindow + 1e-4f;

        public AttackStep CurrentStep => ComboIndex >= 0 && ComboIndex < Stats.LightChain.Length
            ? Stats.LightChain[ComboIndex]
            : default;

        /// <summary>Coup (léger ou lourd) dont la fenêtre active s'est ouverte ce tick.</summary>
        public AttackStep CurrentStrike => _strike;

        /// <summary>Coût réel en énergie d'une technique pour ce combattant.</summary>
        public float TechniqueCost(TechniqueDef def) => def == null ? 0f : def.EnergyCost * Stats.TechniqueCostFactor;

        /// <summary>
        /// Technique que lancerait l'emplacement maintenant (null si vide). Identique à <see cref="Equipped"/> sauf pour la
        /// lame libérée du héros : hors forme libérée, l'emplacement lance la libération (<see cref="HeroTechniques.BladeRelease"/>).
        /// </summary>
        public TechniqueDef EffectiveTechnique(int slot)
        {
            if (slot < 0 || slot >= TechniqueSlots) return null;
            TechniqueDef def = Equipped[slot];
            if (def != null && BladeReleaseEnabled && _releaseTime <= 0f && def.Id == HeroTechniques.ReleasedBlade)
                return HeroTechniques.BladeRelease;
            return def;
        }

        public bool CanUseTechnique(int slot)
        {
            TechniqueDef def = EffectiveTechnique(slot);
            return def != null && Energy >= TechniqueCost(def) - 1e-4f;
        }

        public int TechniqueReadyMask
        {
            get
            {
                int mask = 0;
                for (int i = 0; i < TechniqueSlots; i++) if (CanUseTechnique(i)) mask |= 1 << i;
                return mask;
            }
        }

        public FighterView View => new FighterView(Position, Facing, State, Phase, Hp, Stats.MaxHp,
            Stamina, Stats.StaminaMax, Stats.Radius, Stats.AttackReach,
            Energy, Stats.EnergyMax, UltimateGauge, CanUseUltimate, GuardGauge, Stats.GuardGaugeMax,
            ComboCount, IsInvulnerable, StateTime, TechniqueReadyMask, ActiveTechnique?.Id, PhaseTwoReached,
            _auraTime > 0f, _auraTime, _releaseTime > 0f, _releaseTime, HasFinalForm);

        /// <summary>Remplace la technique d'un emplacement (0 à 2) ; null vide l'emplacement.</summary>
        public void SetTechnique(int slot, TechniqueDef def)
        {
            if (slot < 0 || slot >= TechniqueSlots) throw new ArgumentOutOfRangeException(nameof(slot));
            Equipped[slot] = def;
        }

        /// <summary>Le propriétaire (contrôleur Unity) renvoie la position réellement atteinte après collisions.</summary>
        public void SetPosition(Planar position) => Position = position;

        /// <summary>Intégration simple pour les simulations sans moteur physique (tests, autotest).</summary>
        public void Integrate(float dt) => Position += Velocity * dt;

        /// <summary>Réglages directs pour les tutoriels, l'histoire et les tests.</summary>
        public void SetEnergy(float value) => Energy = Clamp(value, 0f, Stats.EnergyMax);
        public void SetUltimateGauge(float bars) => UltimateGauge = Clamp(bars, 0f, UltimateBarsMax);
        public void SetHp(float value)
        {
            Hp = Clamp(value, 0f, Stats.MaxHp);
            CheckPhaseTwo();
            if (Hp <= 0f && IsAlive) Enter(FighterState.Dead);
        }

        /// <summary>Remet le combattant en début de manche (PV, énergie, garde, état) à la position donnée.</summary>
        public void ResetForRound(Planar position, bool keepUltimate)
        {
            Position = position;
            Enter(FighterState.Neutral);
            Hp = Stats.MaxHp;
            Stamina = Stats.StaminaMax;
            Energy = Math.Min(Stats.EnergyStart, Stats.EnergyMax);
            GuardGauge = 0f;
            if (!keepUltimate) UltimateGauge = 0f;
            InvulnerableTime = 0f;
            PhaseTwoReached = false;
            InCinematic = false;
            Velocity = Planar.Zero;
            _knockback = Planar.Zero;
            _dashCooldownLeft = 0f;
            _bufferedAttack = _bufferedDash = _bufferedHeavy = _bufferedUltimate = _bufferedSubstitute = _bufferedGrab = -1f;
            for (int i = 0; i < TechniqueSlots; i++) _bufferedTechnique[i] = -1f;
            _attackHoldTime = 0f;
            _heavyTriggered = false;
            _guardHeldPrev = false;
            _guardPressedAgo = 999f;
            ComboCount = 0;
            ComboDamage = 0f;
            ComboHitsTaken = 0;
            HitWindowOpened = false;
            TechniqueWindowOpened = false;
            GrabWindowOpened = false;
            TeleportedThisTick = true;
            EndAura();
            EndRelease();
        }

        /// <summary>Coupe les buffs temporaires sans événement (préparation hors match : <c>HeroSkillEffects.Apply</c>).</summary>
        internal void ClearSkillTimers()
        {
            _auraTime = 0f;
            _releaseTime = 0f;
        }

        void TickSkillTimers(float dt)
        {
            // Fin à l'échéance ou au K.O. (le minuteur est gelé pendant une cinématique : Tick n'est pas appelé).
            if (_auraTime > 0f && (State == FighterState.Dead || (_auraTime -= dt) <= 1e-5f)) EndAura();
            if (_releaseTime > 0f && (State == FighterState.Dead || (_releaseTime -= dt) <= 1e-5f)) EndRelease();
        }

        void StartAura()
        {
            _auraTime = HeroSkillEffects.AuraSeconds;
            Emit(MatchEventType.BuffStarted, HeroTechniques.KiAura, -1, null, HeroSkillEffects.AuraSeconds);
        }

        /// <summary>Termine le buff s'il était lancé (minuteur non nul, éventuellement déjà passé sous 0 ce tick).</summary>
        void EndAura()
        {
            if (_auraTime == 0f) return;
            _auraTime = 0f;
            Emit(MatchEventType.BuffEnded, HeroTechniques.KiAura);
        }

        void StartRelease()
        {
            _releaseTime = HeroSkillEffects.ReleasedSeconds;
            Emit(MatchEventType.FormReleased, HeroTechniques.ReleasedBlade, -1, null, HeroSkillEffects.ReleasedSeconds);
        }

        void EndRelease()
        {
            if (_releaseTime == 0f) return;
            _releaseTime = 0f;
            Emit(MatchEventType.FormEnded, HeroTechniques.ReleasedBlade);
        }

        /// <summary>Tick sans connaissance de la distance à la cible (pas de ruée bornée ni de substitution).</summary>
        public void Tick(in FighterIntent intent, Planar toTargetDir, float dt) =>
            Tick(intent, toTargetDir, float.PositiveInfinity, dt);

        /// <summary>
        /// Avance la simulation d'un tick. <paramref name="toTargetDir"/> : direction vers la cible ;
        /// <paramref name="targetDistance"/> : distance centre à centre (infini si inconnue).
        /// </summary>
        public void Tick(in FighterIntent intent, Planar toTargetDir, float targetDistance, float dt)
        {
            HitWindowOpened = false;
            TechniqueWindowOpened = false;
            GrabWindowOpened = false;
            TeleportedThisTick = false;
            Velocity = Planar.Zero;
            if (toTargetDir.Magnitude > 1e-4f) Facing = toTargetDir.Normalized;
            _targetKnown = !float.IsInfinity(targetDistance) && !float.IsNaN(targetDistance);
            _targetDistance = _targetKnown ? targetDistance : float.PositiveInfinity;
            _targetPos = _targetKnown ? Position + Facing * targetDistance : Position;

            if (State != FighterState.Dash)
                Stamina = Math.Min(Stats.StaminaMax, Stamina + Stats.StaminaRegenPerSecond * dt);
            _dashCooldownLeft -= dt;
            if (InvulnerableTime > 0f) InvulnerableTime = Math.Max(0f, InvulnerableTime - dt);
            TickSkillTimers(dt);
            if (State == FighterState.Neutral)
                AddEnergy(Stats.EnergyRegenPerSecond * dt * (_auraTime > 0f ? HeroSkillEffects.AuraEnergyRegenFactor : 1f));
            // Pas de garde infinie : la jauge de garde ne redescend que hors blocage.
            if (State != FighterState.Guard && State != FighterState.GuardBroken)
                GuardGauge = Math.Max(0f, GuardGauge - Stats.GuardGaugeRegenPerSecond * dt);

            // Garde parfaite : la fenêtre part du front montant du maintien de garde.
            _guardPressedAgo += dt;
            if (intent.GuardHeld && !_guardHeldPrev) _guardPressedAgo = 0f;
            _guardHeldPrev = intent.GuardHeld;

            float window = Stats.InputBufferSeconds;
            Buffer(ref _bufferedAttack, intent.AttackPressed, window, dt);
            Buffer(ref _bufferedDash, intent.DashPressed, window, dt);
            Buffer(ref _bufferedUltimate, intent.UltimatePressed, window, dt);
            Buffer(ref _bufferedSubstitute, intent.SubstitutePressed,
                Stats.SubstituteBufferSeconds > 0f ? Stats.SubstituteBufferSeconds : window, dt);
            for (int i = 0; i < TechniqueSlots; i++) Buffer(ref _bufferedTechnique[i], intent.TechniquePressed(i), window, dt);
            // Saisie : appui d'ATK pendant que GARDE est tenue.
            Buffer(ref _bufferedGrab, intent.AttackPressed && intent.GuardHeld, window, dt);

            // Coup lourd : détecté ici, par la durée de maintien d'ATK (une seule fois par maintien).
            _bufferedHeavy -= dt;
            if (intent.AttackHeld)
            {
                _attackHoldTime += dt;
                if (!_heavyTriggered && _attackHoldTime >= Stats.HeavyHoldSeconds - 1e-4f)
                {
                    _heavyTriggered = true;
                    _bufferedHeavy = window;
                }
            }
            else
            {
                _attackHoldTime = 0f;
                _heavyTriggered = false;
            }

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
                    if (_bufferedSubstitute > 0f && _targetKnown && CanSubstitute && !InCinematic) DoSubstitute();
                    else if (StateTime >= _stunDuration) Enter(FighterState.Neutral);
                    break;

                case FighterState.GuardBroken:
                    if (Stats.SubstituteFromGuardBroken && _bufferedSubstitute > 0f && _targetKnown && CanSubstitute && !InCinematic)
                        DoSubstitute();
                    else if (StateTime >= Stats.GuardBreakStunSeconds) Enter(FighterState.Neutral);
                    break;

                case FighterState.Knockdown:
                    if (_bufferedDash > 0f && StateTime >= Stats.QuickRiseMinSeconds && Energy >= Stats.QuickRiseEnergyCost)
                    {
                        Energy -= Stats.QuickRiseEnergyCost;
                        _bufferedDash = -1f;
                        GetUp(true);
                    }
                    else if (StateTime >= Stats.KnockdownSeconds) GetUp(false);
                    break;

                case FighterState.Substitute:
                    if (StateTime >= Stats.SubstituteSeconds) Enter(FighterState.Neutral);
                    break;

                case FighterState.Dash:
                    Velocity += _dashDir * (Stats.DashSpeed * SpeedScale);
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
                    TickAttack();
                    break;

                case FighterState.HeavyAttack:
                    TickHeavy();
                    break;

                case FighterState.Technique:
                case FighterState.Ultimate:
                    TickTechnique(dt);
                    break;

                case FighterState.Grab:
                    TickGrab();
                    break;

                case FighterState.Guard:
                    if (TryStartFromFree(move)) break;
                    if (!intent.GuardHeld) Enter(FighterState.Neutral);
                    else Velocity += move * (Stats.MoveSpeed * Stats.GuardMoveFactor * SpeedScale);
                    break;

                case FighterState.Neutral:
                    if (TryStartFromFree(move)) break;
                    if (intent.GuardHeld) Enter(FighterState.Guard);
                    else if (intent.ChargeHeld && Stats.ChargeEnergyPerSecond > 0f) Enter(FighterState.Charge);
                    else Velocity += move * (Stats.MoveSpeed * SpeedScale);
                    break;

                case FighterState.Charge:
                    // Toute action annule la charge ; relâcher revient au neutre. Pas de déplacement ni de garde.
                    if (TryStartFromFree(move)) break;
                    if (!intent.ChargeHeld || intent.GuardHeld) { Enter(intent.GuardHeld ? FighterState.Guard : FighterState.Neutral); break; }
                    if (StateTime >= Stats.ChargeWindupSeconds) AddEnergy(Stats.ChargeEnergyPerSecond * dt);
                    break;
            }
        }

        static void Buffer(ref float slot, bool pressed, float window, float dt)
        {
            if (pressed) slot = window; else slot -= dt;
        }

        static AttackPhase PhaseAt(float t, float startup, float active)
        {
            if (t < startup) return AttackPhase.Startup;
            if (t < startup + active) return AttackPhase.Active;
            return AttackPhase.Recovery;
        }

        /// <summary>Priorités depuis un état libre : ultime, technique, lourd, dash, attaque légère.</summary>
        bool TryStartFromFree(Planar move)
        {
            if (TryStartSpecial()) return true;
            if (_bufferedGrab > 0f && Stats.GrabRange > 0f) { StartGrab(); return true; }
            if (_bufferedHeavy > 0f) { StartHeavy(); return true; }
            if (_bufferedDash > 0f && CanDash) { StartDash(move); return true; }
            if (_bufferedAttack > 0f) { StartAttack(0); return true; }
            return false;
        }

        bool TryStartSpecial()
        {
            if (_bufferedUltimate > 0f && CanUseUltimate) { StartUltimate(); return true; }
            for (int i = 0; i < TechniqueSlots; i++)
                if (_bufferedTechnique[i] > 0f && CanUseTechnique(i)) { StartTechnique(i); return true; }
            return false;
        }

        void TickAttack()
        {
            AttackStep step = CurrentStep;
            AttackPhase previous = Phase;
            float t = StateTime;
            Phase = PhaseAt(t, step.Startup, step.Active);

            if (previous == AttackPhase.Startup && Phase == AttackPhase.Active)
            {
                _strike = step;
                // Forme libérée : la chaîne légère perce une part de la garde.
                if (_releaseTime > 0f && _strike.GuardPierce < HeroSkillEffects.ReleasedLightGuardPierce)
                    _strike.GuardPierce = HeroSkillEffects.ReleasedLightGuardPierce;
                HitWindowOpened = true;
            }

            if (Phase != AttackPhase.Recovery) Velocity += Facing * step.Lunge;

            // Cancel : une technique, un ultime ou le coup lourd annulent la récupération d'un coup léger.
            if (Phase == AttackPhase.Recovery)
            {
                if (TryStartSpecial()) return;
                if (_bufferedHeavy > 0f) { StartHeavy(); return; }
            }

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

        void TickHeavy()
        {
            AttackStep step = Stats.HeavyAttack;
            AttackPhase previous = Phase;
            Phase = PhaseAt(StateTime, step.Startup, step.Active);
            if (previous == AttackPhase.Startup && Phase == AttackPhase.Active)
            {
                _strike = step;
                HitWindowOpened = true;
            }
            if (Phase != AttackPhase.Recovery) Velocity += Facing * step.Lunge;
            if (Phase == AttackPhase.Recovery && TryStartSpecial()) return;
            if (StateTime >= step.Total) Enter(FighterState.Neutral);
        }

        float RushStopDistance => Stats.AttackReach * 0.6f;

        void TickTechnique(float dt)
        {
            TechniqueDef def = ActiveTechnique;
            if (def == null) { Enter(FighterState.Neutral); return; }
            AttackPhase previous = Phase;
            Phase = PhaseAt(StateTime, def.Startup, def.Active);

            if (def.Kind == TechniqueKind.Rush && Phase == AttackPhase.Startup && !_rushArrived)
            {
                if ((_targetKnown && _targetDistance <= RushStopDistance) || _rushTraveled >= def.Range)
                    _rushArrived = true;
                else
                {
                    Velocity += Facing * def.Speed;
                    _rushTraveled += def.Speed * dt;
                }
            }

            if (previous == AttackPhase.Startup && Phase == AttackPhase.Active)
            {
                TechniqueWindowOpened = true;
                // Compétences du héros : l'aura lance le buff, la libération ouvre la forme libérée.
                if (ReferenceEquals(def, HeroTechniques.BladeRelease)) StartRelease();
                else if (AuraBuffEnabled && def.Id == HeroTechniques.KiAura) StartAura();
            }
            if (StateTime >= def.Total) Enter(FighterState.Neutral);
        }

        void StartGrab()
        {
            _bufferedGrab = -1f;
            _bufferedAttack = -1f;
            _bufferedHeavy = -1f;
            _heavyTriggered = true; // garder ATK enfoncé après la saisie ne déclenche pas de coup lourd
            _grabConnected = false;
            Enter(FighterState.Grab);
            Phase = AttackPhase.Startup;
        }

        void TickGrab()
        {
            AttackPhase previous = Phase;
            Phase = PhaseAt(StateTime, Stats.GrabStartup, Stats.GrabActive);
            if (previous == AttackPhase.Startup && Phase == AttackPhase.Active) GrabWindowOpened = true;
            float recovery = _grabConnected ? Stats.GrabRecovery : Stats.GrabWhiffRecovery;
            if (StateTime >= Stats.GrabStartup + Stats.GrabActive + recovery) Enter(FighterState.Neutral);
        }

        /// <summary>La saisie de ce tick a pris (récupération courte) ; appelé par le match.</summary>
        internal void OnGrabLanded()
        {
            _grabConnected = true;
            GrabsLanded++;
        }

        /// <summary>Saisie cassée par une saisie simultanée : repoussé, retour au neutre.</summary>
        internal void BreakGrab(Planar push)
        {
            _knockback = push;
            Enter(FighterState.Neutral);
        }

        /// <summary>Saisissable : vivant, au sol, pas invulnérable, pas en cinématique, pas déjà étourdi par un coup.</summary>
        public bool CanBeGrabbed => IsAlive && !IsInvulnerable && !InCinematic && State != FighterState.Hitstun;

        void StartDash(Planar move)
        {
            Stamina -= Stats.DashStaminaCost;
            _dashDir = move.Magnitude > 0.2f ? move.Normalized : Facing;
            _dashLateral = Stats.PerfectDodgeWindow > 0f && Math.Abs(Planar.Dot(_dashDir, Facing.Right)) >= Stats.PerfectDodgeLateralMin;
            _bufferedDash = -1f;
            Enter(FighterState.Dash);
            // Le dash part dès le tick de l'appui, pas au suivant.
            Velocity += _dashDir * (Stats.DashSpeed * SpeedScale);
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

        void StartHeavy()
        {
            _bufferedHeavy = -1f;
            _bufferedAttack = -1f;
            Enter(FighterState.HeavyAttack);
            Phase = AttackPhase.Startup;
            Velocity += Facing * Stats.HeavyAttack.Lunge;
            Emit(MatchEventType.HeavyStarted);
        }

        void StartTechnique(int slot)
        {
            TechniqueDef def = EffectiveTechnique(slot);
            Energy = Math.Max(0f, Energy - TechniqueCost(def));
            for (int i = 0; i < TechniqueSlots; i++) _bufferedTechnique[i] = -1f;
            _bufferedAttack = -1f;
            _bufferedHeavy = -1f;
            Enter(FighterState.Technique);
            ActiveTechnique = def;
            ActiveTechniqueSlot = slot;
            Phase = AttackPhase.Startup;
            TechniquesUsed++;
            Emit(MatchEventType.TechniqueStarted, def.Id, slot);
            BeginRush(def);
        }

        void StartUltimate()
        {
            UltimateGauge = 0f;
            _bufferedUltimate = -1f;
            for (int i = 0; i < TechniqueSlots; i++) _bufferedTechnique[i] = -1f;
            _bufferedAttack = -1f;
            _bufferedHeavy = -1f;
            Enter(FighterState.Ultimate);
            ActiveTechnique = Ultimate;
            ActiveTechniqueSlot = UltimateSlot;
            Phase = AttackPhase.Startup;
            Emit(MatchEventType.UltimateStarted, Ultimate.Id, UltimateSlot);
            BeginRush(Ultimate);
        }

        void BeginRush(TechniqueDef def)
        {
            _rushArrived = false;
            _rushTraveled = 0f;
            if (def.Kind != TechniqueKind.Rush) return;
            if (def.Teleport && _targetKnown && _targetDistance <= def.Range)
            {
                Position = _targetPos - Facing * RushStopDistance;
                TeleportedThisTick = true;
                _rushArrived = true;
            }
            Planar aim = _targetKnown ? _targetPos - Facing * RushStopDistance : Position + Facing * def.Range;
            Emit(MatchEventType.RushStarted, def.Id, ActiveTechniqueSlot, aim);
        }

        void DoSubstitute()
        {
            Energy -= Stats.SubstituteEnergyCost;
            _bufferedSubstitute = -1f;
            Position = _targetPos + Facing * Stats.SubstituteBehindDistance;
            TeleportedThisTick = true;
            _knockback = Planar.Zero;
            Velocity = Planar.Zero;
            Enter(FighterState.Substitute);
            InvulnerableTime = Stats.SubstituteInvulnerableSeconds;
            Substitutions++;
            Emit(MatchEventType.Substitution, null, -1, Position);
        }

        void GetUp(bool quick)
        {
            Enter(FighterState.Neutral);
            InvulnerableTime = Stats.GetUpInvulnerableSeconds;
            Emit(MatchEventType.GetUp, null, -1, Position, quick ? 1f : 0f);
        }

        void EnterKnockdown()
        {
            Enter(FighterState.Knockdown);
            Knockdowns++;
            Emit(MatchEventType.Knockdown);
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
            if (state != FighterState.Technique && state != FighterState.Ultimate)
            {
                ActiveTechnique = null;
                ActiveTechniqueSlot = -1;
            }
            // Le combo subi ne continue que tant qu'on reste « étourdi ».
            if (state != FighterState.Hitstun && state != FighterState.GuardBroken) ComboHitsTaken = 0;
        }

        /// <summary>Applique un coup reçu (API P0). <paramref name="fromAttackerDir"/> : direction unitaire attaquant → défenseur.</summary>
        public HitOutcome ReceiveHit(float damage, Planar fromAttackerDir, float knockbackSpeed) =>
            ReceiveHit(new HitInfo { Damage = damage, Knockback = knockbackSpeed }, fromAttackerDir);

        /// <summary>Applique un coup reçu. <paramref name="fromAttackerDir"/> : direction unitaire attaquant → défenseur.</summary>
        public HitOutcome ReceiveHit(in HitInfo hit, Planar fromAttackerDir)
        {
            LastHitDamage = 0f;
            LastHitComboIndex = 0;
            if (!IsAlive || IsInvulnerable || InCinematic) return HitOutcome.Miss;

            if (InPerfectDodgeWindow && !hit.Unblockable)
            {
                PerfectDodges++;
                AddEnergy(Stats.EnergyOnPerfectDodge);
                return HitOutcome.PerfectDodge;
            }

            bool facingAttacker = Planar.Dot(Facing, -fromAttackerDir) > 0f;
            if (State == FighterState.Guard && facingAttacker && !hit.Unblockable)
            {
                if (_guardPressedAgo <= Stats.PerfectGuardWindow + 1e-4f)
                {
                    AddEnergy(Stats.EnergyOnPerfectGuard);
                    PerfectGuards++;
                    HitsBlocked++;
                    return HitOutcome.PerfectGuard;
                }

                float pierce = Clamp(hit.GuardPierce, 0f, 1f);
                float factor = Stats.GuardDamageFactor + (1f - Stats.GuardDamageFactor) * pierce;
                float blocked = hit.Damage * factor;
                ApplyDamage(blocked);
                LastHitDamage = blocked;
                _knockback = fromAttackerDir * Stats.GuardPushback;
                HitsBlocked++;
                AddEnergy(Stats.EnergyOnBlockTaken);
                GainUltimate(blocked * Stats.UltimatePerDamageTaken);
                if (Hp <= 0f) { Enter(FighterState.Dead); return HitOutcome.Killed; }

                GuardGauge += (hit.Damage + hit.GuardFill) * Stats.GuardFillPerDamage;
                if (GuardGauge >= Stats.GuardGaugeMax)
                {
                    GuardGauge = 0f;
                    GuardBreaksSuffered++;
                    Enter(FighterState.GuardBroken);
                    return HitOutcome.GuardBroken;
                }
                return HitOutcome.Blocked;
            }

            int n = (State == FighterState.Hitstun || State == FighterState.GuardBroken) ? ComboHitsTaken + 1 : 1;
            float scale = hit.Unscaled ? 1f : ComboScale(n);
            if (State == FighterState.Charge) scale *= Stats.ChargeDamageTakenFactor;
            float dmg = hit.Damage * scale;
            ApplyDamage(dmg);
            LastHitDamage = dmg;
            LastHitComboIndex = n;
            _knockback = fromAttackerDir * hit.Knockback;
            HitsTaken++;
            AddEnergy(Stats.EnergyOnHitTaken);
            GainUltimate(dmg * Stats.UltimatePerDamageTaken);
            if (Hp <= 0f) { Enter(FighterState.Dead); return HitOutcome.Killed; }

            // Coupure anti-boucle : au-delà du seuil, la touche projette au sol (invulnérable), le combo s'arrête.
            if (hit.Knockdown || n >= Stats.ComboCutoffHits) EnterKnockdown();
            else
            {
                Enter(FighterState.Hitstun);
                ComboHitsTaken = n;
                _stunDuration = Stats.HitstunDuration;
            }
            return HitOutcome.Hit;
        }

        /// <summary>Multiplicateur de dégâts de la n-ième touche d'un combo (1 = première).</summary>
        public float ComboScale(int n) =>
            Math.Max(Stats.ComboMinScale, 1f - Stats.ComboDecayPerHit * Math.Max(0, n - 1));

        /// <summary>Étourdit sans dégâts (attaquant repoussé par une garde parfaite).</summary>
        public void Stagger(float seconds, Planar push)
        {
            if (!IsAlive || InCinematic) return;
            _knockback = push;
            Enter(FighterState.Hitstun);
            _stunDuration = seconds;
        }

        /// <summary>Enregistre un coup porté (dégâts réellement appliqués, rang de la touche dans le combo du défenseur).</summary>
        public void RegisterLanded(HitOutcome outcome, float damageApplied, int defenderComboHits = 1, bool fromUltimate = false)
        {
            if (outcome == HitOutcome.Miss || outcome == HitOutcome.PerfectGuard || outcome == HitOutcome.PerfectDodge) return;
            HitsLanded++;
            DamageDealt += damageApplied;
            if (outcome == HitOutcome.Hit || outcome == HitOutcome.Killed)
            {
                AddEnergy(Stats.EnergyOnHitDealt);
                if (defenderComboHits <= 1) EndCombo();
                ComboCount = Math.Max(1, defenderComboHits);
                ComboDamage += damageApplied;
            }
            else AddEnergy(Stats.EnergyOnBlockDealt);
            if (!fromUltimate) GainUltimate(damageApplied * Stats.UltimatePerDamageDealt);
        }

        /// <summary>Clôt le combo en cours (appelé par le match quand la victime redevient libre).</summary>
        public void EndCombo()
        {
            if (ComboCount <= 0) return;
            LastComboHits = ComboCount;
            LastComboDamage = ComboDamage;
            LastComboRank = ComboRanks.Evaluate(ComboCount, ComboDamage);
            if (ComboCount > BestComboHits) BestComboHits = ComboCount;
            if (LastComboRank > BestComboRank) BestComboRank = LastComboRank;
            if (ComboCount >= 2 && EventSink != null)
                EventSink.Add(new MatchEvent
                {
                    Type = MatchEventType.ComboEnded, Fighter = Slot, Target = Slot >= 0 ? 1 - Slot : -1,
                    Amount = ComboDamage, Hits = ComboCount, Rank = LastComboRank, Position = Position, Slot = -1,
                });
            ComboCount = 0;
            ComboDamage = 0f;
        }

        // --- Ultime : cinématique pilotée par MatchModel ---

        internal void BeginCinematicOwner(TechniqueDef ultimate)
        {
            Enter(FighterState.Ultimate);
            ActiveTechnique = ultimate;
            ActiveTechniqueSlot = UltimateSlot;
            Phase = AttackPhase.Active;
            InCinematic = true;
            _knockback = Planar.Zero;
            Freeze();
        }

        internal void BeginCinematicVictim()
        {
            Enter(FighterState.Hitstun);
            _stunDuration = float.MaxValue;
            InCinematic = true;
            _knockback = Planar.Zero;
            Freeze();
        }

        internal void EndCinematicOwner()
        {
            InCinematic = false;
            UltimatesLanded++;
            Enter(FighterState.Neutral);
        }

        /// <summary>Fin de cinématique sans effet (manche déjà décidée) : l'attaquant revient au neutre sans compter l'ultime.</summary>
        internal void CancelCinematicOwner()
        {
            InCinematic = false;
            Enter(FighterState.Neutral);
        }

        /// <summary>Fin de cinématique sans dégâts pour la victime : elle sort de l'étourdissement infini.</summary>
        internal void CancelCinematicVictim()
        {
            InCinematic = false;
            _stunDuration = 0f;
            if (IsAlive) Enter(FighterState.Neutral);
        }

        /// <summary>
        /// Dégâts de l'ultime en fin de cinématique : imblocables, non dégressifs, mais un ultime ne tue jamais
        /// un combattant qui était à PV pleins (il reste au moins 1 PV). Projette au sol.
        /// </summary>
        internal HitOutcome ApplyUltimateHit(float damage, Planar fromAttackerDir, float knockback)
        {
            InCinematic = false;
            LastHitDamage = 0f;
            LastHitComboIndex = 0;
            if (!IsAlive) return HitOutcome.Miss;
            int n = (State == FighterState.Hitstun || State == FighterState.GuardBroken) ? ComboHitsTaken + 1 : 1;
            float dmg = damage;
            if (Hp >= Stats.MaxHp - 1e-3f) dmg = Math.Min(dmg, Hp - 1f);
            dmg = Math.Max(0f, dmg);
            ApplyDamage(dmg);
            LastHitDamage = dmg;
            LastHitComboIndex = n;
            HitsTaken++;
            GainUltimate(dmg * Stats.UltimatePerDamageTaken);
            _knockback = fromAttackerDir * knockback;
            if (Hp <= 0f) { Enter(FighterState.Dead); return HitOutcome.Killed; }
            EnterKnockdown();
            return HitOutcome.Hit;
        }

        /// <summary>Annule la vitesse et les signaux du tick (combattant gelé par une cinématique).</summary>
        internal void Freeze()
        {
            Velocity = Planar.Zero;
            HitWindowOpened = false;
            TechniqueWindowOpened = false;
            GrabWindowOpened = false;
            TeleportedThisTick = false;
        }

        void ApplyDamage(float dmg)
        {
            Hp = Math.Max(0f, Hp - dmg);
            CheckPhaseTwo();
        }

        void CheckPhaseTwo()
        {
            if (Stats.BossPhases >= 2 && !PhaseTwoReached && Hp > 0f && Hp < Stats.MaxHp * Stats.PhaseTwoHpRatio)
            {
                PhaseTwoReached = true;
                Emit(MatchEventType.PhaseTwo);
            }
        }

        void AddEnergy(float amount) => Energy = Clamp(Energy + amount, 0f, Stats.EnergyMax);

        void GainUltimate(float bars)
        {
            if (bars <= 0f || !IsAlive) return;
            if (Hp < Stats.MaxHp * Stats.LastStandHpRatio) bars *= 1f + Stats.LastStandUltimateBonus;
            UltimateGauge = Math.Min(UltimateBarsMax, UltimateGauge + bars);
        }

        void Emit(MatchEventType type, string techniqueId = null, int slot = -1, Planar? position = null, float amount = 0f)
        {
            if (EventSink == null) return;
            EventSink.Add(new MatchEvent
            {
                Type = type, Fighter = Slot, Target = Slot >= 0 ? 1 - Slot : -1, TechniqueId = techniqueId,
                Slot = slot, Position = position ?? Position, Amount = amount,
            });
        }

        static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }
}
