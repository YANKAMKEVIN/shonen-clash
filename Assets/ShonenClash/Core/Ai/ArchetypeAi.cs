using System;

namespace ShonenClash.Core.Ai
{
    /// <summary>
    /// IA par archétype (GDD 7) : lit l'adversaire via <see cref="FighterView"/> avec un retard égal au temps de réaction
    /// du niveau, puis produit des <see cref="FighterIntent"/>. Aucune triche : pas de lecture des entrées du joueur,
    /// pas de statistiques cachées. Déterministe (<see cref="System.Random"/> seedé), sans allocation par tick.
    /// <para>
    /// Instanciation : <c>new ArchetypeAi(Roster.Get("goku"), AiLevel.Normal, seed)</c>. Pour que l'IA voie les projectiles en vol,
    /// appeler <see cref="Attach"/> avec le <see cref="MatchModel"/> ; sans cela elle infère les tirs de la technique en cours
    /// de l'adversaire (voir README.md).
    /// </para>
    /// </summary>
    public sealed class ArchetypeAi : IIntentSource, IMatchAware
    {
        const int HistorySize = 64;
        const float DefaultLightStartup = 0.13f;
        const float DefaultHeavyStartup = 0.36f;

        enum Act { Idle, Chain, Heavy, Technique, Ultimate, Dash, Telegraph, Feint, Pause, Retreat }
        enum GuardMode { None, Hold, PendingPerfect }
        enum Threat { None, Melee, Zone, Projectile }
        enum DashKind { In, Away, Side }

        // --- Configuration ---
        readonly Random _rng;
        bool _isBoss;
        /// <summary>Comportement de boss (phase 2 agressive + signature). Posé automatiquement pour les boss du roster, réglable pour les boss d'histoire.</summary>
        public bool BossMode { get => _isBoss; set => _isBoss = value; }
        readonly FighterStats _stats;

        /// <summary>Fiche du combattant piloté.</summary>
        public CharacterData Self { get; }
        public AiLevel Level { get; }
        /// <summary>Réglages du niveau (modifiables avant le match pour ajuster le ressenti).</summary>
        public AiLevelSettings Settings { get; }
        /// <summary>Plan de jeu de l'archétype (modifiable).</summary>
        public AiStyle Style { get; }
        /// <summary>Techniques des emplacements 1 à 3 (copiées de la fiche ; à remplacer si le mode histoire les change).</summary>
        public TechniqueDef[] Techniques { get; } = new TechniqueDef[FighterModel.TechniqueSlots];
        public TechniqueDef Ultimate { get; set; }
        /// <summary>Fiche de l'adversaire, si connue : affine l'estimation des coups (startup). Renseignée par <see cref="Attach"/>.</summary>
        public CharacterData Opponent
        {
            get => _opponent;
            set
            {
                _opponent = value;
                _oppLightStartup = value != null && value.Stats.LightChain.Length > 0 ? value.Stats.LightChain[0].Startup : DefaultLightStartup;
                _oppHeavyStartup = value != null ? value.Stats.HeavyAttack.Startup : DefaultHeavyStartup;
            }
        }

        CharacterData _opponent;
        float _oppLightStartup = DefaultLightStartup;
        float _oppHeavyStartup = DefaultHeavyStartup;
        MatchModel _match;
        int _slot = -1;
        float _arenaHalf = 12f;

        // --- Lecture retardée de l'adversaire ---
        readonly FighterView[] _hist = new FighterView[HistorySize];
        int _head = -1;
        int _filled;
        float _reactionCur, _reactionTarget, _reactionTimer;
        int _delayTicks;
        float _delaySeconds;

        // --- Action en cours ---
        Act _act;
        float _actTime, _actDur;
        int _tapsPlanned, _tapsDone;
        float _tapTimer;
        int _actSlot;
        DashKind _dashKind;
        float _dashSign;
        bool _dashAttack;
        bool _heavyPress;

        // --- Garde ---
        GuardMode _guardMode;
        float _guardTimer;
        float _pgWait;
        bool _prevGuardIntent;

        // --- Menaces, ouvertures, états subis ---
        bool _threatActive;
        float _threatFoeTime = float.MaxValue;
        int _lastProjectileId = -1;
        int _lastOpening;
        bool _punishOk;
        FighterState _prevState = FighterState.Neutral;
        float _stunTime;
        bool _subRoll, _subSent;
        bool _qrRoll, _qrSent;
        bool _counter;

        // --- Minuteries ---
        float _decideTimer;
        float _strafeTimer;
        float _strafe;
        float _ultimateReadyTime;
        float _telegraphCooldown;
        float _stallTime;
        float _prevHpSelf = -1f, _prevHpOpp = -1f;
        float _dt = MatchModel.FixedStep;
        FighterView _lastSelf;

        public ArchetypeAi(CharacterData self, AiLevel level, int seed)
        {
            Self = self ?? throw new ArgumentNullException(nameof(self));
            Level = level;
            _rng = new Random(seed);
            Settings = AiLevelSettings.For(level, self);
            Style = AiStyle.For(self, level);
            _stats = self.Stats;
            _isBoss = self.IsBoss || self.BossPhases >= 2;
            Techniques[0] = self.Technique1;
            Techniques[1] = self.Technique2;
            Techniques[2] = self.Technique3;
            Ultimate = self.Ultimate;
            _reactionCur = _reactionTarget = Settings.ReactionMin + (Settings.ReactionMax - Settings.ReactionMin) * Next();
            _strafe = 0f;
            _decideTimer = Settings.DecisionMin + (Settings.DecisionMax - Settings.DecisionMin) * Next();
        }

