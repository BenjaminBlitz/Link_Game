using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Donjon de farm : les combats sont générés (carte aléatoire, ennemis tirés dans un pool)
    /// et donnent des matériaux d'amélioration. Chaque palier augmente la difficulté et le butin.
    /// </summary>
    [CreateAssetMenu(menuName = "Link Game/Donjon", fileName = "Dungeon_New")]
    public class DungeonData : ScriptableObject
    {
        public string id;
        public string displayName = "Donjon";
        [TextArea(2, 4)] public string description;
        [Tooltip("Couleur d'ambiance du donjon.")]
        public LinkColor theme = LinkColor.Red;

        [Header("Butin")]
        public MaterialType rewardMaterial = MaterialType.XpPotion;
        [Min(0)] public int materialPerTier = 3;
        [Min(0)] public int goldPerTier = 150;

        [Header("Difficulté")]
        [Min(1)] public int tiers = 5;
        [Min(1)] public int baseEnemyLevel = 2;
        [Min(0)] public int enemyLevelPerTier = 4;
        [Range(1, 5)] public int waves = 4;
        [Range(1, 6)] public int enemiesPerWave = 3;

        [Header("Ennemis")]
        public List<EnemyData> enemyPool = new List<EnemyData>();
        [Tooltip("Boss de la dernière vague (optionnel).")]
        public EnemyData boss;
        [Tooltip("Le boss est géant : 2×2 cases, beaucoup plus de PV, frappe plus fort.")]
        public bool giantBoss = true;

        public string Id => string.IsNullOrEmpty(id) ? name : id;

        public int EnemyLevel(int tier) => baseEnemyLevel + enemyLevelPerTier * (tier - 1);

        public Reward RewardFor(int tier)
        {
            var r = new Reward { gold = goldPerTier * tier };
            r.AddMaterial(rewardMaterial, materialPerTier * tier);
            return r;
        }
    }
}
