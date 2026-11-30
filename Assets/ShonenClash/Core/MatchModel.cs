using System;
using System.Collections.Generic;

namespace ShonenClash.Core
{
    /// <summary>
    /// Phase d'une manche. Valeurs P0 conservées (codec réseau), <see cref="SuddenDeath"/> ajoutée à la suite.
    /// </summary>
    public enum MatchPhase
    {
        Intro,
        Fighting,
        Finished,
        /// <summary>Temps écoulé à égalité de PV : prolongation courte, la première touche qui départage gagne.</summary>
        SuddenDeath,
    }

    /// <summary>
    /// Une manche : deux combattants, un timer, des projectiles, la cinématique d'ultime et les conditions de victoire.
    /// Réutilisable d'une manche à l'autre via <see cref="ResetRound"/> (le <see cref="SetModel"/> s'en charge).
    /// </summary>
    public sealed class MatchModel
    {
        public const float FixedStep = 1f / 60f;

        public FighterModel A { get; }
        public FighterModel B { get; }
        public float RoundSeconds { get; }
        public float IntroSeconds { get; set; } = 1.2f;
        /// <summary>Durée de la mort subite en cas d'égalité au temps (0 = égalité directe).</summary>
        public float SuddenDeathSeconds { get; set; } = 15f;
        /// <summary>Demi-côté de l'arène carrée centrée en (0, 0) : les projectiles qui en sortent sont détruits.</summary>
        public float ArenaHalfSize { get; set; } = 12f;
        public float TimeLeft { get; private set; }
        /// <summary>Temps écoulé depuis le début de la manche (intro et cinématiques comprises).</summary>
        public float Elapsed { get; private set; }
        /// <summary>Temps passé dans la phase courante.</summary>
        public float PhaseTime { get; private set; }
        public MatchPhase Phase { get; private set; } = MatchPhase.Intro;
        /// <summary>0 = A, 1 = B, -1 = pas encore / égalité.</summary>
        public int Winner { get; private set; } = -1;
        public bool IsDraw { get; private set; }
        /// <summary>Manche gagnée par K.O. (sinon au temps ou nulle).</summary>
        public bool WonByKo { get; private set; }
        /// <summary>La manche est passée par la mort subite.</summary>
        public bool WentToSuddenDeath { get; private set; }
        /// <summary>Quand vrai, le modèle intègre lui-même les positions et sépare les capsules (tests, autotest).</summary>
        public bool AutoIntegrate { get; set; } = true;
        public Planar SpawnA { get; set; }
        public Planar SpawnB { get; set; }

        /// <summary>Résultat le plus récent des coups portés par A (resp. B) pendant le dernier tick.</summary>
        public HitOutcome LastOutcomeA { get; private set; }
        public HitOutcome LastOutcomeB { get; private set; }

        // --- Cinématique d'ultime ---
        /// <summary>Vrai pendant la phase cinématique d'un ultime : les deux combattants et le timer sont gelés.</summary>
        public bool CinematicActive { get; private set; }
        /// <summary>Lanceur de l'ultime (0 = A, 1 = B), -1 hors cinématique.</summary>
        public int CinematicOwner { get; private set; } = -1;
        public int CinematicVictim => CinematicActive ? 1 - CinematicOwner : -1;
        /// <summary>Temps écoulé dans la cinématique (secondes).</summary>
        public float CinematicTime { get; private set; }
        public float CinematicDuration { get; private set; }
        public TechniqueDef CinematicTechnique { get; private set; }
        public string CinematicTechniqueId => CinematicTechnique?.Id;
        public float CinematicProgress => CinematicDuration <= 0f ? 0f : Math.Min(1f, CinematicTime / CinematicDuration);
        /// <summary>
        /// Échange d'ultimes (décision de Kevin) : deux ultimes qui touchent sur le même tick passent tous les deux,
        /// l'un après l'autre. Vrai pendant la première cinématique, quand la seconde attend son tour.
        /// </summary>
        public bool UltimateTradePending => _queuedOwner >= 0;

        // Ultime en attente (échange) : lanceur, technique ; recul de la première victime, rendu après sa propre cinématique.
        int _queuedOwner = -1;
        TechniqueDef _queuedTechnique;
        bool _tradeActive;
        bool _tradeOwnerKnockedDown;
        Planar _tradeOwnerKnockback;
        bool _cinematicStartedThisTick;

