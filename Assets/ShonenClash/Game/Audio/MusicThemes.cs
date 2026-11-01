namespace ShonenClash.Game.Audio
{
    /// <summary>
    /// Les thèmes musicaux du jeu. Un thème par contexte ; les ids des arènes sont ceux d'<c>ArenaTheme</c>
    /// (noyau, terres_ki, foret_ninja, soul_society, pont_navire), donc <c>MusicDirector.Play(arenaId)</c> suffit.
    /// Pur C# (aucun appel Unity) : exécutable sur un thread de fond.
    /// </summary>
    public static class MusicThemes
    {
        public const string Menu = "menu";
        public const string Noyau = "noyau";
        public const string TerresKi = "terres_ki";
        public const string ForetNinja = "foret_ninja";
        public const string SoulSociety = "soul_society";
        public const string PontNavire = "pont_navire";
        public const string Final = "final";
        public const string Victory = "victoire";
        public const string Defeat = "defaite";

        /// <summary>Tous les ids de thèmes, dans l'ordre d'écoute conseillé.</summary>
        public static readonly string[] Ids =
        {
            Menu, Noyau, TerresKi, ForetNinja, SoulSociety, PontNavire, Final, Victory, Defeat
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
                case TerresKi: return BuildTerresKi();
                case ForetNinja: return BuildForetNinja();
                case SoulSociety: return BuildSoulSociety();
                case PontNavire: return BuildPontNavire();
                case Final: return BuildFinal();
                case Victory: return BuildVictory();
                case Defeat: return BuildDefeat();
                default: return null;
            }
        }

        private static Chord C(int root, ChordKind kind)
        {
            return new Chord(root, kind);
        }

        // ------------------------------------------------------------------ menu : calme, majeur, 100 BPM

        private static MusicMotif BuildMenu()
        {
            return new MusicMotif
            {
                Id = Menu, Bpm = 100f, Bars = 8, KeyRoot = 60, Seed = 11,
                Chords = new[]
                {
                    C(0, ChordKind.Maj7), C(9, ChordKind.Min7), C(5, ChordKind.Maj7), C(7, ChordKind.Major),
                    C(0, ChordKind.Maj7), C(9, ChordKind.Min7), C(5, ChordKind.Maj7), C(7, ChordKind.Major)
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 8,
                        BassVoice = BassVoice.Saw, Bass = "1-------5---1---", BassCutoff = 380f, BassGain = 0.8f,
                        Lead = LeadVoice.Sine, LeadScale = MusicScales.Major, LeadLow = 67, LeadHigh = 83, LeadGain = 0.9f,
                        LeadRhythm = "x-----x-x---x---x---x-x-x-------",
                        EchoBeats = 0.75f, EchoGain = 0.35f,
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Triangle, PadAttack = 0.55f, PadGain = 1f, PadLow = 55,
                        Drums = new DrumPattern(DrumKit.Electro, "o.......o.......", "", "..o...o...o...o.", ""),
                        Drive = new DrumPattern(DrumKit.Electro, "x...x...x...x...", "....x.......x...", "x.x.x.x.x.x.x.x.", ""),
                        DrumGain = 0.7f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ noyau : mystérieux, dorien, synthé, 110 BPM

        private static MusicMotif BuildNoyau()
        {
            return new MusicMotif
            {
                Id = Noyau, Bpm = 110f, Bars = 8, KeyRoot = 62, Seed = 23,
                Chords = new[]
                {
                    C(0, ChordKind.Min7), C(5, ChordKind.Major), C(0, ChordKind.Min7), C(5, ChordKind.Major),
                    C(0, ChordKind.Min7), C(10, ChordKind.Major), C(5, ChordKind.Major), C(0, ChordKind.Min7)
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 8,
                        BassVoice = BassVoice.Saw, Bass = "1.1.1.1.1.1.1.1.1.1.8.1.1.1.8.1.", BassCutoff = 520f, BassGain = 0.8f,
                        Lead = LeadVoice.Synth, LeadScale = MusicScales.Dorian, LeadLow = 62, LeadHigh = 86, LeadGain = 0.9f,
                        LeadRhythm = "x.x.x..xx.x..x..x.x.x.x.x...x.x.", LeadCutoff = 2600f,
                        EchoBeats = 0.75f, EchoGain = 0.45f,
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 0.8f, PadGain = 0.75f, PadCutoff = 1100f, PadLow = 50,
                        Drums = new DrumPattern(DrumKit.Electro, "x.......x.....x.", "........x.......", "..o...o...o...o.", ""),
                        Drive = new DrumPattern(DrumKit.Electro, "x...x...x...x...", "....x.......x...", "oooooooooooooooo", "..............o."),
                        DrumGain = 0.85f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ terres_ki : énergique, pentatonique, percussions fortes, 140 BPM

        private static MusicMotif BuildTerresKi()
        {
            return new MusicMotif
            {
                Id = TerresKi, Bpm = 140f, Bars = 8, KeyRoot = 64, Seed = 37,
                Chords = new[]
                {
                    C(0, ChordKind.Power), C(8, ChordKind.Major), C(10, ChordKind.Major), C(0, ChordKind.Power),
                    C(0, ChordKind.Power), C(8, ChordKind.Major), C(10, ChordKind.Major), C(10, ChordKind.Major)
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 8,
                        BassVoice = BassVoice.Saw, Bass = "1.1.1.1.1.1.1.8.", BassCutoff = 700f, BassGain = 0.85f,
                        Lead = LeadVoice.Pluck, LeadScale = MusicScales.MinorPentatonic, LeadLow = 64, LeadHigh = 88, LeadGain = 0.9f,
                        LeadRhythm = "x.xx.x.xx.x.x.xxx.x.xx.x.x.xx.x.", LeadCutoff = 3800f,
                        EchoBeats = 0.75f, EchoGain = 0.3f,
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 0.05f, PadGain = 0.55f, PadCutoff = 1500f, PadLow = 52,
                        Drums = new DrumPattern(DrumKit.Taiko, "X..x..x...x.x...", "....x.......x..x", "xoxoxoxoxoxoxoxo", "..........x.x.o."),
                        Drive = new DrumPattern(DrumKit.Taiko, "x.x.x.x.x.x.x.x.", "..x...x...x...x.", "", "o..o..o..o..o..o"),
                        DrumGain = 1f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ foret_ninja : mineur, flûte, percussions bois, 108 BPM

        private static MusicMotif BuildForetNinja()
        {
            return new MusicMotif
            {
                Id = ForetNinja, Bpm = 108f, Bars = 8, KeyRoot = 57, Seed = 41,
                Chords = new[]
                {
                    C(0, ChordKind.Minor), C(8, ChordKind.Major), C(0, ChordKind.Minor), C(7, ChordKind.Minor),
                    C(0, ChordKind.Minor), C(8, ChordKind.Major), C(3, ChordKind.Major), C(7, ChordKind.Minor)
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 8,
                        BassVoice = BassVoice.Square, Bass = "1.......1.5.....1.......5.1.....", BassCutoff = 420f, BassGain = 0.8f,
                        Lead = LeadVoice.Flute, LeadScale = MusicScales.Hirajoshi, LeadLow = 69, LeadHigh = 88, LeadGain = 1f,
                        LeadRhythm = "x-------x-x-x---x---x-----x-x---", EchoBeats = 1.5f, EchoGain = 0.3f,
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Sine, PadAttack = 0.5f, PadGain = 0.8f, PadLow = 53,
                        Drums = new DrumPattern(DrumKit.Wood, "x.......x.o.....", "..x...x...x.x...", "x.x.x.x.x.x.x.x.", "....x.......x..."),
                        Drive = new DrumPattern(DrumKit.Wood, "x...x...x...x...", "....o.o.....o.o.", "xxxxxxxxxxxxxxxx", "x..x..x...x..x.."),
                        DrumGain = 0.85f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ soul_society : lent (demi-tempo), solennel, nappes, 100 BPM

        private static MusicMotif BuildSoulSociety()
        {
            return new MusicMotif
            {
                Id = SoulSociety, Bpm = 100f, Bars = 8, KeyRoot = 62, Seed = 53,
                Chords = new[]
                {
                    C(0, ChordKind.Minor), C(8, ChordKind.Major), C(5, ChordKind.Minor), C(7, ChordKind.Major),
                    C(0, ChordKind.Minor), C(8, ChordKind.Major), C(10, ChordKind.Major), C(7, ChordKind.Major)
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 8,
                        BassVoice = BassVoice.Sine, Bass = "1---------------1-------5-------", BassCutoff = 0f, BassGain = 1f,
                        Lead = LeadVoice.Bell, LeadScale = MusicScales.NaturalMinor, LeadLow = 69, LeadHigh = 86, LeadGain = 0.8f,
                        LeadRhythm = "x---------------x-------x-------x---------x-----", EchoBeats = 1.5f, EchoGain = 0.4f,
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 1.1f, PadGain = 1f, PadCutoff = 900f, PadLow = 50,
                        Drums = new DrumPattern(DrumKit.Solemn, "x...............................", "", "", "........o......."),
                        Drive = new DrumPattern(DrumKit.Solemn, "x.....x.x.......", "", "", "............o..."),
                        DrumGain = 0.9f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ pont_navire : allègre, majeur, accordéon, 120 BPM

        private static MusicMotif BuildPontNavire()
        {
            return new MusicMotif
            {
                Id = PontNavire, Bpm = 120f, Bars = 8, KeyRoot = 67, Seed = 67, Swing = 0.18f,
                Chords = new[]
                {
                    C(0, ChordKind.Major), C(5, ChordKind.Major), C(0, ChordKind.Major), C(7, ChordKind.Major),
                    C(0, ChordKind.Major), C(5, ChordKind.Major), C(7, ChordKind.Major), C(0, ChordKind.Major)
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 8,
                        BassVoice = BassVoice.Square, Bass = "1-......5-......", BassCutoff = 500f, BassGain = 0.9f,
                        Lead = LeadVoice.Accordion, LeadScale = MusicScales.Major, LeadLow = 67, LeadHigh = 86, LeadGain = 0.95f,
                        LeadRhythm = "x-x-xxx-x-x-x---x-x-xxx-x-----x-", LeadCutoff = 3200f,
                        Pad = PadStyle.Stab, PadVoice = PadVoice.Square, PadAttack = 0.02f, PadGain = 0.7f, PadCutoff = 2600f, PadLow = 55,
                        Drums = new DrumPattern(DrumKit.Electro, "x.......x.......", "....o.......o...", "x.x.x.x.x.x.x.x.", ""),
                        Drive = new DrumPattern(DrumKit.Taiko, "x...x...x...x...", "....x.......x...", "xxxxxxxxxxxxxxxx", "..o...o...o...o."),
                        DrumGain = 0.8f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ final : hybride, alterne les ambiances précédentes, 130 BPM

        private static MusicMotif BuildFinal()
        {
            // Quatre sections de deux mesures (noyau, terres_ki, foret_ninja, pont_navire) sur une nappe solennelle continue.
            DrumPattern solemnDrive = new DrumPattern(DrumKit.Taiko, "x.x.x.x.x.x.x.x.", "....x.......x...", "", "..o...o...o...o.");
            return new MusicMotif
            {
                Id = Final, Bpm = 130f, Bars = 8, KeyRoot = 57, Seed = 79,
                Chords = new[]
                {
                    C(0, ChordKind.Minor), C(8, ChordKind.Major), C(3, ChordKind.Major), C(10, ChordKind.Major),
                    C(0, ChordKind.Minor), C(8, ChordKind.Major), C(10, ChordKind.Major), C(7, ChordKind.Major)
                },
                Sections = new[]
                {
                    // Noyau : synthé mystérieux, arpèges.
                    new MusicSection
                    {
                        Bars = 2,
                        BassVoice = BassVoice.Saw, Bass = "1.1.1.1.1.1.1.1.", BassCutoff = 560f, BassGain = 0.8f,
                        Lead = LeadVoice.Synth, LeadScale = MusicScales.NaturalMinor, LeadLow = 64, LeadHigh = 88, LeadGain = 0.9f,
                        LeadRhythm = "x.x.x..xx.x..x..", LeadCutoff = 2800f, EchoBeats = 0.75f, EchoGain = 0.4f,
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 0.5f, PadGain = 0.7f, PadCutoff = 1100f, PadLow = 52,
                        Drums = new DrumPattern(DrumKit.Electro, "x...x...x...x...", "....x.......x...", "..o...o...o...o.", ""),
                        Drive = solemnDrive, DrumGain = 0.85f
                    },
                    // Terres du Ki : pentatonique, taiko.
                    new MusicSection
                    {
                        Bars = 2,
                        BassVoice = BassVoice.Saw, Bass = "1.1.1.1.1.1.1.8.", BassCutoff = 700f, BassGain = 0.85f,
                        Lead = LeadVoice.Pluck, LeadScale = MusicScales.MinorPentatonic, LeadLow = 69, LeadHigh = 93, LeadGain = 0.9f,
                        LeadRhythm = "x.xx.x.xx.x.x.xx", LeadCutoff = 3800f, EchoBeats = 0.75f, EchoGain = 0.3f,
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 0.5f, PadGain = 0.7f, PadCutoff = 1100f, PadLow = 52,
                        Drums = new DrumPattern(DrumKit.Taiko, "X..x..x...x.x...", "....x.......x..x", "xoxoxoxoxoxoxoxo", "..........x.x.o."),
                        Drive = solemnDrive, DrumGain = 1f
                    },
                    // Forêt ninja : flûte et bois.
                    new MusicSection
                    {
                        Bars = 2,
                        BassVoice = BassVoice.Square, Bass = "1.......1.5.....", BassCutoff = 420f, BassGain = 0.8f,
                        Lead = LeadVoice.Flute, LeadScale = MusicScales.Hirajoshi, LeadLow = 69, LeadHigh = 91, LeadGain = 1f,
                        LeadRhythm = "x-------x-x-x---", EchoBeats = 1.5f, EchoGain = 0.3f,
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 0.5f, PadGain = 0.7f, PadCutoff = 1100f, PadLow = 52,
                        Drums = new DrumPattern(DrumKit.Wood, "x.......x.o.....", "..x...x...x.x...", "x.x.x.x.x.x.x.x.", "....x.......x..."),
                        Drive = solemnDrive, DrumGain = 0.9f
                    },
                    // Pont du navire : accordéon allègre sur gamme mineure harmonique (fin de phrase dramatique).
                    new MusicSection
                    {
                        Bars = 2,
                        BassVoice = BassVoice.Square, Bass = "1-......5-......", BassCutoff = 500f, BassGain = 0.9f,
                        Lead = LeadVoice.Accordion, LeadScale = MusicScales.HarmonicMinor, LeadLow = 64, LeadHigh = 86, LeadGain = 0.95f,
                        LeadRhythm = "x-x-xxx-x-x-x---", LeadCutoff = 3200f,
                        Pad = PadStyle.Stab, PadVoice = PadVoice.Square, PadAttack = 0.02f, PadGain = 0.7f, PadCutoff = 2600f, PadLow = 55,
                        Drums = new DrumPattern(DrumKit.Electro, "x...x...x...x...", "....x.......x...", "x.x.x.x.x.x.x.x.", ""),
                        Drive = solemnDrive, DrumGain = 0.9f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ victoire : jingle court (fanfare en do majeur)

        private static MusicMotif BuildVictory()
        {
            return new MusicMotif
            {
                Id = Victory, Bpm = 128f, Bars = 2, KeyRoot = 60, Seed = 91, Loop = false, JingleTail = 1.6f,
                Chords = new[] { C(0, ChordKind.Major), C(0, ChordKind.Major) },
                FixedLead = new[]
                {
                    new JingleNote(0f, 7, 0.5f), new JingleNote(0.5f, 12, 0.5f), new JingleNote(1f, 16, 0.5f), new JingleNote(1.5f, 19, 1f),
                    new JingleNote(2.5f, 16, 0.5f), new JingleNote(3f, 19, 1f),
                    new JingleNote(4f, 21, 0.5f), new JingleNote(4.5f, 19, 0.5f), new JingleNote(5f, 24, 3.2f)
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 2,
                        BassVoice = BassVoice.Saw, Bass = "1-------5-------1-------1-------", BassCutoff = 700f, BassGain = 0.8f,
                        Lead = LeadVoice.Brass, LeadScale = MusicScales.Major, LeadCutoff = 3200f, LeadGain = 0.9f,
                        EchoBeats = 0.5f, EchoGain = 0.2f,
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 0.12f, PadGain = 0.8f, PadCutoff = 2200f, PadLow = 55,
                        Drums = new DrumPattern(DrumKit.Taiko, "X.......x.x.x...X.......X.......", "........x.x.x.x.........X.......", "x.x.x.x.x.x.x.x.................", ""),
                        DrumGain = 0.9f
                    }
                }
            };
        }

        // ------------------------------------------------------------------ défaite : jingle court (descente en la mineur)

        private static MusicMotif BuildDefeat()
        {
            return new MusicMotif
            {
                Id = Defeat, Bpm = 84f, Bars = 2, KeyRoot = 57, Seed = 97, Loop = false, JingleTail = 2.2f,
                Chords = new[] { C(0, ChordKind.Minor), C(8, ChordKind.Maj7) },
                FixedLead = new[]
                {
                    new JingleNote(0f, 19, 1f), new JingleNote(1f, 15, 1f), new JingleNote(2f, 12, 1f), new JingleNote(3f, 8, 1f),
                    new JingleNote(4f, 7, 4.5f)
                },
                Sections = new[]
                {
                    new MusicSection
                    {
                        Bars = 2,
                        BassVoice = BassVoice.Sine, Bass = "1---------------8---------------", BassCutoff = 0f, BassGain = 1f,
                        Lead = LeadVoice.Triangle, LeadScale = MusicScales.NaturalMinor, LeadCutoff = 2400f, LeadGain = 0.9f,
                        EchoBeats = 1f, EchoGain = 0.35f,
                        Pad = PadStyle.Sustain, PadVoice = PadVoice.Saw, PadAttack = 0.5f, PadGain = 0.8f, PadCutoff = 800f, PadLow = 48,
                        Drums = new DrumPattern(DrumKit.Solemn, "x...............x...............", "", "", ""),
                        DrumGain = 0.9f
                    }
                }
            };
        }
    }
}
