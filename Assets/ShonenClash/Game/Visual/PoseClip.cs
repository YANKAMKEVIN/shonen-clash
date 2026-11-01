using UnityEngine;

namespace ShonenClash.Game.Visual
{
    /// <summary>
    /// Clip court : liste de (temps normalisé, pose) avec interpolation sphérique et adoucissement par segment.
    /// Le temps d'évaluation est normalisé (0–1) : le joueur d'animation le dérive soit de la progression de l'action,
    /// soit d'une horloge interne divisée par <see cref="Duration"/>. Tableaux fixes, aucune allocation à l'évaluation.
    /// </summary>
    public sealed class PoseClip
    {
        public readonly string Name;
        /// <summary>Durée en secondes quand l'horloge est interne (lecture libre).</summary>
        public readonly float Duration;
        public readonly bool Loop;

        Pose[] _poses;
        float[] _times;
        Ease[] _eases;   // adoucissement du segment qui ARRIVE sur la clé i
        int _count;

        public int KeyCount => _count;

        public PoseClip(string name, float duration, bool loop, int capacity = 9)
        {
            if (capacity < 2) capacity = 2;
            Name = name; Duration = duration; Loop = loop;
            _poses = new Pose[capacity];
            _times = new float[capacity];
            _eases = new Ease[capacity];
        }

        /// <summary>Ajoute une clé (temps croissant). <paramref name="easeIn"/> règle le segment précédent → cette clé.</summary>
        public PoseClip Key(float time, Pose pose, Ease easeIn = Ease.InOut)
        {
            if (_count == _poses.Length)
            {
                System.Array.Resize(ref _poses, _count * 2);
                System.Array.Resize(ref _times, _count * 2);
                System.Array.Resize(ref _eases, _count * 2);
            }
            _poses[_count] = pose; _times[_count] = time; _eases[_count] = easeIn;
            _count++;
            return this;
        }

        public Pose KeyPose(int index) => _poses[index];

        public void Evaluate(float t, Pose result)
        {
            if (_count == 0) { result.Reset(); return; }
            if (Loop) t -= Mathf.Floor(t); else t = Mathf.Clamp01(t);
            if (t <= _times[0] || _count == 1) { result.CopyFrom(_poses[0]); return; }
            for (int i = 1; i < _count; i++)
            {
                if (t <= _times[i])
                {
                    float span = _times[i] - _times[i - 1];
                    float k = span < 1e-5f ? 1f : (t - _times[i - 1]) / span;
                    if (_eases[i] == Ease.BackOut) Pose.BlendUnclamped(_poses[i - 1], _poses[i], Easing.Apply(_eases[i], k), result);
                    else Pose.Blend(_poses[i - 1], _poses[i], Easing.Apply(_eases[i], k), result);
                    return;
                }
            }
            result.CopyFrom(_poses[_count - 1]);
        }
    }
}
