namespace ShonenClash.Core.Story
{
    /// <summary>
    /// Identifiants des locuteurs du mode histoire. Les champions gardent l'id de leur personnage de roster ;
    /// <c>noyau</c>, <c>narrateur</c> et <c>soldat</c> n'existent que dans les dialogues.
    /// </summary>
    public static class StorySpeakers
    {
        public const string Kevin = "kevin";
        public const string Noyau = "noyau";
        public const string GardienNoyau = "gardien_noyau";
        public const string Goku = "goku";
        public const string Vegeta = "vegeta";
        public const string Naruto = "naruto";
        public const string Gaara = "gaara";
        public const string Ichigo = "ichigo";
        public const string Byakuya = "byakuya";
        public const string Luffy = "luffy";
        public const string Zoro = "zoro";
        public const string OmbreNoyau = "ombre_noyau";
        public const string Narrator = "narrateur";
        public const string Soldier = "soldat";

        public static readonly string[] All =
        {
            Kevin, Noyau, GardienNoyau, Goku, Vegeta, Naruto, Gaara, Ichigo, Byakuya, Luffy, Zoro, OmbreNoyau,
            Narrator, Soldier,
        };
    }
}
