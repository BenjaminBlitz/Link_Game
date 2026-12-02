using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>Équipe adverse affichée en arène.</summary>
    public class ArenaOpponent
    {
        public string Name;
        public int Rating;
        public readonly List<OwnedHero> Team = new List<OwnedHero>();

        public int Power()
        {
            int sum = 0;
            foreach (var h in Team)
            {
                var d = Game.Data.GetHero(h.heroId);
                if (d != null) sum += Progression.Power(d.AttackAt(h.level, h.stars), d.HpAt(h.level, h.stars));
            }
            return sum;
        }
    }

    /// <summary>Source des adversaires d'arène. Aujourd'hui : des équipes générées localement.
    /// Demain : une implémentation qui interroge un serveur (même interface, rien d'autre à changer).</summary>
    public interface IArenaOpponentProvider
    {
        List<ArenaOpponent> GetOpponents(int playerRating, int count);
    }

    /// <summary>Adversaires générés hors-ligne, de niveau proche de la cote du joueur.</summary>
    public class LocalArenaOpponents : IArenaOpponentProvider
    {
        static readonly string[] Names = { "Zéphyr", "Kaïra", "Orion", "Lysa", "Bram", "Nox", "Elio", "Mira", "Tarek", "Sélène", "Vasco", "Ilya" };
        readonly System.Random rng = new System.Random();

        public List<ArenaOpponent> GetOpponents(int playerRating, int count)
        {
            var list = new List<ArenaOpponent>();
            var heroes = Game.Data.heroes;
            for (int i = 0; i < count; i++)
            {
                int rating = Mathf.Max(0, playerRating + rng.Next(-120, 121));
                var opp = new ArenaOpponent { Name = Names[rng.Next(Names.Length)], Rating = rating };
                int level = Mathf.Clamp((rating - 700) / 25, 1, 60);
                for (int k = 0; k < Progression.TeamSize && heroes.Count > 0; k++)
                {
                    var d = heroes[rng.Next(heroes.Count)];
                    if (d == null) continue;
                    int stars = Progression.BaseStars(d.rarity);
                    opp.Team.Add(new OwnedHero { heroId = d.Id, stars = stars, level = Mathf.Min(level, Progression.MaxLevel(stars)) });
                }
                list.Add(opp);
            }
            list.Sort((a, b) => b.Rating.CompareTo(a.Rating));
            return list;
        }
    }

    /// <summary>Arène : liste d'adversaires, combats, cote (points).</summary>
    public static class ArenaService
    {
        public static IArenaOpponentProvider Provider = new LocalArenaOpponents();
        static List<ArenaOpponent> current;
        static readonly System.Random rng = new System.Random();

        public static List<ArenaOpponent> Opponents => current ??= Provider.GetOpponents(Game.Player.arenaRating, 3);
        public static void Refresh() => current = Provider.GetOpponents(Game.Player.arenaRating, 3);

        public static BattleRequest BuildRequest(ArenaOpponent opponent)
        {
            var request = new BattleRequest
            {
                Mode = BattleMode.Arena,
                Title = "Arène — " + opponent.Name,
                Team = HeroService.BuildBattleTeam(),
                ReturnTab = HubTab.Arena,
                HeartChance = 0f,
            };
            var wave = new List<EnemySpec>();
            foreach (var h in opponent.Team)
            {
                var d = Game.Data.GetHero(h.heroId);
                if (d != null) wave.Add(EnemySpec.FromHero(d, h.level, h.stars));
            }
            request.Waves.Add(wave);
            request.MapLayout = MapGenerator.Generate(rng, request.Team.Count, wave.Count);
            request.OnFinished = victory => Complete(opponent, victory);
            return request;
        }

        static Reward Complete(ArenaOpponent opponent, bool victory)
        {
            var p = Game.Player;
            Reward reward = null;
            if (victory)
            {
                p.arenaWins++;
                p.arenaRating += Game.Data.arenaWinPoints;
                reward = Game.Data.arenaWinReward.Clone();
                Inventory.Grant(reward);
            }
            else
            {
                p.arenaLosses++;
                p.arenaRating = Mathf.Max(0, p.arenaRating - Game.Data.arenaLossPoints);
            }
            Refresh();
            Game.Save.MarkDirty();
            GameEvents.RaiseProgress();
            return reward;
        }
    }
}
