using ShonenClash.Core;
using ShonenClash.Game.Art;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Combat;
using ShonenClash.Game.Visual;
using UnityEngine;

namespace ShonenClash.Game
{
    /// <summary>
    /// Enveloppe Unity d'un <see cref="FighterModel"/> : corps de gameplay (CharacterController), mannequin procédural
    /// animé par poses (<see cref="IFighterAnimator"/>), aura d'énergie, traînée de dash, sons d'état.
    ///
    /// Deux modes :
    /// - simulation (défaut) : <see cref="MatchManager"/> tique le noyau, puis appelle <see cref="ApplyMotion"/> (déplacement,
    ///   téléportation) et chaque frame <see cref="UpdateVisual"/> ;
    /// - piloté de l'extérieur (client PvP) : <see cref="ApplyExternalState"/> fournit l'état reçu du réseau, sans simulation.
    ///
    /// Le HUD lit les propriétés d'affichage (<see cref="Hp"/>, <see cref="Energy"/>…) qui suivent le mode courant.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FighterController : MonoBehaviour
    {
        /// <summary>Épaisseur du contour toon des mannequins (0 = pas de contour, économise une passe par sous-maillage).</summary>
        public static float OutlineWidth = 0.018f;
        /// <summary>Vrai = toutes les pièces du mannequin projettent une ombre (plus coûteux).</summary>
        public static bool FullShadows;

        const float Gravity = 25f;
        const float GetUpSeconds = 0.7f;

        // ------------------------------------------------------------------ identité

        public FighterModel Model { get; private set; }
        public CharacterData Data { get; private set; }
        public string CharacterId => Data != null ? Data.Id : (Model != null ? Model.CharacterId : string.Empty);
        public string DisplayName { get; private set; }
        /// <summary>Couleur d'énergie (univers) : auras, projectiles, impacts.</summary>
        public Color EnergyColor { get; private set; }
        /// <summary>Couleur d'interface lisible dérivée de l'énergie (portrait, barres).</summary>
        public Color UiColor { get; private set; }
        /// <summary>0 = A (P1), 1 = B (P2).</summary>
        public int Slot { get; private set; }
        public IIntentSource Source { get; set; }
        public FighterController Target { get; set; }
        public MannequinRig Rig { get; private set; }
        public IFighterAnimator Animator { get; private set; }
        public bool ExternallyDriven { get; private set; }
        /// <summary>Position du corps avant la dernière téléportation (substitution, ruée téléportée, reset de manche).</summary>
        public Vector3 LastTeleportFrom { get; private set; }
        public float Height => _height;
        public Vector3 ChestPosition => transform.position + Vector3.up * (_height * 0.62f);
        public Vector3 HandPosition => Rig != null && Rig.HandR != null ? Rig.HandR.position : ChestPosition + transform.forward * 0.5f;

        // ------------------------------------------------------------------ affichage (HUD, réseau)

        public FighterState State => ExternallyDriven ? _ext.State : (Model != null ? Model.State : FighterState.Neutral);
        /// <summary>Phase du coup ou de la technique en cours (suit le mode courant).</summary>
        public AttackPhase Phase => ExternallyDriven ? _ext.Phase : (Model != null ? Model.Phase : AttackPhase.Startup);
        /// <summary>Index du coup dans la chaîne légère (-1 si inconnu côté client PvP).</summary>
        public int ComboIndex => ExternallyDriven ? _ext.ComboIndex : (Model != null ? Model.ComboIndex : -1);
        /// <summary>
        /// Fenêtre d'enchaînement ouverte : coup léger en phase active ou de récupération, avec une suite possible dans la chaîne
        /// (même condition que le noyau pour accepter l'appui suivant). Lu par le clignotement du bouton ATK.
        /// </summary>
        public bool ComboChainOpen
        {
            get
            {
                if (Model == null || State != FighterState.Attack || Phase == AttackPhase.Startup) return false;
                int i = ComboIndex;
                AttackStep[] chain = Model.Stats.LightChain;
                return i >= 0 && chain != null && i + 1 < chain.Length;
            }
        }
        /// <summary>Vrai pendant la charge d'un ultime (startup, puis plan rapproché de la cinématique).</summary>
        public bool IsChargingUltimate =>
            (State == FighterState.Ultimate && Phase == AttackPhase.Startup && !_cinematicOverride)
            || (_cinematicOverride && _cinematicAction == MannequinAction.UltimateCharge);
        public float Hp => ExternallyDriven ? _ext.Hp : (Model != null ? Model.Hp : 0f);
        public float MaxHp => Model != null ? Model.Stats.MaxHp : 1f;
        public float HpRatio => MaxHp > 0f ? Mathf.Clamp01(Hp / MaxHp) : 0f;
        public float Energy => ExternallyDriven ? _ext.Energy : (Model != null ? Model.Energy : 0f);
        public float EnergyMax => Model != null ? Model.Stats.EnergyMax : 100f;
        public float EnergyRatio => EnergyMax > 0f ? Mathf.Clamp01(Energy / EnergyMax) : 0f;
        /// <summary>Jauge d'ultime 0..3 (fractionnaire).</summary>
        public float UltimateGauge => ExternallyDriven ? _ext.Ultimate : (Model != null ? Model.UltimateGauge : 0f);
        public bool UltimateReady => Model != null && Model.Ultimate != null && UltimateGauge >= FighterModel.UltimateBarsMax - 1e-3f;
        /// <summary>Remplissage de la jauge de garde 0..1 (0 côté client PvP : non transmis).</summary>
        public float GuardRatio => ExternallyDriven || Model == null || Model.Stats.GuardGaugeMax <= 0f ? 0f : Mathf.Clamp01(Model.GuardGauge / Model.Stats.GuardGaugeMax);
        public int ComboCount => ExternallyDriven ? _ext.Combo : (Model != null ? Model.ComboCount : 0);
        public ComboRank ComboRank => ExternallyDriven ? ComboRanks.Evaluate(_ext.Combo, 0f) : (Model != null ? Model.ComboRank : ComboRank.None);

        public TechniqueDef GetTechnique(int slot) => Model != null && slot >= 0 && slot < FighterModel.TechniqueSlots ? Model.Equipped[slot] : null;
        public float TechniqueCost(int slot) => Model != null ? Model.TechniqueCost(GetTechnique(slot)) : 0f;
        /// <summary>Vrai si la technique existe et que l'énergie suffit (le bouton est grisé sinon).</summary>
        public bool TechniqueAffordable(int slot)
        {
            TechniqueDef t = GetTechnique(slot);
            return t != null && Energy >= TechniqueCost(slot) - 1e-3f;
        }

        // ------------------------------------------------------------------ état interne

        struct ExternalState
        {
            public Planar Facing;
            public FighterState State;
            public AttackPhase Phase;
            public float Hp, Energy, Ultimate, StateTime;
            public int Combo, ComboIndex;
            public string TechniqueId;
        }

        CharacterController _cc;
        float _height = 1.8f;
        float _vy;
        ExternalState _ext;
        float _extClock;
        Vector3 _lastVisualPos;
        Vector3 _extVelocity;

        Renderer _aura;
        float _auraLevel, _auraApplied = -1f, _auraBurst;
        bool _phaseTwoAura;
        TrailRenderer _trail;
        Material _trailMaterial;

        FighterState _prevState;
        AttackPhase _prevPhase;
        int _prevComboIndex = -1;
        bool _strikeLanded;
        float _getUpTimer;
        float _pendingImpulse;
        bool _pendingBlocked;
        bool _teleportedVisual;
        bool _snapRotation = true;

        bool _cinematicOverride;
        MannequinAction _cinematicAction;
        bool _cinematicAura;
        bool _victory;

        // Ressenti (FeelDirector) : retard visuel du mannequin pendant un gel ou un ralenti, anneau de charge, traits de vitesse.
        Transform _rigRoot;
        Vector3 _visualOffset, _lastBodyPos;
        bool _offsetApplied;
        FeelVfx.ChargeRing _chargeRing;
        float _streakAccumulator;

        // ------------------------------------------------------------------ construction

        /// <summary>
        /// Crée un combattant à <paramref name="position"/> (pieds au sol). <paramref name="data"/> peut être null (perso hors roster) :
        /// la silhouette retombe alors sur un mannequin neutre teinté.
        /// </summary>
        public static FighterController Create(string goName, int slot, CharacterData data, FighterModel model, string displayName,
            Vector3 position, Material baseMaterial)
        {
            var go = new GameObject(goName);
            go.transform.position = position;
            var cc = go.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 1f, 0f);
            cc.height = 2f;
            cc.radius = model != null ? model.Stats.Radius : 0.5f;
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.3f;
            cc.minMoveDistance = 0f;
            var fc = go.AddComponent<FighterController>();
            fc.Init(slot, data, model, displayName, baseMaterial);
            return fc;
        }

