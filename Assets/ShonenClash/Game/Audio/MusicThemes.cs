using System.Text;

namespace ShonenClash.Game.Audio
{
    /// <summary>
    /// Les thèmes musicaux du jeu, écrits comme une partition : un seul leitmotif (celui de Kevin Hoshino, voir <see cref="MusicScore"/>)
    /// décliné dans chaque morceau. Les ids des arènes sont ceux d'<c>ArenaTheme</c> (noyau, cimes_ambre, val_lanternes, cite_cloches, archipel_marees),
    /// donc <c>MusicDirector.Play(arenaId)</c> suffit. Pur C# (aucun appel Unity) : exécutable sur un thread de fond.
    /// <para>
    /// Forme des boucles de 8 mesures : A (mesures 1–2) · A' (3–4) · B (5–6, contre-chant, filtre qui s'ouvre) · A (7–8).
    /// Dans <c>noyau</c> le leitmotif est joué en entier (A + A' = 4 mesures) ; dans les autres arènes A est une citation de deux mesures
    /// (les deux premières du leitmotif, dans la gamme et le timbre de l'arène) et A' est une phrase propre à l'arène.
    /// Batterie : 8 mesures écrites, deux moitiés de quatre mesures qui diffèrent, un roulement en fin de chaque moitié, et un « break »
    /// (la batterie et la basse se taisent sur la seconde moitié de la mesure 6) juste avant la reprise.
    /// </para>
    /// </summary>
    public static class MusicThemes
    {
        public const string Menu = "menu";
        public const string Noyau = "noyau";
        public const string CimesAmbre = "cimes_ambre";
        public const string ValLanternes = "val_lanternes";
        public const string CiteCloches = "cite_cloches";
        public const string ArchipelMarees = "archipel_marees";
        public const string Final = "final";
        public const string Victory = "victoire";
        public const string Defeat = "defaite";

        /// <summary>Tous les ids de thèmes, dans l'ordre d'écoute conseillé.</summary>
        public static readonly string[] Ids =
        {
            Menu, Noyau, CimesAmbre, ValLanternes, CiteCloches, ArchipelMarees, Final, Victory, Defeat
        };

        /// <summary>Vrai si l'id correspond à un thème connu.</summary>
        public static bool Has(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < Ids.Length; i++)
            {
                if (Ids[i] == id) return true;
            }
            return false;
        }

        /// <summary>Construit le motif d'un thème (nouvel objet à chaque appel), ou null si l'id est inconnu.</summary>
        public static MusicMotif Get(string id)
        {
            switch (id)
            {
                case Menu: return BuildMenu();
                case Noyau: return BuildNoyau();
                case CimesAmbre: return BuildTerresKi();
                case ValLanternes: return BuildValLanternes();
                case CiteCloches: return BuildSoulSociety();
                case ArchipelMarees: return BuildPontNavire();
                case Final: return BuildFinal();
                case Victory: return BuildVictory();
                case Defeat: return BuildDefeat();
                default: return null;
            }
        }

        // ------------------------------------------------------------------ outils d'écriture

        private static Chord C(int root, ChordKind kind)
        {
            return new Chord(root, kind);
        }

        /// <summary>Notes d'une phrase écrite en degrés (voir <see cref="MusicScore.Line"/>).</summary>
        private static JingleNote[] N(string notation, int[] scale, float startBeat = 0f, int transpose = 0)
        {
            return MusicScore.Line(notation, scale, startBeat, transpose);
        }

        /// <summary>Percussions : une chaîne par mesure ; 8 caractères = 8 croches (chacune sur deux doubles-croches), 16 caractères = 16 doubles-croches.</summary>
        private static string D(params string[] bars)
        {
            return Expand(bars, '.');
        }

        /// <summary>Basse : même principe, chaque note de la grille de croches dure une croche.</summary>
        private static string Bs(params string[] bars)
        {
            return Expand(bars, '-');
        }

        private static string Expand(string[] bars, char fill)
        {
            var sb = new StringBuilder(bars.Length * 16);
            for (int i = 0; i < bars.Length; i++)
            {
                string b = bars[i];
                if (b.Length == 16)
                {
                    sb.Append(b);
                    continue;
                }
                for (int k = 0; k < b.Length; k++)
                {
                    char c = b[k];
                    sb.Append(c);
                    sb.Append(c == '.' ? '.' : c == '-' ? '-' : fill);
                }
            }
            return sb.ToString();
        }

