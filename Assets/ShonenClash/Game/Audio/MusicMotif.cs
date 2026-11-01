namespace ShonenClash.Game.Audio
{
    /// <summary>Timbre d'une ligne mélodique.</summary>
    public enum LeadVoice
    {
        /// <summary>Sinus doux, vibrato tardif et léger.</summary>
        Sine,
        /// <summary>Triangle, vibrato tardif et léger.</summary>
        Triangle,
        /// <summary>Flûte synthétique : sinus + 2e harmonique + souffle bruité à l'attaque, attaque en glissando court.</summary>
        Flute,
        /// <summary>Accordéon : deux carrés légèrement désaccordés (battement d'anches) avec vibrato.</summary>
        Accordion,
        /// <summary>Synthé : dent de scie.</summary>
        Synth,
        /// <summary>Pincé : carré étroit à décroissance rapide.</summary>
        Pluck,
        /// <summary>Cloche inharmonique (notes longues).</summary>
        Bell,
        /// <summary>Cuivre : deux dents de scie désaccordées, attaque franche avec un petit glissando, vibrato sur les notes longues.</summary>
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
        /// <summary>Grosse caisse sinus, caisse claire bruitée, charley (X = crash), tom médium.</summary>
        Electro,
        /// <summary>Taiko synthétique : grosse caisse profonde, tambour aigu, shaker (X = crash), tom grave.</summary>
        Taiko,
        /// <summary>Bois : tambour sourd, deux blocs de bois, tic de charley.</summary>
        Wood,
        /// <summary>Solennel : grosse caisse lente et longue, cymbale douce (charley), cloches.</summary>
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
        Dim,
        /// <summary>Septième de dominante (fondamentale, tierce majeure, quinte, septième mineure).</summary>
        Dom7,
        Sus4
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
                    case ChordKind.Dom7: return Dom7Iv;
                    case ChordKind.Sus4: return Sus4Iv;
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

        /// <summary>Septième de l'accord en demi-tons (11 pour Maj7, 10 sinon).</summary>
        public int Seventh => Kind == ChordKind.Maj7 ? 11 : 10;

        private static readonly int[] MajorIv = { 0, 4, 7 };
        private static readonly int[] MinorIv = { 0, 3, 7 };
        private static readonly int[] PowerIv = { 0, 7, 12 };
        private static readonly int[] Sus2Iv = { 0, 2, 7 };
        private static readonly int[] Min7Iv = { 0, 3, 7, 10 };
        private static readonly int[] Maj7Iv = { 0, 4, 7, 11 };
        private static readonly int[] DimIv = { 0, 3, 6 };
        private static readonly int[] Dom7Iv = { 0, 4, 7, 10 };
        private static readonly int[] Sus4Iv = { 0, 5, 7 };
    }

    /// <summary>Note écrite : position en temps depuis le début du morceau, hauteur en demi-tons au-dessus de la tonique, durée en temps.</summary>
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
    /// Motif de percussions pour chacune des quatre voix du <see cref="DrumKit"/>, écrit mesure par mesure :
    /// 16 doubles-croches par mesure, et une chaîne de 16 × N caractères couvre N mesures (elle revient sur elle-même).
    /// Caractères : <c>.</c> silence, <c>o</c> coup léger, <c>x</c> coup normal, <c>X</c> accent
    /// (sur le charley / la voix 3 d'un kit, <c>X</c> fait un crash ou une cymbale). Une chaîne vide désactive la voix.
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
    /// Une partie du morceau : basse, nappe et percussions. Les sections se suivent et se répètent cycliquement
    /// sur les mesures du motif ; un morceau écrit n'en a en général qu'une, dont les motifs couvrent toutes les mesures.
    /// Motifs rythmiques de basse : 16 caractères par mesure (un par double-croche), une chaîne plus longue (multiple de 16)
    /// décrit plusieurs mesures et revient sur elle-même ; <c>.</c> silence, <c>-</c> note tenue, sinon début de note.
    /// Notes de basse (relatives à l'accord de la mesure) : <c>1</c> fondamentale, <c>3</c> tierce, <c>5</c> quinte, <c>7</c> septième,
    /// <c>8</c> octave, <c>2 4 6</c> degrés de la gamme du morceau au-dessus de la fondamentale (notes de passage),
    /// <c>&lt;</c> et <c>&gt;</c> note de la gamme juste sous / juste au-dessus de la fondamentale de la mesure suivante (note d'approche).
    /// La mélodie n'est pas dans la section : elle est écrite dans <see cref="MusicMotif.Lines"/>.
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

        // Nappe
        public PadStyle Pad = PadStyle.Sustain;
        public PadVoice PadVoice = PadVoice.Triangle;
        /// <summary>Attaque (et relâchement) de la nappe en secondes.</summary>
        public float PadAttack = 0.4f;
        public float PadGain = 1f;
        public float PadCutoff;
        /// <summary>Note MIDI la plus grave du voicing des accords.</summary>
        public int PadLow = 55;
        /// <summary>Quantité de réverbération courte de la nappe (0 = sèche, 0,3 = légère).</summary>
        public float PadReverb = 0.3f;

        // Percussions
        /// <summary>Percussions toujours présentes (peut être null).</summary>
        public DrumPattern Drums;
        /// <summary>Couche ajoutée quand l'intensité monte (peut être null : pas de couche d'intensité).</summary>
        public DrumPattern Drive;
        public float DrumGain = 1f;
    }

    /// <summary>
    /// Une ligne mélodique écrite note à note (lead, reprise du leitmotif, contre-chant). Les notes sont en temps depuis le début
    /// du morceau et en demi-tons au-dessus de la tonique (voir <see cref="MusicScore"/> pour les écrire en degrés de gamme).
    /// Toutes les lignes d'un morceau forment la couche « lead » du mixage.
    /// </summary>
    public sealed class MusicLine
    {
        public LeadVoice Voice = LeadVoice.Triangle;
        public JingleNote[] Notes;
        /// <summary>Niveau relatif de la ligne dans la couche lead.</summary>
        public float Gain = 1f;
        /// <summary>Panoramique (−1 gauche, 1 droite).</summary>
        public float Pan = -0.15f;
        /// <summary>Passe-bas fixe en Hz (0 = aucun). Ignoré si <see cref="CutoffCurve"/> est renseigné.</summary>
        public float Cutoff;
        /// <summary>Filtre automatisé : paires (temps, Hz) ; interpolation exponentielle entre les points, valeur constante hors de la courbe.</summary>
        public float[] CutoffCurve;
        /// <summary>Écho : délai en temps (0 = aucun) et gain de rétroaction.</summary>
        public float EchoBeats;
        public float EchoGain;
        /// <summary>Facteur de durée des notes (1 = legato, 0,5 = staccato).</summary>
        public float Length = 0.97f;
        /// <summary>Multiplicateur du vibrato propre au timbre (0 = aucun).</summary>
        public float Vibrato = 1f;
    }

    /// <summary>Gammes courantes (demi-tons au-dessus de la tonique).</summary>
    public static class MusicScales
    {
        public static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11 };
        public static readonly int[] NaturalMinor = { 0, 2, 3, 5, 7, 8, 10 };
        public static readonly int[] Dorian = { 0, 2, 3, 5, 7, 9, 10 };
        public static readonly int[] MinorPentatonic = { 0, 3, 5, 7, 10 };
        public static readonly int[] MajorPentatonic = { 0, 2, 4, 7, 9 };
        /// <summary>Hirajoshi : gamme pentatonique japonaise.</summary>
        public static readonly int[] Hirajoshi = { 0, 2, 3, 7, 8 };
        public static readonly int[] HarmonicMinor = { 0, 2, 3, 5, 7, 8, 11 };
    }

    /// <summary>
    /// Description complète d'un morceau : tempo, tonalité, progression d'accords, instruments d'accompagnement et lignes mélodiques.
    /// Toujours en 4/4. Un morceau en boucle dure <see cref="Bars"/> mesures ; un jingle (<see cref="Loop"/> faux)
    /// joue ses mesures puis laisse mourir la queue de résonance.
    /// </summary>
    public sealed class MusicMotif
    {
        public string Id;
        public float Bpm = 100f;
        /// <summary>Nombre de mesures (8 pour une boucle de 20 s au plus).</summary>
        public int Bars = 8;
        /// <summary>Tonique (numéro de note MIDI ; 60 = do central).</summary>
        public int KeyRoot = 60;
        /// <summary>Gamme du morceau (pour les notes de passage de la basse).</summary>
        public int[] Scale = MusicScales.Major;
        /// <summary>Un accord par mesure, répété cycliquement si la liste est plus courte que <see cref="Bars"/>.</summary>
        public Chord[] Chords;
        public MusicSection[] Sections;
        /// <summary>Mélodie, reprises du leitmotif et contre-chants, écrits note à note.</summary>
        public MusicLine[] Lines;
        /// <summary>Retard des croches de contretemps (0 = droit, 0,2 = léger swing), en fraction de croche.</summary>
        public float Swing;
        public bool Loop = true;
        /// <summary>Durée de résonance après la dernière mesure d'un jingle (secondes).</summary>
        public float JingleTail = 1.5f;

        // Corrections de mixage propres au morceau, en dB, ajoutées aux niveaux de référence (lead −8, nappe −14, basse −10, batterie −9).
        public float LeadTrimDb;
        public float PadTrimDb;
        public float BassTrimDb;
        public float DrumTrimDb;

        /// <summary>Durée d'une mesure en secondes.</summary>
        public float BarSeconds => 240f / Bpm;

        /// <summary>Durée de la boucle (ou du jingle sans sa queue) en secondes.</summary>
        public float LoopSeconds => Bars * BarSeconds;
    }
}
