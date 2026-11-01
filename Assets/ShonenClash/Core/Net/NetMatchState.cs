namespace ShonenClash.Core.Net
{
    /// <summary>
    /// État d'un combattant tel que l'hôte le diffuse. POINT D'EXTENSION : un nouveau champ s'ajoute
    /// ici, puis À LA FIN de <see cref="Write"/> et de <see cref="Read"/> (gardé par <c>r.Has(end, taille)</c>) ;
    /// les blocs à longueur préfixée gardent la compatibilité dans les deux sens (255 octets au plus par bloc).
    /// </summary>
    public struct NetFighterState
    {
        // Format 1 (P0)
        public Planar Position;
        public Planar Facing;
        public FighterState State;
        public AttackPhase Phase;
        public float Hp;
        public float MaxHp;
        public float Energy;
        public float Stamina;
        public float StaminaMax;
        /// <summary>Jauge d'ultime en barres (0 à <see cref="FighterModel.UltimateBarsMax"/>).</summary>
        public float Ultimate;
        /// <summary>Touches du combo en cours de ce combattant (attaquant).</summary>
        public int Combo;

        // Format 2 (P1)
        public float EnergyMax;
        public float GuardGauge;
        public float GuardGaugeMax;
        /// <summary>Temps passé dans l'état courant (pilote les poses du mannequin).</summary>
        public float StateTime;
        /// <summary>Rang dans la chaîne de coups légers (-1 hors attaque légère).</summary>
        public int ComboIndex;
        public ComboRank ComboRank;
        /// <summary>Bits 0..2 : techniques des emplacements 1..3 utilisables (énergie suffisante).</summary>
        public int TechniqueReadyMask;
        public bool UltimateReady;
        public bool Invulnerable;
        public bool PhaseTwoReached;
        /// <summary>Technique ou ultime en cours (null sinon).</summary>
        public string ActiveTechniqueId;

        // Format 3 (compétences du héros, HeroSkillEffects)
        public bool AuraActive;
        public float AuraTimeLeft;
        public bool IsReleased;
        public float ReleasedTimeLeft;
        public bool HasFinalForm;

        const byte FlagUltimateReady = 1, FlagInvulnerable = 2, FlagPhaseTwo = 4;
        const byte FlagAura = 1, FlagReleased = 2, FlagFinalForm = 4;

        /// <summary>Tout ce que porte la vue (P0 + P1). <see cref="ComboIndex"/> et <see cref="ComboRank"/> n'y sont pas : voir <see cref="FromFighter"/>.</summary>
        public static NetFighterState FromView(in FighterView view)
        {
            return new NetFighterState
            {
                Position = view.Position,
                Facing = view.Facing,
                State = view.State,
                Phase = view.Phase,
                Hp = view.Hp,
                MaxHp = view.MaxHp,
                Stamina = view.Stamina,
                StaminaMax = view.StaminaMax,
                Energy = view.Energy,
                EnergyMax = view.EnergyMax,
                Ultimate = view.UltimateGauge,
                UltimateReady = view.UltimateReady,
                GuardGauge = view.GuardGauge,
                GuardGaugeMax = view.GuardGaugeMax,
                Combo = view.ComboCount,
                Invulnerable = view.Invulnerable,
                StateTime = view.StateTime,
                TechniqueReadyMask = view.TechniqueReadyMask,
                ActiveTechniqueId = view.ActiveTechniqueId,
                PhaseTwoReached = view.PhaseTwoReached,
                AuraActive = view.AuraActive,
                AuraTimeLeft = view.AuraTimeLeft,
                IsReleased = view.IsReleased,
                ReleasedTimeLeft = view.ReleasedTimeLeft,
                HasFinalForm = view.HasFinalForm,
                ComboIndex = -1,
            };
        }

        /// <summary>Vue complète + chaîne légère et rang du combo (lus sur le modèle).</summary>
        public static NetFighterState FromFighter(FighterModel fighter)
        {
            NetFighterState s = FromView(fighter.View);
            s.ComboIndex = fighter.ComboIndex;
            s.ComboRank = fighter.ComboRank;
            return s;
        }

        /// <summary>Vue reconstruite côté client (HUD, IA locale éventuelle). Rayon et portée viennent des données du perso.</summary>
        public FighterView ToView(float radius, float attackReach)
        {
            return new FighterView(Position, Facing, State, Phase, Hp, MaxHp, Stamina, StaminaMax, radius, attackReach,
                Energy, EnergyMax, Ultimate, UltimateReady, GuardGauge, GuardGaugeMax, Combo, Invulnerable, StateTime,
                TechniqueReadyMask, ActiveTechniqueId, PhaseTwoReached,
                AuraActive, AuraTimeLeft, IsReleased, ReleasedTimeLeft, HasFinalForm);
        }

        /// <summary>Vue reconstruite avec le rayon et la portée de la fiche du perso.</summary>
        public FighterView ToView(CharacterData data)
        {
            return data == null ? ToView(0.45f, 1.6f) : ToView(data.Stats.Radius, data.Stats.AttackReach);
        }

        public void Write(NetWriter w)
        {
            int block = w.BeginBlock();
            w.WriteFloat(Position.X);
            w.WriteFloat(Position.Z);
            w.WriteFloat(Facing.X);
            w.WriteFloat(Facing.Z);
            w.WriteByte((byte)State);
            w.WriteByte((byte)Phase);
            w.WriteFloat(Hp);
            w.WriteFloat(MaxHp);
            w.WriteFloat(Energy);
            w.WriteFloat(Stamina);
            w.WriteFloat(StaminaMax);
            w.WriteFloat(Ultimate);
            w.WriteInt32(Combo);
            // Format 2
            w.WriteFloat(EnergyMax);
            w.WriteFloat(GuardGauge);
            w.WriteFloat(GuardGaugeMax);
            w.WriteFloat(StateTime);
            w.WriteSByte((sbyte)(ComboIndex < -1 ? -1 : ComboIndex > 127 ? 127 : ComboIndex));
            w.WriteByte((byte)ComboRank);
            w.WriteByte((byte)TechniqueReadyMask);
            byte flags = 0;
            if (UltimateReady) flags |= FlagUltimateReady;
            if (Invulnerable) flags |= FlagInvulnerable;
            if (PhaseTwoReached) flags |= FlagPhaseTwo;
            w.WriteByte(flags);
            w.WriteString(ActiveTechniqueId, 32);
            // Format 3 : compétences du héros (9 octets).
            byte skillFlags = 0;
            if (AuraActive) skillFlags |= FlagAura;
            if (IsReleased) skillFlags |= FlagReleased;
            if (HasFinalForm) skillFlags |= FlagFinalForm;
            w.WriteByte(skillFlags);
            w.WriteFloat(AuraTimeLeft);
            w.WriteFloat(ReleasedTimeLeft);
            // Nouveaux champs : ici, à la fin.
            w.EndBlock(block);
        }

        public static NetFighterState Read(NetReader r)
        {
            int end = r.BeginBlock();
            var s = new NetFighterState { ComboIndex = -1 };
            if (r.Has(end, 16))
            {
                s.Position = new Planar(r.ReadFloat(), r.ReadFloat());
                s.Facing = new Planar(r.ReadFloat(), r.ReadFloat());
            }
            if (r.Has(end, 2))
            {
                s.State = (FighterState)r.ReadByte();
                s.Phase = (AttackPhase)r.ReadByte();
            }
            if (r.Has(end, 4)) s.Hp = r.ReadFloat();
            if (r.Has(end, 4)) s.MaxHp = r.ReadFloat();
            if (r.Has(end, 4)) s.Energy = r.ReadFloat();
            if (r.Has(end, 4)) s.Stamina = r.ReadFloat();
            if (r.Has(end, 4)) s.StaminaMax = r.ReadFloat();
            if (r.Has(end, 4)) s.Ultimate = r.ReadFloat();
            if (r.Has(end, 4)) s.Combo = r.ReadInt32();
            // Format 2
            if (r.Has(end, 16))
            {
                s.EnergyMax = r.ReadFloat();
                s.GuardGauge = r.ReadFloat();
                s.GuardGaugeMax = r.ReadFloat();
                s.StateTime = r.ReadFloat();
            }
            if (r.Has(end, 4))
            {
                s.ComboIndex = r.ReadSByte();
                s.ComboRank = (ComboRank)r.ReadByte();
                s.TechniqueReadyMask = r.ReadByte();
                byte flags = r.ReadByte();
                s.UltimateReady = (flags & FlagUltimateReady) != 0;
                s.Invulnerable = (flags & FlagInvulnerable) != 0;
                s.PhaseTwoReached = (flags & FlagPhaseTwo) != 0;
            }
            if (r.Has(end, 1))
            {
                string id = r.ReadString();
                s.ActiveTechniqueId = id.Length == 0 ? null : id;
            }
            // Format 3 : compétences du héros.
            if (r.Has(end, 1))
            {
                byte skillFlags = r.ReadByte();
                s.AuraActive = (skillFlags & FlagAura) != 0;
                s.IsReleased = (skillFlags & FlagReleased) != 0;
                s.HasFinalForm = (skillFlags & FlagFinalForm) != 0;
            }
            if (r.Has(end, 8))
            {
                s.AuraTimeLeft = r.ReadFloat();
                s.ReleasedTimeLeft = r.ReadFloat();
            }
            // Nouveaux champs : ici, chacun gardé par r.Has(end, taille).
            r.EndBlock(end);
            return s;
        }
    }

    /// <summary>
    /// Projectile vivant (ou détruit ce tick) tel que l'hôte le diffuse. Le client l'affiche sans le simuler ;
    /// <see cref="StateInterpolator.ProjectilePosition"/> le recale sur la ligne de temps interpolée des combattants.
    /// </summary>
    public struct NetProjectileState
    {
        public int Id;
        public int Owner;
        public string TechniqueId;
        public Planar Position;
        public Planar Direction;
        public float Speed;
        public float Radius;
        public bool Alive;
        public bool IsUltimate;

        public static NetProjectileState From(ProjectileModel p) => new NetProjectileState
        {
            Id = p.Id,
            Owner = p.Owner,
            TechniqueId = p.TechniqueId,
            Position = p.Position,
            Direction = p.Direction,
            Speed = p.Speed,
            Radius = p.Radius,
            Alive = p.Alive,
            IsUltimate = p.IsUltimate,
        };

        public void Write(NetWriter w)
        {
            int block = w.BeginBlock();
            w.WriteInt32(Id);
            w.WriteSByte((sbyte)Owner);
            w.WriteString(TechniqueId, 32);
            w.WriteFloat(Position.X);
            w.WriteFloat(Position.Z);
            w.WriteFloat(Direction.X);
            w.WriteFloat(Direction.Z);
            w.WriteFloat(Speed);
            w.WriteFloat(Radius);
            w.WriteByte((byte)((Alive ? 1 : 0) | (IsUltimate ? 2 : 0)));
            w.EndBlock(block);
        }

        public static NetProjectileState Read(NetReader r)
        {
            int end = r.BeginBlock();
            var p = new NetProjectileState();
            if (r.Has(end, 5))
            {
                p.Id = r.ReadInt32();
                p.Owner = r.ReadSByte();
            }
            if (r.Has(end, 1)) p.TechniqueId = r.ReadString();
            if (r.Has(end, 24))
            {
                p.Position = new Planar(r.ReadFloat(), r.ReadFloat());
                p.Direction = new Planar(r.ReadFloat(), r.ReadFloat());
                p.Speed = r.ReadFloat();
                p.Radius = r.ReadFloat();
            }
            if (r.Has(end, 1))
            {
                byte flags = r.ReadByte();
                p.Alive = (flags & 1) != 0;
                p.IsUltimate = (flags & 2) != 0;
            }
            r.EndBlock(end);
            return p;
        }
    }

    /// <summary>
    /// Événement de combat relayé au client (VFX, sons, bannières). Chaque événement porte un identifiant 16 bits
    /// croissant ; l'hôte répète les événements récents dans plusieurs états successifs (redondance contre la perte)
    /// et <see cref="ClientSession"/> ne lève chacun qu'une fois.
    /// </summary>
    public struct NetMatchEvent
    {
        public ushort Id;
        public MatchEventType Type;
        public int Fighter;
        public int Target;
        public float Amount;
        public Planar Position;
        public string TechniqueId;
        public int Slot;
        public int ProjectileId;
        public HitOutcome Outcome;
        public ProjectileEndReason Reason;
        public int Hits;
        public ComboRank Rank;

        public static NetMatchEvent From(in MatchEvent e, ushort id) => new NetMatchEvent
        {
            Id = id,
            Type = e.Type,
            Fighter = e.Fighter,
            Target = e.Target,
            Amount = e.Amount,
            Position = e.Position,
            TechniqueId = e.TechniqueId,
            Slot = e.Slot,
            ProjectileId = e.ProjectileId,
            Outcome = e.Outcome,
            Reason = e.Reason,
            Hits = e.Hits,
            Rank = e.Rank,
        };

        /// <summary>Événement du noyau équivalent (pour réutiliser côté client le code VFX/sons du solo).</summary>
        public MatchEvent ToMatchEvent() => new MatchEvent
        {
            Type = Type,
            Fighter = Fighter,
            Target = Target,
            Amount = Amount,
            Position = Position,
            TechniqueId = TechniqueId,
            Slot = Slot,
            ProjectileId = ProjectileId,
            Outcome = Outcome,
            Reason = Reason,
            Hits = Hits,
            Rank = Rank,
        };

        static sbyte Small(int v) => (sbyte)(v < -128 ? -128 : v > 127 ? 127 : v);

        public void Write(NetWriter w)
        {
            int block = w.BeginBlock();
            w.WriteUInt16(Id);
            w.WriteByte((byte)Type);
            w.WriteSByte(Small(Fighter));
            w.WriteSByte(Small(Target));
            w.WriteFloat(Amount);
            w.WriteFloat(Position.X);
            w.WriteFloat(Position.Z);
            w.WriteSByte(Small(Slot));
            w.WriteInt32(ProjectileId);
            w.WriteByte((byte)Outcome);
            w.WriteByte((byte)Reason);
            w.WriteByte((byte)(Hits < 0 ? 0 : Hits > 255 ? 255 : Hits));
            w.WriteByte((byte)Rank);
            w.WriteString(TechniqueId, 32);
            w.EndBlock(block);
        }

        public static NetMatchEvent Read(NetReader r)
        {
            int end = r.BeginBlock();
            var e = new NetMatchEvent { Fighter = -1, Target = -1, Slot = -1 };
            if (r.Has(end, 5))
            {
                e.Id = r.ReadUInt16();
                e.Type = (MatchEventType)r.ReadByte();
                e.Fighter = r.ReadSByte();
                e.Target = r.ReadSByte();
            }
            if (r.Has(end, 12))
            {
                e.Amount = r.ReadFloat();
                e.Position = new Planar(r.ReadFloat(), r.ReadFloat());
            }
            if (r.Has(end, 9))
            {
                e.Slot = r.ReadSByte();
                e.ProjectileId = r.ReadInt32();
                e.Outcome = (HitOutcome)r.ReadByte();
                e.Reason = (ProjectileEndReason)r.ReadByte();
                e.Hits = r.ReadByte();
                e.Rank = (ComboRank)r.ReadByte();
            }
            if (r.Has(end, 1))
            {
                string id = r.ReadString();
                e.TechniqueId = id.Length == 0 ? null : id;
            }
            r.EndBlock(end);
            return e;
        }
    }

    /// <summary>
    /// Photo du match diffusée par l'hôte (~30 Hz). Le combattant A est l'hôte (slot 0), B le client (slot 1).
    /// Côté hôte, la remplir avec <see cref="NetStateBuilder"/> ; les tableaux de projectiles et d'événements
    /// appartiennent alors au constructeur (valables jusqu'à sa prochaine capture). Côté client, chaque lecture alloue les siens.
    /// </summary>
    public struct NetMatchState
    {
        /// <summary>Version du format d'état : 2 = champs P1 (set, cinématique, projectiles, événements).</summary>
        public const byte FormatVersion = 2;
        /// <summary>Nombre maximal de projectiles et d'événements par état (un datagramme reste sous ~1 200 octets).</summary>
        public const int MaxProjectiles = 8;
        public const int MaxEvents = 16;

        /// <summary>Tick de simulation de l'hôte (monotone sur toute la session, revanches comprises).</summary>
        public uint Tick;
        public byte Version;
        /// <summary>Phase de la manche en cours (intro, combat, mort subite, terminée).</summary>
        public MatchPhase Phase;
        /// <summary>Temps restant de la manche en secondes (de la mort subite pendant celle-ci).</summary>
        public float TimeLeft;
        /// <summary>Numéro de la manche en cours : 1 = première (comme <see cref="SetModel.Round"/>), 0 = inconnu.</summary>
        public byte Round;
        /// <summary>Manches gagnées par A et par B.</summary>
        public byte ScoreA;
        public byte ScoreB;
        /// <summary>Vainqueur de la manche en cours une fois terminée : 0 = A, 1 = B, -1 = pas encore / nulle.</summary>
        public sbyte Winner;

        // Format 2 : set, cinématique
        public SetPhase SetPhase;
        public byte RoundsToWin;
        /// <summary>Vainqueur du set une fois terminé (-1 = pas encore / nul).</summary>
        public sbyte SetWinner;
        public bool SetDraw;
        /// <summary>Pause entre deux manches : temps restant avant la suivante.</summary>
        public float RoundOverTimeLeft;
        /// <summary>Temps passé dans la phase de manche (intro : « PRÊT… COMBAT ! »).</summary>
        public float PhaseTime;
        public bool RoundDraw;
        public bool RoundByKo;
        public bool WentToSuddenDeath;
        public bool CinematicActive;
        public sbyte CinematicOwner;
        public float CinematicTime;
        public float CinematicDuration;
        public string CinematicTechniqueId;

        public NetFighterState A;
        public NetFighterState B;

        // Sections finales (format 2)
        public NetProjectileState[] Projectiles;
        public int ProjectileCount;
        public NetMatchEvent[] Events;
        public int EventCount;

        public bool IsSuddenDeath => Phase == MatchPhase.SuddenDeath;
        public NetFighterState GetFighter(int slot) => slot == 0 ? A : B;
        public int Score(int slot) => slot == 0 ? ScoreA : ScoreB;

        const byte FlagRoundDraw = 1, FlagRoundByKo = 2, FlagSuddenDeath = 4, FlagCinematic = 8, FlagSetDraw = 16;

        public void Write(NetWriter w)
        {
            w.WriteByte(FormatVersion);
            int block = w.BeginBlock();
            w.WriteUInt32(Tick);
            w.WriteByte((byte)Phase);
            w.WriteFloat(TimeLeft);
            w.WriteByte(Round);
            w.WriteByte(ScoreA);
            w.WriteByte(ScoreB);
            w.WriteSByte(Winner);
            // Format 2
            w.WriteByte((byte)SetPhase);
            w.WriteByte(RoundsToWin);
            w.WriteSByte(SetWinner);
            w.WriteFloat(RoundOverTimeLeft);
            w.WriteFloat(PhaseTime);
            byte flags = 0;
            if (RoundDraw) flags |= FlagRoundDraw;
            if (RoundByKo) flags |= FlagRoundByKo;
            if (WentToSuddenDeath) flags |= FlagSuddenDeath;
            if (CinematicActive) flags |= FlagCinematic;
            if (SetDraw) flags |= FlagSetDraw;
            w.WriteByte(flags);
            w.WriteSByte(CinematicOwner);
            w.WriteFloat(CinematicTime);
            w.WriteFloat(CinematicDuration);
            w.WriteString(CinematicTechniqueId, 32);
            // Nouveaux champs de match : ici, à la fin.
            w.EndBlock(block);
            A.Write(w);
            B.Write(w);

            // Sections finales : liste de projectiles puis liste d'événements (chaque élément dans son bloc).
            int pc = ProjectileCount < 0 ? 0 : ProjectileCount > MaxProjectiles ? MaxProjectiles : ProjectileCount;
            if (Projectiles == null) pc = 0;
            else if (pc > Projectiles.Length) pc = Projectiles.Length;
            w.WriteByte((byte)pc);
            for (int i = 0; i < pc; i++) Projectiles[i].Write(w);

            // Les événements les plus récents sont en fin de tableau : on garde la fin si on doit tronquer.
            int ec = EventCount < 0 ? 0 : EventCount;
            if (Events == null) ec = 0;
            else if (ec > Events.Length) ec = Events.Length;
            int first = ec > MaxEvents ? ec - MaxEvents : 0;
            w.WriteByte((byte)(ec - first));
            for (int i = first; i < ec; i++) Events[i].Write(w);
            // Nouvelles sections : ici, à la fin (un lecteur ancien les ignore).
        }

        public static NetMatchState Read(NetReader r)
        {
            var s = new NetMatchState { Version = r.ReadByte(), Winner = -1, SetWinner = -1, CinematicOwner = -1 };
            int end = r.BeginBlock();
            s.Tick = r.ReadUInt32();
            if (r.Has(end, 1)) s.Phase = (MatchPhase)r.ReadByte();
            if (r.Has(end, 4)) s.TimeLeft = r.ReadFloat();
            if (r.Has(end, 3))
            {
                s.Round = r.ReadByte();
                s.ScoreA = r.ReadByte();
                s.ScoreB = r.ReadByte();
            }
            if (r.Has(end, 1)) s.Winner = r.ReadSByte();
            // Format 2
            if (r.Has(end, 3))
            {
                s.SetPhase = (SetPhase)r.ReadByte();
                s.RoundsToWin = r.ReadByte();
                s.SetWinner = r.ReadSByte();
            }
            if (r.Has(end, 8))
            {
                s.RoundOverTimeLeft = r.ReadFloat();
                s.PhaseTime = r.ReadFloat();
            }
            if (r.Has(end, 1))
            {
                byte flags = r.ReadByte();
                s.RoundDraw = (flags & FlagRoundDraw) != 0;
                s.RoundByKo = (flags & FlagRoundByKo) != 0;
                s.WentToSuddenDeath = (flags & FlagSuddenDeath) != 0;
                s.CinematicActive = (flags & FlagCinematic) != 0;
                s.SetDraw = (flags & FlagSetDraw) != 0;
            }
            if (r.Has(end, 9))
            {
                s.CinematicOwner = r.ReadSByte();
                s.CinematicTime = r.ReadFloat();
                s.CinematicDuration = r.ReadFloat();
            }
            if (r.Has(end, 1))
            {
                string id = r.ReadString();
                s.CinematicTechniqueId = id.Length == 0 ? null : id;
            }
            r.EndBlock(end);
            s.A = NetFighterState.Read(r);
            s.B = NetFighterState.Read(r);

            if (s.Version >= 2 && r.Remaining >= 1)
            {
                int pc = r.ReadByte();
                if (pc > 0)
                {
                    s.Projectiles = new NetProjectileState[pc];
                    for (int i = 0; i < pc; i++) s.Projectiles[i] = NetProjectileState.Read(r);
                    s.ProjectileCount = pc;
                }
            }
            if (s.Version >= 2 && r.Remaining >= 1)
            {
                int ec = r.ReadByte();
                if (ec > 0)
                {
                    s.Events = new NetMatchEvent[ec];
                    for (int i = 0; i < ec; i++) s.Events[i] = NetMatchEvent.Read(r);
                    s.EventCount = ec;
                }
            }
            return s;
        }
    }

    /// <summary>Règles imposées par l'hôte et transmises dans Welcome (puis dans Rules si l'hôte les change au lobby).</summary>
    public struct NetMatchRules
    {
        public float RoundSeconds;
        public byte RoundsToWin;
        public float SuddenDeathSeconds;
        public string ArenaId;

        /// <summary>Règles versus par défaut (plan P1–P4 : 2 manches gagnantes, 90 s, mort subite 15 s).</summary>
        public static NetMatchRules Versus => new NetMatchRules
        {
            RoundSeconds = 90f,
            RoundsToWin = 2,
            SuddenDeathSeconds = 15f,
            ArenaId = "noyau",
        };

        /// <summary>Règles du noyau équivalentes (pour construire le <see cref="SetModel"/> côté hôte).</summary>
        public SetRules ToSetRules() => new SetRules
        {
            RoundsToWin = RoundsToWin < 1 ? 1 : RoundsToWin,
            RoundSeconds = RoundSeconds,
            SuddenDeathSeconds = SuddenDeathSeconds,
        };

        public void Write(NetWriter w)
        {
            int block = w.BeginBlock();
            w.WriteFloat(RoundSeconds);
            w.WriteByte(RoundsToWin);
            w.WriteFloat(SuddenDeathSeconds);
            w.WriteString(ArenaId ?? string.Empty, 32);
            w.EndBlock(block);
        }

        public static NetMatchRules Read(NetReader r)
        {
            var rules = Versus;
            int end = r.BeginBlock();
            if (r.Has(end, 4)) rules.RoundSeconds = r.ReadFloat();
            if (r.Has(end, 1)) rules.RoundsToWin = r.ReadByte();
            if (r.Has(end, 4)) rules.SuddenDeathSeconds = r.ReadFloat();
            if (r.Has(end, 1)) rules.ArenaId = r.ReadString();
            r.EndBlock(end);
            return rules;
        }
    }
}
