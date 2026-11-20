using System;

namespace ShonenClash.Game.Audio
{
    /// <summary>
    /// Recettes de synthèse : une méthode par effet de <see cref="SfxId"/>. C# pur (aucun appel Unity) :
    /// appelable depuis un thread de fond. Chaque recette est déterministe (graine dérivée de l'id).
    /// Pour ajouter un son : nouvelle entrée dans <see cref="SfxId"/> + un <c>case</c> dans <see cref="Build"/> + une méthode ici.
    /// </summary>
    public static class SfxRecipes
    {
        // Rapports de partiels inharmoniques (timbres métalliques).
        private static readonly float[] GongRatios = { 1f, 1.47f, 2.09f, 2.56f, 3.02f, 4.1f };
        private static readonly float[] GongAmps = { 1f, 0.7f, 0.6f, 0.4f, 0.35f, 0.2f };
        private static readonly float[] MetalRatios = { 1f, 2.76f, 5.4f, 8.93f };
        private static readonly float[] MetalAmps = { 1f, 0.8f, 0.5f, 0.3f };
        private static readonly float[] GlassRatios = { 1f, 2.32f, 3.87f, 5.4f };
        private static readonly float[] GlassAmps = { 1f, 0.45f, 0.3f, 0.15f };
        private static readonly float[] ChimeRatios = { 1f, 2f, 3.01f };
        private static readonly float[] ChimeAmps = { 1f, 0.35f, 0.15f };

        /// <summary>Génère les échantillons de l'effet demandé (mono, 44,1 kHz, pic ≤ 1).</summary>
        public static float[] Build(SfxId id)
        {
            uint seed = SfxSynth.Seed(((int)id + 1) * 101 + 7);
            switch (id)
            {
                case SfxId.LightHit1: return LightHit(seed, 190f, 75f, 2600f, 0.16f, 0.85f);
                case SfxId.LightHit2: return LightHit(seed, 165f, 62f, 2200f, 0.17f, 0.85f);
                case SfxId.LightHit3: return LightHit(seed, 120f, 44f, 1500f, 0.22f, 0.9f);
                case SfxId.HeavyHit: return HeavyHit(seed);
                case SfxId.Blocked: return Blocked(seed);
                case SfxId.PerfectGuard: return PerfectGuard(seed);
                case SfxId.GuardBreak: return GuardBreak(seed);
                case SfxId.Whoosh: return Whoosh(seed);
                case SfxId.Dash: return Dash(seed);
                case SfxId.Substitution: return Substitution(seed);
                case SfxId.ProjectileFire: return ProjectileFire(seed);
                case SfxId.ProjectileHit: return ProjectileHit(seed);
                case SfxId.EnergyCharge: return EnergyCharge(seed);
                case SfxId.UltimateStart: return UltimateStart(seed);
                case SfxId.UltimateHit: return UltimateHit(seed);
                case SfxId.Ko: return Ko(seed);
                case SfxId.RoundStart: return RoundStart(seed);
                case SfxId.TimerTick: return TimerTick(seed);
                case SfxId.UiTap: return UiTap(seed);
                case SfxId.UiConfirm: return UiConfirm(seed);
                case SfxId.UiBack: return UiBack(seed);
                case SfxId.LevelUp: return LevelUp(seed);
                case SfxId.Victory: return Victory(seed);
                case SfxId.Defeat: return Defeat(seed);
                case SfxId.DialogueBlip: return DialogueBlip(seed);
                case SfxId.UiDenied: return UiDenied(seed);
                case SfxId.Heartbeat: return Heartbeat(seed);
                default: throw new ArgumentOutOfRangeException(nameof(id), id, "Recette manquante");
            }
        }

        // ------------------------------------------------------------------ combat : coups