        readonly List<ProjectileModel> _projectiles = new List<ProjectileModel>();
        readonly List<MatchEvent> _events = new List<MatchEvent>();
        int _nextProjectileId = 1;
        static readonly Predicate<ProjectileModel> IsDead = p => !p.Alive;

        /// <summary>Projectiles vivants (et ceux détruits pendant le dernier tick, <see cref="ProjectileModel.Alive"/> = faux, retirés au tick suivant).</summary>
        public IReadOnlyList<ProjectileModel> Projectiles => _projectiles;
        /// <summary>Événements émis pendant le dernier tick (liste vidée au début de chaque tick).</summary>
        public IReadOnlyList<MatchEvent> Events => _events;

        public MatchModel(FighterModel a, FighterModel b, float roundSeconds = 90f)
        {
            A = a ?? throw new ArgumentNullException(nameof(a));
            B = b ?? throw new ArgumentNullException(nameof(b));
            RoundSeconds = roundSeconds;
            TimeLeft = roundSeconds;
            A.Slot = 0;
            B.Slot = 1;
            A.EventSink = _events;
            B.EventSink = _events;
            SpawnA = a.Position;
            SpawnB = b.Position;
        }

        public bool IsLive => Phase == MatchPhase.Fighting || Phase == MatchPhase.SuddenDeath;

        public FighterModel Get(int slot) => slot == 0 ? A : B;

        public Planar DirectionAToB
        {
            get
            {
                Planar d = B.Position - A.Position;
                return d.Magnitude > 1e-4f ? d.Normalized : A.Facing;
            }
        }

        public float Distance => Planar.Distance(A.Position, B.Position);

        public void Tick(in FighterIntent intentA, in FighterIntent intentB, float dt)
        {
            _events.Clear();
            _projectiles.RemoveAll(IsDead);
            LastOutcomeA = HitOutcome.Miss;
            LastOutcomeB = HitOutcome.Miss;
            _cinematicStartedThisTick = false;
            Elapsed += dt;

            if (CinematicActive)
            {
                A.Freeze();
                B.Freeze();
                CinematicTime += dt;
                if (CinematicTime >= CinematicDuration - 1e-5f) EndCinematic();
                CheckCombos();
                // Pendant la seconde cinématique d'un échange, le K.O. éventuel de la première attend la fin des deux.
                if (IsLive && !CinematicActive) ResolveOutcome();
                return;
            }

            Planar dirAB = DirectionAToB;
            float dist = Distance;

            FighterIntent ia = intentA, ib = intentB;
            if (!IsLive) { ia = FighterIntent.None; ib = FighterIntent.None; }

            A.Tick(ia, dirAB, dist, dt);
            B.Tick(ib, -dirAB, dist, dt);

            // Une fois la manche finie, plus aucun coup ne compte (le résultat reste stable).
            bool resolveHits = Phase != MatchPhase.Finished;
            if (resolveHits)
            {
                Record(0, CombatResolver.TryHit(A, B));
                Record(1, CombatResolver.TryHit(B, A));
                ProcessGrabs();
                ProcessTechniques();
            }
            TickProjectiles(dt, resolveHits);

            if (AutoIntegrate)
            {
                A.Integrate(dt);
                B.Integrate(dt);
                ClampToArena(A);
                ClampToArena(B);
                Separate();
            }

            CheckCombos();

            PhaseTime += dt;
            switch (Phase)
            {
                case MatchPhase.Intro:
                    if (PhaseTime >= IntroSeconds)
                    {
                        SetPhase(MatchPhase.Fighting);
                        Emit(MatchEventType.FightStarted, -1, -1, 0f);
                    }
                    break;
                case MatchPhase.Fighting:
                case MatchPhase.SuddenDeath:
                    TimeLeft = Math.Max(0f, TimeLeft - dt);
                    ResolveOutcome();
                    break;
            }
        }