        void Init(int slot, CharacterData data, FighterModel model, string displayName, Material baseMaterial)
        {
            Slot = slot;
            Data = data;
            Model = model;
            _cc = GetComponent<CharacterController>();
            DisplayName = !string.IsNullOrEmpty(displayName) ? displayName
                : data != null ? data.DisplayName
                : model != null ? model.Name : "Combattant";
            EnergyColor = CombatPalette.EnergyOf(data);
            UiColor = CombatPalette.UiTint(EnergyColor);

            // Mannequin : les matériaux du rig sont des copies du matériau de base ; on lui passe un gabarit toon
            // (contour compris) pour que chaque emplacement de couleur soit cel-shadé. Repli URP Lit si le shader manque.
            MannequinLook look = CharacterLook.ForId(CharacterId, EnergyColor);
            Material template = ToonMaterials.Toon(Color.white, null, OutlineWidth, baseMaterial);
            ToonMaterials.SetOutlineColor(template, new Color(0.04f, 0.03f, 0.07f, 1f));
            Rig =MannequinRig.Create(transform, look, template != null ? template : baseMaterial);
            if (template != null) Destroy(template);
            _height = Rig != null ? Rig.Height : 1.8f;
            if (Rig != null)
            {
                Animator = MannequinAnimator.Attach(Rig);
                TrimRenderCost(Rig);
            }

            _aura = AuraFactory.Attach(transform, EnergyColor, 1.6f, new Vector3(0f, _height * 0.55f, 0f),
                new Vector3(1.6f, _height * 1.35f, 1.6f), baseMaterial);
            _aura.gameObject.SetActive(false);

            var trailHost = new GameObject("DashTrail");
            trailHost.transform.SetParent(transform, false);
            trailHost.transform.localPosition = new Vector3(0f, _height * 0.55f, 0f);
            _trail = HitVfx.AttachDashTrail(trailHost, EnergyColor, 0.22f, 0.6f, baseMaterial);
            _trailMaterial = _trail != null ? _trail.sharedMaterial : null;

            _chargeRing = new FeelVfx.ChargeRing(transform, EnergyColor, baseMaterial);
            _rigRoot = Rig != null && Rig.transform != transform ? Rig.transform : null;

            _prevState = model != null ? model.State : FighterState.Neutral;
            _lastVisualPos = transform.position;
            _lastBodyPos = transform.position;
            LastTeleportFrom = transform.position;
        }

