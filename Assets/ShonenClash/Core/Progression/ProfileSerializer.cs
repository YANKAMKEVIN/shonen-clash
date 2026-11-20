using System;
using System.Collections.Generic;

namespace ShonenClash.Core.Progression
{
    /// <summary>
    /// Écriture et lecture du profil en JSON, à la main (pas de réflexion, pas de System.Text.Json : IL2CPP + stripping).
    /// La lecture tolère les champs inconnus et manquants (valeurs par défaut) et ne rejette que le JSON mal formé.
    /// </summary>
    public static class ProfileSerializer
    {
        /// <summary>Version du format écrite dans le champ « version ».</summary>
        public const int CurrentVersion = 1;

        // ---------- Écriture ----------

        public static string Serialize(PlayerProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            var w = new MiniJsonWriter();
            w.BeginObject();
            w.Name("version"); w.Value(CurrentVersion);
            w.Name("level"); w.Value(profile.Level);
            w.Name("totalXp"); w.Value(profile.TotalXp);

            w.Name("unlockedSkills");
            w.BeginArray();
            foreach (string id in profile.UnlockedSkills) w.Value(id);
            w.EndArray();

            w.Name("grantedSkills");
            w.BeginArray();
            var granted = new List<string>(profile.GrantedSkills);
            granted.Sort(StringComparer.Ordinal);
            foreach (string id in granted) w.Value(id);
            w.EndArray();

            w.Name("equipped");
            w.BeginArray();
            for (int slot = 0; slot < PlayerProfile.SlotCount; slot++) w.Value(profile.GetEquippedTechnique(slot));
            w.EndArray();

            StoryProgress story = profile.Story;
            w.Name("story");
            w.BeginObject();
            w.Name("chapter"); w.Value(story.CurrentChapter);
            w.Name("nextNode"); w.Value(story.NextNodeIndex);
            w.Name("completed"); w.Value(story.Completed);
            w.Name("bestRanks");
            w.BeginObject();
            var battleIds = new List<string>(story.BestRanks.Keys);
            battleIds.Sort(StringComparer.Ordinal);
            foreach (string battleId in battleIds)
            {
                w.Name(battleId);
                w.Value(GradeName(story.BestRanks[battleId]));
            }
            w.EndObject();
            w.EndObject();

            w.Name("stats");
            w.BeginObject();
            w.Name("battlesPlayed"); w.Value(profile.Stats.BattlesPlayed);
            w.Name("battlesWon"); w.Value(profile.Stats.BattlesWon);
            w.Name("bestCombo"); w.Value(profile.Stats.BestCombo);
            w.EndObject();

            w.Name("options");
            w.BeginObject();
            w.Name("vibration"); w.Value(profile.Options.VibrationEnabled);
            w.Name("buttonScale"); w.Value(profile.Options.ButtonScale);
            w.Name("buttonsOnLeft"); w.Value(profile.Options.ButtonsOnLeft);
            w.Name("sfxVolume"); w.Value(profile.Options.SfxVolume);
            w.Name("musicVolume"); w.Value(profile.Options.MusicVolume);
            w.Name("storyDifficulty"); w.Value(DifficultyName(profile.Options.StoryDifficulty));
            w.EndObject();

            ModeRecords modes = profile.Modes;
            w.Name("modes");
            w.BeginObject();
            w.Name("arcadeBest");
            w.BeginObject();
            var characterIds = new List<string>(modes.ArcadeBestScores.Keys);
            characterIds.Sort(StringComparer.Ordinal);
            foreach (string id in characterIds)
            {
                w.Name(id);
                w.Value(modes.ArcadeBestScores[id]);
            }
            w.EndObject();
            w.Name("arcadeClears"); w.Value(modes.ArcadeClears);
            w.Name("survivalWins"); w.Value(modes.SurvivalBestWins);
            w.Name("survivalDamage"); w.Value(modes.SurvivalBestDamage);
            w.Name("survivalCharacter"); w.Value(modes.SurvivalBestCharacter);
            w.EndObject();

            w.EndObject();
            return w.ToString();
        }