        /// <summary>Impact sourd : thump sinusoïdal descendant + bouffée de bruit grave. Paramétré pour les 3 variantes.</summary>
        private static float[] LightHit(uint seed, float f0, float f1, float noiseCut, float dur, float peak)
        {
            var b = SfxSynth.Alloc(dur);
            SfxSynth.AddTone(b, Wave.Sine, f0, f1, 0f, dur * 0.8f, 1f, Adsr.Percussive(dur * 0.75f));
            SfxSynth.AddNoise(b, seed, 0f, 0.07f, 0.75f, Adsr.Percussive(0.06f, 0.0005f), noiseCut, noiseCut * 0.25f);
            SfxSynth.AddNoise(b, seed ^ 0x55u, 0f, 0.012f, 0.35f, Adsr.Percussive(0.01f, 0.0002f), 0f, 0f, 2500f, 2500f);
            SfxSynth.SoftClip(b, 1.6f);
            return SfxSynth.Finish(b, peak);
        }

        private static float[] HeavyHit(uint seed)
        {
            var b = SfxSynth.Alloc(0.5f);
            SfxSynth.AddTone(b, Wave.Sine, 120f, 34f, 0f, 0.45f, 1.2f, Adsr.Percussive(0.4f));
            SfxSynth.AddTone(b, Wave.Saw, 75f, 32f, 0f, 0.25f, 0.35f, Adsr.Percussive(0.22f));
            SfxSynth.AddNoise(b, seed, 0f, 0.28f, 1f, Adsr.Percussive(0.26f, 0.0005f), 4200f, 300f);
            SfxSynth.AddNoise(b, seed ^ 0x77u, 0f, 0.03f, 0.6f, Adsr.Percussive(0.028f, 0.0002f), 0f, 0f, 3000f, 3000f);
            SfxSynth.SoftClip(b, 2.4f);
            SfxSynth.Echo(b, 0.045f, 0.22f);
            return SfxSynth.Finish(b, 0.97f);
        }

        /// <summary>Clac métallique court : partiels inharmoniques + claquement de bruit aigu.</summary>
        private static float[] Blocked(uint seed)
        {
            var b = SfxSynth.Alloc(0.22f);
            SfxSynth.AddBell(b, 880f, MetalRatios, MetalAmps, 0f, 0.2f, 0.9f, 0.07f);
            SfxSynth.AddNoise(b, seed, 0f, 0.025f, 0.9f, Adsr.Percussive(0.022f, 0.0002f), 0f, 0f, 1800f, 1800f);
            SfxSynth.AddTone(b, Wave.Square, 420f, 190f, 0f, 0.035f, 0.35f, Adsr.Percussive(0.03f, 0.0003f));
            SfxSynth.SoftClip(b, 1.4f);
            return SfxSynth.Finish(b, 0.85f);
        }

        /// <summary>Ting cristallin et durable : partiels de verre aigus avec une paillette de bruit.</summary>
        private static float[] PerfectGuard(uint seed)
        {
            var b = SfxSynth.Alloc(0.95f);
            SfxSynth.AddBell(b, 2093f, GlassRatios, GlassAmps, 0f, 0.9f, 1f, 0.38f);
            SfxSynth.AddBell(b, 3136f, ChimeRatios, ChimeAmps, 0.012f, 0.7f, 0.55f, 0.3f);
            SfxSynth.AddBell(b, 2100f * 1.004f, ChimeRatios, ChimeAmps, 0f, 0.8f, 0.4f, 0.4f); // léger battement
            SfxSynth.AddNoise(b, seed, 0f, 0.02f, 0.4f, Adsr.Percussive(0.018f, 0.0002f), 0f, 0f, 6000f, 6000f);
            return SfxSynth.Finish(b, 0.8f);
        }

