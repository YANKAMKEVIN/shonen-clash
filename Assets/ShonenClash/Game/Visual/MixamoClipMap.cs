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
    /// <see cref="Start"/> fin de la mise en garde (début du geste utile, juste avant l'armé final), <see cref="Contact"/> instant
    /// d'extension maximale du membre qui frappe, ou pose figée, <see cref="End"/> retour en garde. Les valeurs des coups sont
    /// mesurées par cinématique directe sur les courbes des FBX : distance poing / coude / pied → bassin et avancée vers +Z
    /// (voir <c>docs/tech/assets.md</c>).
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
        // Distances au bassin en cm (garde → contact), avancée z vers l'avant du combattant (+Z).
        // Punch1 « Jab Cross » (1,97 s). Jab gauche : petit recul du poing jusqu'à 0,10 (56 cm), tendu à 0,20 (82 cm, z +66),
        // revenu à 0,29. Direct droit : poing ramené à la poitrine 0,20–0,22 (39 cm), tendu à 0,335 (77 cm, z +68), garde à 0,47.
        public static readonly MixamoClipTiming Jab = new MixamoClipTiming(MixamoClip.Punch1, MixamoPlayback.Progress, 0.10f, 0.20f, 0.29f, 0.45f, Snap);
        public static readonly MixamoClipTiming Cross = new MixamoClipTiming(MixamoClip.Punch1, MixamoPlayback.Progress, 0.22f, 0.335f, 0.47f, 0.5f, Snap);
        // Punch2 « Hook Punch » (2,17 s) : long armé (poing droit tiré derrière, z -48 vers 0,38), départ du crochet à 0,36,
        // extension maximale à 0,49 (84 cm, z +59 → +68 à 0,52), garde vers 0,78.
        public static readonly MixamoClipTiming Hook = new MixamoClipTiming(MixamoClip.Punch2, MixamoPlayback.Progress, 0.36f, 0.49f, 0.78f, 0.6f, Snap);
        // Heavy « Elbow Punch » (1,73 s) : coude droit armé en arrière à 0,20 (z -13), au plus loin devant à 0,37 (z +49),
        // corps en fente de 68 cm vers l'avant (revenu à 0 en fin de clip), garde vers 0,80.
        public static readonly MixamoClipTiming Elbow = new MixamoClipTiming(MixamoClip.Heavy, MixamoPlayback.Progress, 0.20f, 0.37f, 0.80f, 0.75f, Snap);
        // Kick « Roundhouse Kick » (2,5 s) : garde immobile jusqu'à 0,19, pivot puis pied droit au plus loin à 0,37–0,43
        // (90 cm, z +80 à +85, à hauteur de tête), pied reposé derrière vers 0,80.
        public static readonly MixamoClipTiming Roundhouse = new MixamoClipTiming(MixamoClip.Kick, MixamoPlayback.Progress, 0.20f, 0.39f, 0.80f, 0.8f, Snap);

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
        // Le clip d'origine recule le bassin de 1,7 m et le tourne de 95° : racine XZ et lacet non cuits à l'import (chute sur
        // place, au pied de la capsule), pour que GetUpStomach reparte du même endroit.
        public static readonly MixamoClipTiming KnockdownFall = new MixamoClipTiming(MixamoClip.Knockdown, MixamoPlayback.Clock, 0.10f, 0.69f, 0.80f, 0.85f, Snap);
        // GetUp « Getting Up From Back » (8,33 s) : allongé jusqu'à 0,32, relevé de 0,34 à 0,70 ; partie utile jouée en 0,7 s (minuteur du contrôleur).
        public static readonly MixamoClipTiming GetUpRise = new MixamoClipTiming(MixamoClip.GetUp, MixamoPlayback.Clock, 0.37f, 0.37f, 0.70f, 0.70f, 0.20f);
        // Death « Dying » (4,4 s) : effondrement 0,45–0,61, immobile après 0,64 ; joué en 1,6 s (le ralenti de K.O. l'étire).
        public static readonly MixamoClipTiming DeathFall = new MixamoClipTiming(MixamoClip.Death, MixamoPlayback.Clock, 0.05f, 0.60f, 0.66f, 1.6f, Mid);
        // Libération d'ultime : coude (Heavy) depuis l'armé, joué en 0,9 s puis figé en garde (l'état ultime n'a pas de progression).
        public static readonly MixamoClipTiming UltimateStrike = new MixamoClipTiming(MixamoClip.Heavy, MixamoPlayback.Clock, 0.20f, 0.37f, 0.80f, 0.9f, Snap);
        // Provocation (repli sans clip Taunt) : première moitié de la victoire, vitesse naturelle, puis figée.
        public static readonly MixamoClipTiming TauntHalf = new MixamoClipTiming(MixamoClip.Victory, MixamoPlayback.Clock, 0f, 0.25f, 0.5f, 0f, Soft);

        // --- Clips ajoutés (mesurés par cinématique directe : hauteur et avancée du bassin, mains) ---
        // GetUpStomach « Getting Up From Stomach » (8,6 s) : allongé immobile jusqu'à 0,12, appui des mains 0,14–0,23, bassin qui
        // monte 0,25–0,40 (à genoux), debout 0,54–0,70, garde à partir de 0,70. Joué de 0,28 (en appui, bassin à 30 cm, proche de
        // la fin du Knockdown) à 0,70 en 0,7 s (minuteur de relevée du contrôleur).
        public static readonly MixamoClipTiming GetUpStomachRise = new MixamoClipTiming(MixamoClip.GetUpStomach, MixamoPlayback.Clock, 0.28f, 0.55f, 0.70f, 0.70f, 0.15f);
        // Dodge « Boxing Dodge Retreat » (2,23 s) : esquive basse 0–0,30, pas de retrait 0,40–0,75 (bassin -35 cm en z ; racine XZ
        // non cuite à l'import : c'est le dash qui déplace le corps), rebond 0,75–1. Dash de 0,22 s : le pas de retrait en 0,26 s.
        public static readonly MixamoClipTiming DodgeRetreat = new MixamoClipTiming(MixamoClip.Dodge, MixamoPlayback.Clock, 0.40f, 0.55f, 0.75f, 0.26f, Snap);
        // Taunt « Boxing Taunt » (1,63 s) : bras baissés, haussement 0,16–0,30, mains relevées 0,41–0,45, second appel 0,53–0,65,
        // retour en garde à 0,98 ; joué en entier à vitesse naturelle.
        public static readonly MixamoClipTiming TauntClip = new MixamoClipTiming(MixamoClip.Taunt, MixamoPlayback.Clock, 0f, 0.45f, 0.98f, 0f, Soft);

        /// <summary>
        /// Repères de l'action (les coups légers dépendent de l'action Light1/2/3, pas de l'index de combo).
        /// <paramref name="dashSideOrBack"/> : dash latéral ou arrière (esquive) plutôt que vers l'avant (course accélérée).
        /// Si le clip renvoyé manque au jeu de clips, <see cref="Fallback"/> donne l'ancien mappage.
        /// </summary>
        public static MixamoClipTiming For(MannequinAction action, bool dashSideOrBack = false)
        {
            switch (action)
            {
                case MannequinAction.Dash: return dashSideOrBack ? DodgeRetreat : DashRun;
                case MannequinAction.GetUp: return GetUpStomachRise;
                case MannequinAction.Taunt: return TauntClip;
                default: return Base(action);
            }
        }

        /// <summary>Mappage sans les clips ajoutés (GetUpStomach, Dodge, Taunt) : relevée depuis le dos, course accélérée, demi-victoire.</summary>
        public static MixamoClipTiming Fallback(MannequinAction action) => Base(action);

        static MixamoClipTiming Base(MannequinAction action)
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