        // ---------- Lecture ----------

        /// <summary>
        /// Lit un profil. Renvoie faux si le texte n'est pas un objet JSON valide ; sinon le profil est normalisé
        /// (champs manquants = défauts d'un nouveau joueur, valeurs hors bornes corrigées).
        /// </summary>
        public static bool TryDeserialize(string json, out PlayerProfile profile)
        {
            profile = null;
            if (!MiniJsonReader.TryParse(json, out object parsed)) return false;
            var root = parsed as Dictionary<string, object>;
            if (root == null) return false;

            int version = ReadInt(root, "version", CurrentVersion);
            if (version < 1) version = 1;
            Migrate(root, version);

            PlayerProfile result = PlayerProfile.CreateNew();
            result.Level = ReadInt(root, "level", 1);
            result.TotalXp = ReadInt(root, "totalXp", 0);

            if (root.TryGetValue("unlockedSkills", out object skillsNode) && skillsNode is List<object> skills)
            {
                var ids = new List<string>();
                foreach (object item in skills)
                    if (item is string id) ids.Add(id);
                result.SetUnlockedSkillsRaw(ids);
            }

            if (root.TryGetValue("grantedSkills", out object grantedNode) && grantedNode is List<object> grantedList)
            {
                var ids = new List<string>();
                foreach (object item in grantedList)
                    if (item is string id) ids.Add(id);
                result.SetGrantedSkillsRaw(ids);
            }

            if (root.TryGetValue("equipped", out object equippedNode) && equippedNode is List<object> equipped)
            {
                for (int slot = 0; slot < PlayerProfile.SlotCount; slot++)
                    result.SetEquippedRaw(slot, slot < equipped.Count ? equipped[slot] as string : null);
            }

            if (root.TryGetValue("story", out object storyNode) && storyNode is Dictionary<string, object> story)
            {
                if (story.TryGetValue("chapter", out object chapter) && chapter is string chapterId) result.Story.CurrentChapter = chapterId;
                result.Story.NextNodeIndex = ReadInt(story, "nextNode", 0);
                result.Story.Completed = ReadBool(story, "completed", false);
                if (story.TryGetValue("bestRanks", out object ranksNode) && ranksNode is Dictionary<string, object> ranks)
                {
                    foreach (KeyValuePair<string, object> pair in ranks)
                        if (TryReadGrade(pair.Value, out ComboGrade grade)) result.Story.SetBestRank(pair.Key, grade);
                }
            }

            if (root.TryGetValue("stats", out object statsNode) && statsNode is Dictionary<string, object> stats)
            {
                result.Stats.BattlesPlayed = ReadInt(stats, "battlesPlayed", 0);
                result.Stats.BattlesWon = ReadInt(stats, "battlesWon", 0);
                result.Stats.BestCombo = ReadInt(stats, "bestCombo", 0);
            }

            if (root.TryGetValue("options", out object optionsNode) && optionsNode is Dictionary<string, object> options)
            {
                result.Options.VibrationEnabled = ReadBool(options, "vibration", true);
                result.Options.ButtonScale = ReadFloat(options, "buttonScale", PlayerOptions.DefaultButtonScale);
                result.Options.ButtonsOnLeft = ReadBool(options, "buttonsOnLeft", false);
                result.Options.SfxVolume = ReadFloat(options, "sfxVolume", PlayerOptions.DefaultSfxVolume);
                result.Options.MusicVolume = ReadFloat(options, "musicVolume", PlayerOptions.DefaultMusicVolume);
                result.Options.StoryDifficulty = ReadDifficulty(options, "storyDifficulty", StoryDifficulty.Normal);
            }

            if (root.TryGetValue("modes", out object modesNode) && modesNode is Dictionary<string, object> modes)
            {
                if (modes.TryGetValue("arcadeBest", out object bestNode) && bestNode is Dictionary<string, object> best)
                {
                    foreach (KeyValuePair<string, object> pair in best)
                        if (pair.Value is double d) result.Modes.SetArcadeBestRaw(pair.Key, d >= int.MaxValue ? int.MaxValue : (int)d);
                }
                result.Modes.ArcadeClears = ReadInt(modes, "arcadeClears", 0);
                result.Modes.SurvivalBestWins = ReadInt(modes, "survivalWins", 0);
                result.Modes.SurvivalBestDamage = ReadInt(modes, "survivalDamage", 0);
                result.Modes.SurvivalBestCharacter = modes.TryGetValue("survivalCharacter", out object who) ? who as string : null;
            }

            result.Normalize();
            profile = result;
            return true;
        }

