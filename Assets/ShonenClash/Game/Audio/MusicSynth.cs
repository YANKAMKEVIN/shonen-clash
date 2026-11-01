using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace ShonenClash.Game.Audio
{
    /// <summary>
    /// Résultat du rendu d'un morceau (thread de fond) : échantillons stéréo entrelacés à 22,05 kHz prêts pour
    /// <c>AudioClip.SetData</c>, et mesures de coût.
    /// </summary>
    public sealed class MusicData
    {
        public string Id;
        public bool Loop;
        public int SampleRate;
        public float Bpm;

        /// <summary>Couche de base (toujours audible), stéréo entrelacée.</summary>
        public float[] Base;

        /// <summary>Couche d'intensité (percussions ajoutées quand le combat chauffe), stéréo entrelacée, même longueur que la base ; null si absente.</summary>
        public float[] Drive;

        /// <summary>Durée du morceau en secondes (boucle exacte, ou jingle avec sa queue).</summary>
        public float Seconds;

        /// <summary>Pic de la somme base + couche d'intensité (≈ -6 dBFS).</summary>
        public float Peak;

        /// <summary>Temps de calcul sur un seul cœur (ms).</summary>
        public double CpuMs;

        /// <summary>Nombre de frames (un échantillon par canal).</summary>
        public int Frames => Base.Length / 2;
    }

    /// <summary>
    /// Synthèse de musique procédurale : à partir d'un <see cref="MusicMotif"/>, génère une boucle stéréo sans clic
    /// (les résonances qui dépassent la fin sont repliées sur le début : fondu enchaîné naturel) ou un jingle.
    /// Réutilise les oscillateurs, enveloppes et filtres de <see cref="SfxSynth"/>. C# pur, déterministe (aucun hasard
    /// non seedé), exécutable sur un thread de fond. Les mesures identiques (nappe, basse, percussions, phrases répétées)
    /// ne sont synthétisées qu'une fois puis recopiées. Rendu à 44,1 kHz puis réduit à 22,05 kHz (mémoire et CPU divisés par deux
    /// pour la lecture ; la musique de fond n'a pas besoin des aigus au-delà de 10 kHz).
    /// </summary>
    public static class MusicSynth
    {
        /// <summary>Fréquence d'échantillonnage des clips produits.</summary>
        public const int OutputRate = 22050;

        /// <summary>Pic cible de la somme (−6 dBFS).</summary>
        public const float PeakTarget = 0.5012f;

        /// <summary>Rend un morceau complet. Thread de fond autorisé.</summary>
        public static MusicData Render(MusicMotif motif)
        {
            long t0 = Stopwatch.GetTimestamp();
            MusicData data = new Renderer(motif).Run();
            data.CpuMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            return data;
        }

        /// <summary>Fréquence en Hz d'une note MIDI (69 = la 440).</summary>
        public static float Hz(float midi)
        {
            return 440f * MathF.Pow(2f, (midi - 69f) / 12f);
        }

        private static int Mod(int a, int n)
        {
            int r = a % n;
            return r < 0 ? r + n : r;
        }

        private sealed class Renderer
        {
            // Réglages de synthèse
            private const float BarTail = 1.6f;          // résonance d'une mesure au-delà de sa fin (secondes)
            private const float LoopTail = 2.0f;         // marge repliée sur le début de la boucle (secondes)

            // Panoramique et niveau de chaque couche avant normalisation
            private const float BassPan = 0f, BassMix = 0.9f;
            private const float LeadPan = -0.15f, LeadMix = 0.6f;
            private const float PadPan = 0.55f, PadMix = 0.5f;
            private static readonly float[] DrumPan = { 0f, 0.1f, 0.4f, -0.35f };
            private static readonly float[] DrumMix = { 0.9f, 0.7f, 0.5f, 0.7f };

            private readonly MusicMotif m;
            private readonly int sr = SfxSynth.SampleRate;
            private readonly float spb;
            private readonly float stepLen;
            private readonly float barLen;
            private readonly int loopSamples;
            private readonly int totalSamples;
            private readonly float barBufSeconds;

            // Accumulateurs stéréo (base et couche d'intensité) : chaque mesure synthétisée est ajoutée avec le panoramique de sa couche.
            private readonly float[] accL, accR, driveL, driveR;
            private readonly bool hasDrive;

            private readonly Dictionary<string, float[]> cache = new Dictionary<string, float[]>();
            private readonly Dictionary<MusicSection, int[]> noteTables = new Dictionary<MusicSection, int[]>();
            private readonly StringBuilder sb = new StringBuilder(128);

            // Mélodie : position courante dans la table de notes (remise à zéro au début de chaque phrase)
            private int leadCur;

            // Notes d'une mesure de lead (tableaux réutilisés)
            private readonly int[] onStep = new int[16];
            private readonly int[] onLen = new int[16];
            private readonly int[] onMidi = new int[16];

            public Renderer(MusicMotif motif)
            {
                m = motif;
                spb = 60f / m.Bpm;
                stepLen = spb * 0.25f;
                barLen = spb * 4f;
                loopSamples = (int)Math.Round(m.Bars * barLen * sr) & ~1;
                float tail = m.Loop ? LoopTail : m.JingleTail;
                totalSamples = loopSamples + ((int)(tail * sr) & ~1);
                barBufSeconds = barLen + BarTail;

                accL = new float[totalSamples];
                accR = new float[totalSamples];
                for (int i = 0; i < m.Sections.Length; i++)
                {
                    if (m.Sections[i].Drive != null) hasDrive = true;
                }
                if (hasDrive)
                {
                    driveL = new float[totalSamples];
                    driveR = new float[totalSamples];
                }
            }

            // ------------------------------------------------------------------ déroulé

            public MusicData Run()
            {
                for (int b = 0; b < m.Bars; b++)
                {
                    int secIdx = SectionAt(b, out int startBar);
                    MusicSection sec = m.Sections[secIdx];
                    Chord chord = m.Chords[b % m.Chords.Length];
                    float t0 = b * barLen;

                    RenderBass(b, sec, chord, t0);
                    if (m.FixedLead == null) RenderLead(b, sec, secIdx, startBar, chord, t0);
                    RenderPad(b, sec, chord, t0);
                    RenderDrums(b, sec, sec.Drums, accL, accR, t0);
                    if (sec.Drive != null) RenderDrums(b, sec, sec.Drive, driveL, driveR, t0);
                }

                if (m.FixedLead != null) RenderFixedLead();

                return Mixdown();
            }

            private int SectionAt(int bar, out int startBar)
            {
                int total = 0;
                for (int i = 0; i < m.Sections.Length; i++) total += m.Sections[i].Bars;
                int pos = bar % total;
                int acc = 0;
                for (int i = 0; i < m.Sections.Length; i++)
                {
                    if (pos < acc + m.Sections[i].Bars)
                    {
                        startBar = bar - (pos - acc);
                        return i;
                    }
                    acc += m.Sections[i].Bars;
                }
                startBar = 0;
                return 0;
            }

            /// <summary>Instant d'une double-croche dans la mesure, avec le swing sur les contretemps de croche.</summary>
            private float TimeOf(int step)
            {
                float t = step * stepLen;
                if ((step & 3) == 2) t += m.Swing * 2f * stepLen;
                return t;
            }

            private float[] NewBarBuffer()
            {
                return SfxSynth.Alloc(barBufSeconds);
            }

            /// <summary>Les 16 caractères du motif pour la mesure <paramref name="bar"/> (les motifs plus longs se répètent cycliquement).</summary>
            private string Slice(string pattern, int bar)
            {
                int off = (bar * 16) % pattern.Length;
                sb.Length = 0;
                for (int i = 0; i < 16; i++) sb.Append(pattern[(off + i) % pattern.Length]);
                return sb.ToString();
            }

            private static string K(float v)
            {
                return ((int)(v * 1000f)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            // ------------------------------------------------------------------ basse

            private void RenderBass(int bar, MusicSection sec, Chord chord, float t0)
            {
                if (string.IsNullOrEmpty(sec.Bass)) return;
                string pat = Slice(sec.Bass, bar);
                int pc = Mod(m.KeyRoot + chord.Root, 12);

                string key = "B" + (int)sec.BassVoice + "|" + K(sec.BassCutoff) + "|" + pat + "|" + pc + "|" + chord.Third;
                if (!cache.TryGetValue(key, out float[] buf))
                {
                    buf = NewBarBuffer();
                    int low = 36 + Mod(pc - 36, 12);
                    Wave wave = sec.BassVoice == BassVoice.Square ? Wave.Square : sec.BassVoice == BassVoice.Sine ? Wave.Sine : Wave.Saw;
                    Adsr env = sec.BassVoice == BassVoice.Sine ? new Adsr(0.01f, 0.2f, 0.9f, 0.12f) : new Adsr(0.006f, 0.18f, 0.55f, 0.05f);

                    for (int i = 0; i < 16; i++)
                    {
                        char c = pat[i];
                        int midi;
                        if (c == '1') midi = low;
                        else if (c == '3') midi = low + chord.Third;
                        else if (c == '5') midi = low + 7;
                        else if (c == '8') midi = low + 12;
                        else continue;

                        int len = 1;
                        while (i + len < 16 && pat[i + len] == '-') len++;
                        float dur = Math.Max(0.07f, len * stepLen * 0.94f);
                        float f = Hz(midi);
                        SfxSynth.AddTone(buf, wave, f, f, TimeOf(i), dur, 0.55f, env, 0.45f);
                    }

                    if (sec.BassCutoff > 0f)
                    {
                        SfxSynth.LowPass(buf, sec.BassCutoff);
                        SfxSynth.LowPass(buf, sec.BassCutoff);
                    }
                    cache[key] = buf;
                }
                MixInto(accL, accR, buf, BassPan, BassMix * sec.BassGain, t0);
            }

            // ------------------------------------------------------------------ lead

            private int[] NoteTable(MusicSection sec)
            {
                if (noteTables.TryGetValue(sec, out int[] table)) return table;
                var list = new List<int>();
                for (int octave = -2; octave <= 10; octave++)
                {
                    for (int i = 0; i < sec.LeadScale.Length; i++)
                    {
                        int midi = m.KeyRoot + octave * 12 + sec.LeadScale[i];
                        if (midi >= sec.LeadLow && midi <= sec.LeadHigh) list.Add(midi);
                    }
                }
                list.Sort();
                table = list.ToArray();
                noteTables[sec] = table;
                return table;
            }

            private bool IsChordTone(int midi, Chord chord)
            {
                int rel = Mod(midi - (m.KeyRoot + chord.Root), 12);
                int[] iv = chord.Intervals;
                for (int i = 0; i < iv.Length; i++)
                {
                    if (Mod(iv[i], 12) == rel) return true;
                }
                return false;
            }

            /// <summary>Ramène l'index vers la note d'accord la plus proche (jusqu'à <paramref name="reach"/> crans), sinon le laisse tel quel.</summary>
            private int Snap(int[] table, int idx, Chord chord, int reach)
            {
                if (IsChordTone(table[idx], chord)) return idx;
                for (int d = 1; d <= reach; d++)
                {
                    if (idx - d >= 0 && IsChordTone(table[idx - d], chord)) return idx - d;
                    if (idx + d < table.Length && IsChordTone(table[idx + d], chord)) return idx + d;
                }
                return idx;
            }

            private void RenderLead(int bar, MusicSection sec, int secIdx, int startBar, Chord chord, float t0)
            {
                if (string.IsNullOrEmpty(sec.LeadRhythm)) return;
                int[] table = NoteTable(sec);
                if (table.Length == 0) return;

                // Phrases de 4 mesures (au plus la section) : la phrase se répète, avec une fin variée à la 2e reprise.
                int sbar = bar - startBar;
                int phraseLen = Math.Min(4, sec.Bars);
                int inPhrase = sbar % phraseLen;
                int phraseIdx = sbar / phraseLen;
                if (inPhrase == 0)
                {
                    int target = sec.LeadLow + (int)((sec.LeadHigh - sec.LeadLow) * 0.3f);
                    int best = 0;
                    for (int i = 1; i < table.Length; i++)
                    {
                        if (Math.Abs(table[i] - target) < Math.Abs(table[best] - target)) best = i;
                    }
                    leadCur = Snap(table, best, chord, 3);
                }

                uint rng = SfxSynth.Seed(m.Seed * 7919 + secIdx * 131 + inPhrase * 17
                                         + ((phraseIdx & 1) == 1 && inPhrase == phraseLen - 1 ? 101 : 0));

                // Début et durée des notes de la mesure.
                string pat = Slice(sec.LeadRhythm, bar);
                int count = 0;
                for (int i = 0; i < 16; i++)
                {
                    if (pat[i] != 'x') continue;
                    int len = 1;
                    while (i + len < 16 && pat[i + len] == '-') len++;
                    onStep[count] = i;
                    onLen[count] = len;
                    count++;
                }

                // Hauteurs : marche aléatoire dans la gamme, avec rappel vers les notes d'accord sur les temps forts.
                for (int n = 0; n < count; n++)
                {
                    float u = SfxSynth.Random01(ref rng);
                    int delta;
                    if (u < 0.12f) delta = 0;
                    else if (u < 0.42f) delta = 1;
                    else if (u < 0.72f) delta = -1;
                    else if (u < 0.83f) delta = 2;
                    else if (u < 0.94f) delta = -2;
                    else delta = SfxSynth.Random01(ref rng) < 0.5f ? 3 : -3;

                    int idx = leadCur + delta;
                    if (idx < 0) idx = Math.Min(table.Length - 1, -idx);
                    if (idx >= table.Length) idx = Math.Max(0, 2 * (table.Length - 1) - idx);
                    if ((onStep[n] & 3) == 0) idx = Snap(table, idx, chord, 2);
                    leadCur = idx;
                    onMidi[n] = table[idx];
                }

                // Clé de cache : mêmes notes et même timbre = même buffer.
                sb.Length = 0;
                sb.Append('L').Append((int)sec.Lead).Append('|').Append(K(sec.LeadCutoff)).Append('|').Append(K(sec.EchoBeats))
                  .Append('|').Append(K(sec.EchoGain)).Append('|');
                for (int n = 0; n < count; n++) sb.Append(onStep[n]).Append(',').Append(onMidi[n]).Append(',').Append(onLen[n]).Append(';');
                string key = sb.ToString();

                if (!cache.TryGetValue(key, out float[] buf))
                {
                    buf = NewBarBuffer();
                    for (int n = 0; n < count; n++)
                    {
                        float dur = onLen[n] * stepLen * 0.95f;
                        LeadNote(buf, sec.Lead, onMidi[n], TimeOf(onStep[n]), dur);
                    }
                    ApplyLeadFx(buf, sec);
                    cache[key] = buf;
                }
                MixInto(accL, accR, buf, LeadPan, LeadMix * sec.LeadGain, t0);
            }

            private void ApplyLeadFx(float[] buf, MusicSection sec)
            {
                if (sec.LeadCutoff > 0f) SfxSynth.LowPass(buf, sec.LeadCutoff);
                if (sec.EchoBeats > 0f && sec.EchoGain > 0f) SfxSynth.Echo(buf, sec.EchoBeats * spb, sec.EchoGain);
            }

            private void RenderFixedLead()
            {
                MusicSection sec = m.Sections[0];
                float[] buf = new float[totalSamples];
                for (int i = 0; i < m.FixedLead.Length; i++)
                {
                    JingleNote n = m.FixedLead[i];
                    LeadNote(buf, sec.Lead, m.KeyRoot + n.Semitones, n.Beat * spb, n.Beats * spb);
                }
                ApplyLeadFx(buf, sec);
                MixInto(accL, accR, buf, LeadPan, LeadMix * sec.LeadGain, 0f);
            }

            private static readonly float[] BellRatios = { 1f, 2.76f, 5.4f, 8.93f };
            private static readonly float[] BellAmps = { 1f, 0.5f, 0.25f, 0.12f };

            /// <summary>Joue une note du lead dans <paramref name="buf"/> (l'enveloppe se termine dans la durée donnée).</summary>
            private static void LeadNote(float[] buf, LeadVoice voice, int midi, float start, float dur)
            {
                float f = Hz(midi);
                switch (voice)
                {
                    case LeadVoice.Sine:
                        SfxSynth.AddTone(buf, Wave.Sine, f, f, start, dur, 0.5f, new Adsr(0.02f, 0.15f, 0.7f, 0.15f), 0.5f, 5f, 0.005f);
                        break;
                    case LeadVoice.Triangle:
                        SfxSynth.AddTone(buf, Wave.Triangle, f, f, start, dur, 0.5f, new Adsr(0.015f, 0.15f, 0.7f, 0.12f), 0.5f, 5f, 0.005f);
                        break;
                    case LeadVoice.Flute:
                    {
                        var env = new Adsr(0.06f, 0.1f, 0.8f, 0.09f);
                        SfxSynth.AddTone(buf, Wave.Sine, f, f, start, dur, 0.5f, env, 0.5f, 5.2f, 0.007f);
                        SfxSynth.AddTone(buf, Wave.Triangle, f * 2f, f * 2f, start, dur, 0.07f, env, 0.5f, 5.2f, 0.007f);
                        uint seed = SfxSynth.Seed(midi * 31 + (int)(start * 1000f));
                        SfxSynth.AddNoise(buf, seed, start, Math.Min(dur, 0.14f), 0.1f, new Adsr(0.015f, 0.12f, 0f, 0.01f, 2),
                            3200f, 4200f, 1400f, 1400f);
                        break;
                    }
                    case LeadVoice.Accordion:
                    {
                        var env = new Adsr(0.03f, 0.08f, 0.85f, 0.06f);
                        SfxSynth.AddTone(buf, Wave.Square, f * 0.997f, f * 0.997f, start, dur, 0.2f, env, 0.5f, 5.5f, 0.006f);
                        SfxSynth.AddTone(buf, Wave.Square, f * 1.003f, f * 1.003f, start, dur, 0.2f, env, 0.5f, 5.5f, 0.006f);
                        break;
                    }
                    case LeadVoice.Synth:
                        SfxSynth.AddTone(buf, Wave.Saw, f, f, start, dur, 0.3f, new Adsr(0.01f, 0.2f, 0.4f, 0.1f), 0.5f, 4f, 0.003f);
                        break;
                    case LeadVoice.Pluck:
                        SfxSynth.AddTone(buf, Wave.Square, f, f, start, dur, 0.34f, new Adsr(0.002f, 0.14f, 0.2f, 0.04f), 0.25f);
                        break;
                    case LeadVoice.Bell:
                        SfxSynth.AddBell(buf, f, BellRatios, BellAmps, start, Math.Min(2.2f, Math.Max(dur, 1.4f)), 0.45f, 0.9f);
                        break;
                    case LeadVoice.Brass:
                    {
                        var env = new Adsr(0.035f, 0.1f, 0.85f, 0.12f);
                        SfxSynth.AddTone(buf, Wave.Saw, f * 0.996f, f * 0.996f, start, dur, 0.2f, env, 0.5f, 5f, 0.004f);
                        SfxSynth.AddTone(buf, Wave.Saw, f * 1.004f, f * 1.004f, start, dur, 0.2f, env, 0.5f, 5f, 0.004f);
                        break;
                    }
                }
            }

            // ------------------------------------------------------------------ nappe

            private void RenderPad(int bar, MusicSection sec, Chord chord, float t0)
            {
                if (sec.Pad == PadStyle.None) return;
                int pc = Mod(m.KeyRoot + chord.Root, 12);
                string key = "P" + (int)sec.Pad + "|" + (int)sec.PadVoice + "|" + K(sec.PadAttack) + "|" + K(sec.PadCutoff)
                             + "|" + sec.PadLow + "|" + pc + "|" + (int)chord.Kind + "|" + K(m.Swing);

                if (!cache.TryGetValue(key + "L", out float[] left))
                {
                    left = NewBarBuffer();
                    float[] right = NewBarBuffer();
                    Wave wave = sec.PadVoice == PadVoice.Saw ? Wave.Saw : sec.PadVoice == PadVoice.Sine ? Wave.Sine
                              : sec.PadVoice == PadVoice.Square ? Wave.Square : Wave.Triangle;
                    int[] iv = chord.Intervals;
                    int rootMidi = sec.PadLow + Mod(pc - sec.PadLow, 12);
                    int voices = Math.Min(iv.Length, 4);

                    for (int v = 0; v < voices; v++)
                    {
                        float f = Hz(rootMidi + iv[v]) * (1f + (v % 2 == 0 ? -0.0015f : 0.0015f));
                        float[] dst = v % 2 == 0 ? left : right;
                        if (sec.Pad == PadStyle.Sustain)
                        {
                            // Dure un peu plus que la mesure : le relâchement de cet accord recouvre l'attaque du suivant.
                            float dur = barLen + sec.PadAttack;
                            SfxSynth.AddTone(dst, wave, f, f, 0f, dur, 0.22f, new Adsr(sec.PadAttack, 0.3f, 0.9f, sec.PadAttack, 1), 0.5f);
                        }
                        else
                        {
                            var env = new Adsr(0.004f, 0.07f, 0.35f, 0.05f);
                            SfxSynth.AddTone(dst, wave, f, f, TimeOf(4), 0.17f, 0.22f, env, 0.5f);
                            SfxSynth.AddTone(dst, wave, f, f, TimeOf(12), 0.17f, 0.22f, env, 0.5f);
                        }
                    }

                    if (sec.PadCutoff > 0f)
                    {
                        SfxSynth.LowPass(left, sec.PadCutoff);
                        SfxSynth.LowPass(right, sec.PadCutoff);
                    }
                    cache[key + "L"] = left;
                    cache[key + "R"] = right;
                }
                MixInto(accL, accR, left, -PadPan, PadMix * sec.PadGain, t0);
                MixInto(accL, accR, cache[key + "R"], PadPan, PadMix * sec.PadGain, t0);
            }

            // ------------------------------------------------------------------ percussions

            private void RenderDrums(int bar, MusicSection sec, DrumPattern pat, float[] dstL, float[] dstR, float t0)
            {
                if (pat == null) return;
                for (int v = 0; v < 4; v++)
                {
                    string p = v == 0 ? pat.Kick : v == 1 ? pat.Snare : v == 2 ? pat.Hat : pat.Perc;
                    if (string.IsNullOrEmpty(p)) continue;
                    string slice = Slice(p, bar);
                    string key = "D" + (int)pat.Kit + "|" + v + "|" + slice + "|" + K(sec.DrumGain) + "|" + K(m.Swing);
                    if (!cache.TryGetValue(key, out float[] buf))
                    {
                        buf = NewBarBuffer();
                        for (int i = 0; i < 16; i++)
                        {
                            char c = slice[i];
                            float vel = c == 'X' ? 1.25f : c == 'x' ? 1f : c == 'o' ? 0.5f : 0f;
                            if (vel <= 0f) continue;
                            DrumHit(buf, pat.Kit, v, TimeOf(i), vel * sec.DrumGain, SfxSynth.Seed(v * 1000 + i + 7));
                        }
                        cache[key] = buf;
                    }
                    MixInto(dstL, dstR, buf, DrumPan[v], DrumMix[v], t0);
                }
            }

            /// <summary>Une frappe. Voix : 0 grosse caisse, 1 caisse claire, 2 charley, 3 percussion.</summary>
            private static void DrumHit(float[] b, DrumKit kit, int voice, float t, float vel, uint seed)
            {
                switch (kit)
                {
                    case DrumKit.Taiko:
                        switch (voice)
                        {
                            case 0:
                                SfxSynth.AddTone(b, Wave.Sine, 110f, 52f, t, 0.42f, 1.1f * vel, Adsr.Percussive(0.38f));
                                SfxSynth.AddTone(b, Wave.Triangle, 220f, 100f, t, 0.14f, 0.3f * vel, Adsr.Percussive(0.12f));
                                SfxSynth.AddNoise(b, seed, t, 0.03f, 0.3f * vel, Adsr.Percussive(0.025f), 1200f, 600f);
                                break;
                            case 1:
                                SfxSynth.AddTone(b, Wave.Sine, 210f, 130f, t, 0.2f, 0.7f * vel, Adsr.Percussive(0.18f));
                                SfxSynth.AddNoise(b, seed, t, 0.06f, 0.3f * vel, Adsr.Percussive(0.05f), 3200f, 2200f);
                                break;
                            case 2:
                                SfxSynth.AddNoise(b, seed, t, 0.08f, 0.3f * vel, new Adsr(0.02f, 0.05f, 0f, 0.005f), 11000f, 11000f, 5000f, 5000f);
                                break;
                            default:
                                SfxSynth.AddTone(b, Wave.Sine, 130f, 75f, t, 0.32f, 0.9f * vel, Adsr.Percussive(0.3f));
                                SfxSynth.AddNoise(b, seed, t, 0.025f, 0.2f * vel, Adsr.Percussive(0.02f), 1500f, 800f);
                                break;
                        }
                        break;

                    case DrumKit.Wood:
                        switch (voice)
                        {
                            case 0:
                                SfxSynth.AddTone(b, Wave.Sine, 85f, 58f, t, 0.3f, 0.8f * vel, Adsr.Percussive(0.28f));
                                break;
                            case 1:
                                SfxSynth.AddTone(b, Wave.Triangle, 1050f, 900f, t, 0.08f, 0.6f * vel, Adsr.Percussive(0.065f));
                                SfxSynth.AddNoise(b, seed, t, 0.012f, 0.25f * vel, Adsr.Percussive(0.01f), 0f, 0f, 3000f, 3000f);
                                break;
                            case 2:
                                SfxSynth.AddNoise(b, seed, t, 0.025f, 0.25f * vel, Adsr.Percussive(0.02f), 0f, 0f, 6500f, 6500f);
                                break;
                            default:
                                SfxSynth.AddTone(b, Wave.Triangle, 600f, 500f, t, 0.11f, 0.6f * vel, Adsr.Percussive(0.09f));
                                SfxSynth.AddTone(b, Wave.Sine, 920f, 800f, t, 0.06f, 0.2f * vel, Adsr.Percussive(0.05f));
                                break;
                        }
                        break;

                    case DrumKit.Solemn:
                        switch (voice)
                        {
                            case 0:
                                SfxSynth.AddTone(b, Wave.Sine, 70f, 42f, t, 0.9f, 1.1f * vel, Adsr.Percussive(0.8f));
                                SfxSynth.AddNoise(b, seed, t, 0.05f, 0.25f * vel, Adsr.Percussive(0.04f), 400f, 250f);
                                break;
                            case 1:
                                SfxSynth.AddBell(b, 880f, BellRatios, null, t, 1.4f, 0.25f * vel, 0.9f);
                                break;
                            case 2:
                                break;
                            default:
                                SfxSynth.AddBell(b, 440f, BellRatios, null, t, 1.5f, 0.3f * vel, 1f);
                                break;
                        }
                        break;

                    default: // Electro
                        switch (voice)
                        {
                            case 0:
                                SfxSynth.AddTone(b, Wave.Sine, 150f, 48f, t, 0.24f, 1.0f * vel, Adsr.Percussive(0.2f));
                                SfxSynth.AddNoise(b, seed, t, 0.012f, 0.35f * vel, Adsr.Percussive(0.01f), 3000f, 1500f);
                                break;
                            case 1:
                                SfxSynth.AddNoise(b, seed, t, 0.16f, 0.6f * vel, Adsr.Percussive(0.14f), 9000f, 7000f, 1800f, 1200f);
                                SfxSynth.AddTone(b, Wave.Triangle, 210f, 160f, t, 0.1f, 0.35f * vel, Adsr.Percussive(0.09f));
                                break;
                            case 2:
                                SfxSynth.AddNoise(b, seed, t, 0.045f, 0.35f * vel, Adsr.Percussive(0.035f), 0f, 0f, 7000f, 7000f);
                                break;
                            default:
                                SfxSynth.AddTone(b, Wave.Sine, 200f, 110f, t, 0.24f, 0.7f * vel, Adsr.Percussive(0.22f));
                                break;
                        }
                        break;
                }
            }

            // ------------------------------------------------------------------ mixage

            private static void Pan(float pan, out float gl, out float gr)
            {
                float a = (pan + 1f) * 0.7853982f;   // 0..pi/2, puissance constante
                gl = MathF.Cos(a);
                gr = MathF.Sin(a);
            }

            /// <summary>Ajoute une couche mono dans les accumulateurs stéréo à partir de l'instant <paramref name="start"/> (secondes).</summary>
            private void MixInto(float[] l, float[] r, float[] src, float pan, float gain, float start)
            {
                Pan(pan, out float gl, out float gr);
                gl *= gain;
                gr *= gain;
                int first = (int)(start * sr);
                int n = Math.Min(src.Length, l.Length - first);
                for (int i = 0; i < n; i++)
                {
                    float s = src[i];
                    l[first + i] += s * gl;
                    r[first + i] += s * gr;
                }
            }

            /// <summary>Boucle : replie la résonance qui dépasse la fin sur le début (jonction sans clic). Jingle : garde la queue.</summary>
            private float[] Fold(float[] src)
            {
                if (!m.Loop) return src;
                var dst = new float[loopSamples];
                Array.Copy(src, dst, loopSamples);
                int tail = Math.Min(totalSamples - loopSamples, loopSamples);
                for (int i = 0; i < tail; i++) dst[i] += src[loopSamples + i];
                return dst;
            }

            /// <summary>Réduction 44,1 → 22,05 kHz avec un filtre [1 3 3 1]/8 (circulaire pour une boucle).</summary>
            private float[] Decimate(float[] x)
            {
                int n = x.Length / 2;
                var y = new float[n];
                bool loop = m.Loop;
                int len = x.Length;
                for (int i = 0; i < n; i++)
                {
                    int c = 2 * i;
                    float a, d;
                    if (c - 1 >= 0) a = x[c - 1]; else a = loop ? x[len - 1] : 0f;
                    if (c + 2 < len) d = x[c + 2]; else d = loop ? x[(c + 2) % len] : 0f;
                    y[i] = (a + 3f * x[c] + 3f * x[c + 1] + d) * 0.125f;
                }
                return y;
            }

            private MusicData Mixdown()
            {
                float[] l = Fold(accL);
                float[] r = Fold(accR);
                float[] dl = null, dr = null;
                if (hasDrive)
                {
                    dl = Fold(driveL);
                    dr = Fold(driveR);
                }

                if (!m.Loop)
                {
                    SfxSynth.FadeIn(l, 0.002f);
                    SfxSynth.FadeIn(r, 0.002f);
                    SfxSynth.FadeOut(l, 0.4f);
                    SfxSynth.FadeOut(r, 0.4f);
                }

                l = Decimate(l);
                r = Decimate(r);
                if (hasDrive)
                {
                    dl = Decimate(dl);
                    dr = Decimate(dr);
                }

                // Écrêtage doux (rapproche le niveau moyen du pic), puis normalisation de la somme à −6 dBFS.
                float peak = CombinedPeak(l, r, dl, dr);
                if (peak < 1e-6f) peak = 1e-6f;
                Scale(2.0f / peak, l, r, dl, dr);
                SfxSynth.SoftClip(l, 1f);
                SfxSynth.SoftClip(r, 1f);
                if (hasDrive)
                {
                    SfxSynth.SoftClip(dl, 1f);
                    SfxSynth.SoftClip(dr, 1f);
                }
                peak = CombinedPeak(l, r, dl, dr);
                if (peak < 1e-6f) peak = 1e-6f;
                float k = PeakTarget / peak;

                var data = new MusicData
                {
                    Id = m.Id,
                    Loop = m.Loop,
                    SampleRate = OutputRate,
                    Bpm = m.Bpm,
                    Base = Interleave(l, r, k),
                    Drive = hasDrive ? Interleave(dl, dr, k) : null,
                    Seconds = l.Length / (float)OutputRate,
                    Peak = PeakTarget
                };
                return data;
            }

            private static float CombinedPeak(float[] l, float[] r, float[] dl, float[] dr)
            {
                float max = 0f;
                for (int i = 0; i < l.Length; i++)
                {
                    float a = l[i];
                    float b = r[i];
                    if (dl != null)
                    {
                        a += dl[i];
                        b += dr[i];
                    }
                    if (a < 0f) a = -a;
                    if (b < 0f) b = -b;
                    if (a > max) max = a;
                    if (b > max) max = b;
                }
                return max;
            }

            private static void Scale(float k, float[] l, float[] r, float[] dl, float[] dr)
            {
                for (int i = 0; i < l.Length; i++)
                {
                    l[i] *= k;
                    r[i] *= k;
                }
                if (dl == null) return;
                for (int i = 0; i < dl.Length; i++)
                {
                    dl[i] *= k;
                    dr[i] *= k;
                }
            }

            private static float[] Interleave(float[] l, float[] r, float k)
            {
                var o = new float[l.Length * 2];
                for (int i = 0; i < l.Length; i++)
                {
                    o[2 * i] = l[i] * k;
                    o[2 * i + 1] = r[i] * k;
                }
                return o;
            }
        }
    }
}
