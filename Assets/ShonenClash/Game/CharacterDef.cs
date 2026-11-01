using ShonenClash.Core;
using UnityEngine;

namespace ShonenClash.Game
{
    /// <summary>Fiche d'un combattant : identité, couleur et réglages de simulation.</summary>
    [CreateAssetMenu(menuName = "Shonen Clash/Character", fileName = "Character")]
    public sealed class CharacterDef : ScriptableObject
    {
        public string DisplayName = "Combattant";
        public Color Color = Color.white;
        public FighterStats Stats = new FighterStats();

        public static CharacterDef Create(string displayName, Color color)
        {
            var def = CreateInstance<CharacterDef>();
            def.name = displayName;
            def.DisplayName = displayName;
            def.Color = color;
            def.Stats = new FighterStats();
            return def;
        }
    }
}