        void OnDestroy()
        {
            if (_trailMaterial != null) Destroy(_trailMaterial);
            if (_chargeRing != null) _chargeRing.Dispose();
        }

        /// <summary>
        /// Budget de draw calls (≤ 100 par frame) : seuls le bassin, le torse, la tête et les cuisses projettent une ombre
        /// (sauf <see cref="FullShadows"/>), et le contour toon est retiré des petites pièces (yeux, chaussures, accessoires),
        /// soit environ 40 draw calls par mannequin au lieu de 60.
        /// </summary>
        static void TrimRenderCost(MannequinRig rig)
        {
            var renderers = rig.Renderers;
            for (int i = 0; i < renderers.Count; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (!FullShadows)
                {
                    Transform t = r.transform;
                    bool caster = t == rig.GetJoint(MannequinJoint.Pelvis) || t == rig.GetJoint(MannequinJoint.Torso)
                                  || t == rig.GetJoint(MannequinJoint.Head) || t == rig.GetJoint(MannequinJoint.HipL)
                                  || t == rig.GetJoint(MannequinJoint.HipR);
                    if (!caster) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                Material[] mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    string n = mat.name;
                    if (n.EndsWith("Eyes") || n.EndsWith("Shoes") || n.EndsWith("Accent") || n.EndsWith("Accent2")
                        || n.EndsWith("Metal") || n.EndsWith("Dark"))
                        ToonMaterials.SetOutline(mat, 0f);
                }
            }
        }

