using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Définition d'un héros (asset). Les stats réelles dépendent du niveau et des étoiles du joueur
    /// (voir <see cref="Progression"/>). Le comportement d'attaque est défini par la liste <see cref="attacks"/> :
    /// on peut combiner plusieurs patterns (ex. mêlée + rayon horizontal) sans écrire de code.
    /// </summary>
    [CreateAssetMenu(menuName = "Link Game/Héros", fileName = "Hero_New")]
    public class HeroData : ScriptableObject
    {
        [Tooltip("Identifiant unique et stable (utilisé dans la sauvegarde). Ne pas changer après publication.")]
        public string id;
        public string displayName = "Héros";
        public Rarity rarity = Rarity.Common;
        public LinkColor element = LinkColor.Red;
        public HeroClass heroClass = HeroClass.Warrior;
        public Gender gender = Gender.Male;

        [Header("Stats de base (niveau 1, étoiles de base)")]
        [Min(1)] public int baseAttack = 30;
        [Min(1)] public int baseHp = 250;
        [Tooltip("Dégâts élémentaires de base : ajoutés à chaque coup, indépendamment de l'ATK, " +
                 "et seuls à être augmentés (avantage) ou réduits (désavantage) selon l'élément de la cible.")]
        [Min(0)] public int baseElement = 18;
        [Tooltip("Chance de coup critique (%). Un critique inflige ×1,5.")]
        [Range(0, 100)] public int critChance = 10;
        [Tooltip("Chance (%) d'appliquer l'effet de son élément sur une cible touchée (une fois par attaque et par cible) :\n" +
                 "Feu : brûlure 2 tours • Vent : étourdi 1 tour • Eau : gel 1 tour\n" +
                 "Ombre : marque (+dégâts subis) • Lumière : marque (soigne ceux qui la frappent).")]
        [Range(0, 100)] public int effectChance = 20;
        [Tooltip("Gain de stats par niveau, en fraction des stats de base (ATK, PV, élément).")]
        [Range(0f, 0.3f)] public float growthPerLevel = 0.08f;

        [Header("Combat")]
        [Tooltip("Patterns d'attaque appliqués quand le héros a parcouru son chemin.")]
        public List<AttackPattern> attacks = new List<AttackPattern>();
        [Tooltip("Ultime déclenché quand la jauge est pleine (optionnel).")]
        public UltimateData ultimate;

        [Header("Visuels (optionnels)")]
        [Tooltip("Sprite affiché sur le plateau. Vide = sprite choisi automatiquement (classe + genre) dans Resources/SpriteLibrary.")]
        public Sprite boardSprite;
        [Tooltip("Portrait affiché dans les menus (sinon boardSprite).")]
        public Sprite portrait;

        [Header("Invocation")]
        [Tooltip("Peut sortir de l'invocation.")]
        public bool summonable = true;
        [TextArea(2, 5)] public string description;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        public Sprite Portrait => portrait != null ? portrait : boardSprite;

        public int AttackAt(int level, int stars, int transcend = 0) => Mathf.RoundToInt(baseAttack * Progression.StatMultiplier(level, stars, growthPerLevel, rarity, transcend));
        public int HpAt(int level, int stars, int transcend = 0) => Mathf.RoundToInt(baseHp * Progression.StatMultiplier(level, stars, growthPerLevel, rarity, transcend));
        public int ElementAt(int level, int stars, int transcend = 0) => Mathf.RoundToInt(baseElement * Progression.StatMultiplier(level, stars, growthPerLevel, rarity, transcend));
    }
}
