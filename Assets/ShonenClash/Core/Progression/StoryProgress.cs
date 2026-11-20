using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Progression
{
    /// <summary>Avancement dans le mode histoire : chapitre courant, prochain nœud, combats réussis et meilleur rang par combat.</summary>
    public sealed class StoryProgress
    {
        readonly Dictionary<string, ComboGrade> _bestRanks = new Dictionary<string, ComboGrade>(StringComparer.Ordinal);

        /// <summary>Chapitre en cours (identifiant de <see cref="ChapterIds"/>).</summary>
        public string CurrentChapter { get; internal set; } = ChapterIds.Prologue;

        /// <summary>Index, dans le chapitre courant, du prochain nœud à jouer.</summary>
        public int NextNodeIndex { get; internal set; }

        /// <summary>Vrai une fois le chapitre final terminé.</summary>
        public bool Completed { get; set; }

        /// <summary>Meilleur rang obtenu par combat réussi. Un combat absent n'a jamais été gagné.</summary>
        public IReadOnlyDictionary<string, ComboGrade> BestRanks => _bestRanks;

        public int ClearedBattleCount => _bestRanks.Count;

        public bool IsCleared(string battleId) => battleId != null && _bestRanks.ContainsKey(battleId);

        /// <summary>Meilleur rang d'un combat, ou null s'il n'a jamais été gagné.</summary>
        public ComboGrade? GetBestRank(string battleId)
        {
            if (battleId != null && _bestRanks.TryGetValue(battleId, out ComboGrade grade)) return grade;
            return null;
        }

        /// <summary>Enregistre une victoire. Renvoie vrai si c'est un nouveau meilleur rang (ou la première victoire).</summary>
        public bool RecordVictory(string battleId, ComboGrade grade)
        {
            if (string.IsNullOrEmpty(battleId)) return false;
            if (_bestRanks.TryGetValue(battleId, out ComboGrade best) && best >= grade) return false;
            _bestRanks[battleId] = grade;
            return true;
        }

        public void SetNextNodeIndex(int index) => NextNodeIndex = Math.Max(0, index);

        /// <summary>Passe au nœud suivant et renvoie son index.</summary>
        public int AdvanceNode() => ++NextNodeIndex;

        /// <summary>Remplace les rangs (désérialisation) en ignorant les identifiants vides.</summary>
        internal void SetBestRank(string battleId, ComboGrade grade)
        {
            if (string.IsNullOrEmpty(battleId)) return;
            _bestRanks[battleId] = grade;
        }
    }

    /// <summary>Statistiques cumulées du joueur.</summary>
    public sealed class PlayerStats
    {
        public int BattlesPlayed { get; internal set; }
        public int BattlesWon { get; internal set; }
        /// <summary>Plus long combo jamais réalisé (nombre de touches).</summary>
        public int BestCombo { get; internal set; }
    }

    /// <summary>Options du joueur. Les valeurs sont bornées à l'écriture.</summary>
    public sealed class PlayerOptions
    {
        public const float MinButtonScale = 0.8f;
        public const float MaxButtonScale = 1.3f;
        public const float DefaultButtonScale = 1f;
        public const float DefaultSfxVolume = 0.8f;
        public const float DefaultMusicVolume = 0.5f;

        float _buttonScale = DefaultButtonScale;
        float _sfxVolume = DefaultSfxVolume;
        float _musicVolume = DefaultMusicVolume;

        public bool VibrationEnabled { get; set; } = true;

        /// <summary>Disposition pour gaucher : boutons de combat à gauche, stick à droite (faux par défaut).</summary>
        public bool ButtonsOnLeft { get; set; }

        /// <summary>Difficulté du mode histoire (PV et dégâts des adversaires), Normal par défaut.</summary>
        public StoryDifficulty StoryDifficulty { get; set; } = StoryDifficulty.Normal;

        /// <summary>Taille des boutons tactiles, de 0,8 à 1,3.</summary>
        public float ButtonScale
        {
            get => _buttonScale;
            set => _buttonScale = Clamp(value, MinButtonScale, MaxButtonScale, DefaultButtonScale);
        }

        /// <summary>Volume des effets sonores, de 0 à 1.</summary>
        public float SfxVolume
        {
            get => _sfxVolume;
            set => _sfxVolume = Clamp(value, 0f, 1f, DefaultSfxVolume);
        }

        /// <summary>Volume de la musique (0 = coupée).</summary>
        public float MusicVolume
        {
            get => _musicVolume;
            set => _musicVolume = Clamp(value, 0f, 1f, DefaultMusicVolume);
        }

        static float Clamp(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return fallback;
            return value < min ? min : value > max ? max : value;
        }
    }
}
