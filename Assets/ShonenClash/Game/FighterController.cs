using ShonenClash.Core;
using ShonenClash.Game.Art;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Combat;
using ShonenClash.Game.Visual;
using UnityEngine;

namespace ShonenClash.Game
{
    /// <summary>
    /// Enveloppe Unity d'un <see cref="FighterModel"/> : corps de gameplay (CharacterController), visuel animé derrière
    /// <see cref="IFighterAnimator"/> (modèle Mixamo si le personnage en a un, sinon mannequin procédural animé par poses,
    /// voir <see cref="CharacterVisualFactory"/>), aura d'énergie, traînée de dash, sons d'état, et le visuel des
    /// formes du héros (<see cref="CharacterLook.HeroForms"/>) : buff d'aura (aura dorée / violette + particules), forme
    /// libérée (lame émissive en main, énergie bleu spirituel, contour épaissi, traînée de lame), forme finale (accent plus
    /// lumineux, cheveux violet clair, aura de base permanente). Ces looks suivent l'état courant (<see cref="AuraActive"/>,
    /// <see cref="IsReleased"/>, <see cref="HasFinalForm"/>), en simulation comme côté client PvP.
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
        /// <summary>
        /// Couleur d'énergie courante : auras, projectiles, impacts. Celle de l'univers, ou le bleu spirituel pendant la forme
        /// libérée (l'onde de lame et ses impacts sont bleus).
        /// </summary>
        public Color EnergyColor => IsReleased ? CharacterLook.HeroForms.SpiritBlue : _baseEnergy;
        /// <summary>Couleur d'énergie de l'univers (hors forme).</summary>
        public Color BaseEnergyColor => _baseEnergy;
        /// <summary>Couleur d'interface lisible dérivée de l'énergie (portrait, barres).</summary>
        public Color UiColor { get; private set; }
        /// <summary>0 = A (P1), 1 = B (P2).</summary>
        public int Slot { get; private set; }
        public IIntentSource Source { get; set; }
        public FighterController Target { get; set; }
        /// <summary>Mannequin procédural (null si le combattant est rendu par un modèle Mixamo).</summary>
        public MannequinRig Rig { get; private set; }
        /// <summary>Modèle Mixamo (null si le combattant est un mannequin procédural, voir <see cref="CharacterVisualFactory"/>).</summary>
        public MixamoRig Mixamo { get; private set; }
        public IFighterAnimator Animator { get; private set; }
        public bool ExternallyDriven { get; private set; }
        /// <summary>Position du corps avant la dernière téléportation (substitution, ruée téléportée, reset de manche).</summary>
        public Vector3 LastTeleportFrom { get; private set; }
        public float Height => _height;
        public Vector3 ChestPosition => transform.position + Vector3.up * (_height * 0.62f);
        public Vector3 HandPosition => Rig != null && Rig.HandR != null ? Rig.HandR.position
            : Mixamo != null && Mixamo.HandR != null ? Mixamo.HandR.position
            : ChestPosition + transform.forward * 0.5f;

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

        // --- Compétences du héros (HeroSkillEffects) : suivent le mode courant, comme les jauges ---
        /// <summary>Buff d'aura de ki en cours.</summary>
        public bool AuraActive => ExternallyDriven ? _ext.AuraActive : Model != null && Model.AuraActive;
        public float AuraTimeLeft => ExternallyDriven ? _ext.AuraTime : (Model != null ? Model.AuraTimeLeft : 0f);
        /// <summary>Forme libérée (lame « Éclat ») en cours.</summary>
        public bool IsReleased => ExternallyDriven ? _ext.Released : Model != null && Model.IsReleased;
        public float ReleasedTimeLeft => ExternallyDriven ? _ext.ReleasedTime : (Model != null ? Model.ReleasedTimeLeft : 0f);
        /// <summary>Forme finale du Noyau acquise (look permanent, ultime étendu).</summary>
        public bool HasFinalForm => ExternallyDriven ? _ext.FinalForm : Model != null && Model.HasFinalForm;
        /// <summary>Temps restant du buff d'aura, 0..1 (jauge du HUD).</summary>
        public float AuraRatio => AuraActive ? Mathf.Clamp01(AuraTimeLeft / HeroSkillEffects.AuraSeconds) : 0f;
        /// <summary>Temps restant de la forme libérée, 0..1 (jauge du HUD).</summary>
        public float ReleasedRatio => IsReleased ? Mathf.Clamp01(ReleasedTimeLeft / HeroSkillEffects.ReleasedSeconds) : 0f;