        float Next() => (float)_rng.NextDouble();
        float Range(float min, float max) => min + (max - min) * Next();

        /// <summary>
        /// Branche l'IA sur le match : projectiles en vol (<see cref="MatchModel.Projectiles"/>), taille de l'arène et fiche
        /// de l'adversaire (via <see cref="FighterModel.CharacterId"/> et <see cref="Roster"/>).
        /// </summary>
        public void Attach(MatchModel match, int slot)
        {
            _match = match;
            _slot = slot;
            if (match == null) return;
            _arenaHalf = match.ArenaHalfSize;
            if (Roster.TryGet(match.Get(1 - slot).CharacterId, out var data)) Opponent = data;
        }

        /// <summary>Oublie l'action en cours (nouvelle manche).</summary>
        public void Reset()
        {
            _act = Act.Idle;
            _guardMode = GuardMode.None;
            _threatActive = false;
            _threatFoeTime = float.MaxValue;
            _lastOpening = 0;
            _counter = false;
            _decideTimer = Range(Settings.DecisionMin, Settings.DecisionMax);
            _filled = 0;
            _head = -1;
            _stallTime = 0f;
            _prevHpSelf = -1f;
        }

        // =====================================================================================================
        // Boucle principale
        // =====================================================================================================

        public FighterIntent Sample(in FighterView self, in FighterView opponent, float dt)
        {
            if (dt <= 0f) dt = MatchModel.FixedStep;
            FighterIntent intent = default;
            Track(opponent, dt);
            FighterView foe = _hist[(_head - _delayTicks + HistorySize) % HistorySize];

            if (!self.IsAlive || !opponent.IsAlive)
            {
                _act = Act.Idle;
                _guardMode = GuardMode.None;
                _prevState = self.State;
                _prevGuardIntent = false;
                return intent;
            }

            _lastSelf = self;
            _dt = dt;
            if (_prevHpSelf < 0f || self.Hp < _prevHpSelf - 0.01f || opponent.Hp < _prevHpOpp - 0.01f) _stallTime = 0f;
            else _stallTime += dt;
            _prevHpSelf = self.Hp;
            _prevHpOpp = opponent.Hp;
            if (self.UltimateReady) _ultimateReadyTime += dt; else _ultimateReadyTime = 0f;

            float dist = Planar.Distance(self.Position, opponent.Position);
            bool stateChanged = self.State != _prevState;
            FighterState state = self.State;
            _prevState = state;

            if (state != FighterState.Hitstun) { _stunTime = 0f; _subSent = false; }

            switch (state)
            {
                case FighterState.Hitstun:
                    if (stateChanged) OnHit();
                    _stunTime += dt;
                    if (_subRoll && !_subSent && _stunTime >= SubDelay() && self.Energy >= _stats.SubstituteEnergyCost + 1f)
                    {
                        _subSent = true;
                        intent.SubstitutePressed = true;
                    }
                    return Finish(intent);

                case FighterState.Knockdown:
                    if (stateChanged) { OnHit(); _qrRoll = Next() < Settings.QuickRise; _qrSent = false; }
                    if (_qrRoll && !_qrSent && self.StateTime >= _stats.QuickRiseMinSeconds + 0.02f && self.Energy >= _stats.QuickRiseEnergyCost + 3f)
                    {
                        _qrSent = true;
                        intent.DashPressed = true;
                    }
                    return Finish(intent);

                case FighterState.GuardBroken:
                    if (stateChanged) OnHit();
                    return Finish(intent);

                case FighterState.Substitute:
                    // Contre-attaque juste après la substitution (Difficile et Normal).
                    if (stateChanged) { OnHit(); _counter = true; }
                    return Finish(intent);

                case FighterState.Dead:
                    return Finish(intent);
            }

            bool free = state == FighterState.Neutral || state == FighterState.Guard;

            // 1. Menaces : garde, garde parfaite ou esquive.
            if (free && !Committed()) UpdateThreat(self, foe, dist);

            // 2. Punir une ouverture (interrompt les actions non engagées et la garde).
            bool interruptible = _act == Act.Idle || _act == Act.Pause || _act == Act.Retreat || _act == Act.Feint;
            if (free && interruptible && TryPunish(self, opponent, foe, dist, ref intent)) return Finish(intent);

            // 3. Action engagée.
            if (_act != Act.Idle && RunAct(self, opponent, foe, dist, ref intent)) return Finish(intent);

            // 4. Garde.
            if (_guardMode != GuardMode.None)
            {
                if (RunGuard(self, foe, dist, ref intent)) return Finish(intent);
            }

            if (!free) return Finish(intent);

            // 5. Décider d'une nouvelle action.
            if (_decideTimer <= 0f)
            {
                Decide(self, opponent, foe, dist);
                if (_act != Act.Idle && RunAct(self, opponent, foe, dist, ref intent)) return Finish(intent);
                if (_guardMode != GuardMode.None && RunGuard(self, foe, dist, ref intent)) return Finish(intent);
            }

            // 6. Déplacement par défaut.
            IdleMovement(self, opponent, dist, ref intent);
            return Finish(intent);
        }

        FighterIntent Finish(FighterIntent intent)
        {
            _prevGuardIntent = intent.GuardHeld;
            return intent;
        }

