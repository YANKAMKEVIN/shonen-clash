using System;
using System.Collections.Generic;
using System.Globalization;

namespace ShonenClash.Game.Audio
{
    /// <summary>
    /// Écriture de mélodies en degrés de gamme, et leitmotif de Kevin Hoshino.
    /// <para>
    /// Notation : des jetons séparés par des espaces, <c>|</c> marque une barre de mesure (vérifiée par <see cref="Check"/>).
    /// Un jeton note = <c>[#|b]</c> degré (<c>1</c> à <c>7</c>) <c>['|,]*</c> <c>[:durée]</c> :
    /// <c>#</c> / <c>b</c> haussent / baissent d'un demi-ton, <c>'</c> monte d'une octave, <c>,</c> descend d'une octave,
    /// la durée est en temps (<c>:.5</c> = croche, <c>:1.5</c> = noire pointée) et reste celle du jeton précédent si elle est omise.
    /// <c>r</c> est un silence. Exemple : <c>"1:1 1:.5 2:.5 3:1 5:1 | 6:2 5:1 3:1"</c>.
    /// </para>
    /// <para>
    /// Les degrés sont relatifs à une gamme (<see cref="MusicScales"/>) : la même phrase écrite en degrés prend la couleur de la gamme
    /// qu'on lui donne (dorien, majeur, mineur naturel...), ce qui sert à citer le leitmotif dans chaque thème.
    /// </para>
    /// </summary>
    public static class MusicScore
    {
        /// <summary>Leitmotif de Kevin Hoshino, mesures 1 et 2 (le « cri de guerre » : montée de tierce en quinte, puis retombée).</summary>
        public const string LeitmotifHook = "1:1 1:.5 2:.5 3:1 5:1 | 6:2 5:1 3:1";

        /// <summary>Leitmotif de Kevin Hoshino, mesures 3 et 4 (la montée vers l'octave, puis la résolution sur la tonique).</summary>
        public const string LeitmotifAnswer = "4:1 5:.5 6:.5 7:1 1':1 | 5:1 3:1 1:2";

        /// <summary>Le leitmotif en entier : quatre mesures, seize temps.</summary>
        public const string Leitmotif = LeitmotifHook + " | " + LeitmotifAnswer;

        /// <summary>
        /// Transforme une notation en notes. <paramref name="scale"/> : gamme des degrés ; <paramref name="startBeat"/> : temps de départ ;
        /// <paramref name="transpose"/> : décalage final en demi-tons ; <paramref name="invert"/> : renversement des intervalles autour de la tonique ;
        /// <paramref name="stretch"/> : multiplicateur des durées (2 = augmentation).
        /// Les jetons incompréhensibles sont ignorés.
        /// </summary>
        public static JingleNote[] Line(string notation, int[] scale, float startBeat = 0f, int transpose = 0, bool invert = false, float stretch = 1f)
        {
            var notes = new List<JingleNote>(32);
            float beat = startBeat;
            float lastDur = 1f;
            string[] tokens = notation.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int t = 0; t < tokens.Length; t++)
            {
                string tok = tokens[t];
                if (tok == "|") continue;
                if (!ParseToken(tok, scale, invert, transpose, ref lastDur, out bool rest, out int semis, out float dur)) continue;
                dur *= stretch;
                if (!rest) notes.Add(new JingleNote(beat, semis, dur));
                beat += dur;
            }
            return notes.ToArray();
        }

