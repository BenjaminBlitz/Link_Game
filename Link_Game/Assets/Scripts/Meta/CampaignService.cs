using System.Collections.Generic;

namespace LinkGame
{
    /// <summary>Campagne : déblocage séquentiel des niveaux, préparation des combats, récompenses.</summary>
    public static class CampaignService
    {
        public static bool IsCleared(StageData s) => Game.Player.clearedStages.Contains(s.Id);

        /// <summary>Un niveau est jouable si c'est le premier, ou si le précédent (dans l'ordre global) est terminé.</summary>
        public static bool IsUnlocked(StageData s)
        {
            var all = Game.Data.StagesInOrder;
            int index = -1;
            for (int i = 0; i < all.Count; i++) if (all[i] == s) { index = i; break; }
            return index <= 0 || IsCleared(all[index - 1]);
        }

        public static string StageLayout(StageData s, int teamSize, int enemyCount, int giantSize = 1)
        {
            if (s.map != null && LinkPuzzleGenerator.ValidateLayout(s.map.layout, teamSize, enemyCount, out _, giantSize)) return s.map.layout;
            return MapGenerator.Generate(new System.Random(), teamSize, enemyCount, giantSize);
        }

        public static BattleRequest BuildRequest(StageData stage)
        {
            var request = new BattleRequest
            {
                Mode = BattleMode.Campaign,
                Title = stage.displayName,
                Team = HeroService.BuildBattleTeam(),
                ReturnTab = HubTab.Campaign,
            };
            foreach (var wave in stage.waves)
            {
                var specs = new List<EnemySpec>();
                foreach (var spawn in wave.enemies)
                {
                    if (spawn.enemy == null) continue;
                    var spec = EnemySpec.From(spawn.enemy, spawn.level);
                    if (spawn.giant) spec.MakeGiant();
                    specs.Add(spec);
                }
                if (specs.Count > 0) request.Waves.Add(specs);
            }
            request.MapLayout = StageLayout(stage, request.Team.Count, request.MaxEnemiesPerWave(), request.LargestEnemySize());
            if (!IsCleared(stage))
            {
                // L'histoire n'est racontée qu'avant la première victoire (pas à chaque farm).
                request.DialogueBefore = stage.dialogueBefore;
                request.DialogueAfter = stage.dialogueAfter;
            }
            request.OnFinished = victory => Complete(stage, victory);
            request.Replay = () => BuildRequest(stage);
            return request;
        }

        static Reward Complete(StageData stage, bool victory)
        {
            if (!victory) return null;
            var gained = stage.reward.Clone();
            if (!IsCleared(stage))
            {
                gained.Add(stage.firstClearReward);
                Game.Player.clearedStages.Add(stage.Id);
                GameEvents.RaiseProgress();
            }
            Inventory.RollTicketDrop(gained, Progression.TicketDropCampaign);
            Inventory.Grant(gained);
            Game.Save.MarkDirty();
            return gained;
        }
    }
}