        /// <summary>
        /// Technique que lancerait l'emplacement maintenant (<see cref="FighterModel.EffectiveTechnique"/>) : libellé et coût des
        /// boutons. Lame libérée du héros : la libération hors forme, l'onde en forme libérée. Côté client PvP le modèle n'est pas
        /// simulé (son minuteur de forme reste à 0, il rendrait toujours la libération) : en forme libérée reçue, l'onde équipée.
        /// </summary>
        public TechniqueDef GetTechnique(int slot)
        {
            if (Model == null || slot < 0 || slot >= FighterModel.TechniqueSlots) return null;
            return ExternallyDriven && _ext.Released ? Model.Equipped[slot] : Model.EffectiveTechnique(slot);
        }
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
            /// <summary>Technique en cours résolue au début de l'état (libération ou onde, même id).</summary>
            public TechniqueDef Technique;
            public bool AuraActive, Released, FinalForm;
            public float AuraTime, ReleasedTime;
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

        // Formes du héros : couleur d'univers, aura de forme (couleur appliquée, fondu de sortie du buff), lame libérée.
        Color _baseEnergy;
        Material _baseMaterial;
        Color _auraColorApplied = new Color(-1f, -1f, -1f, -1f);
        Color _buffColor;
        float _buffFade;
        float _moteAccumulator;
        bool _releasedLook, _finalLook;
        float _bladeLevel, _bladeSurge;
        TrailRenderer _bladeTrail;
        Material _bladeTrailMaterial;
        bool _bladeTrailTried;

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
            _baseEnergy = CombatPalette.EnergyOf(data);
            UiColor = CombatPalette.UiTint(_baseEnergy);
            _baseMaterial = baseMaterial;

            // Visuel : modèle Mixamo animé si le personnage en a un (Resources/Characters/<id>/), sinon mannequin procédural
            // (matériaux copiés d'un gabarit toon, contour compris ; repli URP Lit si le shader manque). Voir CharacterVisualFactory.
            MannequinLook look = CharacterLook.ForId(CharacterId, EnergyColor);
            Transform visual = CharacterVisualFactory.Create(transform, CharacterId, look, baseMaterial, out IFighterAnimator animator,
                OutlineWidth, FullShadows);
            Animator = animator;
            Rig = visual != null ? visual.GetComponent<MannequinRig>() : null;
            Mixamo = visual != null ? visual.GetComponent<MixamoRig>() : null;
            _height = Rig != null ? Rig.Height : Mixamo != null ? Mixamo.Height : 1.8f;
            if (Rig != null)
            {
                TrimRenderCost(Rig);
                // Lame de la forme libérée préparée dès la construction (cachée) : rien n'est construit en plein combat.
                if (CharacterLook.HasReleaseBlade(CharacterId)) Rig.EnsureReleaseBlade();
            }
            else if (Mixamo != null && CharacterLook.HasReleaseBlade(CharacterId)) Mixamo.EnsureReleaseBlade(baseMaterial);

            _aura = AuraFactory.Attach(transform, EnergyColor, 1.6f, new Vector3(0f, _height * 0.55f, 0f),
                new Vector3(1.6f, _height * 1.35f, 1.6f), baseMaterial);
            _aura.gameObject.SetActive(false);

            var trailHost = new GameObject("DashTrail");
            trailHost.transform.SetParent(transform, false);
            trailHost.transform.localPosition = new Vector3(0f, _height * 0.55f, 0f);
            _trail = HitVfx.AttachDashTrail(trailHost, EnergyColor, 0.22f, 0.6f, baseMaterial);
            _trailMaterial = _trail != null ? _trail.sharedMaterial : null;

            _chargeRing = new FeelVfx.ChargeRing(transform, EnergyColor, baseMaterial);
            _rigRoot = visual != null && visual != transform ? visual : null;