        /// <summary>Verre qui casse : choc, puis pluie d'éclats aigus à fréquences et départs aléatoires.</summary>
        private static float[] GuardBreak(uint seed)
        {
            var b = SfxSynth.Alloc(1.0f);
            SfxSynth.AddNoise(b, seed, 0f, 0.09f, 1f, Adsr.Percussive(0.085f, 0.0003f), 0f, 0f, 2800f, 2800f);
            SfxSynth.AddTone(b, Wave.Sine, 170f, 55f, 0f, 0.18f, 0.8f, Adsr.Percussive(0.16f));
            SfxSynth.AddNoise(b, seed ^ 0x33u, 0.02f, 0.7f, 0.28f, Adsr.Percussive(0.65f, 0.002f, 3), 9000f, 3500f, 4500f, 4500f);

            uint rng = seed ^ 0xA5A5u;
            for (int i = 0; i < 26; i++)
            {
                float t = SfxSynth.Random01(ref rng);
                float start = 0.01f + t * t * 0.55f;                 // éclats plus denses au début
                float freq = SfxSynth.Range(ref rng, 2400f, 9500f);
                float len = SfxSynth.Range(ref rng, 0.05f, 0.16f);
                float amp = SfxSynth.Range(ref rng, 0.12f, 0.42f);
                SfxSynth.AddTone(b, Wave.Sine, freq, freq * 0.97f, start, len, amp, Adsr.Percussive(len * 0.9f, 0.0004f));
                if ((i & 1) == 0)
                {
                    SfxSynth.AddNoise(b, rng, start, 0.008f, amp * 0.6f, Adsr.Percussive(0.007f, 0.0002f), 0f, 0f, 5000f, 5000f);
                }
            }

            SfxSynth.SoftClip(b, 1.5f);
            return SfxSynth.Finish(b, 0.9f);
        }

        /// <summary>Coup dans le vide : souffle qui monte en fréquence puis retombe, volontairement discret.</summary>
        private static float[] Whoosh(uint seed)
        {
            var b = SfxSynth.Alloc(0.36f);
            SfxSynth.AddNoise(b, seed, 0f, 0.34f, 1f, new Adsr(0.13f, 0.2f, 0f, 0.01f), 500f, 4200f);
            SfxSynth.AddNoise(b, seed ^ 0x9u, 0f, 0.34f, 0.5f, new Adsr(0.1f, 0.22f, 0f, 0.01f), 0f, 0f, 250f, 1800f);
            return SfxSynth.Finish(b, 0.55f);
        }

        /// <summary>Dash : zip tonal montant sur un souffle bref, ponctué d'un petit coup en fin de course.</summary>
        private static float[] Dash(uint seed)
        {
            var b = SfxSynth.Alloc(0.3f);
            SfxSynth.AddNoise(b, seed, 0f, 0.26f, 0.9f, new Adsr(0.05f, 0.2f, 0f, 0.01f), 1800f, 7000f, 500f, 2200f);
            SfxSynth.AddTone(b, Wave.Saw, 260f, 1250f, 0f, 0.2f, 0.22f, new Adsr(0.03f, 0.17f, 0f, 0.01f));
            SfxSynth.AddTone(b, Wave.Sine, 130f, 70f, 0.2f, 0.07f, 0.4f, Adsr.Percussive(0.065f));
            return SfxSynth.Finish(b, 0.6f);
        }

        /// <summary>Substitution (pouf) : bouffée de fumée sourde, petit pop aigu au début.</summary>
        private static float[] Substitution(uint seed)
        {
            var b = SfxSynth.Alloc(0.42f);
            SfxSynth.AddNoise(b, seed, 0f, 0.38f, 1f, Adsr.Percussive(0.36f, 0.006f), 3200f, 280f);
            SfxSynth.AddTone(b, Wave.Sine, 320f, 90f, 0f, 0.16f, 0.5f, Adsr.Percussive(0.15f, 0.002f));
            SfxSynth.AddNoise(b, seed ^ 0x1Fu, 0f, 0.02f, 0.4f, Adsr.Percussive(0.018f, 0.0003f), 0f, 0f, 1800f, 1800f);
            SfxSynth.SoftClip(b, 1.2f);
            return SfxSynth.Finish(b, 0.7f);
        }

        // ------------------------------------------------------------------ combat : techniques et énergie

        /// <summary>Tir d'énergie : pew descendant (carré) sur souffle brillant et petit recul grave.</summary>
        private static float[] ProjectileFire(uint seed)
        {
            var b = SfxSynth.Alloc(0.42f);
            SfxSynth.AddTone(b, Wave.Square, 1500f, 260f, 0f, 0.2f, 0.28f, Adsr.Percussive(0.19f, 0.001f));
            SfxSynth.AddTone(b, Wave.Saw, 220f, 880f, 0f, 0.28f, 0.4f, new Adsr(0.02f, 0.26f, 0f, 0.01f));
            SfxSynth.AddNoise(b, seed, 0f, 0.3f, 0.45f, Adsr.Percussive(0.28f, 0.004f), 5500f, 900f, 700f, 700f);
            SfxSynth.AddTone(b, Wave.Sine, 150f, 55f, 0f, 0.13f, 0.7f, Adsr.Percussive(0.12f));
            SfxSynth.SoftClip(b, 1.8f);
            return SfxSynth.Finish(b, 0.85f);
        }

