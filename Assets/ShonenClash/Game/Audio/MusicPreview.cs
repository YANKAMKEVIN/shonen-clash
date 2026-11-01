using System.Collections;
using UnityEngine;

namespace ShonenClash.Game.Audio
{
    /// <summary>
    /// Démonstration : joue chaque thème 8 secondes (fondus enchaînés) en journalisant son nom, avec une montée d'intensité
    /// pendant l'écoute (calme, puis combat qui chauffe, puis dernier souffle).
    /// Usage : ajouter le composant à un GameObject (ou appeler <see cref="Spawn"/>), lancer, écouter.
    /// </summary>
    public sealed class MusicPreview : MonoBehaviour
    {
        [Tooltip("Durée d'écoute de chaque thème (secondes).")]
        public float SecondsPerTheme = 8f;

        [Tooltip("Lancer automatiquement au démarrage.")]
        public bool PlayOnStart = true;

        [Tooltip("Rejouer en boucle quand tous les thèmes sont passés.")]
        public bool Loop;

        [Tooltip("Faire monter l'intensité pendant chaque thème (filtre qui s'ouvre, percussions qui s'ajoutent).")]
        public bool SweepIntensity = true;

        /// <summary>Crée un GameObject de démonstration qui démarre tout de suite.</summary>
        public static MusicPreview Spawn()
        {
            var go = new GameObject("MusicPreview");
            return go.AddComponent<MusicPreview>();
        }

        private void Start()
        {
            if (PlayOnStart) StartCoroutine(PlayAll());
        }

        /// <summary>Joue tous les thèmes dans l'ordre de <see cref="MusicThemes.Ids"/>.</summary>
        public IEnumerator PlayAll()
        {
            if (AudioDirector.Muted)
            {
                Debug.LogWarning("[MusicPreview] AudioDirector.Muted est actif (batchmode ou -shonen-autotest) : aucune musique ne sera jouée. " +
                                 "Passer AudioDirector.Muted = false pour écouter.");
            }
            MusicDirector.Enabled = true;

            do
            {
                string[] ids = MusicThemes.Ids;
                for (int i = 0; i < ids.Length; i++)
                {
                    MusicMotif motif = MusicThemes.Get(ids[i]);
                    Debug.Log($"[MusicPreview] {i + 1}/{ids.Length} {ids[i]} ({motif.Bpm:F0} BPM, {motif.Bars} mesures, {motif.LoopSeconds:F1} s" +
                              (motif.Loop ? ", boucle)" : ", jingle)"));

                    MusicDirector.Play(ids[i], 0.6f);
                    float third = SecondsPerTheme / 3f;
                    yield return new WaitForSecondsRealtime(third);
                    if (SweepIntensity)
                    {
                        Debug.Log("[MusicPreview]   intensité 0,5 (le combat chauffe)");
                        MusicDirector.SetIntensity(0.5f);
                    }
                    yield return new WaitForSecondsRealtime(third);
                    if (SweepIntensity)
                    {
                        Debug.Log("[MusicPreview]   intensité 1 (dernier souffle)");
                        MusicDirector.SetIntensity(1f);
                    }
                    yield return new WaitForSecondsRealtime(third);
                }

                MusicDirector.Stop(0.8f);
                Debug.Log("[MusicPreview] terminé");
                yield return new WaitForSecondsRealtime(1f);
            }
            while (Loop);
        }
    }
}