        /// <summary>Remet la manche à zéro (positions de départ, PV, projectiles, timer) ; la jauge d'ultime peut être conservée.</summary>
        public void ResetRound(bool keepUltimate)
        {
            foreach (var p in _projectiles)
            {
                if (!p.Alive) continue;
                p.Destroy(ProjectileEndReason.RoundReset);
                EmitProjectileDestroyed(p);
            }
            _projectiles.Clear();
            CinematicActive = false;
            CinematicOwner = -1;
            CinematicTime = 0f;
            CinematicDuration = 0f;
            CinematicTechnique = null;
            ClearTrade();
            A.ResetForRound(SpawnA, keepUltimate);
            B.ResetForRound(SpawnB, keepUltimate);
            Phase = MatchPhase.Intro;
            PhaseTime = 0f;
            Elapsed = 0f;
            TimeLeft = RoundSeconds;
            Winner = -1;
            IsDraw = false;
            WonByKo = false;
            WentToSuddenDeath = false;
            LastOutcomeA = HitOutcome.Miss;
            LastOutcomeB = HitOutcome.Miss;
        }

        internal void AddEvent(in MatchEvent e) => _events.Add(e);

        void Record(int slot, HitOutcome outcome)
        {
            if (outcome == HitOutcome.Miss) return;
            if (slot == 0) LastOutcomeA = outcome; else LastOutcomeB = outcome;
        }

        /// <summary>
        /// Saisies dont la fenêtre s'ouvre ce tick (après les coups : un coup qui touche le saisisseur sur le même tick
        /// l'a sorti de sa saisie). Deux saisies simultanées se cassent ; sinon la projection passe la garde.
        /// </summary>
        void ProcessGrabs()
        {
            bool openA = A.GrabWindowOpened && A.State == FighterState.Grab;
            bool openB = B.GrabWindowOpened && B.State == FighterState.Grab;
            if (!openA && !openB) return;
            if (openA && openB && Distance <= Math.Max(A.Stats.GrabRange, B.Stats.GrabRange))
            {
                Planar d = DirectionAToB;
                A.BreakGrab(-d * A.Stats.GrabClashPushback);
                B.BreakGrab(d * B.Stats.GrabClashPushback);
                Emit(MatchEventType.GrabClash, -1, -1, 0f, (A.Position + B.Position) * 0.5f);
                return;
            }
            bool reachA = openA && CombatResolver.GrabReaches(A, B);
            bool reachB = openB && CombatResolver.GrabReaches(B, A);
            if (reachA) Record(0, CombatResolver.DeliverGrab(A, B));
            else if (openA) Emit(MatchEventType.GrabMissed, 0, 1, 0f, A.Position);
            if (reachB) Record(1, CombatResolver.DeliverGrab(B, A));
            else if (openB) Emit(MatchEventType.GrabMissed, 1, 0, 0f, B.Position);
        }

        /// <summary>
        /// Techniques dont la fenêtre s'ouvre ce tick, résolues sans avantage d'emplacement : les deux sont figées avant
        /// toute résolution (une zone de A ne peut plus annuler celle de B ouverte sur le même tick), les techniques
        /// normales passent avant les ultimes, et deux ultimes qui touchent sur le même tick passent tous les deux
        /// (échange, voir <see cref="UltimateTradePending"/>).
        /// </summary>
        void ProcessTechniques()
        {
            TechniqueDef techA = A.TechniqueWindowOpened ? A.ActiveTechnique : null;
            TechniqueDef techB = B.TechniqueWindowOpened ? B.ActiveTechnique : null;
            int slotA = A.ActiveTechniqueSlot, slotB = B.ActiveTechniqueSlot;
            if (techA == null && techB == null) return;

            if (techA != null && !techA.IsUltimate) ProcessTechnique(A, B, techA, slotA);
            if (techB != null && !techB.IsUltimate) ProcessTechnique(B, A, techB, slotB);

            bool ultA = techA != null && techA.IsUltimate, ultB = techB != null && techB.IsUltimate;
            if (!ultA && !ultB) return;
            if (ultA && techA.Kind == TechniqueKind.Projectile) { SpawnProjectile(A, techA, slotA); ultA = false; }
            if (ultB && techB.Kind == TechniqueKind.Projectile) { SpawnProjectile(B, techB, slotB); ultB = false; }
            if (ultA && techA.Kind == TechniqueKind.Zone) Emit(MatchEventType.ZoneTriggered, 0, 1, techA.Range, A.Position, techA.Id);
            if (ultB && techB.Kind == TechniqueKind.Zone) Emit(MatchEventType.ZoneTriggered, 1, 0, techB.Range, B.Position, techB.Id);

            bool hitA = ultA && !CinematicActive && A.IsAlive && CombatResolver.UltimateConnects(A, B, techA);
            bool hitB = ultB && !CinematicActive && B.IsAlive && CombatResolver.UltimateConnects(B, A, techB);
            // Échange : les deux passent ; A est montré en premier (ordre d'affichage seulement, sans effet sur le résultat).
            if (ultA) { if (hitA) BeginCinematic(A, B, techA); else Emit(MatchEventType.UltimateMissed, 0, 1, 0f, A.Position, techA.Id); }
            if (ultB)
            {
                if (hitB && hitA) QueueUltimate(B, techB);
                else if (hitB) BeginCinematic(B, A, techB);
                else Emit(MatchEventType.UltimateMissed, 1, 0, 0f, B.Position, techB.Id);
            }
        }