        private static float[] ProjectileHit(uint seed)
        {
            var b = SfxSynth.Alloc(0.55f);
            SfxSynth.AddNoise(b, seed, 0f, 0.45f, 1f, Adsr.Percussive(0.42f, 0.0008f), 5200f, 350f);
            SfxSynth.AddTone(b, Wave.Sine, 140f, 38f, 0f, 0.4f, 1.1f, Adsr.Percussive(0.36f));
            SfxSynth.AddTone(b, Wave.Square, 600f, 120f, 0f, 0.08f, 0.25f, Adsr.Percussive(0.07f));
            SfxSynth.SoftClip(b, 2.2f);
            SfxSynth.Echo(b, 0.06f, 0.2f);
            return SfxSynth.Finish(b, 0.92f);
        }

        /// <summary>Montée d'énergie (charge) : plusieurs couches qui montent ensemble, avec vibrato croissant.</summary>
        private static float[] EnergyCharge(uint seed)
        {
            var b = SfxSynth.Alloc(1.2f);
            SfxSynth.AddTone(b, Wave.Saw, 100f, 620f, 0f, 1.15f, 0.3f, new Adsr(1f, 0.12f, 0f, 0.03f, 1), 0.5f, 7f, 0.02f);
            SfxSynth.AddTone(b, Wave.Sine, 200f, 1250f, 0f, 1.15f, 0.45f, new Adsr(1f, 0.12f, 0f, 0.03f, 1));
            SfxSynth.AddTone(b, Wave.Triangle, 400f, 2500f, 0.1f, 1.05f, 0.18f, new Adsr(0.9f, 0.1f, 0f, 0.03f, 1));
            SfxSynth.AddNoise(b, seed, 0f, 1.15f, 0.3f, new Adsr(1f, 0.12f, 0f, 0.03f, 1), 0f, 0f, 400f, 4500f);
            SfxSynth.SoftClip(b, 1.5f);
            return SfxSynth.Finish(b, 0.8f);
        }

        /// <summary>Début d'ultime : choc grave immédiat puis longue montée qui prépare l'attaque.</summary>
        private static float[] UltimateStart(uint seed)
        {
            var b = SfxSynth.Alloc(1.2f);
            SfxSynth.AddTone(b, Wave.Sine, 95f, 28f, 0f, 0.6f, 1.3f, Adsr.Percussive(0.55f));
            SfxSynth.AddNoise(b, seed, 0f, 0.35f, 0.9f, Adsr.Percussive(0.33f, 0.0006f), 3200f, 220f);
            SfxSynth.AddTone(b, Wave.Saw, 80f, 800f, 0.12f, 1.05f, 0.4f, new Adsr(0.85f, 0.15f, 0f, 0.03f, 1), 0.5f, 6f, 0.015f);
            SfxSynth.AddTone(b, Wave.Sine, 160f, 1700f, 0.12f, 1.05f, 0.35f, new Adsr(0.85f, 0.15f, 0f, 0.03f, 1));
            SfxSynth.AddNoise(b, seed ^ 0x2Bu, 0.15f, 1.0f, 0.25f, new Adsr(0.85f, 0.12f, 0f, 0.03f, 1), 0f, 0f, 500f, 5000f);
            SfxSynth.SoftClip(b, 2.0f);
            SfxSynth.Echo(b, 0.08f, 0.25f);
            return SfxSynth.Finish(b, 0.95f);
        }

