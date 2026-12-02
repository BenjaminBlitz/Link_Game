using System;
using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>Taux par défaut des invocations (chaque <see cref="SummonBanner"/> peut avoir les siens). Prix et garantie : voir les bannières.</summary>
    [Serializable]
    public class GachaConfig
    {
        [Header("Taux (normalisés automatiquement)")]
        public float commonRate = 60f;
        public float rareRate = 28f;
        public float epicRate = 10f;
        public float legendaryRate = 2f;

        public float Rate(Rarity r)
        {
            switch (r)
            {
                case Rarity.Common: return commonRate;
                case Rarity.Rare: return rareRate;
                case Rarity.Epic: return epicRate;
                default: return legendaryRate;
            }
        }

        public float TotalRate => commonRate + rareRate + epicRate + legendaryRate;
    }

    [Serializable]
    public class StartingSetup
    {
        public int gold = 2000;
        public int gems = 1500;
        [Tooltip("Héros donnés à la création de la partie (les 4 premiers forment l'équipe).")]
        public List<HeroData> heroes = new List<HeroData>();
        public List<MaterialAmount> materials = new List<MaterialAmount>();
    }

    /// <summary>
    /// Base de données centrale du jeu (Assets/Resources/GameDatabase.asset), seul asset chargé au lancement :
    /// héros, attaques, ultimes, ennemis, cartes, niveaux, dialogues, donjons et invocations sont des assets
    /// rangés dans les dossiers de Resources et chargés via les listes ci-dessous.
    /// Pour ajouter un objet : créer l'asset (clic droit > Create > Link Game) puis l'ajouter à la bonne liste
    /// (le Créateur de héros le fait tout seul pour les héros). Base absente ou vide : contenu par défaut en mémoire.
    /// </summary>
    [CreateAssetMenu(menuName = "Link Game/Base de données", fileName = "GameDatabase")]
    public class GameDatabase : ScriptableObject
    {
        public const string ResourcePath = "GameDatabase";

        public List<HeroData> heroes = new List<HeroData>();
        public List<EnemyData> enemies = new List<EnemyData>();
        public List<MapData> maps = new List<MapData>();
        public List<ChapterData> campaign = new List<ChapterData>();
        public List<DungeonData> dungeons = new List<DungeonData>();
        public GachaConfig gacha = new GachaConfig();
        [Tooltip("Invocations proposées (dans l'ordre d'affichage). Les évènements n'apparaissent que pendant leurs dates.")]
        public List<SummonBanner> banners = new List<SummonBanner>();
        public StartingSetup start = new StartingSetup();

        [Header("Arène")]
        public Reward arenaWinReward = new Reward { gold = 300, gems = 20 };
        [Min(0)] public int arenaWinPoints = 20;
        [Min(0)] public int arenaLossPoints = 15;

        // Index construits au chargement (accès O(1) par id).
        readonly Dictionary<string, HeroData> heroById = new Dictionary<string, HeroData>();
        readonly Dictionary<string, StageData> stageById = new Dictionary<string, StageData>();
        readonly Dictionary<string, DungeonData> dungeonById = new Dictionary<string, DungeonData>();
        readonly List<StageData> stagesInOrder = new List<StageData>();

        public IReadOnlyList<StageData> StagesInOrder => stagesInOrder;

        public void BuildIndex()
        {
            heroById.Clear();
            stageById.Clear();
            dungeonById.Clear();
            stagesInOrder.Clear();
            foreach (var h in heroes)
            {
                if (h == null) continue;
                if (heroById.ContainsKey(h.Id)) Debug.LogWarning($"[GameDatabase] Id de héros en double : {h.Id}");
                heroById[h.Id] = h;
            }
            foreach (var c in campaign)
                foreach (var s in c.stages)
                {
                    if (s == null) continue;
                    stageById[s.Id] = s;
                    stagesInOrder.Add(s);
                }
            foreach (var d in dungeons)
                if (d != null) dungeonById[d.Id] = d;
        }

        public HeroData GetHero(string id) => id != null && heroById.TryGetValue(id, out var h) ? h : null;
        public StageData GetStage(string id) => id != null && stageById.TryGetValue(id, out var s) ? s : null;
        public DungeonData GetDungeon(string id) => id != null && dungeonById.TryGetValue(id, out var d) ? d : null;

        /// <summary>Invocations disponibles à cette date (évènements terminés ou pas encore commencés exclus).</summary>
        public List<SummonBanner> ActiveBanners(DateTime now)
        {
            var list = new List<SummonBanner>();
            foreach (var b in banners)
                if (b != null && b.IsActive(now)) list.Add(b);
            return list;
        }
    }
}
