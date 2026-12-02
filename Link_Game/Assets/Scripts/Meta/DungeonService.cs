using System.Collections.Generic;

namespace LinkGame
{
    /// <summary>Donjons de farm : combats générés (carte aléatoire + ennemis du pool), paliers débloqués un par un.</summary>
    public static class DungeonService
    {
        static readonly System.Random rng = new System.Random();

        public static int HighestCleared(DungeonData d) => Game.Player.GetDungeon(d.Id).highestTierCleared;
        public static int MaxPlayableTier(DungeonData d) => System.Math.Min(d.tiers, HighestCleared(d) + 1);

        public static BattleRequest BuildRequest(DungeonData dungeon, int tier)
        {
            int level = dungeon.EnemyLevel(tier);
            var request = new BattleRequest
            {
                Mode = BattleMode.Dungeon,
                Title = $"{dungeon.displayName} — Palier {tier}",
                Team = HeroService.BuildBattleTeam(),
                ReturnTab = HubTab.Dungeons,
            };
            for (int w = 0; w < dungeon.waves; w++)
            {
                var specs = new List<EnemySpec>();
                bool bossWave = w == dungeon.waves - 1 && dungeon.boss != null;
                if (bossWave)
                {
                    // Dernière vague : le boss (géant 2×2 par défaut) + un sbire de moins pour lui laisser la place.
                    var boss = EnemySpec.From(dungeon.boss, level + 2);
                    if (dungeon.giantBoss) boss.MakeGiant();
                    specs.Add(boss);
                }
                int minions = bossWave ? dungeon.enemiesPerWave - 1 : dungeon.enemiesPerWave;
                for (int i = 0; i < minions && dungeon.enemyPool.Count > 0; i++)
                {
                    var data = dungeon.enemyPool[rng.Next(dungeon.enemyPool.Count)];
                    if (data != null) specs.Add(EnemySpec.From(data, level));
                }
                request.Waves.Add(specs);
            }
            request.MapLayout = MapGenerator.Generate(rng, request.Team.Count, request.MaxEnemiesPerWave(), request.LargestEnemySize());
            request.OnFinished = victory => Complete(dungeon, tier, victory);
            request.Replay = () => BuildRequest(dungeon, tier);
            return request;
        }

        static Reward Complete(DungeonData dungeon, int tier, bool victory)
        {
            if (!victory) return null;
            var progress = Game.Player.GetDungeon(dungeon.Id);
            if (tier > progress.highestTierCleared)
            {
                progress.highestTierCleared = tier;
                GameEvents.RaiseProgress();
            }
            var reward = dungeon.RewardFor(tier);
            Inventory.RollTicketDrop(reward, Progression.TicketDropDungeon);
            Inventory.Grant(reward);
            Game.Save.MarkDirty();
            return reward;
        }
    }
}