        float SubDelay() => _reactionCur * 0.5f + 0.02f;

        void OnHit()
        {
            _act = Act.Idle;
            _guardMode = GuardMode.None;
            _threatActive = false;
            float p = Settings.Substitute * Style.SubstituteBias;
            _subRoll = Next() < p;
        }

        void Track(in FighterView opponent, float dt)
        {
            _head = (_head + 1) % HistorySize;
            _hist[_head] = opponent;
            if (_filled == 0)
            {
                for (int i = 0; i < HistorySize; i++) _hist[i] = opponent;
            }
            if (_filled < HistorySize) _filled++;

            _reactionTimer -= dt;
            if (_reactionTimer <= 0f)
            {
                _reactionTarget = Range(Settings.ReactionMin, Settings.ReactionMax);
                _reactionTimer = Range(2f, 4f);
            }
            float step = 0.5f * dt;
            float diff = _reactionTarget - _reactionCur;
            _reactionCur += diff > step ? step : diff < -step ? -step : diff;
            int d = (int)(_reactionCur / dt + 0.5f);
            if (d > _filled - 1) d = _filled - 1;
            if (d > HistorySize - 1) d = HistorySize - 1;
            if (d < 0) d = 0;
            _delayTicks = d;
            _delaySeconds = d * dt;

            _decideTimer -= dt;
            _strafeTimer -= dt;
            _guardTimer -= dt;
            _actTime += dt;
            _tapTimer -= dt;
            _telegraphCooldown -= dt;
            if (_strafeTimer <= 0f)
            {
                float r = Next();
                _strafe = r < 0.35f ? -1f : r < 0.65f ? 0f : 1f;
                _strafeTimer = Range(0.4f, 1.1f);
            }
        }

        bool Committed() =>
            _act == Act.Chain || _act == Act.Heavy || _act == Act.Technique || _act == Act.Ultimate || _act == Act.Dash || _act == Act.Telegraph;

        void Begin(Act act, float duration = 0f)
        {
            _act = act;
            _actTime = 0f;
            _actDur = duration;
        }

        void End()
        {
            _act = Act.Idle;
            _actTime = 0f;
        }

        // =====================================================================================================
        // Menaces et garde
        // =====================================================================================================

        void UpdateThreat(in FighterView self, in FighterView foe, float dist)
        {
            Threat threat = DetectThreat(self, foe, dist, out float tRem, out bool unblockable, out bool isNew);
            if (threat == Threat.None)
            {
                _threatActive = false;
                _threatFoeTime = float.MaxValue;
                return;
            }

            // Une garde en cours est prolongée tant que la menace dure.
            if (_guardMode == GuardMode.Hold && _guardTimer < 0.25f) _guardTimer = 0.25f;

            if (_threatActive && !isNew) return;
            _threatActive = true;
            if (!isNew) return;

            // Déjà en garde : on la maintient (enchaînement adverse). Seul un ultime incite à relâcher pour esquiver.
            if ((_guardMode == GuardMode.Hold || _guardMode == GuardMode.PendingPerfect) && !unblockable) return;

            // Nouvelle menace : une seule décision de réaction.
            if (Next() < Settings.Mistake) return;
            bool canDodge = self.Stamina >= _stats.DashStaminaCost && tRem > 0.05f && (threat == Threat.Projectile ? tRem > 0.10f : tRem > 0.08f);
            float gW = unblockable ? 0f : Style.GuardResponse * Settings.GuardSkill;
            float dW = canDodge ? Style.DodgeResponse * Settings.Dodge * (unblockable ? 2f : 1f) : 0f;
            if (Settings.AvoidGuardBreak && self.GuardRatio > 0.6f) { gW *= 0.3f; dW *= 2f; }
            if (unblockable) dW *= Settings.GuardSkill + 0.2f;
            if (gW + dW <= 0f) return;

            float pick = Next() * (gW + dW);
            if (pick < gW)
            {
                _act = Act.Idle;
                bool perfect = tRem < 0.6f && Next() < Settings.PerfectGuard * Style.PerfectBias;
                // Niveau sans garde parfaite : une garde levée à moins de 0,12 s de l'impact serait parfaite par hasard.
                // Réaction trop tardive : la garde est ratée.
                if (!perfect && Settings.PerfectGuard <= 0f && tRem < _stats.PerfectGuardWindow + 0.02f) { _guardMode = GuardMode.None; return; }
                if (perfect)
                {
                    float lead = Range(0.02f, 0.08f);
                    _guardMode = GuardMode.PendingPerfect;
                    _pgWait = tRem > lead ? tRem - lead : 0f;
                    _guardTimer = _pgWait + 0.45f;
                }
                else
                {
                    _guardMode = GuardMode.Hold;
                    _guardTimer = (tRem > 0f ? tRem : 0f) + 0.35f;
                }
            }
            else
            {
                _guardMode = GuardMode.None;
                _dashKind = threat == Threat.Projectile ? DashKind.Side : DashKind.Away;
                _dashSign = SideTowardCenter(self);
                _dashAttack = false;
                _tapsPlanned = 0;
                Begin(Act.Dash, 0.3f);
            }
        }

