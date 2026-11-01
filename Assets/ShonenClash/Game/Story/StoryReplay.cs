using System;
using System.Collections.Generic;
using ShonenClash.Core;
using ShonenClash.Core.Progression;
using ShonenClash.Core.Story;

namespace ShonenClash.Game.Story
{
    /// <summary>
    /// « Rejouer un chapitre » — règle la plus simple possible : on rejoue <b>uniquement les combats</b> d'un chapitre
    /// déjà terminé, dans l'ordre (boss compris, avec ses indices et sa phase 2), sans dialogues, tutoriels ni
    /// récompenses. Le profil n'est <b>jamais modifié</b> : ni XP, ni niveau, ni statistiques, ni meilleur rang, ni
    /// sauvegarde ; l'avancement de l'histoire reste où il est. Le héros joue avec son équipement et ses compétences
    /// actuels (il est donc plus fort qu'à la première fois). L'état du rejeu vit en mémoire (perdu si on quitte l'appli).
    /// </summary>
    public sealed class StoryReplay
    {
        public Chapter Chapter { get; }
        public IReadOnlyList<BattleNode> Battles => _battles;
        public int Index { get; private set; }
        public BattleNode Current => Index >= 0 && Index < _battles.Count ? _battles[Index] : null;
        public bool Finished => Index >= _battles.Count;

        readonly List<BattleNode> _battles = new List<BattleNode>();

        StoryReplay(Chapter chapter)
        {
            Chapter = chapter;
            foreach (StoryNode n in chapter.Nodes)
                if (n is BattleNode b) _battles.Add(b);
        }

        /// <summary>Rejeu d'un chapitre, ou null s'il est inconnu ou sans combat.</summary>
        public static StoryReplay For(string chapterId)
        {
            Chapter c = StoryCatalog.GetChapter(chapterId);
            if (c == null) return null;
            var r = new StoryReplay(c);
            return r._battles.Count > 0 ? r : null;
        }

        public void Advance() => Index++;

        /// <summary>Configuration du combat courant (mêmes règles que dans l'histoire, voir <see cref="StorySession.PrepareBattle"/>).</summary>
        public StoryBattleSetup Prepare(PlayerProfile profile)
        {
            BattleNode battle = Current;
            if (battle == null) return null;
            return new StoryBattleSetup
            {
                ChapterId = Chapter.Id,
                NodeId = battle.Id,
                Battle = battle,
                IsBoss = battle.IsBoss,
                OpponentId = battle.OpponentId,
                OpponentName = battle.OpponentName,
                AiLevel = battle.AiLevel,
                ArenaId = string.IsNullOrEmpty(battle.ArenaId) ? Chapter.ArenaId : battle.ArenaId,
                RoundsToWin = Math.Max(1, battle.Rules.Rounds),
                RoundSeconds = battle.Rules.TimerSeconds,
                OpponentHpFactor = battle.Rules.OpponentHpFactor,
                OpponentDamageFactor = battle.Rules.OpponentDamageFactor,
                HeroHpCap = battle.Rules.HeroHpCap,
                HeroTechniqueIds = StoryLoadout.For(profile, battle),
                HeroModifiers = profile != null ? profile.ComputeModifiers() : StatModifiers.Identity,
            };
        }
    }
}