        void ProcessTechnique(FighterModel owner, FighterModel target, TechniqueDef def, int slot)
        {
            switch (def.Kind)
            {
                case TechniqueKind.Projectile:
                    SpawnProjectile(owner, def, slot);
                    break;
                case TechniqueKind.Zone:
                    Emit(MatchEventType.ZoneTriggered, owner.Slot, target.Slot, def.Range, owner.Position, def.Id);
                    Record(owner.Slot, CombatResolver.TryZone(owner, target, def));
                    break;
                case TechniqueKind.Rush:
                    Record(owner.Slot, CombatResolver.TryRush(owner, target, def));
                    break;
            }
        }

        /// <summary>Second ultime d'un échange : il attend la fin de la cinématique en cours, lancée sur le même tick.</summary>
        void QueueUltimate(FighterModel owner, TechniqueDef def)
        {
            _queuedOwner = owner.Slot;
            _queuedTechnique = def;
        }

        /// <summary>
        /// Un ultime qui touche alors qu'une cinématique vient de démarrer sur ce même tick, lancé par sa victime :
        /// c'est un échange (les deux passent). Sinon (cinématique d'un tick précédent, ou déjà un échange), il ne passe pas.
        /// </summary>
        bool CanTradeWithCurrentCinematic(FighterModel owner) =>
            CinematicActive && _cinematicStartedThisTick && _queuedOwner < 0 && !_tradeActive
            && owner.Slot == CinematicVictim && owner.IsAlive;

        void ClearTrade()
        {
            _queuedOwner = -1;
            _queuedTechnique = null;
            _tradeActive = false;
            _tradeOwnerKnockedDown = false;
            _tradeOwnerKnockback = Planar.Zero;
        }

        void BeginCinematic(FighterModel owner, FighterModel victim, TechniqueDef def)
        {
            _cinematicStartedThisTick = true;
            CinematicActive = true;
            CinematicOwner = owner.Slot;
            CinematicTime = 0f;
            CinematicDuration = def.CinematicSeconds;
            CinematicTechnique = def;
            owner.BeginCinematicOwner(def);
            victim.BeginCinematicVictim();
            Record(owner.Slot, HitOutcome.Hit);
            Emit(MatchEventType.CinematicStarted, owner.Slot, victim.Slot, def.CinematicSeconds, victim.Position, def.Id);
        }

        void EndCinematic()
        {
            FighterModel owner = Get(CinematicOwner);
            FighterModel victim = Get(1 - CinematicOwner);
            TechniqueDef def = CinematicTechnique;

            // Manche déjà décidée (gong sur le tick où la cinématique a démarré) : l'ultime ne compte plus,
            // la cinématique se termine sans dégâts pour que le résultat au temps reste stable.
            // Un échange en attente est annulé aussi (aucun des deux ultimes ne compte).
            if (Phase == MatchPhase.Finished)
            {
                owner.CancelCinematicOwner();
                victim.CancelCinematicVictim();
                CinematicActive = false;
                CinematicOwner = -1;
                CinematicTechnique = null;
                ClearTrade();
                Emit(MatchEventType.CinematicEnded, owner.Slot, victim.Slot, 0f, victim.Position, def.Id);
                return;
            }

            Planar delta = victim.Position - owner.Position;
            Planar dir = delta.Magnitude < 1e-4f ? owner.Facing : delta.Normalized;

            HitOutcome outcome = victim.ApplyUltimateHit(def.Damage, dir, def.Knockback);
            float dmg = victim.LastHitDamage;
            owner.RegisterLanded(outcome, dmg, victim.LastHitComboIndex, fromUltimate: true);
            owner.EndCinematicOwner();
            // Fin du second ultime d'un échange : son lanceur reprend la chute que le premier lui avait infligée.
            if (_tradeActive)
            {
                if (_tradeOwnerKnockedDown) owner.ResumeKnockdown(_tradeOwnerKnockback);
                ClearTrade();
            }

            CinematicActive = false;
            CinematicOwner = -1;
            CinematicTechnique = null;
            Record(owner.Slot, outcome);
            Emit(MatchEventType.CinematicEnded, owner.Slot, victim.Slot, dmg, victim.Position, def.Id);
            CombatResolver.EmitOutcome(owner, victim, outcome, dmg, def.Id);

            // Échange : le second ultime part aussitôt, même si son lanceur vient d'être mis K.O. (il avait déjà touché).
            if (_queuedOwner >= 0)
            {
                FighterModel next = Get(_queuedOwner);
                TechniqueDef nextDef = _queuedTechnique;
                _queuedOwner = -1;
                _queuedTechnique = null;
                _tradeActive = true;
                _tradeOwnerKnockedDown = outcome == HitOutcome.Hit;
                _tradeOwnerKnockback = dir * def.Knockback;
                BeginCinematic(next, Get(1 - next.Slot), nextDef);
            }
        }

