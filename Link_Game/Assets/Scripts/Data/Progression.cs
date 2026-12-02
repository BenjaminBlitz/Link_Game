using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Formules de progression des héros (niveaux, étoiles, coûts). Tout l'équilibrage méta est ici.
    /// </summary>
    public static class Progression
    {
        public const int MaxStars = 6;
        /// <summary>Héros par équipe (= longueur de chaîne max et nombre de couleurs de lien).</summary>
        public const int TeamSize = 5;

        /// <summary>Étoiles de départ selon la rareté : Commun 1★ … Légendaire 4★.</summary>
        public static int BaseStars(Rarity r) => (int)r + 1;

        /// <summary>Niveau max selon les étoiles : 1★ = 20, +10 par étoile.</summary>
        public static int MaxLevel(int stars) => 10 + 10 * Mathf.Clamp(stars, 1, MaxStars);

        /// <param name="transcend">Étoiles de transcendance (violettes) : bonus multiplicatif en plus de l'éveil.</param>
        public static float StatMultiplier(int level, int stars, float growth, Rarity rarity, int transcend = 0)
        {
            float levelMult = 1f + growth * Mathf.Max(0, level - 1);
            float starMult = 1f + 0.15f * Mathf.Max(0, stars - BaseStars(rarity));
            float transcendMult = 1f + TranscendBonus * Mathf.Max(0, transcend);
            return levelMult * starMult * transcendMult;
        }

        /// <summary>XP de combat nécessaire pour passer du niveau <paramref name="level"/> au suivant.</summary>
        public static int XpToNext(int level) => 60 + 30 * level;

        /// <summary>XP donnée à CHAQUE héros de l'équipe par niveau d'ennemi VAINCU (fuir sans rien tuer = 0 XP).</summary>
        public const int XpPerEnemyLevel = 4;

        public static int LevelUpGold(int level) => 50 + level * 40;
        public static int LevelUpPotions(int level) => 1 + level / 5;

        // ------------------------------------------------------------------ éveil (étoiles)
        // Aucun niveau minimum : l'éveil dépend des EXEMPLAIRES du héros (doublons invoqués).
        // Chaque copie manquante peut être remplacée par des Pierres d'éveil (farmables en donjon),
        // pour que les joueurs qui n'invoquent pas puissent aussi progresser.

        /// <summary>
        /// Copies nécessaires pour passer de <paramref name="stars"/> à stars+1 = nombre d'étoiles actuel
        /// (1★→2★ : 1 copie, 2★→3★ : 2, … 5★→6★ : 5).
        /// </summary>
        public static int AscendCopies(int stars) => Mathf.Max(1, stars);

        /// <summary>Paliers d'éveil après 6★ (6★ +1 … +5), chacun au même coût que le passage 5★ → 6★.</summary>
        public const int MaxAwakenPlus = 5;

        /// <summary>
        /// Niveau d'éveil total utilisé pour les stats : étoiles + paliers « + » (6★ +3 compte comme 9).
        /// Chaque palier « + » donne donc le même bonus qu'une étoile.
        /// </summary>
        public static int AwakenLevel(int stars, int plus) => stars + (stars >= MaxStars ? Mathf.Clamp(plus, 0, MaxAwakenPlus) : 0);

        /// <summary>Pierres d'éveil qui remplacent UNE copie manquante.</summary>
        public static int StonesPerCopy(Rarity r)
        {
            switch (r)
            {
                case Rarity.Common: return 10;
                case Rarity.Rare: return 20;
                case Rarity.Epic: return 40;
                default: return 80;
            }
        }

        /// <summary>Cristaux de l'élément du héros, coût secondaire (mettre 0 pour le supprimer).</summary>
        public static int AscendCrystals(int stars) => stars * 5;

        public static MaterialType CrystalFor(LinkColor c)
        {
            switch (c)
            {
                case LinkColor.Red: return MaterialType.FireCrystal;
                case LinkColor.Blue: return MaterialType.WaterCrystal;
                case LinkColor.Green: return MaterialType.WindCrystal;
                case LinkColor.Yellow: return MaterialType.LightCrystal;
                default: return MaterialType.ShadowCrystal;
            }
        }

        // ------------------------------------------------------------------ transcendance (étoiles violettes)
        // 2e éveil : on peut avoir au plus autant d'étoiles violettes que d'étoiles d'éveil
        // (5★ → jusqu'à 5 violettes ; il faut passer 6★ pour débloquer la 6e).
        // Coût : Essence astrale (donjon « Sanctuaire astral », le plus dur) + or.

        /// <summary>Bonus de stats par étoile de transcendance (+10 % ATK et PV, multiplicatif avec l'éveil).</summary>
        public const float TranscendBonus = 0.10f;

        public static int MaxTranscend(int stars) => Mathf.Clamp(stars, 0, MaxStars);

        /// <summary>Essences pour passer de <paramref name="transcend"/> à transcend+1 : 10, 20, 30…</summary>
        public static int TranscendEssence(int transcend) => 10 * (transcend + 1);

        public static int TranscendGold(int transcend) => 2000 * (transcend + 1);

        // ------------------------------------------------------------------ tickets d'invocation
        // Surtout gagnés via missions / évènements ; petite chance de butin en combat pour le farm.

        /// <summary>Chance qu'une victoire en campagne donne 1 ticket d'invocation.</summary>
        public const float TicketDropCampaign = 0.02f;
        /// <summary>Chance qu'une victoire en donjon donne 1 ticket d'invocation.</summary>
        public const float TicketDropDungeon = 0.03f;

        /// <summary>Indicateur de puissance affiché dans les menus.</summary>
        public static int Power(int attack, int hp) => attack * 5 + hp / 2;
    }
}
