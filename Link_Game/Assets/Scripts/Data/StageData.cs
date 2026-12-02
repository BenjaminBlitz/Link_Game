using System;
using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    [Serializable]
    public class EnemySpawn
    {
        public EnemyData enemy;
        [Min(1)] public int level = 1;
        [Tooltip("Boss géant : occupe 2×2 cases, beaucoup plus de PV et frappe plus fort.")]
        public bool giant;
    }

    [Serializable]
    public class WaveData
    {
        public List<EnemySpawn> enemies = new List<EnemySpawn>();
    }

    /// <summary>Un niveau de campagne : carte + vagues d'ennemis + récompenses.</summary>
    [CreateAssetMenu(menuName = "Link Game/Niveau de campagne", fileName = "Stage_New")]
    public class StageData : ScriptableObject
    {
        public string id;
        public string displayName = "Niveau";
        [Tooltip("Carte fixe du niveau. Vide = carte aléatoire à chaque combat.")]
        public MapData map;
        public List<WaveData> waves = new List<WaveData>();

        [Header("Histoire (joués tant que le niveau n'est pas terminé)")]
        [Tooltip("Dialogue avant l'entrée des héros.")]
        public DialogueData dialogueBefore;
        [Tooltip("Dialogue après la victoire, avant les récompenses.")]
        public DialogueData dialogueAfter;

        [Header("Récompenses")]
        public Reward reward = new Reward();
        [Tooltip("Bonus donné uniquement à la première victoire.")]
        public Reward firstClearReward = new Reward();

        public string Id => string.IsNullOrEmpty(id) ? name : id;
    }

    /// <summary>Chapitre de campagne : une suite de niveaux débloqués dans l'ordre.</summary>
    [Serializable]
    public class ChapterData
    {
        public string displayName = "Chapitre";
        public List<StageData> stages = new List<StageData>();
    }
}