        /// <summary>Explosion longue de l'ultime : craquement, souffle qui s'assombrit, sub-grave et grondement.</summary>
        private static float[] UltimateHit(uint seed)
        {
            var b = SfxSynth.Alloc(1.9f);
            SfxSynth.AddNoise(b, seed, 0f, 1.55f, 1f, Adsr.Percussive(1.5f, 0.003f), 7000f, 140f);
            SfxSynth.AddTone(b, Wave.Sine, 105f, 24f, 0f, 1.3f, 1.3f, Adsr.Percussive(1.25f, 0.002f));
            SfxSynth.AddTone(b, Wave.Saw, 62f, 30f, 0f, 0.9f, 0.45f, Adsr.Percussive(0.85f, 0.002f));
            SfxSynth.AddNoise(b, seed ^ 0xC3u, 0f, 0.05f, 0.9f, Adsr.Percussive(0.045f, 0.0002f), 0f, 0f, 2500f, 2500f);
            SfxSynth.AddNoise(b, seed ^ 0xD4u, 0.05f, 1.7f, 0.85f, new Adsr(0.1f, 1.5f, 0f, 0.05f, 2), 220f, 120f);
            SfxSynth.SoftClip(b, 3f);
            SfxSynth.Echo(b, 0.11f, 0.33f);
            SfxSynth.Echo(b, 0.23f, 0.18f);
            return SfxSynth.Finish(b, 0.98f);
        }

        // ------------------------------------------------------------------ déroulement du match

        /// <summary>K.O. : gong grave, long, avec le choc de la mailloche et un sous-grave.</summary>
        private static float[] Ko(uint seed)
        {
            var b = SfxSynth.Alloc(2.6f);
            SfxSynth.AddBell(b, 72f, GongRatios, GongAmps, 0f, 2.5f, 1f, 1.7f);
            SfxSynth.AddBell(b, 72f * 1.006f, GongRatios, GongAmps, 0f, 2.5f, 0.5f, 1.5f);
            SfxSynth.AddTone(b, Wave.Sine, 58f, 46f, 0f, 1.8f, 0.8f, Adsr.Percussive(1.7f, 0.004f));
            SfxSynth.AddNoise(b, seed, 0f, 0.12f, 0.8f, Adsr.Percussive(0.11f, 0.0005f), 1400f, 300f);
            SfxSynth.SoftClip(b, 1.6f);
            SfxSynth.Echo(b, 0.17f, 0.22f);
            return SfxSynth.Finish(b, 0.95f);
        }

        /// <summary>« Ding-ding » de gong : deux frappes rapprochées, la seconde plus haute.</summary>
        private static float[] RoundStart(uint seed)
        {
            var b = SfxSynth.Alloc(1.7f);
            SfxSynth.AddBell(b, 420f, GongRatios, GongAmps, 0f, 1.0f, 0.8f, 0.7f);
            SfxSynth.AddNoise(b, seed, 0f, 0.03f, 0.5f, Adsr.Percussive(0.028f, 0.0003f), 2500f, 600f);
            SfxSynth.AddBell(b, 520f, GongRatios, GongAmps, 0.34f, 1.3f, 1f, 0.85f);
            SfxSynth.AddNoise(b, seed ^ 0x6Eu, 0.34f, 0.03f, 0.55f, Adsr.Percussive(0.028f, 0.0003f), 2500f, 600f);
            SfxSynth.SoftClip(b, 1.3f);
            SfxSynth.Echo(b, 0.14f, 0.2f);
            return SfxSynth.Finish(b, 0.9f);
        }

        private static float[] TimerTick(uint seed)
        {
            var b = SfxSynth.Alloc(0.09f);
            SfxSynth.AddTone(b, Wave.Sine, 1500f, 1300f, 0f, 0.05f, 0.8f, Adsr.Percussive(0.045f, 0.0005f));
            SfxSynth.AddNoise(b, seed, 0f, 0.006f, 0.3f, Adsr.Percussive(0.005f, 0.0001f), 0f, 0f, 3000f, 3000f);
            return SfxSynth.Finish(b, 0.5f);
        }

        // ------------------------------------------------------------------ interface

        private static float[] UiTap(uint seed)
        {
            var b = SfxSynth.Alloc(0.07f);
            SfxSynth.AddTone(b, Wave.Sine, 1250f, 880f, 0f, 0.055f, 0.9f, Adsr.Percussive(0.05f, 0.0006f));
            SfxSynth.AddNoise(b, seed, 0f, 0.004f, 0.25f, Adsr.Percussive(0.0035f, 0.0001f), 0f, 0f, 3500f, 3500f);
            return SfxSynth.Finish(b, 0.6f);
        }