        void SpawnProjectile(FighterModel owner, TechniqueDef def, int slot)
        {
            Planar pos = owner.Position + owner.Facing * (owner.Stats.Radius + def.Radius + 0.05f);
            var p = new ProjectileModel(_nextProjectileId++, owner.Slot, def, pos, owner.Facing);
            _projectiles.Add(p);
            _events.Add(new MatchEvent
            {
                Type = MatchEventType.ProjectileSpawned, Fighter = owner.Slot, Target = 1 - owner.Slot,
                ProjectileId = p.Id, TechniqueId = def.Id, Position = pos, Amount = def.Radius, Slot = slot,
            });
        }

        void TickProjectiles(float dt, bool resolveHits)
        {
            if (_projectiles.Count == 0) return;
            foreach (var p in _projectiles) p.Advance(dt);

            // Choc de projectiles adverses : ils s'annulent (un ultime passe à travers un tir normal).
            for (int i = 0; i < _projectiles.Count; i++)
            {
                var pi = _projectiles[i];
                for (int j = i + 1; j < _projectiles.Count && pi.Alive; j++)
                {
                    var pj = _projectiles[j];
                    if (!pj.Alive || pi.Owner == pj.Owner) continue;
                    if (Planar.Distance(pi.Position, pj.Position) > pi.Radius + pj.Radius) continue;
                    if (!pi.IsUltimate || pj.IsUltimate) pi.Destroy(ProjectileEndReason.Clashed);
                    if (!pj.IsUltimate || pi.IsUltimate) pj.Destroy(ProjectileEndReason.Clashed);
                }
            }

            foreach (var p in _projectiles)
            {
                if (!p.Alive) continue;
                FighterModel owner = Get(p.Owner);
                FighterModel target = Get(1 - p.Owner);
                if (resolveHits && target.IsAlive && Planar.Distance(p.Position, target.Position) <= p.Radius + target.Stats.Radius)
                {
                    if (p.IsUltimate)
                    {
                        // Le lanceur peut avoir été mis K.O. plus tôt dans ce tick (zone, coup) : son tir ne compte plus.
                        if (!CinematicActive && owner.IsAlive && !target.IsInvulnerable && !target.InCinematic)
                        {
                            p.Destroy(ProjectileEndReason.HitFighter);
                            BeginCinematic(owner, target, p.Technique);
                        }
                        else if (CanTradeWithCurrentCinematic(owner))
                        {
                            // Échange : l'ultime adverse a touché sur ce même tick, celui-ci passe juste après.
                            p.Destroy(ProjectileEndReason.HitFighter);
                            QueueUltimate(owner, p.Technique);
                        }
                    }
                    else
                    {
                        HitOutcome outcome = p.Dodged ? HitOutcome.Miss : CombatResolver.ProjectileHit(owner, target, p);
                        if (outcome == HitOutcome.PerfectDodge) p.Dodged = true;
                        else if (outcome != HitOutcome.Miss)
                        {
                            Record(p.Owner, outcome);
                            bool blocked = outcome == HitOutcome.Blocked || outcome == HitOutcome.PerfectGuard || outcome == HitOutcome.GuardBroken;
                            p.Destroy(blocked ? ProjectileEndReason.Blocked : ProjectileEndReason.HitFighter);
                        }
                    }
                }
                if (!p.Alive) continue;
                if (p.Traveled >= p.MaxDistance) p.Destroy(ProjectileEndReason.OutOfRange);
                else if (Math.Abs(p.Position.X) > ArenaHalfSize || Math.Abs(p.Position.Z) > ArenaHalfSize)
                    p.Destroy(ProjectileEndReason.OutOfArena);
            }

            foreach (var p in _projectiles)
            {
                if (p.Alive || p.EndReason == ProjectileEndReason.None) continue;
                EmitProjectileDestroyed(p);
                if (p.IsUltimate && p.EndReason != ProjectileEndReason.HitFighter)
                    Emit(MatchEventType.UltimateMissed, p.Owner, 1 - p.Owner, 0f, p.Position, p.TechniqueId);
            }
        }