        Threat DetectThreat(in FighterView self, in FighterView foe, float dist, out float tRem, out bool unblockable, out bool isNew)
        {
            tRem = float.MaxValue;
            unblockable = false;
            isNew = false;
            Threat best = Threat.None;

            // Projectiles en vol (match branché) ou inférés de la technique de l'adversaire.
            float tp = ProjectileThreat(self, foe, dist, out bool projUlti, out int projId);
            if (tp < float.MaxValue)
            {
                best = Threat.Projectile;
                tRem = tp;
                unblockable = projUlti;
                isNew = projId < 0 ? !_threatActive : projId != _lastProjectileId;
                if (projId >= 0) _lastProjectileId = projId;
            }

            // Coup, technique ou ultime au corps à corps en phase de startup.
            if (foe.IsWindingUp)
            {
                float age = foe.StateTime + _delaySeconds;
                float startup = 0f;
                Threat kind = Threat.None;
                bool ulti = false;
                float reachMargin = 0f;
                switch (foe.State)
                {
                    case FighterState.Attack:
                        startup = _oppLightStartup; kind = Threat.Melee; reachMargin = foe.AttackReach + 1.0f;
                        break;
                    case FighterState.HeavyAttack:
                        startup = _oppHeavyStartup; kind = Threat.Melee; reachMargin = foe.AttackReach + 1.9f;
                        break;
                    default:
                    {
                        TechniqueDef def = Roster.FindTechnique(foe.ActiveTechniqueId);
                        if (def == null) { startup = 0.3f; kind = Threat.Melee; reachMargin = foe.AttackReach + 1.2f; break; }
                        ulti = def.IsUltimate;
                        startup = def.Startup;
                        if (def.Kind == TechniqueKind.Zone) { kind = Threat.Zone; reachMargin = def.Range + 0.8f; }
                        else if (def.Kind == TechniqueKind.Rush) { kind = Threat.Melee; reachMargin = def.Range + 0.8f; }
                        break;
                    }
                }
                if (kind != Threat.None && dist <= reachMargin)
                {
                    float t = startup - age;
                    if (t > -0.04f && t < tRem)
                    {
                        best = kind;
                        tRem = t;
                        unblockable = ulti;
                        isNew = foe.StateTime < _threatFoeTime - 1e-4f || !_threatActive;
                        _threatFoeTime = foe.StateTime;
                    }
                }
            }
            return best;
        }

        float ProjectileThreat(in FighterView self, in FighterView foe, float dist, out bool ultimate, out int id)
        {
            ultimate = false;
            id = -1;
            float best = float.MaxValue;
            if (_match != null)
            {
                var list = _match.Projectiles;
                for (int i = 0; i < list.Count; i++)
                {
                    ProjectileModel p = list[i];
                    if (!p.Alive || p.Owner == _slot || p.Age < _delaySeconds) continue;
                    Planar rel = self.Position - p.Position;
                    float along = Planar.Dot(rel, p.Direction);
                    if (along < -0.1f) continue;
                    float lateral = Math.Abs(rel.X * p.Direction.Z - rel.Z * p.Direction.X);
                    float hitR = p.Radius + self.Radius + 0.15f;
                    if (lateral > hitR) continue;
                    float t = Math.Max(0f, along - p.Radius - self.Radius) / Math.Max(0.1f, p.Speed);
                    if (t < best) { best = t; ultimate = p.IsUltimate; id = p.Id; }
                }
                // Tir pas encore parti : on anticipe le startup ci-dessous.
                if (best < float.MaxValue) return best;
            }

            if (foe.State != FighterState.Technique && foe.State != FighterState.Ultimate) return best;
            TechniqueDef def = Roster.FindTechnique(foe.ActiveTechniqueId);
            if (def == null || def.Kind != TechniqueKind.Projectile) return best;
            float age = foe.StateTime + _delaySeconds;
            if (_match == null || age < def.Startup)
            {
                float travelled = age > def.Startup ? (age - def.Startup) * def.Speed : 0f;
                if (_match != null && age >= def.Startup) return best;
                float remaining = dist - travelled - def.Radius - self.Radius - 0.5f;
                if (remaining < -1f || travelled > def.Range) return best;
                float t = (age < def.Startup ? def.Startup - age : 0f) + Math.Max(0f, remaining) / def.Speed;
                if (t < best) { best = t; ultimate = def.IsUltimate; }
            }
            return best;
        }

        bool RunGuard(in FighterView self, in FighterView foe, float dist, ref FighterIntent intent)
        {
            if (_guardMode == GuardMode.PendingPerfect)
            {
                _pgWait -= _dt;
                if (_pgWait > 0f || _prevGuardIntent)
                {
                    // Garde relâchée jusqu'à l'instant voulu : le front montant ouvre la fenêtre de garde parfaite.
                    if (_pgWait <= 0f) _pgWait = 0f;
                    return true;
                }
                _guardMode = GuardMode.Hold;
                if (_guardTimer < 0.4f) _guardTimer = 0.4f;
            }

            if (_guardTimer <= 0f)
            {
                _guardMode = GuardMode.None;
                return false;
            }
            // Garde sur le point de se briser : on lâche pour esquiver (Difficile).
            if (Settings.AvoidGuardBreak && self.GuardRatio > 0.8f && self.Stamina >= _stats.DashStaminaCost)
            {
                _guardMode = GuardMode.None;
                _dashKind = DashKind.Away;
                _dashSign = SideTowardCenter(self);
                _dashAttack = false;
                _tapsPlanned = 0;
                Begin(Act.Dash, 0.3f);
                return false;
            }
            intent.GuardHeld = true;
            // Garde sans bouger : léger recul de côté pour ne pas rester collé au mur.
            return true;
        }

