using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>Façon de lire un clip Mixamo pour une action.</summary>
    public enum MixamoPlayback
    {
        /// <summary>Repos / marche / course choisis par la vitesse locale (boucles, marche arrière = clip à l'envers).</summary>
        Locomotion = 0,
        /// <summary>
        /// Position du clip pilotée par la progression du noyau (<see cref="AnimatorInput.ActionProgress"/> ≥ 0) : le contact du clip
        /// tombe au début de la fenêtre active (0,35). Sans progression, repli sur l'horloge (<see cref="Clock"/>).
        /// </summary>
        Progress,
        /// <summary>Joué une fois de Start à End en <see cref="MixamoClipTiming.Seconds"/> (horloge de l'action), puis figé sur End.</summary>
        Clock,
        /// <summary>Boucle à la vitesse <see cref="MixamoClipTiming.Speed"/>.</summary>
        Loop,
        /// <summary>Pose fixe : le clip est figé sur <see cref="MixamoClipTiming.Contact"/>.</summary>
        Freeze,
    }

    /// <summary>
    /// Repères d'un clip pour une action, en temps normalisé du clip (0 = début, 1 = fin) :
    /// <see cref="Start"/> début utile (on saute l'élan inutile), <see cref="Contact"/> instant du contact (bras ou jambe tendu)
    /// ou pose figée, <see cref="End"/> retour en garde. Les valeurs des coups ont été mesurées sur les courbes des FBX
    /// (angle du coude / du genou qui frappe, voir <c>docs/tech/assets.md</c>).
    ///
    /// Lecture pilotée par la progression (repères du noyau, <see cref="MannequinActionMapper.StartupEnd"/> = 0,35 et
    /// <see cref="MannequinActionMapper.ActiveEnd"/> = 0,55) :
    /// startup 0 → 0,35 = clip Start → Contact ; active 0,35 → 0,55 = Contact → Contact + <see cref="ContactHold"/> de la suite
    /// (le membre reste tendu pendant la fenêtre où le coup touche) ; recovery 0,55 → 1 = le reste jusqu'à End.
    /// </summary>
    public readonly struct MixamoClipTiming
    {
        /// <summary>Part du trajet Contact → End consommée pendant la fenêtre active (membre tendu).</summary>
        public const float ContactHold = 0.12f;

        public readonly MixamoClip Clip;
        public readonly MixamoPlayback Mode;
        public readonly float Start, Contact, End;
        /// <summary>Durée réelle de Start → End pour <see cref="MixamoPlayback.Clock"/> (et repli de <see cref="MixamoPlayback.Progress"/>) ; 0 = vitesse naturelle × <see cref="Speed"/>.</summary>
        public readonly float Seconds;
        /// <summary>Vitesse de lecture des boucles et des lectures à vitesse naturelle.</summary>
        public readonly float Speed;
        /// <summary>Durée du fondu d'entrée (s).</summary>
        public readonly float Transition;

        public MixamoClipTiming(MixamoClip clip, MixamoPlayback mode, float start, float contact, float end, float seconds,
            float transition, float speed = 1f)
        {
            Clip = clip;
            Mode = mode;
            Start = start;
            Contact = contact;
            End = end;
            Seconds = seconds;
            Transition = transition;
            Speed = speed;
        }

        /// <summary>Progression du noyau 0–1 → temps normalisé du clip (voir la description du type).</summary>
        public float ProgressToClip(float progress)
        {
            float p = Mathf.Clamp01(progress);
            float hold = Contact + (End - Contact) * ContactHold;
            const float s = MannequinActionMapper.StartupEnd, a = MannequinActionMapper.ActiveEnd;
            if (p < s) return Mathf.Lerp(Start, Contact, p / s);
            if (p < a) return Mathf.Lerp(Contact, hold, (p - s) / (a - s));
            return Mathf.Lerp(hold, End, (p - a) / (1f - a));
        }

        /// <summary>Temps écoulé dans l'action (s) → temps normalisé du clip, figé sur End à la fin.</summary>
        public float ClockToClip(float seconds, float clipLength)
        {
            if (Seconds > 0f) return Mathf.Lerp(Start, End, seconds / Seconds);
            float u = Start + seconds * Speed / Mathf.Max(0.01f, clipLength);
            return u < End ? u : End;
        }
    }

    /// <summary>
    /// Table actions visuelles → clips Mixamo (voir <c>Game/Visual/README.md</c>, section Mixamo). Aucune allocation : les
    /// repères sont des structs en lecture seule renvoyés par valeur.
    /// </summary>
    public static class MixamoClipMap
    {
        // Transitions : 80 ms pour les frappes et réactions, 90 ms garde / K.O., 120 ms repos et victoire, 200 ms relevée
        // (le Knockdown finit sur le ventre et la relevée Mixamo part du dos : un fondu plus long fait une roulade).
        const float Snap = 0.08f, Mid = 0.09f, Soft = 0.12f;

        // --- Coups (mesurés sur les FBX) ---
        // Punch1 « Jab Cross » (1,97 s) : jab gauche tendu à 0,20, direct droit tendu à 0,34, retour en garde vers 0,51.
        public static readonly MixamoClipTiming Jab = new MixamoClipTiming(MixamoClip.Punch1, MixamoPlayback.Progress, 0.08f, 0.20f, 0.30f, 0.45f, Snap);
        public static readonly MixamoClipTiming Cross = new MixamoClipTiming(MixamoClip.Punch1, MixamoPlayback.Progress, 0.24f, 0.34f, 0.50f, 0.5f, Snap);
        // Punch2 « Hook Punch » (2,17 s) : armé 0,12–0,25, crochet droit au contact vers 0,43, garde vers 0,75.
        public static readonly MixamoClipTiming Hook = new MixamoClipTiming(MixamoClip.Punch2, MixamoPlayback.Progress, 0.12f, 0.43f, 0.75f, 0.6f, Snap);
        // Heavy « Elbow Punch » (1,73 s) : rotation du buste maximale et coude au contact vers 0,33, garde vers 0,85.
        public static readonly MixamoClipTiming Elbow = new MixamoClipTiming(MixamoClip.Heavy, MixamoPlayback.Progress, 0.12f, 0.33f, 0.85f, 0.75f, Snap);
        // Kick « Roundhouse Kick » (2,5 s) : genou droit tendu, cuisse haute vers 0,39, pied reposé vers 0,85.
        public static readonly MixamoClipTiming Roundhouse = new MixamoClipTiming(MixamoClip.Kick, MixamoPlayback.Progress, 0.10f, 0.39f, 0.85f, 0.8f, Snap);

        // --- Locomotion et boucles ---
        public static readonly MixamoClipTiming Locomotion = new MixamoClipTiming(MixamoClip.Idle, MixamoPlayback.Locomotion, 0f, 0f, 1f, 0f, Soft);
        /// <summary>Dash : course accélérée (pas de clip dédié), penchée dans le sens du mouvement par l'animateur.</summary>
        public static readonly MixamoClipTiming DashRun = new MixamoClipTiming(MixamoClip.Run, MixamoPlayback.Loop, 0f, 0f, 1f, 0f, Snap, 1.6f);
        public static readonly MixamoClipTiming IntroIdle = new MixamoClipTiming(MixamoClip.Idle, MixamoPlayback.Loop, 0f, 0f, 1f, 0f, Soft);
        public static readonly MixamoClipTiming VictoryLoop = new MixamoClipTiming(MixamoClip.Victory, MixamoPlayback.Loop, 0f, 0f, 1f, 0f, Soft);

        // --- Poses figées ---
        // Block « Body Block » (3,43 s) : bras levés au plus haut vers 0,31–0,43.
        public static readonly MixamoClipTiming GuardPose = new MixamoClipTiming(MixamoClip.Block, MixamoPlayback.Freeze, 0.37f, 0.37f, 0.37f, 0f, Mid);
        public static readonly MixamoClipTiming ChargePose = new MixamoClipTiming(MixamoClip.Block, MixamoPlayback.Freeze, 0.37f, 0.37f, 0.37f, 0f, Soft);

        // --- Réactions (horloge de l'action, durées calées sur le noyau) ---
        // Hit « Head Hit » (1,43 s) : tête rejetée au maximum vers 0,21, revenue vers 0,55 ; joué en 0,42 s (hitstun 0,35 s).
        public static readonly MixamoClipTiming HitReact = new MixamoClipTiming(MixamoClip.Hit, MixamoPlayback.Clock, 0.02f, 0.21f, 0.55f, 0.42f, Snap);
        // Garde brisée : début du Head Hit puis figé tête rejetée (vacillement ajouté par l'animateur), 1,5 s d'étourdissement.
        public static readonly MixamoClipTiming GuardBrokenReact = new MixamoClipTiming(MixamoClip.Hit, MixamoPlayback.Clock, 0.02f, 0.21f, 0.40f, 0.45f, Snap);
        // Knockdown « Knocked Down To Stomach » (2,8 s) : chute de 0,10 à ~0,69 (sur le ventre), posé vers 0,80 ; joué en 0,85 s (état 1 s).
        public static readonly MixamoClipTiming KnockdownFall = new MixamoClipTiming(MixamoClip.Knockdown, MixamoPlayback.Clock, 0.10f, 0.69f, 0.80f, 0.85f, Snap);
        // GetUp « Getting Up From Back » (8,33 s) : allongé jusqu'à 0,32, relevé de 0,34 à 0,70 ; partie utile jouée en 0,7 s (minuteur du contrôleur).
        public static readonly MixamoClipTiming GetUpRise = new MixamoClipTiming(MixamoClip.GetUp, MixamoPlayback.Clock, 0.37f, 0.37f, 0.70f, 0.70f, 0.20f);
        // Death « Dying » (4,4 s) : effondrement 0,45–0,61, immobile après 0,64 ; joué en 1,6 s (le ralenti de K.O. l'étire).
        public static readonly MixamoClipTiming DeathFall = new MixamoClipTiming(MixamoClip.Death, MixamoPlayback.Clock, 0.05f, 0.60f, 0.66f, 1.6f, Mid);
        // Libération d'ultime : coude (Heavy) depuis l'armé, joué en 0,9 s puis figé en garde (l'état ultime n'a pas de progression).
        public static readonly MixamoClipTiming UltimateStrike = new MixamoClipTiming(MixamoClip.Heavy, MixamoPlayback.Clock, 0.20f, 0.33f, 0.85f, 0.9f, Snap);
        // Provocation : première moitié de la victoire, vitesse naturelle, puis figée.
        public static readonly MixamoClipTiming TauntHalf = new MixamoClipTiming(MixamoClip.Victory, MixamoPlayback.Clock, 0f, 0.25f, 0.5f, 0f, Soft);

        /// <summary>Repères de l'action (les coups légers dépendent de l'action Light1/2/3, pas de l'index de combo).</summary>
        public static MixamoClipTiming For(MannequinAction action)
        {
            switch (action)
            {
                case MannequinAction.Idle:
                case MannequinAction.Walk:
                case MannequinAction.Run: return Locomotion;
                case MannequinAction.Dash: return DashRun;
                case MannequinAction.Guard: return GuardPose;
                case MannequinAction.GuardBroken: return GuardBrokenReact;
                case MannequinAction.Light1: return Jab;
                case MannequinAction.Light2: return Cross;
                case MannequinAction.Light3: return Hook;
                case MannequinAction.Heavy: return Elbow;
                case MannequinAction.Hit: return HitReact;
                case MannequinAction.Knockdown: return KnockdownFall;
                case MannequinAction.GetUp: return GetUpRise;
                case MannequinAction.TechProjectile: return Hook;
                case MannequinAction.TechZone: return Elbow;
                case MannequinAction.TechRush: return Roundhouse;
                case MannequinAction.UltimateCharge: return ChargePose;
                case MannequinAction.UltimateRelease: return UltimateStrike;
                case MannequinAction.KO: return DeathFall;
                case MannequinAction.Victory: return VictoryLoop;
                case MannequinAction.Intro: return IntroIdle;
                case MannequinAction.Taunt: return TauntHalf;
                default: return Locomotion;
            }
        }
    }
}