        public static Planar ToPlanar(Vector3 p) => new Planar(p.x, p.z);

        // ------------------------------------------------------------------ simulation

        public FighterIntent SampleIntent(float dt)
        {
            if (Source == null || Target == null || Model == null || Target.Model == null) return FighterIntent.None;
            return Source.Sample(Model.View, Target.Model.View, dt);
        }

        /// <summary>Après le tick du modèle : déplace le corps (ou le téléporte) et renvoie la position atteinte au modèle.</summary>
        public void ApplyMotion(float dt)
        {
            if (ExternallyDriven || Model == null || _cc == null) return;
            if (Model.TeleportedThisTick)
            {
                LastTeleportFrom = transform.position;
                bool was = _cc.enabled;
                _cc.enabled = false;
                transform.position = new Vector3(Model.Position.X, transform.position.y, Model.Position.Z);
                _cc.enabled = was;
                _vy = 0f;
                _teleportedVisual = true;
                return;
            }
            var v = new Vector3(Model.Velocity.X, 0f, Model.Velocity.Z);
            _vy = _cc.isGrounded ? -2f : _vy - Gravity * dt;
            v.y = _vy;
            _cc.Move(v * dt);
            Model.SetPosition(ToPlanar(transform.position));
        }

        // ------------------------------------------------------------------ pilotage externe (client PvP)

        /// <summary>
        /// Pilote le visuel sans simulation (état reçu de l'hôte, déjà interpolé). Passe le contrôleur en mode externe
        /// (CharacterController désactivé). <paramref name="combo"/> = compteur de combo affiché ; les paramètres optionnels
        /// affinent l'animation : index du coup dans la chaîne, temps dans l'état (sinon horloge locale), technique active.
        /// </summary>
        public void ApplyExternalState(Planar pos, Planar facing, FighterState state, AttackPhase phase, float hp, float energy,
            float ultimate, int combo, int comboIndex = -1, float stateTime = -1f, string activeTechniqueId = null)
        {
            if (!ExternallyDriven) SetExternallyDriven(true);
            if (state != _ext.State || (state == FighterState.Attack && comboIndex != _ext.ComboIndex)) _extClock = 0f;
            _ext.Facing = facing;
            _ext.State = state;
            _ext.Phase = phase;
            _ext.Hp = hp;
            _ext.Energy = energy;
            _ext.Ultimate = ultimate;
            _ext.Combo = combo;
            _ext.ComboIndex = comboIndex;
            _ext.StateTime = stateTime;
            _ext.TechniqueId = activeTechniqueId;

            var target = new Vector3(pos.X, transform.position.y, pos.Z);
            if ((target - transform.position).sqrMagnitude > 9f)
            {
                LastTeleportFrom = transform.position;
                _teleportedVisual = true;
            }
            transform.position = target;
            if (Model != null) Model.SetPosition(pos);
        }

        /// <summary>Bascule entre simulation locale et pilotage externe.</summary>
        public void SetExternallyDriven(bool external)
        {
            ExternallyDriven = external;
            if (_cc != null) _cc.enabled = !external;
            if (external && Model != null)
            {
                _ext.State = Model.State;
                _ext.Hp = Model.Hp;
                _ext.Energy = Model.Energy;
                _ext.Ultimate = Model.UltimateGauge;
                _ext.Facing = Model.Facing;
                _ext.ComboIndex = -1;
                _ext.StateTime = -1f;
            }
        }

        // ------------------------------------------------------------------ retours de combat (appelés par le routeur d'événements)