        // =====================================================================================================
        // Actions engagées
        // =====================================================================================================

        bool RunAct(in FighterView self, in FighterView opp, in FighterView foe, float dist, ref FighterIntent intent)
        {
            switch (_act)
            {
                case Act.Chain: return RunChain(self, dist, ref intent);
                case Act.Heavy: return RunHeavy(self, ref intent);
                case Act.Technique:
                    intent = intent.WithTechnique(_actSlot);
                    End();
                    AfterSpecial();
                    return true;
                case Act.Ultimate:
                    intent.UltimatePressed = true;
                    End();
                    AfterSpecial();
                    return true;
                case Act.Dash: return RunDash(self, ref intent);
                case Act.Telegraph: return RunTelegraph(self, ref intent);
                case Act.Feint: return RunFeint(self, ref intent);
                case Act.Pause: return RunPause(self, opp, dist, ref intent);
                case Act.Retreat:
                    if (_actTime >= _actDur) { End(); return false; }
                    RetreatMove(self, ref intent, 1f);
                    return true;
            }
            return false;
        }

        void AfterSpecial()
        {
            _decideTimer = Range(Settings.DecisionMin, Settings.DecisionMax) + 0.2f;
        }

        bool RunChain(in FighterView self, float dist, ref FighterIntent intent)
        {
            FighterState st = self.State;
            bool free = st == FighterState.Neutral || st == FighterState.Guard;

            // Annulation de la récupération en technique.
            if (_actSlot >= 0 && st == FighterState.Attack && self.Phase == AttackPhase.Recovery && _tapsDone >= 2 && self.TechniqueReady(_actSlot))
            {
                intent = intent.WithTechnique(_actSlot);
                End();
                AfterSpecial();
                return true;
            }

            if (_tapsDone < _tapsPlanned)
            {
                if (free && dist > self.AttackReach + 1.6f && _tapsDone > 0) { AfterChain(); return false; }
                if (_tapTimer <= 0f && (free || st == FighterState.Attack || st == FighterState.Dash))
                {
                    intent.AttackPressed = true;
                    _tapsDone++;
                    _tapTimer = 0.17f;
                }
                return true;
            }

            if (st == FighterState.Attack || st == FighterState.Dash) return true;
            AfterChain();
            return false;
        }

        void AfterChain()
        {
            End();
            float r = Next();
            if (r < Style.DashAwayAfterChain && ReadyToDash(_lastSelf))
            {
                _dashKind = DashKind.Away;
                _dashSign = SideTowardCenter(_lastSelf);
                _dashAttack = false;
                _tapsPlanned = 0;
                Begin(Act.Dash, 0.3f);
            }
            else if (r < Style.DashAwayAfterChain + Style.RetreatAfterChain)
                Begin(Act.Retreat, Range(0.25f, 0.5f));
            else
                Begin(Act.Pause, Range(Settings.ChainRestMin, Settings.ChainRestMax) * Style.RestScale);
            _decideTimer = Math.Max(_decideTimer, 0.05f);
        }

        bool RunHeavy(in FighterView self, ref FighterIntent intent)
        {
            float hold = _stats.HeavyHoldSeconds + 0.07f;
            if (_actTime < hold)
            {
                intent.AttackHeld = true;
                if (_heavyPress && _actTime < 0.02f) intent.AttackPressed = true;
                return true;
            }
            if (self.State == FighterState.HeavyAttack) return true;
            // Le coup lourd part au tick qui suit la fin du maintien (ou à la fin du coup léger d'amorce).
            if (_actTime < hold + 0.3f && (self.State == FighterState.Attack || _actTime < hold + 0.12f)) return true;
            End();
            AfterSpecial();
            return false;
        }

        bool RunDash(in FighterView self, ref FighterIntent intent)
        {
            if (_actTime < 0.001f)
            {
                switch (_dashKind)
                {
                    case DashKind.In: intent.MoveY = 1f; intent.MoveX = _strafe * 0.3f; break;
                    case DashKind.Away: RetreatMove(self, ref intent, 1f); if (intent.MoveX == 0f) intent.MoveX = _dashSign * 0.5f; break;
                    default: intent.MoveX = _dashSign; intent.MoveY = 0.1f; break;
                }
                intent.DashPressed = true;
                if (_dashAttack) intent.AttackPressed = true;
                return true;
            }
            bool dashing = self.State == FighterState.Dash;
            if (_actTime < 0.3f && (dashing || _actTime < 0.05f)) return true;
            if (_dashAttack && _tapsPlanned > 1 && (self.State == FighterState.Attack || self.State == FighterState.Dash))
            {
                // Le dash a lancé le premier coup : on poursuit l'enchaînement.
                _dashAttack = false;
                _tapsDone = 1;
                _tapTimer = 0.04f;
                Begin(Act.Chain);
                return RunChain(self, 0f, ref intent);
            }
            End();
            _decideTimer = Math.Min(_decideTimer, 0.05f);
            return false;
        }

        bool RunTelegraph(in FighterView self, ref FighterIntent intent)
        {
            // GDD 5.3 : la phase 2 introduit une attaque lisible, annoncée par une pose de garde de 0,6 à 0,8 s.
            if (_actTime < _actDur)
            {
                intent.GuardHeld = true;
                return true;
            }
            if (self.TechniqueReady(_actSlot)) intent = intent.WithTechnique(_actSlot);
            End();
            _telegraphCooldown = 1.2f;
            AfterSpecial();
            return true;
        }

