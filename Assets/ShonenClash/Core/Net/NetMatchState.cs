namespace ShonenClash.Core.Net
{
    /// <summary>
    /// État d'un combattant tel que l'hôte le diffuse. POINT D'EXTENSION : un nouveau champ s'ajoute
    /// ici, puis À LA FIN de <see cref="Write"/> et de <see cref="Read"/> (gardé par <c>r.Has(end, taille)</c>) ;
    /// les blocs à longueur préfixée gardent la compatibilité dans les deux sens.
    /// </summary>
    public struct NetFighterState
    {
        public Planar Position;
        public Planar Facing;
        public FighterState State;
        public AttackPhase Phase;
        public float Hp;
        public float MaxHp;
        public float Energy;
        public float Stamina;
        public float StaminaMax;
        public float Ultimate;
        public int Combo;

        /// <summary>
        /// Construit l'état réseau depuis la vue du combattant. Énergie, jauge d'ultime et combo ne sont pas
        /// encore dans <see cref="FighterView"/> (ajout P1) : on les passe à part en attendant la fusion.
        /// </summary>
        public static NetFighterState FromView(in FighterView view, float energy = 0f, float ultimate = 0f, int combo = 0)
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
                Energy = energy,
                Ultimate = ultimate,
                Combo = combo,
            };
        }

        /// <summary>Vue reconstruite côté client (HUD, IA locale éventuelle). Rayon et portée viennent des données du perso.</summary>
        public FighterView ToView(float radius, float attackReach)
        {
            return new FighterView(Position, Facing, State, Phase, Hp, MaxHp, Stamina, StaminaMax, radius, attackReach);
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
            // Nouveaux champs : ici, à la fin.
            w.EndBlock(block);
        }

        public static NetFighterState Read(NetReader r)
        {
            int end = r.BeginBlock();
            var s = new NetFighterState();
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
            // Nouveaux champs : ici, chacun gardé par r.Has(end, taille).
            r.EndBlock(end);
            return s;
        }
    }

    /// <summary>Photo du match diffusée par l'hôte (~30 Hz). Le combattant A est l'hôte (slot 0), B le client (slot 1).</summary>
    public struct NetMatchState
    {
        /// <summary>Version du format d'état ; un lecteur l'expose pour adapter l'affichage si besoin.</summary>
        public const byte FormatVersion = 1;

        /// <summary>Tick de simulation de l'hôte (monotone sur toute la session, revanches comprises).</summary>
        public uint Tick;
        public byte Version;
        public MatchPhase Phase;
        /// <summary>Temps restant du round en secondes.</summary>
        public float TimeLeft;
        /// <summary>Numéro de manche (0 = première).</summary>
        public byte Round;
        public byte ScoreA;
        public byte ScoreB;
        /// <summary>0 = A, 1 = B, -1 = pas encore / égalité.</summary>
        public sbyte Winner;
        public NetFighterState A;
        public NetFighterState B;

        public NetFighterState GetFighter(int slot) => slot == 0 ? A : B;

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
            // Nouveaux champs de match : ici, à la fin.
            w.EndBlock(block);
            A.Write(w);
            B.Write(w);
        }

        public static NetMatchState Read(NetReader r)
        {
            var s = new NetMatchState { Version = r.ReadByte(), Winner = -1 };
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
            r.EndBlock(end);
            s.A = NetFighterState.Read(r);
            s.B = NetFighterState.Read(r);
            return s;
        }
    }

    /// <summary>Règles imposées par l'hôte et transmises dans Welcome. Extensible comme les états.</summary>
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