        void EmitProjectileDestroyed(ProjectileModel p)
        {
            _events.Add(new MatchEvent
            {
                Type = MatchEventType.ProjectileDestroyed, Fighter = p.Owner, Target = 1 - p.Owner,
                ProjectileId = p.Id, TechniqueId = p.TechniqueId, Position = p.Position, Reason = p.EndReason, Slot = -1,
            });
        }

        void CheckCombos()
        {
            if (A.ComboCount > 0 && B.ComboHitsTaken == 0 && !B.InCinematic) A.EndCombo();
            if (B.ComboCount > 0 && A.ComboHitsTaken == 0 && !A.InCinematic) B.EndCombo();
        }

        void ResolveOutcome()
        {
            bool aDead = !A.IsAlive, bDead = !B.IsAlive;
            if (aDead && bDead) { Finish(-1, true, true); return; }
            if (bDead) { Finish(0, false, true); return; }
            if (aDead) { Finish(1, false, true); return; }

            float ra = A.View.HpRatio, rb = B.View.HpRatio;
            bool equal = Math.Abs(ra - rb) < 1e-4f;
            if (Phase == MatchPhase.SuddenDeath)
            {
                // Mort subite : la première touche qui départage les PV gagne.
                if (!equal) Finish(ra > rb ? 0 : 1, false, false);
                else if (TimeLeft <= 0f) Finish(-1, true, false);
                return;
            }

            if (TimeLeft > 0f) return;
            if (!equal) Finish(ra > rb ? 0 : 1, false, false);
            else if (SuddenDeathSeconds > 0f)
            {
                SetPhase(MatchPhase.SuddenDeath);
                WentToSuddenDeath = true;
                TimeLeft = SuddenDeathSeconds;
                Emit(MatchEventType.SuddenDeathStarted, -1, -1, SuddenDeathSeconds);
            }
            else Finish(-1, true, false);
        }

        void Finish(int winner, bool draw, bool ko)
        {
            SetPhase(MatchPhase.Finished);
            Winner = winner;
            IsDraw = draw;
            WonByKo = ko && !draw;
            Emit(MatchEventType.RoundFinished, winner, winner >= 0 ? 1 - winner : -1, 0f);
        }

        void SetPhase(MatchPhase phase)
        {
            Phase = phase;
            PhaseTime = 0f;
        }

        void Emit(MatchEventType type, int fighter, int target, float amount, Planar position = default, string techniqueId = null)
        {
            _events.Add(new MatchEvent
            {
                Type = type, Fighter = fighter, Target = target, Amount = amount, Position = position,
                TechniqueId = techniqueId, Slot = -1,
            });
        }

        void ClampToArena(FighterModel f)
        {
            float lim = ArenaHalfSize - f.Stats.Radius;
            Planar p = f.Position;
            float x = p.X < -lim ? -lim : p.X > lim ? lim : p.X;
            float z = p.Z < -lim ? -lim : p.Z > lim ? lim : p.Z;
            if (x != p.X || z != p.Z) f.SetPosition(new Planar(x, z));
        }

        void Separate()
        {
            Planar d = B.Position - A.Position;
            float minDist = A.Stats.Radius + B.Stats.Radius;
            float dist = d.Magnitude;
            if (dist >= minDist) return;
            Planar push = (dist < 1e-4f ? new Planar(0f, 1f) : d.Normalized) * ((minDist - dist) * 0.5f);
            A.SetPosition(A.Position - push);
            B.SetPosition(B.Position + push);
        }
    }
}