        bool RunFeint(in FighterView self, ref FighterIntent intent)
        {
            // Feinte : un pas en avant puis un pas en arrière, pour inviter l'adversaire à frapper dans le vide.
            if (_actTime < 0.18f) { intent.MoveY = 1f; return true; }
            if (_actTime < _actDur) { RetreatMove(self, ref intent, 1f); return true; }
            End();
            return false;
        }

        bool RunPause(in FighterView self, in FighterView opp, float dist, ref FighterIntent intent)
        {
            if (_actTime >= _actDur) { End(); return false; }
            // On respire : on garde un peu de distance sans attaquer.
            float keep = Style.KeepAway ? Style.RangeMin : self.AttackReach + 0.9f;
            if (dist < keep) RetreatMove(self, ref intent, 0.6f);
            else intent.MoveX = _strafe * 0.6f;
            return true;
        }

        // =====================================================================================================
        // Punition et décisions
        // =====================================================================================================

        bool TryPunish(in FighterView self, in FighterView opp, in FighterView foe, float dist, ref FighterIntent intent)
        {
            int opening = 0;
            if (foe.State == FighterState.GuardBroken) opening = 3;
            else if (foe.Phase == AttackPhase.Recovery && (foe.State == FighterState.HeavyAttack || foe.State == FighterState.Technique || foe.State == FighterState.Ultimate)) opening = 2;
            else if (foe.Phase == AttackPhase.Recovery && foe.State == FighterState.Attack) opening = 1;
            else if (foe.State == FighterState.Hitstun && foe.StateTime < 0.2f) opening = 4;
            if (opening == 0) { _lastOpening = 0; return false; }
            if (opening != _lastOpening)
            {
                _lastOpening = opening;
                _punishOk = Next() < Settings.Punish;
            }
            if (!_punishOk) return false;

            float reach = self.AttackReach;
            bool inRange = dist <= reach + 0.25f;
            if (!inRange)
            {
                bool reachable = dist <= reach + 4.2f && ReadyToDash(self) && opp.State != FighterState.Hitstun;
                if (!reachable || opening == 1) return false;
                _guardMode = GuardMode.None;
                StartDashIn(self, 2 + (int)(Next() * 1.99f));
                _punishOk = false;
                RunAct(self, opp, foe, dist, ref intent);
                return true;
            }

            _guardMode = GuardMode.None;
            _punishOk = false;
            if (opening == 3)
            {
                if (TryUltimate(self, opp, foe, dist, true)) { RunAct(self, opp, foe, dist, ref intent); return true; }
                int tech = Next() < 0.5f * Settings.TechniqueUse ? PickTechnique(self, dist, true) : -1;
                if (tech >= 0) { BeginTechnique(tech); }
                else BeginHeavy(false);
            }
            else if (opening == 2) StartChain(self, dist, 3);
            else StartChain(self, dist, 2);
            RunAct(self, opp, foe, dist, ref intent);
            return true;
        }

        void Decide(in FighterView self, in FighterView opp, in FighterView foe, float dist)
        {
            float p2 = _isBoss && self.PhaseTwoReached ? 1f : 0f;
            _decideTimer = Range(Settings.DecisionMin, Settings.DecisionMax) * (1f - 0.3f * p2);
            if (_act != Act.Idle) return;

            if (Next() < Settings.Mistake) { _decideTimer += Range(0.3f, 0.6f); return; }

            float reach = self.AttackReach;

            // Boss en phase 2 : attaque signature (technique 2) télégraphée.
            if (p2 > 0f && TryBossSignature(self, dist)) return;

            if (TryUltimate(self, opp, foe, dist, false)) return;

            // Contre-attaque après une substitution.
            if (_counter)
            {
                _counter = false;
                if (dist <= reach + 0.6f && Level != AiLevel.Easy) { StartChain(self, dist, 3); return; }
            }

            bool melee = dist <= reach + 0.15f;
            bool pressure = _stallTime > Settings.StallLimit;
            float aggression = Math.Min(1f, Settings.Aggression * (1f + 0.4f * p2));
            if (pressure) aggression = Math.Max(aggression, 0.85f);

            if (Style.KeepAway && !pressure)
            {
                DecideKeepAway(self, foe, dist, aggression);
                return;
            }

            if (!melee)
            {
                if (dist > reach + 1.2f && dist < reach + 6f && ReadyToDash(self) && Next() < Math.Max(Style.DashIn, pressure ? 0.6f : 0f) * aggression)
                {
                    StartDashIn(self, dist <= reach + 4f ? 2 + (int)(Next() * Math.Max(1, Style.ChainMax - 1)) : 0);
                    return;
                }
                if (TryTechniqueNow(self, foe, dist)) return;
                if (dist < reach + 2.5f && Next() < Style.Feint * aggression) { _dashSign = SideTowardCenter(self); Begin(Act.Feint, 0.45f); return; }
                if (Style.GuardStance > 0f && dist < reach + 1.8f && foe.State == FighterState.Dash) StartGuardStance(0.6f);
                return;
            }

            // Au contact.
            if (Next() > Math.Max(Style.MeleeEngage, pressure ? 0.8f : 0f) * aggression)
            {
                if (Next() < Style.GuardStance) StartGuardStance(Range(0.4f, 0.9f));
                return;
            }
            if (foe.IsGuarding && Next() < Settings.HeavyVsGuard) { BeginHeavy(false); return; }
            if (TryTechniqueNow(self, foe, dist)) return;
            if (Next() < Style.HeavyChance) { BeginHeavy(Next() < 0.5f); return; }
            StartChain(self, dist, 2 + (int)(Next() * Math.Max(1, Style.ChainMax - 1)));
        }