            _prevState = model != null ? model.State : FighterState.Neutral;
            _lastVisualPos = transform.position;
            _lastBodyPos = transform.position;
            LastTeleportFrom = transform.position;
        }

        void OnDestroy()
        {
            if (_trailMaterial != null) Destroy(_trailMaterial);
            if (_bladeTrailMaterial != null) Destroy(_bladeTrailMaterial);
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
        /// affinent l'animation : index du coup dans la chaîne, temps dans l'état (sinon horloge locale), technique active, et
        /// les états des compétences du héros (buff d'aura, forme libérée et leurs temps restants, forme finale) pour son visuel
        /// et le HUD. Les événements de début et de fin (<c>BuffStarted</c>, <c>FormReleased</c>…) arrivent par le routeur.
        /// </summary>
        public void ApplyExternalState(Planar pos, Planar facing, FighterState state, AttackPhase phase, float hp, float energy,
            float ultimate, int combo, int comboIndex = -1, float stateTime = -1f, string activeTechniqueId = null,
            bool auraActive = false, float auraTimeLeft = 0f, bool released = false, float releasedTimeLeft = 0f, bool finalForm = false)
        {
            if (!ExternallyDriven) SetExternallyDriven(true);
            if (state != _ext.State || (state == FighterState.Attack && comboIndex != _ext.ComboIndex)) _extClock = 0f;
            // Technique résolue au début de l'état : la libération ouvre la forme au milieu de son animation, elle doit garder
            // son geste de zone jusqu'au bout (même id que l'onde).
            if (state != _ext.State || !string.Equals(activeTechniqueId, _ext.TechniqueId, System.StringComparison.Ordinal))
                _ext.Technique = ResolveExternalTechnique(activeTechniqueId, released);
            _ext.AuraActive = auraActive;
            _ext.AuraTime = auraTimeLeft;
            _ext.Released = released;
            _ext.ReleasedTime = releasedTimeLeft;
            _ext.FinalForm = finalForm;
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
                _ext.TechniqueId = null;
                _ext.Technique = null;
                _ext.AuraActive = Model.AuraActive;
                _ext.AuraTime = Model.AuraTimeLeft;
                _ext.Released = Model.IsReleased;
                _ext.ReleasedTime = Model.ReleasedTimeLeft;
                _ext.FinalForm = Model.HasFinalForm;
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

        /// <summary>Forme libérée qui s'ouvre (événement) : allumage brusque de la lame, en plus du look suivi par l'état.</summary>
        public void NotifyFormReleased()
        {
            _bladeSurge = 1f;
            if (_bladeLevel < 0.6f) _bladeLevel = 0.6f;
        }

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
                tech = _ext.Technique ?? FindTechnique(_ext.TechniqueId);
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

            // --- Formes du héros : looks permanents (bascules rares) -------------
            bool alive = state != FighterState.Dead;
            bool auraBuff = alive && AuraActive;
            bool released = IsReleased;
            UpdateFormLooks(released, HasFinalForm);

            // --- Aura -------------------------------------------------------------
            if (_auraBurst > 0f) _auraBurst -= adt;
            float auraTarget = _cinematicAura ? 2.4f
                : state == FighterState.Ultimate ? 1.9f
                : _auraBurst > 0f ? 1.4f
                : _phaseTwoAura ? 0.7f
                : 0f;
            if (FeelSettings.Active && alive)
            {
                float fromEnergy = EnergyAuraLevel(EnergyRatio);
                if (fromEnergy > auraTarget) auraTarget = fromEnergy;
            }
            Color auraColor = FormAuraColor(auraBuff, released && alive, alive, adt, ref auraTarget);
            // Fin du buff : l'aura dorée s'éteint en douceur au lieu de la descente rapide habituelle.
            float auraRate = _buffFade > 0f && auraTarget < _auraLevel ? 2.6f : 7f;
            _auraLevel = Mathf.MoveTowards(_auraLevel, auraTarget, adt * auraRate);
            if (_aura != null)
            {
                bool on = _auraLevel > 0.02f;
                if (_aura.gameObject.activeSelf != on) _aura.gameObject.SetActive(on);
                if (on && (Mathf.Abs(_auraLevel - _auraApplied) > 0.03f || ColorDiffers(auraColor, _auraColorApplied)))
                {
                    AuraFactory.SetEnergy(_aura, auraColor, _auraLevel);
                    _auraApplied = _auraLevel;
                    _auraColorApplied = auraColor;
                }
            }

            // Particules montantes : buff d'aura (dorées / violettes), forme libérée (quelques étincelles bleues).
            if (FeelSettings.Active && adt > 0f && alive && !_cinematicOverride && FeelVfx.Instance != null && (auraBuff || released))
                FeelVfx.Instance.EmitRising(transform.position, _height, 0.6f, auraColor,
                    auraBuff ? CharacterLook.HeroForms.AuraMoteRate : CharacterLook.HeroForms.ReleasedMoteRate, adt, ref _moteAccumulator);

            UpdateReleaseBlade(released && alive, state, animPhase, phaseProgress, adt);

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

        // ------------------------------------------------------------------ formes du héros

        /// <summary>
        /// Bascules des looks permanents (une fois par changement, pas par frame) : forme libérée (contour épaissi, traînée de
        /// dash bleue, lame préparée) et forme finale (accent plus lumineux, cheveux violet clair légèrement émissifs, yeux).
        /// </summary>
        void UpdateFormLooks(bool released, bool final)
        {
            if (Rig == null && Mixamo == null) return;
            if (released != _releasedLook)
            {
                _releasedLook = released;
                float outline = released ? CharacterLook.HeroForms.ReleasedOutlineScale : 1f;
                if (Rig != null)
                {
                    Rig.SetOutlineScale(outline);
                    if (released) Rig.EnsureReleaseBlade();   // sans effet pour le héros (préparée à la construction)
                }
                else
                {
                    Mixamo.SetOutlineScale(outline);
                    if (released) Mixamo.EnsureReleaseBlade(_baseMaterial);
                }
                if (_trail != null)
                {
                    Color c = released ? CharacterLook.HeroForms.SpiritBlue : _baseEnergy;
                    Color head = Color.Lerp(c, Color.white, 0.4f);
                    _trail.startColor = new Color(head.r, head.g, head.b, 0.9f);
                    _trail.endColor = new Color(c.r, c.g, c.b, 0f);
                }
            }
            if (final != _finalLook)
            {
                _finalLook = final;
                if (Rig == null)
                {
                    // Modèle Mixamo (pas de cheveux ni d'yeux) : articulations violet clair plus lumineuses.
                    if (final) Mixamo.SetPartEmission(MixamoRig.Part.Joints, CharacterLook.HeroForms.FinalHair * (CharacterLook.HeroForms.FinalAccentGlow * 0.4f));
                    else Mixamo.ResetPartEmission(MixamoRig.Part.Joints);
                    return;
                }
                MannequinLook look = Rig.Look;
                if (final)
                {
                    Color hair = Color.Lerp(look.HairColor, CharacterLook.HeroForms.FinalHair, 0.8f);
                    Rig.SetSlotColor(MannequinSlot.Hair, hair);
                    Rig.SetSlotEmission(MannequinSlot.Hair, CharacterLook.HeroForms.FinalHair * 0.35f);
                    Rig.SetSlotEmission(MannequinSlot.Accent, look.Accent * CharacterLook.HeroForms.FinalAccentGlow);
                    Rig.SetSlotEmission(MannequinSlot.Eyes, CharacterLook.HeroForms.FinalHair * 1.4f);
                }
                else
                {
                    Rig.SetSlotColor(MannequinSlot.Hair, look.HairColor);
                    Rig.ResetSlotEmission(MannequinSlot.Hair);
                    Rig.ResetSlotEmission(MannequinSlot.Accent);
                    Rig.ResetSlotEmission(MannequinSlot.Eyes);
                }
            }
        }

        /// <summary>
        /// Couleur de l'aura et plancher d'intensité selon la forme : buff d'aura (or ↔ violet, pulsé, plus intense que l'aura
        /// d'énergie), forme libérée (bleu spirituel), forme finale (violet clair, faible mais permanente). À la fin du buff,
        /// la couleur dorée revient vers la couleur de base pendant le fondu (<see cref="CharacterLook.HeroForms.AuraFadeSeconds"/>).
        /// </summary>
        Color FormAuraColor(bool auraBuff, bool released, bool alive, float adt, ref float auraTarget)
        {
            Color baseColor = released ? CharacterLook.HeroForms.SpiritBlue
                : _finalLook && alive ? CharacterLook.HeroForms.FinalAura
                : _baseEnergy;
            if (released && auraTarget < CharacterLook.HeroForms.ReleasedAuraLevel) auraTarget = CharacterLook.HeroForms.ReleasedAuraLevel;
            else if (_finalLook && alive && auraTarget < CharacterLook.HeroForms.FinalAuraLevel) auraTarget = CharacterLook.HeroForms.FinalAuraLevel;

            if (auraBuff)
            {
                float t = Time.time;
                _buffColor = Color.Lerp(CharacterLook.HeroForms.AuraGold, CharacterLook.HeroForms.AuraViolet, 0.5f + 0.5f * Mathf.Sin(t * 3.2f));
                _buffFade = 1f;
                float level = CharacterLook.HeroForms.AuraLevel + CharacterLook.HeroForms.AuraPulse * Mathf.Sin(t * 7f);
                if (level > auraTarget) auraTarget = level;
                return _buffColor;
            }
            if (_buffFade > 0f)
            {
                _buffFade -= adt / Mathf.Max(0.05f, CharacterLook.HeroForms.AuraFadeSeconds);
                if (_buffFade < 0f) _buffFade = 0f;
                return Color.Lerp(baseColor, _buffColor, _buffFade);
            }
            return baseColor;
        }

        static bool ColorDiffers(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) > 0.02f || Mathf.Abs(a.g - b.g) > 0.02f || Mathf.Abs(a.b - b.b) > 0.02f;
        }

        /// <summary>
        /// Lame de la forme libérée : apparaît dans la main en s'allumant (pic d'émission à l'ouverture de la forme), pulse
        /// doucement, s'éteint puis disparaît à la fin. Traînée bleue à la pointe pendant les coups (fenêtre active) et les techniques.
        /// </summary>
        void UpdateReleaseBlade(bool released, FighterState state, AttackPhase animPhase, float phaseProgress, float adt)
        {
            if (Rig == null && Mixamo == null) return;
            if (!released && _bladeLevel <= 0f && _bladeSurge <= 0f)
            {
                if (_bladeTrail != null && _bladeTrail.emitting) _bladeTrail.emitting = false;
                return;
            }
            if (_bladeSurge > 0f) _bladeSurge = Mathf.Max(0f, _bladeSurge - adt * 2.2f);
            _bladeLevel = Mathf.MoveTowards(_bladeLevel, released ? 1f : 0f, adt * (released ? 5f : 2.5f));
            bool shown = _bladeLevel > 0.01f;
            float glow = _bladeLevel * (CharacterLook.HeroForms.BladeGlow + CharacterLook.HeroForms.BladeSurge * _bladeSurge
                                        + 0.3f * Mathf.Sin(Time.time * 6f));
            if (Rig != null) Rig.SetReleaseBlade(shown, CharacterLook.HeroForms.SpiritBlue * glow);
            else Mixamo.SetReleaseBlade(shown, CharacterLook.HeroForms.SpiritBlue * glow);

            if (_bladeTrail == null && shown && !_bladeTrailTried)
            {
                // Une fois, sur un objet à part : la pointe peut être la main (lame fondue dans son maillage), qui porte déjà un
                // MeshRenderer et ne peut pas recevoir un second Renderer.
                _bladeTrailTried = true;
                Transform tip = Rig != null ? Rig.BladeTip : Mixamo.BladeTip;
                if (tip != null)
                {
                    var host = new GameObject("BladeTrail");
                    host.transform.SetParent(tip, false);
                    _bladeTrail = HitVfx.AttachDashTrail(host, CharacterLook.HeroForms.SpiritBlue, 0.16f, 0.2f, _baseMaterial);
                    _bladeTrailMaterial = _bladeTrail != null ? _bladeTrail.sharedMaterial : null;
                }
            }
            if (_bladeTrail != null)
            {
                if (_teleportedVisual) _bladeTrail.Clear();
                bool striking = state == FighterState.Attack || state == FighterState.HeavyAttack;
                bool swing = striking
                    ? animPhase == AttackPhase.Active || (animPhase == AttackPhase.Startup && phaseProgress > 0.6f)
                      || (animPhase == AttackPhase.Recovery && phaseProgress < 0.25f)
                    : state == FighterState.Technique && animPhase != AttackPhase.Recovery;
                bool emit = released && shown && swing && !_cinematicOverride && adt > 0f;
                if (_bladeTrail.emitting != emit) _bladeTrail.emitting = emit;
            }
        }

        /// <summary>
        /// Technique d'un état reçu (client PvP). Lame libérée : la libération (zone) si la forme n'était pas encore ouverte au
        /// début de l'état, sinon l'onde équipée ; les autres via <see cref="FindTechnique"/>.
        /// </summary>
        TechniqueDef ResolveExternalTechnique(string id, bool released)
        {
            if (string.IsNullOrEmpty(id) || Model == null) return null;
            if (id == HeroTechniques.ReleasedBlade)
            {
                for (int i = 0; i < FighterModel.TechniqueSlots; i++)
                {
                    TechniqueDef t = Model.Equipped[i];
                    if (t != null && t.Id == id) return released ? t : Model.EffectiveTechnique(i);
                }
            }
            return FindTechnique(id);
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
            return Roster.FindTechnique(id) ?? HeroTechniques.Get(id);
        }
    }
}
