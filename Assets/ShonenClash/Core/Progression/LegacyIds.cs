using System.Collections.Generic;

namespace ShonenClash.Core.Progression
{
    /// <summary>
    /// Anciens identifiants (personnages, techniques, chapitres, compétences, arènes) de la version qui reprenait des
    /// licences existantes, et leur équivalent dans l'univers original des quatre Éclats. Sert à la migration v2 → v3 des
    /// sauvegardes (<see cref="ProfileSerializer"/>) et aux préférences du menu. Ne jamais retirer une entrée : une vieille
    /// sauvegarde peut toujours être relue.
    /// </summary>
    public static class LegacyIds
    {
        static readonly Dictionary<string, string> _map = new Dictionary<string, string>
        {
            // Épreuves d'après-histoire et titres gagnés (les titres sont enregistrés par leur texte).
            ["ep_arc1_prince"] = "ep_arc1_abbesse",
            ["ep_arc2_buches"] = "ep_arc2_silhouettes",
            ["ep_arc2_sable"] = "ep_arc2_papier",
            ["ep_arc3_shunpo"] = "ep_arc3_battement",
            ["ep_arc3_bankai"] = "ep_arc3_accord",
            ["ep_arc4_haki"] = "ep_arc4_maree",
            ["ep_arc4_trois"] = "ep_arc4_harpon",
            ["Rival du Prince"] = "Rival de l'Abbesse",
            ["Pas éclair"] = "Pas du sonneur",
            ["Roi de la fissure"] = "Capitaine des courants",
            ["arc1_dragonball"] = "arc1_ambre",
            ["arc1_dragonball_c1"] = "arc1_ambre_c1",
            ["arc2_naruto"] = "arc2_lanternes",
            ["arc2_naruto_c1"] = "arc2_lanternes_c1",
            ["arc3_bleach"] = "arc3_cloches",
            ["arc4_onepiece"] = "arc4_marees",
            ["byakuya"] = "liora",
            ["byakuya_t1"] = "liora_t1",
            ["byakuya_t2"] = "liora_t2",
            ["byakuya_ulti"] = "liora_ulti",
            ["foret_ninja"] = "val_lanternes",
            ["fruit_capacite"] = "maree_courant",
            ["gaara"] = "tessa",
            ["gaara_t1"] = "tessa_t1",
            ["gaara_t2"] = "tessa_t2",
            ["gaara_ulti"] = "tessa_ulti",
            ["goku"] = "sora",
            ["goku_t1"] = "sora_t1",
            ["goku_t2"] = "sora_t2",
            ["goku_ulti"] = "sora_ulti",
            ["haki_garde"] = "maree_garde",
            ["ichigo"] = "ren",
            ["ichigo_t1"] = "ren_t1",
            ["ichigo_t2"] = "ren_t2",
            ["ichigo_ulti"] = "ren_ulti",
            ["ki_aura"] = "souffle_aura",
            ["ki_teleport"] = "souffle_eclair",
            ["luffy"] = "brakka",
            ["luffy_t1"] = "brakka_t1",
            ["luffy_t2"] = "brakka_t2",
            ["luffy_ulti"] = "brakka_ulti",
            ["naruto"] = "mio",
            ["naruto_t1"] = "mio_t1",
            ["naruto_t2"] = "mio_t2",
            ["naruto_ulti"] = "mio_ulti",
            ["ninja_clones"] = "encre_doubles",
            ["ninja_substitution"] = "encre_substitution",
            ["pont_navire"] = "archipel_marees",
            ["soul_society"] = "cite_cloches",
            ["terres_ki"] = "cimes_ambre",
            ["vegeta"] = "odai",
            ["vegeta_t1"] = "odai_t1",
            ["vegeta_t2"] = "odai_t2",
            ["vegeta_ulti"] = "odai_ulti",
            ["zanpakuto_liberee"] = "resonance_liberee",
            ["zoro"] = "ilan",
            ["zoro_t1"] = "ilan_t1",
            ["zoro_t2"] = "ilan_t2",
            ["zoro_ulti"] = "ilan_ulti",
        };

        /// <summary>Table complète, ancien id → nouvel id.</summary>
        public static IReadOnlyDictionary<string, string> Map => _map;

        /// <summary>Nouvel identifiant d'un ancien, ou l'identifiant tel quel s'il n'a pas changé (null reste null).</summary>
        public static string Upgrade(string id) => id != null && _map.TryGetValue(id, out string next) ? next : id;

        /// <summary>
        /// Remplace, dans un arbre JSON lu par <c>MiniJsonReader</c>, toute valeur texte et toute clé d'objet égale à un ancien
        /// identifiant. En cas de collision de clés (ancienne et nouvelle déjà présentes), la valeur existante est gardée.
        /// </summary>
        public static object UpgradeTree(object node)
        {
            switch (node)
            {
                case string s:
                    return Upgrade(s);
                case List<object> list:
                    for (int i = 0; i < list.Count; i++) list[i] = UpgradeTree(list[i]);
                    return list;
                case Dictionary<string, object> obj:
                    var copy = new Dictionary<string, object>();
                    foreach (KeyValuePair<string, object> pair in obj)
                    {
                        string key = Upgrade(pair.Key);
                        object value = UpgradeTree(pair.Value);
                        if (!copy.ContainsKey(key) || key == pair.Key) copy[key] = value;
                    }
                    obj.Clear();
                    foreach (KeyValuePair<string, object> pair in copy) obj[pair.Key] = pair.Value;
                    return obj;
                default:
                    return node;
            }
        }
    }
}