        void DecideKeepAway(in FighterView self, in FighterView foe, float dist, float aggression)
        {
            float reach = self.AttackReach;
            if (dist < Style.RangeMin)
            {
                // L'adversaire est entré dans la zone de confort : zone/technique si c'est sûr, sinon on se dégage.
                if (TryTechniqueNow(self, foe, dist)) return;
                bool foeFree = foe.State == FighterState.Neutral || foe.State == FighterState.Guard || foe.State == FighterState.Dash
                    || (foe.Phase != AttackPhase.None && foe.Phase != AttackPhase.Recovery);
                if (dist <= reach + 1.4f && foeFree && ReadyToDash(self) && Next() < Math.Min(1f, 0.5f + Style.DashAwayAfterChain) * Settings.Dodge + 0.2f)
                {
                    StartDashAway(self);
                    return;
                }
                if (dist <= reach + 0.15f && Next() < Style.MeleeEngage * aggression) { StartChain(self, dist, 2); return; }
                Begin(Act.Retreat, Range(0.3f, 0.6f));
                return;
            }
            if (dist <= Style.RangeMax + 2f)
            {
                TryTechniqueNow(self, foe, dist);
                return;
            }
            // Trop loin : on se rapproche (mouvement par défaut).
        }

        void StartGuardStance(float duration)
        {
            if (_guardMode != GuardMode.None) return;
            _guardMode = GuardMode.Hold;
            _guardTimer = duration;
        }

        void StartChain(in FighterView self, float dist, int taps)
        {
            int max = Math.Max(1, _stats.LightChain.Length);
            if (taps > max) taps = max;
            if (taps < 1) taps = 1;
            _tapsPlanned = taps;
            _tapsDone = 0;
            _tapTimer = 0f;
            _actSlot = Next() < Settings.Cancel * Style.CancelChance ? PickTechnique(self, dist, true) : -1;
            Begin(Act.Chain);
        }

        void BeginHeavy(bool withPress)
        {
            _heavyPress = withPress;
            Begin(Act.Heavy);
        }

        void BeginTechnique(int slot)
        {
            _actSlot = slot;
            Begin(Act.Technique);
        }

        void StartDashIn(in FighterView self, int taps)
        {
            _dashKind = DashKind.In;
            _dashAttack = taps > 0;
            _tapsPlanned = taps;
            _tapsDone = 0;
            _actSlot = -1;
            Begin(Act.Dash, 0.3f);
        }

        void StartDashAway(in FighterView self)
        {
            _dashKind = DashKind.Away;
            _dashSign = SideTowardCenter(self);
            _dashAttack = false;
            _tapsPlanned = 0;
            Begin(Act.Dash, 0.3f);
        }

        bool ReadyToDash(in FighterView self) => self.Stamina >= _stats.DashStaminaCost + 2f;

        bool TryBossSignature(in FighterView self, float dist)
        {
            if (_telegraphCooldown > 0f) return false;
            TechniqueDef def = Techniques[1];
            if (def == null || !self.TechniqueReady(1)) return false;
            if (Fit(def, dist, self.AttackReach) < 0.9f) return false;
            _actSlot = 1;
            Begin(Act.Telegraph, Range(0.6f, 0.8f));
            return true;
        }

        // --- Techniques ---

        bool TryTechniqueNow(in FighterView self, in FighterView foe, float dist)
        {
            if (self.TechniqueReadyMask == 0) return false;
            float chance = Style.TechniqueChance * Settings.TechniqueUse;
            float er = self.EnergyRatio;
            chance *= 0.6f + 0.8f * er;
            if (Next() > chance) return false;
            int slot = PickTechnique(self, dist, true);
            if (slot < 0) return false;
            // Une technique à départ lent lancée sous le nez d'un adversaire libre se fait punir : les bons niveaux s'en abstiennent.
            if (!IsSafeToStart(Techniques[slot], foe, dist) && Next() < Settings.Safety) return false;
            BeginTechnique(slot);
            return true;
        }

        /// <summary>Vrai si l'adversaire ne peut pas interrompre le départ de la technique (loin, ou incapable d'agir à temps).</summary>
        static bool IsSafeToStart(TechniqueDef def, in FighterView foe, float dist)
        {
            if (def.Startup <= 0.22f) return true;
            if (dist > foe.AttackReach + 1.4f) return true;
            switch (foe.State)
            {
                case FighterState.Hitstun:
                case FighterState.GuardBroken:
                case FighterState.Knockdown:
                case FighterState.Substitute:
                    return true;
                case FighterState.Attack:
                case FighterState.HeavyAttack:
                case FighterState.Technique:
                case FighterState.Ultimate:
                    return foe.Phase == AttackPhase.Recovery;
                default:
                    return false;
            }
        }