        /// <summary>Lit un profil, ou renvoie null si le texte est invalide.</summary>
        public static PlayerProfile Deserialize(string json) => TryDeserialize(json, out PlayerProfile profile) ? profile : null;

        /// <summary>
        /// Chaîne de migrations : amène l'arbre lu à la version courante. v1 est la version courante, donc rien à faire ;
        /// une future v2 ajoutera ici son étape (par exemple renommer des champs avant la lecture).
        /// Une version plus récente que la nôtre est lue au mieux : les champs connus sont repris, les autres ignorés.
        /// </summary>
        static void Migrate(Dictionary<string, object> root, int fromVersion)
        {
            int version = fromVersion;
            while (version < CurrentVersion)
            {
                switch (version)
                {
                    // case 1: root["..."] = ...; version = 2; break;   (exemple pour la suite)
                    default: version = CurrentVersion; break;
                }
            }
        }

        // ---------- Aides de lecture tolérantes ----------

        static int ReadInt(Dictionary<string, object> node, string key, int fallback)
        {
            if (!node.TryGetValue(key, out object value) || !(value is double d)) return fallback;
            if (d >= int.MaxValue) return int.MaxValue;
            if (d <= int.MinValue) return int.MinValue;
            return (int)d;
        }

        static float ReadFloat(Dictionary<string, object> node, string key, float fallback)
        {
            if (!node.TryGetValue(key, out object value) || !(value is double d)) return fallback;
            return (float)d;
        }

        static bool ReadBool(Dictionary<string, object> node, string key, bool fallback)
        {
            return node.TryGetValue(key, out object value) && value is bool b ? b : fallback;
        }

        // Difficulté écrite en clair (pas d'Enum.ToString/Parse, comme les rangs).
        static string DifficultyName(StoryDifficulty d)
        {
            switch (d)
            {
                case StoryDifficulty.Easy: return "easy";
                case StoryDifficulty.Hard: return "hard";
                default: return "normal";
            }
        }

        static StoryDifficulty ReadDifficulty(Dictionary<string, object> node, string key, StoryDifficulty fallback)
        {
            if (!node.TryGetValue(key, out object value) || !(value is string name)) return fallback;
            switch (name)
            {
                case "easy": return StoryDifficulty.Easy;
                case "normal": return StoryDifficulty.Normal;
                case "hard": return StoryDifficulty.Hard;
                default: return fallback;
            }
        }

        // Rangs écrits à la main (pas d'Enum.ToString/Parse : pas de dépendance aux métadonnées de types).
        static string GradeName(ComboGrade grade)
        {
            switch (grade)
            {
                case ComboGrade.C: return "C";
                case ComboGrade.B: return "B";
                case ComboGrade.A: return "A";
                case ComboGrade.S: return "S";
                default: return "D";
            }
        }

        static bool TryReadGrade(object value, out ComboGrade grade)
        {
            grade = ComboGrade.D;
            if (value is string name)
            {
                switch (name)
                {
                    case "D": grade = ComboGrade.D; return true;
                    case "C": grade = ComboGrade.C; return true;
                    case "B": grade = ComboGrade.B; return true;
                    case "A": grade = ComboGrade.A; return true;
                    case "S": grade = ComboGrade.S; return true;
                    default: return false;
                }
            }
            if (value is double d && d >= 0 && d <= (int)ComboGrade.S) { grade = (ComboGrade)(int)d; return true; }
            return false;
        }
    }
}
