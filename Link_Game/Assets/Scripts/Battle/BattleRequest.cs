using System;
using System.Collections.Generic;

namespace LinkGame
{
    public enum BattleMode { Campaign, Dungeon, Arena }

    /// <summary>
    /// Description complète d'un combat, préparée par un service (campagne, donjon, arène) puis passée au BattleScreen.
    /// Le combat ne connaît rien de la méta : il reçoit des stats déjà calculées et rend juste victoire / défaite.
    /// </summary>
    public class BattleRequest
    {
        public BattleMode Mode;
        public string Title;
        /// <summary>Carte du combat (fixe pour tous les rounds et toutes les vagues).</summary>
        public string MapLayout;
        public List<BattleHeroSpec> Team = new List<BattleHeroSpec>();
        public List<List<EnemySpec>> Waves = new List<List<EnemySpec>>();

        public int MaxLinkedHeroes = Progression.TeamSize;
        /// <summary>Dialogue joué avant l'entrée des héros (optionnel).</summary>
        public DialogueData DialogueBefore;
        /// <summary>Dialogue joué après une victoire, avant les récompenses (optionnel).</summary>
        public DialogueData DialogueAfter;
        public float FullLinkChance = 0.4f;
        public float HeartChance = 0.35f;
        /// <summary>0 = aléatoire.</summary>
        public int Seed;

        /// <summary>Appelé à la fin : le service applique les récompenses et renvoie ce qui a été gagné (affiché au joueur).</summary>
        public Func<bool, Reward> OnFinished;
        /// <summary>Recrée le même combat (bouton « Rejouer », utile pour farmer). Null = pas de bouton.</summary>
        public Func<BattleRequest> Replay;
        /// <summary>Onglet du hub à rouvrir après le combat.</summary>
        public HubTab ReturnTab = HubTab.Campaign;

        /// <summary>Côté du plus gros ennemi du combat (2 s'il y a un boss géant).</summary>
        public int LargestEnemySize()
        {
            int max = 1;
            foreach (var w in Waves)
                foreach (var e in w)
                    if (e != null) max = Math.Max(max, e.Size);
            return max;
        }

        /// <summary>Plus grand nombre de CASES occupées par les ennemis d'une vague (un boss géant 2×2 compte pour 4).</summary>
        public int MaxEnemiesPerWave()
        {
            int max = 0;
            foreach (var w in Waves)
            {
                int cells = 0;
                foreach (var e in w) if (e != null) cells += e.Size * e.Size;
                max = Math.Max(max, cells);
            }
            return max;
        }
    }
}