        /// <summary>Confirmation : deux notes montantes (quinte) avec un scintillement bref.</summary>
        private static float[] UiConfirm(uint seed)
        {
            var b = SfxSynth.Alloc(0.3f);
            SfxSynth.AddTone(b, Wave.Triangle, 660f, 660f, 0f, 0.09f, 0.7f, Adsr.Percussive(0.085f, 0.002f));
            SfxSynth.AddTone(b, Wave.Triangle, 990f, 990f, 0.075f, 0.22f, 0.8f, Adsr.Percussive(0.2f, 0.002f));
            SfxSynth.AddBell(b, 1980f, ChimeRatios, ChimeAmps, 0.075f, 0.2f, 0.25f, 0.1f);
            return SfxSynth.Finish(b, 0.65f);
        }

        /// <summary>Retour : deux notes descendantes, plus sourdes.</summary>
        private static float[] UiBack(uint seed)
        {
            var b = SfxSynth.Alloc(0.2f);
            SfxSynth.AddTone(b, Wave.Triangle, 740f, 700f, 0f, 0.07f, 0.7f, Adsr.Percussive(0.065f, 0.002f));
            SfxSynth.AddTone(b, Wave.Triangle, 494f, 440f, 0.06f, 0.14f, 0.8f, Adsr.Percussive(0.13f, 0.002f));
            return SfxSynth.Finish(b, 0.6f);
        }

        /// <summary>Appui refusé : coup sourd et bref, grave, sans attaque brillante (ne se confond pas avec un coup porté).</summary>
        private static float[] UiDenied(uint seed)
        {
            var b = SfxSynth.Alloc(0.14f);
            SfxSynth.AddTone(b, Wave.Sine, 150f, 95f, 0f, 0.11f, 1f, Adsr.Percussive(0.1f, 0.002f));
            SfxSynth.AddTone(b, Wave.Triangle, 230f, 180f, 0f, 0.05f, 0.3f, Adsr.Percussive(0.045f, 0.002f));
            SfxSynth.AddNoise(b, seed, 0f, 0.02f, 0.2f, Adsr.Percussive(0.018f, 0.0005f), 600f, 300f);
            return SfxSynth.Finish(b, 0.55f);
        }

        /// <summary>
        /// Battement de cœur (PV critiques) : deux coups graves, le second plus faible. Une harmonique en triangle le garde
        /// audible sur un haut-parleur de téléphone, qui ne restitue pas le grave.
        /// </summary>
        private static float[] Heartbeat(uint seed)
        {
            var b = SfxSynth.Alloc(0.42f);
            SfxSynth.AddTone(b, Wave.Sine, 110f, 62f, 0f, 0.14f, 1f, Adsr.Percussive(0.13f, 0.004f));
            SfxSynth.AddTone(b, Wave.Triangle, 220f, 140f, 0f, 0.09f, 0.3f, Adsr.Percussive(0.08f, 0.004f));
            SfxSynth.AddTone(b, Wave.Sine, 96f, 56f, 0.19f, 0.16f, 0.7f, Adsr.Percussive(0.15f, 0.004f));
            SfxSynth.AddTone(b, Wave.Triangle, 192f, 124f, 0.19f, 0.1f, 0.2f, Adsr.Percussive(0.09f, 0.004f));
            SfxSynth.AddNoise(b, seed, 0f, 0.03f, 0.12f, Adsr.Percussive(0.028f, 0.001f), 400f, 200f);
            return SfxSynth.Finish(b, 0.6f);
        }

