using System;
using System.Collections.Generic;

namespace LinkGame
{
    public struct SummonResult
    {
        public HeroData Hero;
        /// <summary>false = doublon : ajouté à la réserve de copies du héros (éveil).</summary>
        public bool IsNew;
        /// <summary>Sorti grâce à la garantie (compteur arrivé au bout).</summary>
        public bool FromPity;
    }

    /// <summary>Moyen de paiement choisi pour une invocation.</summary>
    public enum SummonPayment
    {
        /// <summary>Tickets d'invocation en priorité (si la bannière les accepte), gemmes pour le reste.</summary>
        Gems,
        /// <summary>Matériau de la bannière (ex. jetons d'évènement).</summary>
        Material,
    }

    /// <summary>Prix d'une invocation : tickets + gemmes, ou matériau.</summary>
    public struct SummonPrice
    {
        public int Tickets, Gems, Material;
        public MaterialType MaterialType;
        public bool Available, Affordable;

        public string Describe()
        {
            if (!Available) return "Indisponible";
            var parts = new List<string>();
            if (Tickets > 0) parts.Add($"{Tickets} ticket{(Tickets > 1 ? "s" : "")}");
            if (Gems > 0) parts.Add($"{GameText.Number(Gems)} gemmes");
            if (Material > 0) parts.Add($"{GameText.Number(Material)} {GameText.MaterialName(MaterialType)}");
            return parts.Count == 0 ? "Gratuit" : string.Join(" + ", parts);
        }
    }

    /// <summary>
    /// Invocation façon gacha, par bannière (<see cref="SummonBanner"/>) :
    ///  - prix : tickets d'invocation d'abord (invocation classique), les gemmes complètent
    ///    (8 tickets pour une x10 → 8 tickets + 200 gemmes) ; multi = 10 + 1 héros offert ;
    ///  - garantie : un Légendaire tous les N tirages, le compteur repart à 0 À CHAQUE FOIS qu'il arrive au bout,
    ///    même si un Légendaire est sorti avant (un compteur par bannière) ;
    ///  - au moins un Rare+ dans une multi ; héros mis en avant sur les évènements (sans rien bloquer).
    /// Les doublons deviennent des copies pour l'éveil.
    /// </summary>
    public static class GachaService
    {
        public const string ClassicId = "classic";
        static readonly Random rng = new Random();

        public static GachaConfig Config => Game.Data.gacha;
        public static int Tickets => Inventory.Material(MaterialType.SummonTicket);

        public static int PityCount(SummonBanner b) => Game.Player.GetPity(b.Id).count;
        public static int PullsUntilPity(SummonBanner b) => b.pity <= 0 ? -1 : b.pity - PityCount(b);

        /// <summary>Nombre de héros reçus : 1, ou multiCount + bonus.</summary>
        public static int HeroCount(SummonBanner b, bool multi) => multi ? b.MultiTotal : 1;

        public static SummonPrice Price(SummonBanner b, bool multi, SummonPayment payment)
        {
            var price = new SummonPrice { MaterialType = b.material };
            int paid = multi ? b.multiCount : 1; // héros payants (le bonus est offert)
            if (payment == SummonPayment.Material)
            {
                price.Available = b.acceptsMaterial;
                price.Material = multi ? b.materialMulti : b.materialSingle;
                price.Affordable = price.Available && Inventory.Material(b.material) >= price.Material;
                return price;
            }

            price.Available = b.gemSingle > 0 || b.acceptsTickets;
            price.Tickets = b.acceptsTickets ? Math.Min(Tickets, paid) : 0;
            if (price.Tickets == 0) price.Gems = multi ? b.gemMulti : b.gemSingle;
            else price.Gems = (paid - price.Tickets) * b.gemSingle; // les gemmes complètent les tickets manquants
            if (price.Gems > 0 && b.gemSingle <= 0) price.Available = false;
            price.Affordable = price.Available && Inventory.Gems >= price.Gems;
            return price;
        }

