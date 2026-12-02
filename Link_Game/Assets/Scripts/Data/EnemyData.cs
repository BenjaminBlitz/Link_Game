using UnityEngine;

namespace LinkGame
{
    /// <summary>Définition d'un monstre (asset). Ses stats sont multipliées selon le niveau de l'apparition.</summary>
    [CreateAssetMenu(menuName = "Link Game/Ennemi", fileName = "Enemy_New")]
    public class EnemyData : ScriptableObject
    {
        public string id;
        public string displayName = "Monstre";
        [Tooltip("Feu > Vent > Eau > Feu. Lumière et Ombre se battent mutuellement.")]
        public LinkColor element = LinkColor.Green;
        [Min(1)] public int baseHp = 120;
        [Min(0)] public int baseAttack = 30;
        [Tooltip("Attaque tous les N rounds.")]
        [Min(1)] public int attackEvery = 2;
        public bool isBoss;
        [Tooltip("Attaque TOUTE l'équipe (dégâts réduits, voir LinkRules.AoeAttackRatio) au lieu d'un seul héros au hasard.")]
        public bool attackAllHeroes;
        public Sprite sprite;

        public string Id => string.IsNullOrEmpty(id) ? name : id;

        /// <summary>+12 % de PV et d'attaque par niveau au-delà du premier.</summary>
        public static float LevelMultiplier(int level) => 1f + 0.12f * Mathf.Max(0, level - 1);
    }
}
