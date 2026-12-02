namespace LinkGame
{
    /// <summary>Monnaies et matériaux du joueur. Toute modification passe ici (sauvegarde + événement UI).</summary>
    public static class Inventory
    {
        public static int Gold => Game.Player.gold;
        public static int Gems => Game.Player.gems;
        public static int Material(MaterialType t) => Game.Player.GetMaterial(t);

        public static bool TrySpend(int gold, int gems)
        {
            var p = Game.Player;
            if (p.gold < gold || p.gems < gems) return false;
            p.gold -= gold;
            p.gems -= gems;
            Changed();
            return true;
        }

        public static bool TrySpendMaterial(MaterialType t, int amount)
        {
            if (Material(t) < amount) return false;
            Game.Player.AddMaterial(t, -amount);
            Changed();
            return true;
        }

        public static void Grant(Reward r)
        {
            if (r == null || r.IsEmpty) return;
            var p = Game.Player;
            p.gold += r.gold;
            p.gems += r.gems;
            foreach (var m in r.materials) p.AddMaterial(m.type, m.amount);
            Changed();
        }

        static readonly System.Random dropRng = new System.Random();

        /// <summary>Butin rare : ajoute 1 ticket d'invocation à <paramref name="reward"/> avec la probabilité <paramref name="chance"/>.</summary>
        public static void RollTicketDrop(Reward reward, float chance)
        {
            if (reward != null && dropRng.NextDouble() < chance) reward.AddMaterial(MaterialType.SummonTicket, 1);
        }

        static void Changed()
        {
            Game.Save.MarkDirty();
            GameEvents.RaiseWallet();
        }
    }
}