        // Courbes de filtre (temps, Hz) : fermé en A, s'ouvre sur toute la section B (temps 16 à 24), referme à la reprise.
        private static float[] OpenOnB(float closed, float open, float reprise)
        {
            return new[] { 0f, closed, 15.5f, closed, 16f, closed * 0.85f, 23.5f, open, 24f, reprise, 32f, closed };
        }

        // ------------------------------------------------------------------ leitmotif et phrases propres aux thèmes

        // Les deux dernières mesures de A' pour chaque arène, et la section B (notation en degrés, voir MusicScore).
        private const string NtNoyauB = "3':1.5 1':.5 7:1 5:1 | 5:1 4:1 2:2";
        private const string NtNoyauCounter = "3:2 5:2 | 2:2 7,:2";

        private const string NtTerresAnswer = "4:1 4:.5 5:.5 6:1 1':1 | 7:2 6:1 4:1";
        private const string NtTerresB = "3':1.5 2':.5 1':1 6:1 | 4:1 3:1 2:1 1:1";
        private const string NtTerresCounter = "6,:.5 1:.5 3:.5 1:.5 6,:.5 1:.5 3:.5 1:.5 | 4,:.5 6,:.5 1:.5 6,:.5 4,:.5 6,:.5 1:.5 6,:.5";

        private const string NtForetAnswer = "4:1 5:.5 6:.5 7:1 1':1 | 5:1 3:1 1:2";
        private const string NtForetB = "6:1.5 5:.5 3:1 1:1 | 5:1 4:1 2:1 5,:1";
        private const string NtForetCounter = "6,:1 1:1 3:1 1:1 | 5,:1 2:1 5:1 2:1";

        private const string NtSoulAnswer = "4:1 5:.5 6:.5 7:1 1':1 | 5:1 3:1 1:2";
        private const string NtSoulB = "3':2 1':2 | 5:2 4:1 2:1";
        private const string NtSoulCounter = "1:2 7,:2 | 2:2 7,:2";

        private const string NtPontAnswer = "4:1 5:.5 6:.5 7:1 1':1 | 5:1 3:1 1:2";
        private const string NtPontB = "1':1.5 7:.5 6:1 5:1 | 4:1 3:1 2:1 1:1";
        private const string NtPontCounter = "3:2 5:2 | 1:2 5:2";

        private const string NtMenuA = "3:2 5:1 6:1 | 5:3 3:1";
        private const string NtMenuA2 = "6:1.5 5:.5 4:1 3:1 | 2:2 7,:1 2:1";
        private const string NtMenuB = "7:1 6:1 5:1 3:1 | 1':2 7:1 5:1";
        private const string NtMenuCounter = "5,:2 7,:2 | 6,:2 1:2";

        private const string NtVictory = MusicScore.LeitmotifHook + " | 5:1 1':3";

        private const string NtDefeatLow = "5,:1 4,:1 1,:2";

        // ------------------------------------------------------------------ menu : calme, do majeur, 100 BPM

