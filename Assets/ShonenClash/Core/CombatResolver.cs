namespace ShonenClash.Core
{
    /// <summary>Résolution des coups par volumes simples, à pas fixe. Pas de physique.</summary>
    public static class CombatResolver
    {
        /// <summary>Marge ajoutée à la portée du corps à corps pour le coup d'une ruée.</summary>
        public const float RushReachBonus = 0.3f;

        /// <summary>Coup léger ou lourd dont la fenêtre active s'ouvre ce tick : portée + cône.</summary>
        public static HitOutcome TryHit(FighterModel attacker, FighterModel defender)
        {
            if (!attacker.HitWindowOpened || !defender.IsAlive) return HitOutcome.Miss;
            if (!InReachAndCone(attacker, defender, attacker.Stats.AttackReach, out Planar dir)) return HitOutcome.Miss;
            return Deliver(attacker, defender, HitInfo.FromStep(attacker.CurrentStrike), dir, true, null);
        }

        /// <summary>Vrai si la saisie dont la fenêtre s'ouvre ce tick attrape le défenseur (portée courte, cône).</summary>
        public static bool GrabReaches(FighterModel attacker, FighterModel defender) =>
            attacker.GrabWindowOpened && attacker.State == FighterState.Grab && defender.CanBeGrabbed
            && InReachAndCone(attacker, defender, attacker.Stats.GrabRange, out _);

        /// <summary>Projection : imblocable, projette au sol (relevée et remontée rapide comme après un coup lourd).</summary>
        public static HitOutcome DeliverGrab(FighterModel attacker, FighterModel defender)
        {
            Planar delta = defender.Position - attacker.Position;
            Planar dir = delta.Magnitude < 1e-4f ? attacker.Facing : delta.Normalized;
            var hit = new HitInfo
            {
                Damage = attacker.Stats.GrabDamage, Knockback = attacker.Stats.GrabKnockback, Unblockable = true, Knockdown = true,
            };
            attacker.OnGrabLanded();
            if (attacker.EventSink != null)
                attacker.EventSink.Add(new MatchEvent
                {
                    Type = MatchEventType.Grab, Fighter = attacker.Slot, Target = defender.Slot, Position = defender.Position, Slot = -1,
                });
            return Deliver(attacker, defender, hit, dir, true, null);
        }

        /// <summary>Technique de zone : touche tout ce qui est dans le rayon autour du lanceur (360°).</summary>
        public static HitOutcome TryZone(FighterModel owner, FighterModel target, TechniqueDef def)
        {
            if (!target.IsAlive || !InZone(owner, target, def)) return HitOutcome.Miss;
            return Deliver(owner, target, HitInfo.FromTechnique(def), DirTo(owner, target), true, def.Id);
        }

        /// <summary>Coup final d'une ruée : portée du corps à corps (+ marge) et cône.</summary>
        public static HitOutcome TryRush(FighterModel owner, FighterModel target, TechniqueDef def)
        {
            if (!target.IsAlive) return HitOutcome.Miss;
            if (!InReachAndCone(owner, target, owner.Stats.AttackReach + RushReachBonus, out Planar dir)) return HitOutcome.Miss;
            return Deliver(owner, target, HitInfo.FromTechnique(def), dir, true, def.Id);
        }

        /// <summary>Un projectile au contact du défenseur. Pas de recul de l'attaquant sur garde parfaite (il est loin).</summary>
        public static HitOutcome ProjectileHit(FighterModel owner, FighterModel target, ProjectileModel projectile)
        {
            return Deliver(owner, target, HitInfo.FromTechnique(projectile.Technique), projectile.Direction, false, projectile.TechniqueId);
        }

        /// <summary>Vrai si un ultime de corps à corps ou de zone atteint la cible à l'ouverture de sa fenêtre.</summary>
        public static bool UltimateConnects(FighterModel owner, FighterModel target, TechniqueDef def)
        {
            if (!target.IsAlive || target.IsInvulnerable || target.InCinematic) return false;
            switch (def.Kind)
            {
                case TechniqueKind.Zone: return InZone(owner, target, def);
                case TechniqueKind.Rush: return InReachAndCone(owner, target, owner.Stats.AttackReach + RushReachBonus, out _);
                default: return false; // Projectile : la connexion se fait au contact du tir.
            }
        }

        /// <summary>Applique un coup, crédite l'attaquant, gère la garde parfaite et émet l'événement.</summary>
        public static HitOutcome Deliver(FighterModel attacker, FighterModel defender, in HitInfo hit, Planar dir, bool melee, string techniqueId)
        {
            // Multiplicateur de dégâts de l'attaquant (compétences du héros : stats, aura, forme libérée ; 1 sinon).
            HitInfo scaled = hit;
            float scale = attacker.OutgoingDamageScale;
            if (scale != 1f) scaled.Damage *= scale;
            HitOutcome outcome = defender.ReceiveHit(scaled, dir);
            attacker.RegisterLanded(outcome, defender.LastHitDamage, defender.LastHitComboIndex);
            if (outcome == HitOutcome.PerfectGuard && melee)
                attacker.Stagger(defender.Stats.PerfectGuardStagger, -dir * defender.Stats.PerfectGuardPushback);
            else if (outcome == HitOutcome.PerfectDodge && melee)
                attacker.Stagger(defender.Stats.PerfectDodgeStagger, Planar.Zero);
            EmitOutcome(attacker, defender, outcome, defender.LastHitDamage, techniqueId);
            return outcome;
        }

        internal static void EmitOutcome(FighterModel attacker, FighterModel defender, HitOutcome outcome, float damage, string techniqueId)
        {
            if (outcome == HitOutcome.Miss || attacker.EventSink == null) return;
            MatchEventType type;
            switch (outcome)
            {
                case HitOutcome.Blocked: type = MatchEventType.Blocked; break;
                case HitOutcome.PerfectGuard: type = MatchEventType.PerfectGuard; break;
                case HitOutcome.GuardBroken: type = MatchEventType.GuardBroken; break;
                case HitOutcome.Killed: type = MatchEventType.Killed; break;
                case HitOutcome.PerfectDodge: type = MatchEventType.PerfectDodge; break;
                default: type = MatchEventType.Hit; break;
            }
            attacker.EventSink.Add(new MatchEvent
            {
                Type = type, Fighter = attacker.Slot, Target = defender.Slot, Amount = damage, Outcome = outcome,
                Position = defender.Position, TechniqueId = techniqueId, Slot = -1, Hits = defender.LastHitComboIndex,
            });
        }

        static Planar DirTo(FighterModel from, FighterModel to)
        {
            Planar delta = to.Position - from.Position;
            return delta.Magnitude < 1e-4f ? from.Facing : delta.Normalized;
        }

        static bool InZone(FighterModel owner, FighterModel target, TechniqueDef def) =>
            Planar.Distance(owner.Position, target.Position) <= def.Range + target.Stats.Radius;

        static bool InReachAndCone(FighterModel attacker, FighterModel defender, float reach, out Planar dir)
        {
            Planar delta = defender.Position - attacker.Position;
            float dist = delta.Magnitude;
            dir = dist < 1e-4f ? attacker.Facing : delta.Normalized;
            if (dist > reach) return false;
            return Planar.Dot(attacker.Facing, dir) >= attacker.Stats.AttackConeCos;
        }
    }
}