        /// <summary>Invoque sur la bannière. Retourne null si le joueur ne peut pas payer.</summary>
        public static List<SummonResult> Summon(SummonBanner b, bool multi, SummonPayment payment)
        {
            var price = Price(b, multi, payment);
            if (!price.Affordable) return null;
            if (price.Material > 0) Inventory.TrySpendMaterial(price.MaterialType, price.Material);
            if (price.Tickets > 0) Inventory.TrySpendMaterial(MaterialType.SummonTicket, price.Tickets);
            if (price.Gems > 0) Inventory.TrySpend(0, price.Gems);

            int count = HeroCount(b, multi);
            var results = new List<SummonResult>();
            bool gotRarePlus = false;
            for (int i = 0; i < count; i++)
            {
                var rarity = RollRarity(b, out bool fromPity);
                // Garantie Rare+ sur le dernier héros d'une multi si aucun Rare+ n'est sorti.
                if (multi && b.multiGuaranteesRare && i == count - 1 && !gotRarePlus && rarity == Rarity.Common)
                    rarity = Rarity.Rare;
                if (rarity >= Rarity.Rare) gotRarePlus = true;

                var hero = PickHero(b, rarity);
                if (hero == null) continue;
                bool isNew = HeroService.AddHero(hero);
                results.Add(new SummonResult { Hero = hero, IsNew = isNew, FromPity = fromPity });
            }
            Game.Player.totalSummons += count;
            Game.Save.MarkDirty();
            return results;
        }

        static Rarity RollRarity(SummonBanner b, out bool fromPity)
        {
            fromPity = false;
            if (b.pity > 0)
            {
                var counter = Game.Player.GetPity(b.Id);
                counter.count++;
                if (counter.count >= b.pity)
                {
                    // Le compteur repart de zéro à chaque fin de cycle, qu'un Légendaire soit sorti avant ou non.
                    counter.count = 0;
                    fromPity = true;
                    return Rarity.Legendary;
                }
            }
            double roll = rng.NextDouble() * b.TotalRate(Config);
            for (int r = (int)Rarity.Legendary; r >= 0; r--)
            {
                // On teste de la plus rare à la plus commune.
                float rate = b.Rate((Rarity)r, Config);
                if (roll < rate) return (Rarity)r;
                roll -= rate;
            }
            return Rarity.Common;
        }

        static readonly List<HeroData> pool = new List<HeroData>();
        static readonly List<HeroData> featured = new List<HeroData>();

        /// <summary>
        /// Héros aléatoire de cette rareté dans la bannière (héros mis en avant favorisés).
        /// Si la bannière n'en a pas à cette rareté, on descend, puis on remonte.
        /// </summary>
        static HeroData PickHero(SummonBanner b, Rarity rarity)
        {
            for (int step = 0; step <= 2 * (int)Rarity.Legendary; step++)
            {
                // Ordre : rareté tirée, en dessous jusqu'à Commun, puis au-dessus.
                int r = step <= (int)rarity ? (int)rarity - step : step;
                if (r > (int)Rarity.Legendary) break;
                FillPool(b, (Rarity)r);
                if (pool.Count == 0) continue;

                featured.Clear();
                foreach (var h in b.rateUp)
                    if (h != null && pool.Contains(h)) featured.Add(h);
                if (featured.Count > 0 && rng.NextDouble() < b.rateUpShare) return featured[rng.Next(featured.Count)];
                return pool[rng.Next(pool.Count)];
            }
            return null;
        }

        static void FillPool(SummonBanner b, Rarity rarity)
        {
            pool.Clear();
            foreach (var h in Game.Data.heroes)
                if (b.Contains(h) && h.rarity == rarity) pool.Add(h);
        }

        /// <summary>Héros obtenables sur la bannière (pour l'aperçu), du plus rare au plus commun.</summary>
        public static List<HeroData> Pool(SummonBanner b)
        {
            var list = new List<HeroData>();
            foreach (var h in Game.Data.heroes) if (b.Contains(h)) list.Add(h);
            list.Sort((x, y) =>
            {
                int c = y.rarity.CompareTo(x.rarity);
                return c != 0 ? c : string.CompareOrdinal(x.displayName, y.displayName);
            });
            return list;
        }
    }
}
