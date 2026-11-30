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
        public const string Sora = "sora";
        public const string Odai = "odai";
        public const string Mio = "mio";
        public const string Tessa = "tessa";
        public const string Ren = "ren";
        public const string Liora = "liora";
        public const string Brakka = "brakka";
        public const string Ilan = "ilan";
        public const string OmbreNoyau = "ombre_noyau";
        public const string Narrator = "narrateur";
        public const string Soldier = "soldat";

        public static readonly string[] All =
        {
            Kevin, Noyau, GardienNoyau, Sora, Odai, Mio, Tessa, Ren, Liora, Brakka, Ilan, OmbreNoyau,
            Narrator, Soldier,
        };
    }
}
