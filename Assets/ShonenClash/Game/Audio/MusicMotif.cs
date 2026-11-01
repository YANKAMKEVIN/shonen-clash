namespace ShonenClash.Game.Audio
{
    /// <summary>Timbre du lead (la mélodie).</summary>
    public enum LeadVoice
    {
        /// <summary>Sinus doux avec vibrato léger.</summary>
        Sine,
        /// <summary>Triangle avec vibrato léger.</summary>
        Triangle,
        /// <summary>Flûte synthétique : sinus + 2e harmonique + souffle bruité à l'attaque.</summary>
        Flute,
        /// <summary>Accordéon : deux carrés légèrement désaccordés (battement d'anches) avec vibrato.</summary>
        Accordion,
        /// <summary>Synthé : dent de scie filtrée.</summary>
        Synth,
        /// <summary>Pincé : carré étroit à décroissance rapide.</summary>
        Pluck,
        /// <summary>Cloche inharmonique (notes longues).</summary>
        Bell,
        /// <summary>Cuivre : deux dents de scie désaccordées, attaque franche (fanfares).</summary>
        Brass
    }

    /// <summary>Forme d'onde de la basse.</summary>
    public enum BassVoice
    {
        Saw,
        Square,
        Sine
    }

    /// <summary>Forme d'onde de la nappe (accords).</summary>
    public enum PadVoice
    {
        Triangle,
        Saw,
        Sine,
        Square
    }

    /// <summary>Façon de jouer les accords.</summary>
    public enum PadStyle
    {
        /// <summary>Pas de nappe.</summary>
        None,
        /// <summary>Accord tenu toute la mesure (attaque lente réglable).</summary>
        Sustain,
        /// <summary>Accords courts sur les temps 2 et 4 (« pah » de l'accordéon / de la fanfare).</summary>
        Stab
    }

    /// <summary>Famille de sons de percussions : détermine le timbre des quatre voix (grosse caisse, caisse claire, charley, percussion).</summary>
    public enum DrumKit
    {
        /// <summary>Grosse caisse sinus, caisse claire bruitée, charley, tom médium.</summary>
        Electro,
        /// <summary>Taiko : grosse caisse profonde, tom aigu, shaker, tom grave.</summary>
        Taiko,
        /// <summary>Bois : tambour sourd, deux blocs de bois, tic de charley.</summary>
        Wood,
        /// <summary>Solennel : grosse caisse lente et longue, cloches.</summary>
        Solemn
    }

    /// <summary>Qualité d'un accord (intervalles en demi-tons depuis la fondamentale).</summary>
    public enum ChordKind
    {
        Major,
        Minor,
        /// <summary>Fondamentale, quinte, octave.</summary>
        Power,
        Sus2,
        Min7,
        Maj7,
        Dim
    }

    /// <summary>Accord : fondamentale en demi-tons au-dessus de la tonique du morceau, et qualité.</summary>
    public readonly struct Chord
    {
        public readonly int Root;
        public readonly ChordKind Kind;

        public Chord(int root, ChordKind kind)
        {
            Root = root;
            Kind = kind;
        }

        /// <summary>Intervalles de l'accord en demi-tons (tableaux partagés, ne pas modifier).</summary>
        public int[] Intervals
        {
            get
            {
                switch (Kind)
                {
                    case ChordKind.Minor: return MinorIv;
                    case ChordKind.Power: return PowerIv;
                    case ChordKind.Sus2: return Sus2Iv;
                    case ChordKind.Min7: return Min7Iv;
                    case ChordKind.Maj7: return Maj7Iv;
                    case ChordKind.Dim: return DimIv;
                    default: return MajorIv;
                }
            }
        }

        /// <summary>Tierce de l'accord (3 ou 4 demi-tons ; 4 par défaut pour les accords sans tierce).</summary>
        public int Third
        {
            get
            {
                switch (Kind)
                {
                    case ChordKind.Minor:
                    case ChordKind.Min7:
                    case ChordKind.Dim:
                        return 3;
                    default:
                        return 4;
                }
            }
        }

        private static readonly int[] MajorIv = { 0, 4, 7 };
        private static readonly int[] MinorIv = { 0, 3, 7 };
        private static readonly int[] PowerIv = { 0, 7, 12 };
        private static readonly int[] Sus2Iv = { 0, 2, 7 };
        private static readonly int[] Min7Iv = { 0, 3, 7, 10 };
        private static readonly int[] Maj7Iv = { 0, 4, 7, 11 };
        private static readonly int[] DimIv = { 0, 3, 6 };
    }

    /// <summary>Note écrite d'un jingle : position en temps depuis le début, hauteur en demi-tons au-dessus de la tonique, durée en temps.</summary>
    public readonly struct JingleNote
    {
        public readonly float Beat;
        public readonly int Semitones;
        public readonly float Beats;

        public JingleNote(float beat, int semitones, float beats)
        {
            Beat = beat;
            Semitones = semitones;
            Beats = beats;
        }
    }

    /// <summary>
    /// Motif de percussions d'une mesure (16 doubles-croches) pour chacune des quatre voix du <see cref="DrumKit"/>.
    /// Caractères : <c>.</c> silence, <c>o</c> coup léger, <c>x</c> coup normal, <c>X</c> accent.
    /// Une chaîne de 32 caractères couvre deux mesures ; une chaîne vide désactive la voix.
    /// </summary>
    public sealed class DrumPattern
    {
        public DrumKit Kit;
        public string Kick;
        public string Snare;
        public string Hat;
        public string Perc;

        public DrumPattern(DrumKit kit, string kick, string snare, string hat, string perc)
        {
            Kit = kit;
            Kick = kick ?? "";
            Snare = snare ?? "";
            Hat = hat ?? "";
            Perc = perc ?? "";
        }
    }

    /// <summary>
    /// Une partie du morceau (instruments, gamme, percussions). Les sections se suivent et se répètent cycliquement
    /// sur les mesures du motif : un morceau ordinaire n'en a qu'une, le thème « final » en alterne quatre.
    /// Motifs rythmiques de basse et de lead : 16 caractères par mesure (ou 32 pour deux mesures), un par double-croche ;
    /// <c>.</c> silence, <c>-</c> note tenue, sinon début de note. Basse : <c>1</c> fondamentale, <c>3</c> tierce, <c>5</c> quinte, <c>8</c> octave.
    /// Lead : <c>x</c> début de note (la hauteur est choisie par la mélodie générée).
    /// </summary>
    public sealed class MusicSection
    {
        /// <summary>Nombre de mesures de la section.</summary>
        public int Bars = 8;

        // Basse
        public BassVoice BassVoice = BassVoice.Saw;
        public string Bass = "";
        /// <summary>Coupure du passe-bas de la basse en Hz (0 = aucun).</summary>
        public float BassCutoff = 600f;
        public float BassGain = 1f;

        // Lead
        public LeadVoice Lead = LeadVoice.Triangle;
        public string LeadRhythm = "";
        /// <summary>Gamme de la mélodie : demi-tons au-dessus de la tonique.</summary>
        public int[] LeadScale = MusicScales.Major;
        /// <summary>Ambitus de la mélodie (numéros de notes MIDI).</summary>
        public int LeadLow = 64;
        public int LeadHigh = 81;
        public float LeadGain = 1f;
        public float LeadCutoff;
        /// <summary>Écho du lead : délai en temps (0 = aucun) et gain de rétroaction.</summary>
        public float EchoBeats;
        public float EchoGain;

        // Nappe
        public PadStyle Pad = PadStyle.Sustain;
        public PadVoice PadVoice = PadVoice.Triangle;
        /// <summary>Attaque (et relâchement) de la nappe en secondes.</summary>
        public float PadAttack = 0.4f;
        public float PadGain = 1f;
        public float PadCutoff;
        /// <summary>Note MIDI la plus grave du voicing des accords.</summary>
        public int PadLow = 55;

        // Percussions
        /// <summary>Percussions toujours présentes (peut être null).</summary>
        public DrumPattern Drums;
        /// <summary>Couche ajoutée quand l'intensité monte (peut être null : pas de couche d'intensité).</summary>
        public DrumPattern Drive;
        public float DrumGain = 1f;
    }

    /// <summary>Gammes courantes (demi-tons au-dessus de la tonique).</summary>
    public static class MusicScales
    {
        public static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11 };
        public static readonly int[] NaturalMinor = { 0, 2, 3, 5, 7, 8, 10 };
        public static readonly int[] Dorian = { 0, 2, 3, 5, 7, 9, 10 };
        public static readonly int[] MinorPentatonic = { 0, 3, 5, 7, 10 };
        public static readonly int[] MajorPentatonic = { 0, 2, 4, 7, 9 };
        /// <summary>Hirajoshi : gamme pentatonique japonaise (flûte de la forêt ninja).</summary>
        public static readonly int[] Hirajoshi = { 0, 2, 3, 7, 8 };
        public static readonly int[] HarmonicMinor = { 0, 2, 3, 5, 7, 8, 11 };
    }

    /// <summary>
    /// Description complète d'un morceau : tempo, tonalité, progression d'accords, sections d'instruments.
    /// Toujours en 4/4. Un morceau en boucle dure <see cref="Bars"/> mesures ; un jingle (<see cref="Loop"/> faux)
    /// joue ses mesures puis laisse mourir la queue de résonance.
    /// </summary>
    public sealed class MusicMotif
    {
        public string Id;
        public float Bpm = 100f;
        /// <summary>Nombre de mesures (8 à 16 pour une boucle).</summary>
        public int Bars = 8;
        /// <summary>Tonique (numéro de note MIDI ; 60 = do central).</summary>
        public int KeyRoot = 60;
        /// <summary>Un accord par mesure, répété cycliquement si la liste est plus courte que <see cref="Bars"/>.</summary>
        public Chord[] Chords;
        public MusicSection[] Sections;
        /// <summary>Retard des doubles-croches de contretemps (0 = droit, 0,2 = léger swing), en fraction de croche.</summary>
        public float Swing;
        public bool Loop = true;
        /// <summary>Mélodie écrite note à note (jingles). Si non null, remplace la mélodie générée.</summary>
        public JingleNote[] FixedLead;
        /// <summary>Durée de résonance après la dernière mesure d'un jingle (secondes).</summary>
        public float JingleTail = 1.5f;
        /// <summary>Graine du hasard de la mélodie (déterministe).</summary>
        public int Seed = 1;

        /// <summary>Durée d'une mesure en secondes.</summary>
        public float BarSeconds => 240f / Bpm;

        /// <summary>Durée de la boucle (ou du jingle sans sa queue) en secondes.</summary>
        public float LoopSeconds => Bars * BarSeconds;
    }
}
