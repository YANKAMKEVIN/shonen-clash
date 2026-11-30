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
        public const int CurrentVersion = 3;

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

            // Épreuves d'après-histoire et titres (ajout sans changement de version : un ancien lecteur les ignore).
            w.Name("challenges");
            w.BeginArray();
            var challengeIds = new List<string>(profile.CompletedChallenges);
            challengeIds.Sort(StringComparer.Ordinal);
            foreach (string id in challengeIds) w.Value(id);
            w.EndArray();
            w.Name("titles");
            w.BeginArray();
            foreach (string t in profile.Titles) w.Value(t);
            w.EndArray();

            // Historique des 10 derniers combats (ajout sans changement de version).
            w.Name("recent");
            w.BeginArray();
            foreach (FightRecord r in profile.Recent.Items)
            {
                w.BeginObject();
                w.Name("mode"); w.Value(r.Mode ?? "");
                w.Name("me"); w.Value(r.Character ?? "");
                w.Name("vs"); w.Value(r.Opponent ?? "");
                w.Name("result"); w.Value(r.Outcome);
                w.Name("seconds"); w.Value(r.Seconds);
                w.Name("combo"); w.Value(r.MaxCombo);
                w.Name("date"); w.Value(r.DateUtc ?? "");
                w.EndObject();
            }
            w.EndArray();

            // v2 : versus par personnage { "sora": { "w":3, "l":1, "d":0, "vs": { "mio": [2, 1, 0] } } }
            VersusRecords versus = profile.Versus;
            w.Name("versus");
            w.BeginObject();
            foreach (string id in versus.Characters)
            {
                WinLoss total = versus.For(id);
                w.Name(id);
                w.BeginObject();
                w.Name("w"); w.Value(total.Wins);
                w.Name("l"); w.Value(total.Losses);
                w.Name("d"); w.Value(total.Draws);
                w.Name("vs");
                w.BeginObject();
                foreach (string opp in versus.OpponentsOf(id))
                {
                    WinLoss vs = versus.Against(id, opp);
                    w.Name(opp);
                    w.BeginArray();
                    w.Value(vs.Wins); w.Value(vs.Losses); w.Value(vs.Draws);
                    w.EndArray();
                }
                w.EndObject();
                w.EndObject();
            }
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

            result.SetChallengesRaw(ReadStrings(root, "challenges"), ReadStrings(root, "titles"));

            if (root.TryGetValue("recent", out object recentNode) && recentNode is List<object> recent)
            {
                var records = new List<FightRecord>();
                foreach (object o in recent)
                {
                    if (!(o is Dictionary<string, object> n)) continue;
                    int outcome = ReadInt(n, "result", 0);
                    records.Add(new FightRecord
                    {
                        Mode = ReadString(n, "mode"), Character = ReadString(n, "me"), Opponent = ReadString(n, "vs"),
                        Outcome = outcome > 0 ? 1 : outcome < 0 ? -1 : 0,
                        Seconds = Math.Max(0f, ReadFloat(n, "seconds", 0f)), MaxCombo = Math.Max(0, ReadInt(n, "combo", 0)),
                        DateUtc = ReadString(n, "date"),
                    });
                }
                result.Recent.SetRaw(records);
            }

            if (root.TryGetValue("versus", out object versusNode) && versusNode is Dictionary<string, object> versus)
            {
                foreach (KeyValuePair<string, object> pair in versus)
                {
                    if (!(pair.Value is Dictionary<string, object> node)) continue;
                    result.Versus.SetRaw(pair.Key, new WinLoss
                    {
                        Wins = ReadInt(node, "w", 0), Losses = ReadInt(node, "l", 0), Draws = ReadInt(node, "d", 0),
                    });
                    if (!node.TryGetValue("vs", out object vsNode) || !(vsNode is Dictionary<string, object> vs)) continue;
                    foreach (KeyValuePair<string, object> opp in vs)
                    {
                        if (!(opp.Value is List<object> arr) || arr.Count < 3) continue;
                        result.Versus.SetRaw(pair.Key, opp.Key, new WinLoss { Wins = ArrayInt(arr, 0), Losses = ArrayInt(arr, 1), Draws = ArrayInt(arr, 2) });
                    }
                }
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
                    case 1:
                        // v1 → v2 : statistiques de versus (vides : les combats d'avant n'étaient pas comptés par perso).
                        if (!root.ContainsKey("versus")) root["versus"] = new Dictionary<string, object>();
                        version = 2;
                        break;
                    case 2:
                        // v2 → v3 : univers original. Les anciens ids (personnages, techniques, chapitres, compétences)
                        // sont réécrits partout dans l'arbre, y compris dans les clés (versus, records d'arcade).
                        LegacyIds.UpgradeTree(root);
                        version = 3;
                        break;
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

        static string ReadString(Dictionary<string, object> node, string key) =>
            node.TryGetValue(key, out object value) && value is string s ? s : "";

        static List<string> ReadStrings(Dictionary<string, object> node, string key)
        {
            var list = new List<string>();
            if (node.TryGetValue(key, out object value) && value is List<object> arr)
                foreach (object o in arr) if (o is string s) list.Add(s);
            return list;
        }

        static int ArrayInt(List<object> arr, int i)
        {
            if (!(arr[i] is double d)) return 0;
            return d >= int.MaxValue ? int.MaxValue : d <= 0 ? 0 : (int)d;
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