        /// <summary>Coup reçu : secousse + flash pendant une frame d'animation.</summary>
        public void NotifyHit(bool blocked, float strength = 1f)
        {
            if (strength > _pendingImpulse) _pendingImpulse = strength;
            _pendingBlocked = blocked;
        }

        /// <summary>Le coup en cours a touché (évite le « whoosh » de coup dans le vide).</summary>
        public void NotifyStrikeLanded() { _strikeLanded = true; }

        /// <summary>Allume brièvement l'aura (lancement de technique).</summary>
        public void BurstAura(float seconds) { if (seconds > _auraBurst) _auraBurst = seconds; }

        /// <summary>Aura permanente légère (boss en phase 2).</summary>
        public void SetPhaseTwoAura(bool on) { _phaseTwoAura = on; }

        /// <summary>Pose imposée pendant la cinématique d'ultime (l'état noyau est gelé).</summary>
        public void SetCinematicOverride(bool active, MannequinAction action = MannequinAction.Idle, bool aura = false)
        {
            _cinematicOverride = active;
            _cinematicAction = action;
            _cinematicAura = active && aura;
        }

        /// <summary>Pose de victoire (fin de manche) ; annulée au début de la manche suivante.</summary>
        public void SetVictoryPose(bool on) { _victory = on; }

        // ------------------------------------------------------------------ visuel (chaque frame, appelé par MatchManager)