        /// <summary>Niveau supérieur : arpège do-mi-sol-do en triangle, avec octave en sinus et scintillement final.</summary>
        private static float[] LevelUp(uint seed)
        {
            var b = SfxSynth.Alloc(0.95f);
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            for (int i = 0; i < notes.Length; i++)
            {
                float t = i * 0.085f;
                bool last = i == notes.Length - 1;
                float len = last ? 0.55f : 0.2f;
                SfxSynth.AddTone(b, Wave.Triangle, notes[i], notes[i], t, len, 0.8f, new Adsr(0.003f, len * 0.9f, 0.1f, 0.05f));
                SfxSynth.AddTone(b, Wave.Sine, notes[i] * 2f, notes[i] * 2f, t, len, 0.3f, Adsr.Percussive(len * 0.9f, 0.002f));
            }
            SfxSynth.AddBell(b, 2093f, ChimeRatios, ChimeAmps, 0.255f, 0.6f, 0.3f, 0.3f);
            return SfxSynth.Finish(b, 0.8f);
        }

        /// <summary>Victoire : fanfare de 4 notes (sol-do-mi-sol) en cuivres synthétiques, la dernière tenue avec vibrato.</summary>
        private static float[] Victory(uint seed)
        {
            var b = SfxSynth.Alloc(1.9f);
            float[] freqs = { 392f, 523.25f, 659.25f, 783.99f };
            float[] starts = { 0f, 0.17f, 0.34f, 0.55f };
            float[] lens = { 0.16f, 0.16f, 0.2f, 1.2f };
            for (int i = 0; i < freqs.Length; i++)
            {
                bool last = i == freqs.Length - 1;
                var env = new Adsr(0.012f, lens[i] * 0.4f, last ? 0.55f : 0.7f, last ? 0.4f : 0.04f);
                float vh = last ? 5.5f : 0f;
                float vd = last ? 0.006f : 0f;
                SfxSynth.AddTone(b, Wave.Saw, freqs[i], freqs[i], starts[i], lens[i], 0.5f, env, 0.5f, vh, vd);
                SfxSynth.AddTone(b, Wave.Square, freqs[i] * 1.004f, freqs[i] * 1.004f, starts[i], lens[i], 0.28f, env, 0.4f, vh, vd);
                SfxSynth.AddTone(b, Wave.Sine, freqs[i] * 0.5f, freqs[i] * 0.5f, starts[i], lens[i], 0.4f, env);
            }
            SfxSynth.LowPass(b, 3600f);
            SfxSynth.SoftClip(b, 1.4f);
            SfxSynth.Echo(b, 0.12f, 0.22f);
            return SfxSynth.Finish(b, 0.85f);
        }

        /// <summary>Défaite : descente de 3 notes (la-fa-ré), timbre voilé, dernière note longue.</summary>
        private static float[] Defeat(uint seed)
        {
            var b = SfxSynth.Alloc(1.9f);
            float[] freqs = { 440f, 349.23f, 293.66f };
            float[] starts = { 0f, 0.3f, 0.6f };
            float[] lens = { 0.32f, 0.32f, 1.15f };
            for (int i = 0; i < freqs.Length; i++)
            {
                bool last = i == freqs.Length - 1;
                var env = new Adsr(0.02f, lens[i] * 0.5f, last ? 0.5f : 0.65f, last ? 0.5f : 0.06f);
                float vh = last ? 4.5f : 0f;
                float vd = last ? 0.012f : 0f;
                SfxSynth.AddTone(b, Wave.Saw, freqs[i], last ? freqs[i] * 0.94f : freqs[i], starts[i], lens[i], 0.5f, env, 0.5f, vh, vd);
                SfxSynth.AddTone(b, Wave.Triangle, freqs[i] * 0.5f, freqs[i] * 0.5f, starts[i], lens[i], 0.6f, env);
            }
            SfxSynth.LowPass(b, 1500f);
            SfxSynth.Echo(b, 0.16f, 0.22f);
            return SfxSynth.Finish(b, 0.8f);
        }

        /// <summary>Bip de texte (dialogues) : impulsion carrée très courte, style 8 bits adouci. Le pitch varie à la lecture.</summary>
        private static float[] DialogueBlip(uint seed)
        {
            var b = SfxSynth.Alloc(0.055f);
            SfxSynth.AddTone(b, Wave.Square, 540f, 530f, 0f, 0.045f, 0.8f, new Adsr(0.002f, 0.04f, 0.2f, 0.01f, 1), 0.35f);
            SfxSynth.LowPass(b, 3200f);
            return SfxSynth.Finish(b, 0.45f);
        }
    }
}