        /// <summary>Vérifie une notation : renvoie null si elle est correcte (jetons valides, barres de mesure tous les 4 temps), sinon un message d'erreur.</summary>
        public static string Check(string notation, int[] scale)
        {
            float beat = 0f;
            float lastDur = 1f;
            string[] tokens = notation.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int t = 0; t < tokens.Length; t++)
            {
                string tok = tokens[t];
                if (tok == "|")
                {
                    float bars = beat / 4f;
                    if (Math.Abs(bars - Math.Round(bars)) > 0.001f) return "barre de mesure au temps " + beat.ToString(CultureInfo.InvariantCulture) + " (jeton " + t + ")";
                    continue;
                }
                if (!ParseToken(tok, scale, false, 0, ref lastDur, out _, out _, out float dur)) return "jeton invalide « " + tok + " »";
                beat += dur;
            }
            float total = beat / 4f;
            if (Math.Abs(total - Math.Round(total)) > 0.001f) return "durée totale de " + beat.ToString(CultureInfo.InvariantCulture) + " temps (pas un nombre entier de mesures)";
            return null;
        }

        /// <summary>Durée en temps d'une notation.</summary>
        public static float Beats(string notation)
        {
            float beat = 0f;
            float lastDur = 1f;
            string[] tokens = notation.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int t = 0; t < tokens.Length; t++)
            {
                if (tokens[t] == "|") continue;
                if (ParseToken(tokens[t], MusicScales.Major, false, 0, ref lastDur, out _, out _, out float dur)) beat += dur;
            }
            return beat;
        }

        /// <summary>Concatène des morceaux de ligne (chacun déjà placé dans le temps).</summary>
        public static JingleNote[] Join(params JingleNote[][] parts)
        {
            var all = new List<JingleNote>(64);
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] != null) all.AddRange(parts[i]);
            }
            return all.ToArray();
        }

        /// <summary>Décale une ligne dans le temps.</summary>
        public static JingleNote[] Shift(JingleNote[] notes, float beats)
        {
            var o = new JingleNote[notes.Length];
            for (int i = 0; i < notes.Length; i++) o[i] = new JingleNote(notes[i].Beat + beats, notes[i].Semitones, notes[i].Beats);
            return o;
        }

        /// <summary>Transpose une ligne (demi-tons).</summary>
        public static JingleNote[] Transpose(JingleNote[] notes, int semitones)
        {
            var o = new JingleNote[notes.Length];
            for (int i = 0; i < notes.Length; i++) o[i] = new JingleNote(notes[i].Beat, notes[i].Semitones + semitones, notes[i].Beats);
            return o;
        }

        /// <summary>Fenêtre de temps [from, to[ d'une ligne (pour garder une partie d'un jeu de notes déjà placé).</summary>
        public static JingleNote[] Window(JingleNote[] notes, float from, float to)
        {
            var o = new List<JingleNote>(notes.Length);
            for (int i = 0; i < notes.Length; i++)
            {
                if (notes[i].Beat >= from - 0.001f && notes[i].Beat < to - 0.001f) o.Add(notes[i]);
            }
            return o.ToArray();
        }

        private static bool ParseToken(string tok, int[] scale, bool invert, int transpose, ref float lastDur,
            out bool rest, out int semis, out float dur)
        {
            rest = false;
            semis = 0;
            dur = lastDur;
            int i = 0;
            int alt = 0;
            while (i < tok.Length && (tok[i] == '#' || tok[i] == 'b'))
            {
                alt += tok[i] == '#' ? 1 : -1;
                i++;
            }
            if (i >= tok.Length) return false;

            char c = tok[i++];
            int degree = 0;
            if (c == 'r') rest = true;
            else if (c >= '1' && c <= '7') degree = c - '0';
            else return false;

            int oct = 0;
            while (i < tok.Length && (tok[i] == '\'' || tok[i] == ','))
            {
                oct += tok[i] == '\'' ? 1 : -1;
                i++;
            }

            if (i < tok.Length)
            {
                if (tok[i] != ':') return false;
                string num = tok.Substring(i + 1);
                if (num.Length == 0 || !float.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out dur) || dur <= 0f) return false;
                lastDur = dur;
            }

            if (!rest)
            {
                int len = scale.Length;
                int idx = degree - 1 + len * oct;
                if (invert)
                {
                    idx = -idx;
                    alt = -alt;
                }
                int o = idx >= 0 ? idx / len : -((-idx + len - 1) / len);
                int d = idx - o * len;
                semis = scale[d] + 12 * o + alt + transpose;
            }
            return true;
        }
    }
}