        public void UpdateVisual(float dt)
        {
            if (Model == null) return;

            // Horloge visuelle du ressenti : 0 pendant un hit-stop (pose figée), 0,3 pendant le ralenti de K.O.
            // La simulation n'est pas concernée : seul le rendu du mannequin est gelé ou ralenti.
            float vscale = FeelSettings.Active ? FeelDirector.VisualScale : 1f;
            if (vscale <= 0f && _pendingImpulse <= 0f && !_teleportedVisual)
            {
                if (ExternallyDriven) _extClock += dt;
                _lastVisualPos = transform.position;
                UpdateVisualOffset(dt, 0f);
                return;
            }
            // Pas d'animation : 0 à la première frame d'un gel (le flash de coup s'allume, la pose ne bouge pas).
            float adt = dt * vscale;

            FighterState state;
            AttackPhase phase;
            float stateTime;
            int comboIndex;
            TechniqueDef tech;
            Planar velocity, facing;

            Vector3 pos = transform.position;
            if (ExternallyDriven)
            {
                _extClock += dt;
                state = _ext.State;
                phase = _ext.Phase;
                stateTime = _ext.StateTime >= 0f ? _ext.StateTime : _extClock;
                comboIndex = _ext.ComboIndex;
                tech = FindTechnique(_ext.TechniqueId);
                if (dt > 1e-5f && !_teleportedVisual)
                {
                    Vector3 v = (pos - _lastVisualPos) / dt;
                    _extVelocity = Vector3.Lerp(_extVelocity, v, 1f - Mathf.Exp(-15f * dt));
                }
                velocity = new Planar(_extVelocity.x, _extVelocity.z);
                facing = _ext.Facing;
            }
            else
            {
                state = Model.State;
                phase = Model.Phase;
                stateTime = Model.StateTime;
                comboIndex = Model.ComboIndex;
                tech = Model.ActiveTechnique;
                velocity = Model.Velocity;
                facing = Model.Facing;
            }
            _lastVisualPos = pos;

            // --- Progression du coup / de la technique ------------------------
            AttackPhase animPhase = phase;
            float phaseProgress = 0f;
            switch (state)
            {
                case FighterState.Attack:
                {
                    AttackStep[] chain = Model.Stats.LightChain;
                    if (chain != null && chain.Length > 0)
                    {
                        int i = Mathf.Clamp(comboIndex, 0, chain.Length - 1);
                        MannequinActionMapper.PhaseOf(stateTime, chain[i], out animPhase, out phaseProgress);
                    }
                    break;
                }
                case FighterState.HeavyAttack:
                    MannequinActionMapper.PhaseOf(stateTime, Model.Stats.HeavyAttack, out animPhase, out phaseProgress);
                    break;
                case FighterState.Technique:
                case FighterState.Ultimate:
                    if (tech != null) MannequinActionMapper.PhaseOf(stateTime, tech, out animPhase, out phaseProgress);
                    break;
            }

            // --- Transitions : sons, relevée, coups dans le vide --------------
            if (state != _prevState) OnStateChanged(_prevState, state);
            bool striking = state == FighterState.Attack || state == FighterState.HeavyAttack;
            if (striking && comboIndex != _prevComboIndex) _strikeLanded = false;
            if (striking && _prevPhase == AttackPhase.Active && animPhase == AttackPhase.Recovery && !_strikeLanded)
                AudioDirector.Sfx(SfxId.Whoosh, 0.45f);
            _prevState = state;
            _prevPhase = animPhase;
            _prevComboIndex = comboIndex;

            // --- Entrée d'animation ---------------------------------------------
            TechniqueKind kind = tech != null ? tech.Kind : TechniqueKind.Projectile;
            AnimatorInput input = MannequinActionMapper.FromState(state, comboIndex, animPhase, phaseProgress, kind, state == FighterState.Guard);
            float speed = velocity.Magnitude;
            if (_getUpTimer > 0f)
            {
                if (state != FighterState.Neutral || speed > 1.5f) _getUpTimer = 0f;
                else _getUpTimer -= adt;
            }

            if (_cinematicOverride) { input.Action = _cinematicAction; input.ActionProgress = -1f; }
            else if (_victory && state != FighterState.Dead) { input.Action = MannequinAction.Victory; input.ActionProgress = -1f; }
            else if (_getUpTimer > 0f) { input.Action = MannequinAction.GetUp; input.ActionProgress = -1f; }

            input.LocalForward = Planar.Dot(velocity, facing);
            input.LocalRight = Planar.Dot(velocity, facing.Right);
            input.Grounded = true;
            if (_pendingImpulse > 0f)
            {
                input.HitImpulse = _pendingImpulse;
                input.HitWasBlocked = _pendingBlocked;
                _pendingImpulse = 0f;
            }
            if (Animator != null) Animator.Apply(in input, adt);

            // --- Orientation ----------------------------------------------------
            if (facing.Magnitude > 1e-4f)
            {
                Quaternion target = Quaternion.LookRotation(new Vector3(facing.X, 0f, facing.Z), Vector3.up);
                transform.rotation = _snapRotation || _teleportedVisual ? target
                    : Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-30f * adt));
                _snapRotation = false;
            }

            // --- Aura -------------------------------------------------------------
            if (_auraBurst > 0f) _auraBurst -= adt;
            float auraTarget = _cinematicAura ? 2.4f
                : state == FighterState.Ultimate ? 1.9f
                : _auraBurst > 0f ? 1.4f
                : _phaseTwoAura ? 0.7f
                : 0f;
            if (FeelSettings.Active && state != FighterState.Dead)
            {
                float fromEnergy = EnergyAuraLevel(EnergyRatio);
                if (fromEnergy > auraTarget) auraTarget = fromEnergy;
            }
            _auraLevel = Mathf.MoveTowards(_auraLevel, auraTarget, adt * 7f);
            if (_aura != null)
            {
                bool on = _auraLevel > 0.02f;
                if (_aura.gameObject.activeSelf != on) _aura.gameObject.SetActive(on);
                if (on && Mathf.Abs(_auraLevel - _auraApplied) > 0.03f)
                {
                    AuraFactory.SetEnergy(_aura, EnergyColor, _auraLevel);
                    _auraApplied = _auraLevel;
                }
            }

            // --- Traînée de dash ------------------------------------------------
            if (_trail != null)
            {
                if (_teleportedVisual) _trail.Clear();
                bool rushing = (state == FighterState.Technique || state == FighterState.Ultimate)
                               && kind == TechniqueKind.Rush && animPhase == AttackPhase.Startup;
                bool emit = !_cinematicOverride && (state == FighterState.Dash || state == FighterState.Substitute || rushing);
                if (_trail.emitting != emit) _trail.emitting = emit;

                // Traits de vitesse autour du corps pendant les ruées.
                if (emit && FeelSettings.Active && adt > 0f && FeelVfx.Instance != null)
                    FeelVfx.Instance.EmitStreaks(transform.position, _height, new Vector3(velocity.X, 0f, velocity.Z), EnergyColor,
                        FeelSettings.StreakRate, adt, ref _streakAccumulator);
            }

            // --- Charge d'ultime : anneau pulsant au sol ---------------------------
            if (_chargeRing != null)
                _chargeRing.Update(FeelSettings.Active && state != FighterState.Dead && IsChargingUltimate, adt,
                    FeelSettings.ChargeRingPeriod, FeelSettings.ChargeRingFrom, FeelSettings.ChargeRingTo);

            UpdateVisualOffset(dt, vscale);
            _teleportedVisual = false;
        }

        /// <summary>Intensité d'aura liée à l'énergie (0..100) : éteinte sous le seuil, puis croissante, pulsée au plein.</summary>
        static float EnergyAuraLevel(float ratio)
        {
            float threshold = FeelSettings.AuraEnergyThreshold;
            if (ratio < threshold) return 0f;
            float k = threshold < 1f ? (ratio - threshold) / (1f - threshold) : 1f;
            float level = Mathf.Lerp(FeelSettings.AuraEnergyMin, FeelSettings.AuraEnergyMax, k);
            if (ratio >= 0.999f) level += FeelSettings.AuraFullPulse * (0.5f + 0.5f * Mathf.Sin(Time.time * 9f));
            return level;
        }

        /// <summary>
        /// Retard visuel du mannequin sur le corps de gameplay : pendant un gel (échelle 0) le mannequin reste sur place pendant
        /// que le corps simulé continue ; pendant le ralenti, il n'avance qu'au rythme de l'échelle ; ensuite il rattrape le corps
        /// en douceur. Remis à zéro sur une téléportation (substitution, reset de manche) ou si le ressenti est coupé.
        /// </summary>
        void UpdateVisualOffset(float dt, float vscale)
        {
            if (_rigRoot == null) return;
            Vector3 body = transform.position;
            Vector3 delta = body - _lastBodyPos;
            _lastBodyPos = body;
            if (!FeelSettings.Active || _teleportedVisual || delta.sqrMagnitude > 4f) _visualOffset = Vector3.zero;
            else
            {
                _visualOffset -= delta * (1f - vscale);
                // Rattrapage franc à vitesse normale, très doux pendant le ralenti (sinon le ralenti ne se verrait pas).
                float catchUp = vscale >= 0.999f ? 1f : vscale * vscale * 0.5f;
                if (catchUp > 0f && dt > 0f) _visualOffset *= Mathf.Exp(-FeelSettings.VisualCatchUp * catchUp * dt);
                float m = _visualOffset.sqrMagnitude;
                if (m > 2.25f) _visualOffset *= 1.5f / Mathf.Sqrt(m);
                else if (m < 1e-6f) _visualOffset = Vector3.zero;
            }
            bool has = _visualOffset != Vector3.zero;
            if (!has && !_offsetApplied) return;
            _rigRoot.localPosition = has ? transform.InverseTransformVector(_visualOffset) : Vector3.zero;
            _offsetApplied = has;
        }

        void OnStateChanged(FighterState from, FighterState to)
        {
            if (to == FighterState.Dash) AudioDirector.Sfx(SfxId.Dash, 0.7f);
            if (from == FighterState.Knockdown && to == FighterState.Neutral) _getUpTimer = GetUpSeconds;
            if (to == FighterState.Attack || to == FighterState.HeavyAttack) _strikeLanded = false;
        }

        TechniqueDef FindTechnique(string id)
        {
            if (string.IsNullOrEmpty(id) || Model == null) return null;
            for (int i = 0; i < FighterModel.TechniqueSlots; i++)
            {
                TechniqueDef t = Model.Equipped[i];
                if (t != null && t.Id == id) return t;
            }
            if (Model.Ultimate != null && Model.Ultimate.Id == id) return Model.Ultimate;
            return Roster.FindTechnique(id);
        }
    }
}