        private static MusicMotif BuildMenu()
        {
            int[] sc = MusicScales.Major;
            return new MusicMotif
            {
                Id = Menu, Bpm = 100f, Bars = 8, KeyRoot = 60, Scale = sc,
                Chords = new[]
                {
                    C(0, ChordKind.Maj7), C(9, ChordKind.Min7), C(5, ChordKind.Maj7), C(7, ChordKind.Major),
                    C(4, ChordKind.Min7), C(9, ChordKind.Min7), C(0, ChordKind.Maj7), C(5, ChordKind.Maj7)
                },
                Lines = new[]
                {
                    // Mélodie propre au menu (A, A', B), puis le cri du héros en douceur à la reprise.
                    new MusicLine
                    {
                        Voice = LeadVoice.Sine, Gain = 1f, EchoBeats = 0.75f, EchoGain = 0.3f,
                        CutoffCurve = OpenOnB(2600f, 6500f, 2800f),
                        Notes = MusicScore.Join(N(NtMenuA, sc), N(NtMenuA2, sc, 8f), N(NtMenuB, sc, 16f), N(MusicScore.LeitmotifHook, sc, 24f))
                    },
                    new MusicLine
                    {
                        Voice = LeadVoice.Bell, Gain = 0.45f, Pan = 0.3f,
                        Notes = N(MusicScore.LeitmotifHook, sc, 24f)
                    },
                    new MusicLine
                    {
                        Voice = LeadVoice.Triangle, Gain = 0.6f, Pan = 0.35f, Cutoff = 1800f,
                        Notes = N(NtMenuCounter, sc, 16f)
                    }
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 8,
                        BassVoice = BassVoice.Saw, BassCutoff = 380f, BassGain = 0.9f,
                        Bass = Bs("1-------5-------", "1-------5-------", "1-------5-------", "1-------5-----<-",
                                  "1-------5-------", "1-------5-------", "1-------5-------", "1-------5-----<-"),
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Triangle, PadAttack = 0.55f, PadGain = 1f, PadLow = 55, PadReverb = 0.35f,
                        Drums = new DrumPattern(DrumKit.Electro,
                            D("o...o...", "o...o...", "o...o...", "o...o..o", "o...o...", "o...o...", "o...o...", "o...o..."),
                            D("........", "........", "........", "........", "....o...", "....o...", "....o...", "....o..."),
                            D("..o...o.", "..o...o.", "..o...o.", "o.o.o.o.", "..o...o.", "..o...o.", "..o...o.", "o.o.o.o."),
                            ""),
                        Drive = new DrumPattern(DrumKit.Electro,
                            D("x...x...", "x...x...", "x...x...", "x...x...", "x...x...", "x...x...", "x...x...", "x...x..."),
                            D("..x...x.", "..x...x.", "..x...x.", "..x...x.", "..x...x.", "..x...x.", "..x...x.", "..x...x."),
                            D("x.x.x.x.", "x.x.x.x.", "x.x.x.x.", "x.x.x.x.", "x.x.x.x.", "x.x.x.x.", "x.x.x.x.", "x.x.x.x."),
                            ""),
                        DrumGain = 0.7f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ noyau : le leitmotif en entier, ré dorien, synthé, 112 BPM

        private static MusicMotif BuildNoyau()
        {
            int[] sc = MusicScales.Dorian;
            return new MusicMotif
            {
                Id = Noyau, Bpm = 112f, Bars = 8, KeyRoot = 62, Scale = sc, DrumTrimDb = 2.5f,
                // i · IV · VII · i  |  III · VII · i · IV
                Chords = new[]
                {
                    C(0, ChordKind.Min7), C(5, ChordKind.Major), C(10, ChordKind.Major), C(0, ChordKind.Min7),
                    C(3, ChordKind.Major), C(10, ChordKind.Major), C(0, ChordKind.Min7), C(5, ChordKind.Major)
                },
                Lines = new[]
                {
                    new MusicLine
                    {
                        Voice = LeadVoice.Synth, Gain = 1f, EchoBeats = 0.75f, EchoGain = 0.4f,
                        CutoffCurve = OpenOnB(1700f, 5200f, 2000f),
                        Notes = MusicScore.Join(N(MusicScore.Leitmotif, sc), N(NtNoyauB, sc, 16f), N(MusicScore.LeitmotifHook, sc, 24f))
                    },
                    new MusicLine
                    {
                        Voice = LeadVoice.Flute, Gain = 0.7f, Pan = 0.3f, Cutoff = 3500f,
                        Notes = N(NtNoyauCounter, sc, 16f)
                    }
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 8,
                        BassVoice = BassVoice.Saw, BassCutoff = 520f, BassGain = 0.9f,
                        Bass = Bs("1.1.1.5<", "1.1.1.5>", "1.1.1.8.", "1.1.1.5.",
                                  "1.1.1.5.", "1.1.1.1.........", "1.1.1.8.", "1.1.1.5<"),
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 0.8f, PadGain = 0.9f, PadCutoff = 1100f, PadLow = 50, PadReverb = 0.3f,
                        Drums = new DrumPattern(DrumKit.Electro,
                            D("x...xo..", "x...x...", "x...xo..", "x...x.xo",
                              "x..xx.o.", "x...x...........", "x...xo..", "x..xx.xo"),
                            D("....x...", "....x...", "....x...", "........x.....xx",
                              "..x...x.", "....x...o.o.oxXX", "..x...x.", "....x.......x.xx"),
                            D("o.o.o.o.", "o.o.o.o.", "o.o.o.o.", "o.o.o.oo",
                              "x.o.x.o.", "x.o.x.o.........", "X.o.x.o.", "x.o.x.o."),
                            D("........", "........", "........", "......x.",
                              "........", "........", "........", "..........x.x.xx")),
                        Drive = new DrumPattern(DrumKit.Electro,
                            D("x...x...", "x...x...", "x...x...", "x...x...", "x...x...", "x...x...........", "x...x...", "x...x..."),
                            D("....x...", "....x...", "....x...", "....x...", "....x...", "....x...........", "....x...", "....x..."),
                            D("o.x.o.x.", "o.x.o.x.", "o.x.o.x.", "o.x.o.x.", "o.x.o.x.", "o.x.o.x.........", "o.x.o.x.", "o.x.o.x."),
                            ""),
                        DrumGain = 0.85f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ cimes_ambre : mi majeur, énergique, taiko, 140 BPM

        private static MusicMotif BuildTerresKi()
        {
            int[] sc = MusicScales.Major;
            JingleNote[] lead = MusicScore.Join(N(MusicScore.LeitmotifHook, sc), N(NtTerresAnswer, sc, 8f), N(NtTerresB, sc, 16f), N(MusicScore.LeitmotifHook, sc, 24f));
            return new MusicMotif
            {
                Id = CimesAmbre, Bpm = 140f, Bars = 8, KeyRoot = 64, Scale = sc,
                // I · vi · IV · V  |  vi · IV · I · V
                Chords = new[]
                {
                    C(0, ChordKind.Major), C(9, ChordKind.Minor), C(5, ChordKind.Major), C(7, ChordKind.Major),
                    C(9, ChordKind.Minor), C(5, ChordKind.Major), C(0, ChordKind.Major), C(7, ChordKind.Major)
                },
                Lines = new[]
                {
                    new MusicLine
                    {
                        Voice = LeadVoice.Pluck, Gain = 1f, EchoBeats = 0.75f, EchoGain = 0.3f,
                        CutoffCurve = OpenOnB(3300f, 7500f, 3800f),
                        Notes = lead
                    },
                    // Cuivres qui doublent la citation, l'enchaînement et la reprise (pas la section B).
                    new MusicLine
                    {
                        Voice = LeadVoice.Brass, Gain = 0.55f, Pan = 0.25f, Cutoff = 3200f,
                        Notes = MusicScore.Join(MusicScore.Window(lead, 0f, 16f), MusicScore.Window(lead, 24f, 32f))
                    },
                    new MusicLine
                    {
                        Voice = LeadVoice.Triangle, Gain = 0.7f, Pan = 0.4f, Length = 0.7f, Cutoff = 3000f,
                        Notes = N(NtTerresCounter, sc, 16f)
                    }
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 8,
                        BassVoice = BassVoice.Saw, BassCutoff = 700f, BassGain = 0.9f,
                        Bass = Bs("1.1.1.1.1.1.1.8.", "1.1.1.1.1.1.1.5.", "1.1.1.1.1.1.1.8.", "1.1.1.1.1.1.5.>.",
                                  "1.1.1.1.1.1.1.5.", "1.1.1.1.........", "1.1.1.1.1.1.1.8.", "1.1.1.1.1.1.5.>."),
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 0.05f, PadGain = 0.8f, PadCutoff = 1500f, PadLow = 52, PadReverb = 0.2f,
                        Drums = new DrumPattern(DrumKit.Taiko,
                            D("X.....x.x.......", "x.....x.x.x.....", "X.....x.x.......", "x.....x.x.x.x.xx",
                              "X..x..x...x.x...", "X..x..x.........", "X.....x.x.x.....", "X..x..x...x.x.xx"),
                            D("....x.......x...", "....x.......x...", "....x.......x...", "....x.......xxxx",
                              "....x..x....x..x", "....x...o.o.oxXX", "....x.......x...", "....x.......xxxx"),
                            D("x.o.x.o.x.o.x.o.", "x.o.x.o.x.o.x.o.", "x.o.x.o.x.o.x.o.", "xoxoxoxoxoxoxoxo",
                              "xoxoxoxoxoxoxoxo", "xoxoxoxo........", "Xoxoxoxoxoxoxoxo", "xoxoxoxoxoxoxoxo"),
                            D("..........x.x.o.", "..........x.x.o.", "..........x.x.o.", "......x...x.x.xx",
                              "..........x.x.o.", "................", "..........x.x.o.", "......x...x.x.xx")),
                        Drive = new DrumPattern(DrumKit.Taiko,
                            D("x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.",
                              "x.x.x.x.x.x.x.x.", "x.x.x.x.........", "x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x."),
                            D("..x...x...x...x.", "..x...x...x...x.", "..x...x...x...x.", "..x...x...x...x.",
                              "..x...x...x...x.", "..x...x.........", "..x...x...x...x.", "..x...x...x...x."),
                            "",
                            D("o..o..o..o..o..o", "o..o..o..o..o..o", "o..o..o..o..o..o", "o..o..o..o..o..o",
                              "o..o..o..o..o..o", "o..o..o.........", "o..o..o..o..o..o", "o..o..o..o..o..o")),
                        DrumGain = 1f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ val_lanternes : la mineur, flûte, percussions bois, 108 BPM

        private static MusicMotif BuildValLanternes()
        {
            int[] sc = MusicScales.NaturalMinor;
            return new MusicMotif
            {
                Id = ValLanternes, Bpm = 108f, Bars = 8, KeyRoot = 57, Scale = sc, DrumTrimDb = 3.5f,
                // i · VI · III · i  |  iv · V7 · i · VI
                Chords = new[]
                {
                    C(0, ChordKind.Minor), C(8, ChordKind.Major), C(3, ChordKind.Major), C(0, ChordKind.Minor),
                    C(5, ChordKind.Minor), C(7, ChordKind.Dom7), C(0, ChordKind.Minor), C(8, ChordKind.Major)
                },
                Lines = new[]
                {
                    new MusicLine
                    {
                        Voice = LeadVoice.Flute, Gain = 1f, EchoBeats = 1.5f, EchoGain = 0.28f,
                        CutoffCurve = OpenOnB(3000f, 7000f, 3200f),
                        Notes = MusicScore.Join(N(MusicScore.LeitmotifHook, sc, 0f, 12), N(NtForetAnswer, sc, 8f, 12),
                                                N(NtForetB, sc, 16f, 12), N(MusicScore.LeitmotifHook, sc, 24f, 12))
                    },
                    // Contre-chant pincé (pentatonique : la, si, do, mi, fa) sur la section B.
                    new MusicLine
                    {
                        Voice = LeadVoice.Pluck, Gain = 0.8f, Pan = 0.35f, EchoBeats = 0.5f, EchoGain = 0.3f, Cutoff = 3000f,
                        Notes = N(NtForetCounter, sc, 16f)
                    }
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 8,
                        BassVoice = BassVoice.Square, BassCutoff = 420f, BassGain = 0.9f,
                        Bass = Bs("1.......1.5.....", "1.......1.5.....", "1.......1.5.....", "1.......1.5.<...",
                                  "1...1...5...1.5.", "1...1...........", "1.......1.5.....", "1.......1.5.<..."),
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Sine, PadAttack = 0.5f, PadGain = 0.9f, PadLow = 53, PadReverb = 0.3f,
                        Drums = new DrumPattern(DrumKit.Wood,
                            D("x.......x.o.....", "x.......x.o.....", "x.......x.o.....", "x.......x.o.x.o.",
                              "x...o...x...o.o.", "x...............", "x.......x.o.....", "x.......x.o.x.x."),
                            D("....x.......x...", "....x.......x...", "....x.......x...", "....x.......x.xx",
                              "..x.x...x..x....", "....x...o.o.oxxx", "....x.......x...", "....x.....x.x.xx"),
                            D("x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.",
                              "x.xxx.x.x.xxx.x.", "x.x.x.x.........", "X.x.x.x.x.x.x.x.", "x.xxx.x.x.xxx.x."),
                            D("........", "....x...", "........", "....x...",
                              "........", "................", "....x...", "....x...x..x....")),
                        Drive = new DrumPattern(DrumKit.Wood,
                            D("x...x...x...x...", "x...x...x...x...", "x...x...x...x...", "x...x...x...x...",
                              "x...x...x...x...", "x...x...........", "x...x...x...x...", "x...x...x...x..."),
                            D("....o.o.....o.o.", "....o.o.....o.o.", "....o.o.....o.o.", "....o.o.....o.o.",
                              "....o.o.....o.o.", "....o.o.........", "....o.o.....o.o.", "....o.o.....o.o."),
                            D("xxxxxxxxxxxxxxxx", "xxxxxxxxxxxxxxxx", "xxxxxxxxxxxxxxxx", "xxxxxxxxxxxxxxxx",
                              "xxxxxxxxxxxxxxxx", "xxxxxxxx........", "xxxxxxxxxxxxxxxx", "xxxxxxxxxxxxxxxx"),
                            D("x..x..x...x..x..", "x..x..x...x..x..", "x..x..x...x..x..", "x..x..x...x..x..",
                              "x..x..x...x..x..", "x..x..x.........", "x..x..x...x..x..", "x..x..x...x..x..")),
                        DrumGain = 0.85f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ cite_cloches : ré mineur, lent et solennel, cloches, 98 BPM

        private static MusicMotif BuildSoulSociety()
        {
            int[] sc = MusicScales.NaturalMinor;
            return new MusicMotif
            {
                Id = CiteCloches, Bpm = 98f, Bars = 8, KeyRoot = 62, Scale = sc,
                // i · VI · iv · i  |  VI · v · i · VI
                Chords = new[]
                {
                    C(0, ChordKind.Minor), C(8, ChordKind.Major), C(5, ChordKind.Minor), C(0, ChordKind.Minor),
                    C(8, ChordKind.Major), C(7, ChordKind.Minor), C(0, ChordKind.Minor), C(8, ChordKind.Major)
                },
                Lines = new[]
                {
                    new MusicLine
                    {
                        Voice = LeadVoice.Bell, Gain = 1f, Pan = -0.1f, EchoBeats = 1.5f, EchoGain = 0.3f,
                        CutoffCurve = OpenOnB(2200f, 6500f, 2400f),
                        Notes = MusicScore.Join(N(MusicScore.LeitmotifHook, sc), N(NtSoulAnswer, sc, 8f), N(NtSoulB, sc, 16f), N(MusicScore.LeitmotifHook, sc, 24f))
                    },
                    new MusicLine
                    {
                        Voice = LeadVoice.Triangle, Gain = 0.65f, Pan = 0.3f, Cutoff = 1500f, Length = 1f,
                        Notes = N(NtSoulCounter, sc, 16f)
                    }
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 8,
                        BassVoice = BassVoice.Sine, BassCutoff = 0f, BassGain = 1f,
                        Bass = Bs("1-------5-------", "1-------5-------", "1---------------", "1-------------<-",
                                  "1-------5-------", "1-------........", "1---------------", "1-------------<-"),
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 1.1f, PadGain = 1f, PadCutoff = 900f, PadLow = 50, PadReverb = 0.4f,
                        Drums = new DrumPattern(DrumKit.Solemn,
                            D("x...............", "........x.......", "x...............", "x.......x.......",
                              "x.......x.......", "x...............", "x...............", "x.......x......."),
                            "",
                            D("................", "........o.......", "................", "........o.......",
                              "................", "........x.......", "X...............", "........o......."),
                            D("................", "................", "........o.......", "............o...",
                              "................", "................", "............o...", "............o...")),
                        Drive = new DrumPattern(DrumKit.Solemn,
                            D("x.....x.x.......", "x.....x.x.......", "x.....x.x.......", "x.....x.x.......",
                              "x.....x.x.......", "x...............", "x.....x.x.......", "x.....x.x......."),
                            "",
                            D("x.......x.......", "x.......x.......", "x.......x.......", "x.......x.......",
                              "x.......x.......", "........x.......", "x.......x.......", "x.......x......."),
                            D("............o...", "............o...", "............o...", "............o...",
                              "............o...", "................", "............o...", "............o...")),
                        DrumGain = 0.9f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ archipel_marees : sol majeur, accordéon, swing, 120 BPM

        private static MusicMotif BuildPontNavire()
        {
            int[] sc = MusicScales.Major;
            return new MusicMotif
            {
                Id = ArchipelMarees, Bpm = 120f, Bars = 8, KeyRoot = 67, Scale = sc, Swing = 0.18f, DrumTrimDb = 3.5f, PadTrimDb = 6f,
                // I · IV · I · V  |  vi · IV · I · V
                Chords = new[]
                {
                    C(0, ChordKind.Major), C(5, ChordKind.Major), C(0, ChordKind.Major), C(7, ChordKind.Sus4),
                    C(9, ChordKind.Minor), C(5, ChordKind.Major), C(0, ChordKind.Major), C(7, ChordKind.Major)
                },
                Lines = new[]
                {
                    new MusicLine
                    {
                        Voice = LeadVoice.Accordion, Gain = 1f, Length = 0.85f,
                        CutoffCurve = OpenOnB(2600f, 6000f, 2800f),
                        Notes = MusicScore.Join(N(MusicScore.LeitmotifHook, sc), N(NtPontAnswer, sc, 8f), N(NtPontB, sc, 16f), N(MusicScore.LeitmotifHook, sc, 24f))
                    },
                    new MusicLine
                    {
                        Voice = LeadVoice.Flute, Gain = 0.6f, Pan = 0.3f, Cutoff = 3500f,
                        Notes = N(NtPontCounter, sc, 16f)
                    }
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 8,
                        BassVoice = BassVoice.Square, BassCutoff = 500f, BassGain = 0.9f,
                        Bass = Bs("1-......5-......", "1-......5-......", "1-......5-......", "1-......5-....<-",
                                  "1-......5-......", "1-..............", "1-......5-......", "1-......5-....>-"),
                        Pad = PadStyle.Stab, PadVoice = PadVoice.Square, PadAttack = 0.02f, PadGain = 0.8f, PadCutoff = 2600f, PadLow = 55, PadReverb = 0.15f,
                        Drums = new DrumPattern(DrumKit.Electro,
                            D("x.......x.......", "x.......x.......", "x.......x.......", "x.......x.....x.",
                              "x.......x.....x.", "x...............", "x.......x.......", "x.......x.....x."),
                            D("....o.......o...", "....o.......o...", "....o.......o...", "....o.......o.xx",
                              "....x.......x...", "....x...o.o.oxXX", "....x.......x...", "....x.......x.xx"),
                            D("x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.",
                              "x.x.x.x.x.x.x.x.", "x.x.x.x.........", "X.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x."),
                            ""),
                        Drive = new DrumPattern(DrumKit.Taiko,
                            D("x...x...x...x...", "x...x...x...x...", "x...x...x...x...", "x...x...x...x...",
                              "x...x...x...x...", "x...x...........", "x...x...x...x...", "x...x...x...x..."),
                            D("....x.......x...", "....x.......x...", "....x.......x...", "....x.......x...",
                              "....x.......x...", "....x...........", "....x.......x...", "....x.......x..."),
                            "",
                            D("..o...o...o...o.", "..o...o...o...o.", "..o...o...o...o.", "..o...o...o...o.",
                              "..o...o...o...o.", "..o...o.........", "..o...o...o...o.", "..o...o...o...o.")),
                        DrumGain = 0.8f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ final : apothéose, le leitmotif entier en ré dorien puis en mi dorien (+1 ton), 132 BPM

        private static MusicMotif BuildFinal()
        {
            int[] sc = MusicScales.Dorian;
            JingleNote[] theme = MusicScore.Join(N(MusicScore.Leitmotif, sc), N(MusicScore.Leitmotif, sc, 16f, 2));
            return new MusicMotif
            {
                Id = Final, Bpm = 132f, Bars = 8, KeyRoot = 62, Scale = sc,
                // Ré dorien : i · IV · VII · i   puis mi dorien : i · IV · VII · V7 de ré (qui ramène à la boucle)
                Chords = new[]
                {
                    C(0, ChordKind.Min7), C(5, ChordKind.Major), C(10, ChordKind.Major), C(0, ChordKind.Min7),
                    C(2, ChordKind.Min7), C(7, ChordKind.Major), C(0, ChordKind.Major), C(7, ChordKind.Dom7)
                },
                Lines = new[]
                {
                    new MusicLine { Voice = LeadVoice.Brass, Gain = 1f, Cutoff = 4800f, EchoBeats = 0.75f, EchoGain = 0.25f, Notes = theme },
                    new MusicLine { Voice = LeadVoice.Synth, Gain = 0.6f, Pan = 0.2f, Cutoff = 3200f, Notes = theme },
                    new MusicLine { Voice = LeadVoice.Flute, Gain = 0.55f, Pan = -0.3f, Notes = MusicScore.Transpose(theme, 12) },
                    new MusicLine { Voice = LeadVoice.Accordion, Gain = 0.4f, Pan = 0.4f, Cutoff = 3500f, Notes = theme },
                    // Après la modulation, un pincé à l'octave aiguë qui fait scintiller le second leitmotif.
                    new MusicLine
                    {
                        Voice = LeadVoice.Pluck, Gain = 0.45f, Pan = 0.5f, Cutoff = 5000f,
                        Notes = MusicScore.Transpose(MusicScore.Window(theme, 16f, 32f), 12)
                    }
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 8,
                        BassVoice = BassVoice.Saw, BassCutoff = 650f, BassGain = 0.95f,
                        Bass = Bs("1.1.8.1.1.1.8.1.", "1.1.8.1.1.1.8.1.", "1.1.8.1.1.1.8.1.", "1.1.8.1.1.1.8.1.",
                                  "1.1.8.1.1.1.8.1.", "1.1.8.1.1.1.8.1.", "1.1.8.1.1.1.8.1.", "1.1.8.1.1.1.8.1."),
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 0.5f, PadGain = 0.9f, PadCutoff = 1300f, PadLow = 50, PadReverb = 0.3f,
                        Drums = new DrumPattern(DrumKit.Taiko,
                            D("X.....x.X.....x.", "X.....x.X.....x.", "X.....x.X.....x.", "X.....x.X.x.x.xx",
                              "X..x..x.X..x..x.", "X..x..x.X..x..x.", "X..x..x.X..x..x.", "X..x..x.X.x.x.xx"),
                            D("....x.......x...", "....x.......x...", "....x.......x...", "....x.....x.xxxx",
                              "....x.......x...", "....x.......x...", "....x.......x...", "....x...x.x.xxxx"),
                            D("x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.",
                              "X.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x."),
                            D("..........x.x.o.", "..........x.x.o.", "..........x.x.o.", "......x...x.x.xx",
                              "..........x.x.o.", "..........x.x.o.", "..........x.x.o.", "......x...x.x.xx")),
                        Drive = new DrumPattern(DrumKit.Electro,
                            D("x...x...x...x...", "x...x...x...x...", "x...x...x...x...", "x...x...x...x...",
                              "x...x...x...x...", "x...x...x...x...", "x...x...x...x...", "x...x...x...x..."),
                            D("....x.......x...", "....x.......x...", "....x.......x...", "....x.......x...",
                              "....x.......x...", "....x.......x...", "....x.......x...", "....x.......x..."),
                            D("xoxoxoxoxoxoxoxo", "xoxoxoxoxoxoxoxo", "xoxoxoxoxoxoxoxo", "xoxoxoxoxoxoxoxo",
                              "xoxoxoxoxoxoxoxo", "xoxoxoxoxoxoxoxo", "xoxoxoxoxoxoxoxo", "xoxoxoxoxoxoxoxo"),
                            D("..o...o...o...o.", "..o...o...o...o.", "..o...o...o...o.", "..o...o...o...o.",
                              "..o...o...o...o.", "..o...o...o...o.", "..o...o...o...o.", "..o...o...o...o.")),
                        DrumGain = 0.95f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ victoire : jingle, le leitmotif aux cuivres en do majeur

        private static MusicMotif BuildVictory()
        {
            int[] sc = MusicScales.Major;
            JingleNote[] fanfare = N(NtVictory, sc);
            return new MusicMotif
            {
                Id = Victory, Bpm = 138f, Bars = 3, KeyRoot = 60, Scale = sc, Loop = false, JingleTail = 1.8f,
                Chords = new[] { C(0, ChordKind.Major), C(5, ChordKind.Major), C(0, ChordKind.Major) },
                Lines = new[]
                {
                    new MusicLine { Voice = LeadVoice.Brass, Gain = 1f, Cutoff = 4200f, EchoBeats = 0.5f, EchoGain = 0.2f, Notes = fanfare },
                    new MusicLine { Voice = LeadVoice.Pluck, Gain = 0.5f, Pan = 0.3f, Notes = MusicScore.Transpose(fanfare, 12) }
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 3,
                        BassVoice = BassVoice.Saw, BassCutoff = 700f, BassGain = 0.9f,
                        Bass = Bs("1.1.8.1.1.1.8.1.", "1.1.8.1.1.1.5.<.", "1---------------"),
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 0.12f, PadGain = 0.9f, PadCutoff = 2200f, PadLow = 55, PadReverb = 0.25f,
                        Drums = new DrumPattern(DrumKit.Taiko,
                            D("X.....x.x.x.....", "x.....x.x.x.x.xx", "X......."),
                            D("....x.......x...", "....x.....xxxxXX", "........"),
                            D("x.x.x.x.x.x.x.x.", "x.x.x.x.x.x.x.x.", "X..............."),
                            ""),
                        DrumGain = 0.9f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ défaite : jingle, le leitmotif renversé (il descend) en la mineur

        private static MusicMotif BuildDefeat()
        {
            int[] sc = MusicScales.NaturalMinor;
            return new MusicMotif
            {
                Id = Defeat, Bpm = 76f, Bars = 3, KeyRoot = 57, Scale = sc, Loop = false, JingleTail = 2.4f,
                Chords = new[] { C(5, ChordKind.Minor), C(8, ChordKind.Major), C(0, ChordKind.Minor) },
                Lines = new[]
                {
                    new MusicLine
                    {
                        Voice = LeadVoice.Triangle, Gain = 1f, Cutoff = 2400f, EchoBeats = 1f, EchoGain = 0.35f,
                        Notes = MusicScore.Join(MusicScore.Line(MusicScore.LeitmotifHook, sc, 0f, 12, true), N(NtDefeatLow, sc, 8f, 12))
                    },
                    new MusicLine { Voice = LeadVoice.Bell, Gain = 0.7f, Pan = 0.25f, Notes = N("1,:2", sc, 10f, 12) }
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 3,
                        BassVoice = BassVoice.Sine, BassCutoff = 0f, BassGain = 1f,
                        Bass = Bs("1---------------", "1---------------", "1---------------"),
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 0.5f, PadGain = 0.9f, PadCutoff = 800f, PadLow = 48, PadReverb = 0.35f,
                        Drums = new DrumPattern(DrumKit.Solemn,
                            D("x...............", "........o.......", "x......."),
                            "",
                            D("................", "................", "X..............."),
                            D("................", "............o...", "................")),
                        DrumGain = 0.9f
                    }
                }
            };
        }
    }
}
