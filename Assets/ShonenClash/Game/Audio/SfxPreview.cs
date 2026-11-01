using System.Collections;
using UnityEngine;

namespace ShonenClash.Game.Audio
{
    /// <summary>
    /// Démonstration : joue toute la banque à la suite en journalisant le nom de chaque effet.
    /// Usage : ajouter le composant à un GameObject (ou appeler <see cref="Spawn"/>), lancer, écouter.
    /// </summary>
    public sealed class SfxPreview : MonoBehaviour
    {
        [Tooltip("Pause entre la fin d'un effet et le suivant (secondes).")]
        public float GapSeconds = 0.35f;

        [Tooltip("Durée maximale attendue par effet (les sons longs sont tronqués dans l'attente, pas dans la lecture).")]
        public float MaxWaitSeconds = 2.8f;

        [Tooltip("Lancer automatiquement au démarrage.")]
        public bool PlayOnStart = true;

        [Tooltip("Rejouer en boucle quand la banque est terminée.")]
        public bool Loop;

        /// <summary>Crée un GameObject de démonstration qui démarre tout de suite.</summary>
        public static SfxPreview Spawn()
        {
            var go = new GameObject("SfxPreview");
            return go.AddComponent<SfxPreview>();
        }

        private void Start()
        {
            if (PlayOnStart) StartCoroutine(PlayAll());
        }

        /// <summary>Joue tous les effets dans l'ordre de l'enum.</summary>
        public IEnumerator PlayAll()
        {
            if (AudioDirector.Muted)
            {
                Debug.LogWarning("[SfxPreview] AudioDirector.Muted est actif (batchmode ou -shonen-autotest) : aucun son ne sera joué. " +
                                 "Passer AudioDirector.Muted = false pour écouter.");
            }

            AudioDirector director = AudioDirector.Instance;
            if (director != null && !AudioDirector.Muted)
            {
                AudioDirector.Warmup();
                while (!director.IsReady) yield return null;
            }

            do
            {
                var ids = (SfxId[])System.Enum.GetValues(typeof(SfxId));
                for (int i = 0; i < ids.Length; i++)
                {
                    SfxId id = ids[i];
                    float length = director != null ? director.GetLength(id) : 0f;
                    Debug.Log($"[SfxPreview] {i + 1}/{ids.Length} {id} ({length:F2} s, priorité {AudioDirector.PriorityOf(id)})");
                    if (director != null) director.Play(id, 1f, 0f);
                    yield return new WaitForSecondsRealtime(Mathf.Min(length, MaxWaitSeconds) + GapSeconds);
                }
                Debug.Log("[SfxPreview] terminé");
            }
            while (Loop);
        }
    }
}