        int PickTechnique(in FighterView self, float dist, bool requireGood)
        {
            int bestSlot = -1;
            float best = 0f;
            for (int s = 0; s < FighterModel.TechniqueSlots; s++)
            {
                TechniqueDef def = Techniques[s];
                if (def == null || !self.TechniqueReady(s)) continue;
                float fit = Fit(def, dist, self.AttackReach);
                if (requireGood && fit < 0.5f) continue;
                if (fit <= 0f) continue;
                float score = fit * (0.6f + Next());
                if (score > best) { best = score; bestSlot = s; }
            }
            return bestSlot;
        }

        static float Fit(TechniqueDef def, float dist, float reach)
        {
            switch (def.Kind)
            {
                case TechniqueKind.Projectile:
                    if (dist < 2.2f) return 0.6f;
                    return dist <= def.Range * 0.85f ? 1f : 0f;
                case TechniqueKind.Zone:
                    return dist <= def.Range + 0.2f ? 1f : 0f;
                default:
                    if (dist > def.Range) return 0f;
                    if (def.Teleport) return dist >= reach ? 1f : 0.5f;
                    return dist >= reach * 0.8f ? 1f : 0.7f;
            }
        }

        // --- Ultime ---

        bool TryUltimate(in FighterView self, in FighterView opp, in FighterView foe, float dist, bool forced)
        {
            if (!self.UltimateReady || Ultimate == null || opp.Invulnerable) return false;
            if (Fit(Ultimate, dist, self.AttackReach) < 0.5f) return false;
            // Bonne fenêtre : l'adversaire est immobilisé assez longtemps pour que le départ de l'ultime ne soit pas interrompu.
            float openFor = OpenTime(foe);
            bool window = openFor >= Ultimate.Startup * 0.85f
                || (foe.IsGuarding && foe.StateTime > 0.4f);
            bool safe = window || dist > foe.AttackReach + 1.0f + 6f * Ultimate.Startup;
            bool fair = !foe.IsWindingUp && foe.Phase != AttackPhase.Active;
            bool go;
            switch (Level)
            {
                case AiLevel.Easy: go = Next() < Settings.UltimateRate; break;
                case AiLevel.Hard:
                    go = window || safe
                        || (fair && _ultimateReadyTime > Settings.UltimateWait && Next() < 0.3f)
                        || _ultimateReadyTime > Settings.UltimateWait * 2.5f;
                    break;
                default: go = Next() < (window ? 0.9f : safe ? 0.7f : fair ? 0.2f : 0f); break;
            }
            if (forced && Level != AiLevel.Easy) go = true;
            if (!go) return false;
            Begin(Act.Ultimate);
            return true;
        }

        /// <summary>Durée estimée (s) pendant laquelle l'adversaire ne peut ni frapper ni esquiver : garde brisée, récupération longue.</summary>
        float OpenTime(in FighterView foe)
        {
            float age = foe.StateTime + _delaySeconds;
            switch (foe.State)
            {
                case FighterState.GuardBroken:
                    return Math.Max(0f, _stats.GuardBreakStunSeconds - age);
                case FighterState.HeavyAttack:
                    if (foe.Phase != AttackPhase.Recovery) return 0f;
                    return Math.Max(0f, (_opponent != null ? _opponent.Stats.HeavyAttack.Total : 0.9f) - age);
                case FighterState.Technique:
                case FighterState.Ultimate:
                {
                    if (foe.Phase != AttackPhase.Recovery) return 0f;
                    TechniqueDef def = Roster.FindTechnique(foe.ActiveTechniqueId);
                    return def == null ? 0.3f : Math.Max(0f, def.Total - age);
                }
                case FighterState.Attack:
                    return foe.Phase == AttackPhase.Recovery ? 0.15f : 0f;
                default:
                    return 0f;
            }
        }

        // =====================================================================================================
        // Déplacement
        // =====================================================================================================

        void IdleMovement(in FighterView self, in FighterView opp, float dist, ref FighterIntent intent)
        {
            _lastSelf = self;
            float reach = self.AttackReach;
            bool pressure = _stallTime > Settings.StallLimit;
            float hi = Style.RangeMax > 0f && !pressure ? Style.RangeMax : reach - 0.2f;
            float lo = pressure ? 0f : Style.RangeMin;
            if (dist > hi)
            {
                intent.MoveY = 1f;
                intent.MoveX = _strafe * 0.3f;
            }
            else if (dist < lo)
            {
                RetreatMove(self, ref intent, 1f);
            }
            else
            {
                intent.MoveX = _strafe * 0.7f;
                if (lo == 0f && dist > reach * 0.9f) intent.MoveY = 0.4f;
            }
        }

        void RetreatMove(in FighterView self, ref FighterIntent intent, float strength)
        {
            Planar back = -self.Facing;
            Planar p = self.Position;
            float lim = _arenaHalf - 1.6f;
            bool wallBehind = (back.X > 0.3f && p.X > lim) || (back.X < -0.3f && p.X < -lim)
                || (back.Z > 0.3f && p.Z > lim) || (back.Z < -0.3f && p.Z < -lim);
            if (wallBehind)
            {
                intent.MoveY = -0.2f * strength;
                intent.MoveX = SideTowardCenter(self) * strength;
            }
            else
            {
                intent.MoveY = -strength;
                intent.MoveX = _strafe * 0.4f;
            }
        }

        static float SideTowardCenter(in FighterView self)
        {
            Planar toCenter = new Planar(-self.Position.X, -self.Position.Z);
            return Planar.Dot(self.Facing.Right, toCenter) >= 0f ? 1f : -1f;
        }
    }
}
