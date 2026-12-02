using System;
using System.Collections.Generic;

namespace LinkGame
{
    /// <summary>Héros possédé par le joueur (référencé par l'id stable du HeroData).</summary>
    [Serializable]
    public class OwnedHero
    {
        public string heroId;
        public int level = 1;
        /// <summary>XP accumulée vers le niveau suivant (gagnée en combat).</summary>
        public int xp;
        public int stars = 1;
        /// <summary>Éveil au-delà de 6★ : « 6★ +1 » à « 6★ +5 » (0 tant que le héros n'est pas 6★).</summary>
        public int awakenPlus;
        /// <summary>Étoiles de transcendance (violettes), au plus égales à <see cref="stars"/>.</summary>
        public int transcend;
        /// <summary>Exemplaires en réserve (doublons invoqués), consommés par l'éveil.</summary>
        public int copies;
        /// <summary>Ancien système (fragments) : converti en copies au chargement, gardé pour lire les vieilles sauvegardes.</summary>
        public int fragments;
    }

    /// <summary>Équipe enregistrée (preset). Classe enveloppe : JsonUtility ne sait pas sérialiser une liste de listes.</summary>
    [Serializable]
    public class TeamPreset
    {
        public List<string> heroes = new List<string>();
    }

    /// <summary>Compteur de garantie d'une invocation (tirages depuis la dernière garantie).</summary>
    [Serializable]
    public class BannerPity
    {
        public string bannerId;
        public int count;
    }

    [Serializable]
    public class DungeonProgress
    {
        public string dungeonId;
        public int highestTierCleared;
    }

    /// <summary>
    /// Toutes les données de progression du joueur, sérialisées en JSON (JsonUtility : rapide et sans allocation inutile).
    /// Ajoute les nouveaux champs avec une valeur par défaut : les anciennes sauvegardes restent compatibles.
    /// </summary>
    [Serializable]
    public class PlayerData
    {
        public int version = 1;
        public string playerName = "Invocateur";
        public int gold;
        public int gems;
        public List<MaterialAmount> materials = new List<MaterialAmount>();
        public List<OwnedHero> heroes = new List<OwnedHero>();
        /// <summary>Ids des héros de l'équipe (max <see cref="Progression.TeamSize"/>).</summary>
        public List<string> team = new List<string>();
        /// <summary>Équipes enregistrées (<see cref="HeroService.PresetCount"/>) ; <see cref="team"/> = celle d'index <see cref="activePreset"/>.</summary>
        public List<TeamPreset> teamPresets = new List<TeamPreset>();
        public int activePreset;
        public List<string> clearedStages = new List<string>();
        public List<DungeonProgress> dungeons = new List<DungeonProgress>();
        public int arenaRating = 1000;
        public int arenaWins;
        public int arenaLosses;
        /// <summary>Ancienne garantie unique : reprise comme compteur de l'invocation classique.</summary>
        public int summonsSinceLegendary;
        public int totalSummons;
        /// <summary>Compteurs de garantie, un par invocation.</summary>
        public List<BannerPity> pity = new List<BannerPity>();
        /// <summary>Mode auto du combat (gardé d'un combat à l'autre pour farmer).</summary>
        public bool autoBattle;

        public OwnedHero GetHero(string id)
        {
            for (int i = 0; i < heroes.Count; i++) if (heroes[i].heroId == id) return heroes[i];
            return null;
        }

        public int GetMaterial(MaterialType type)
        {
            for (int i = 0; i < materials.Count; i++) if (materials[i].type == type) return materials[i].amount;
            return 0;
        }

        public void AddMaterial(MaterialType type, int delta)
        {
            for (int i = 0; i < materials.Count; i++)
            {
                if (materials[i].type != type) continue;
                materials[i] = new MaterialAmount(type, Math.Max(0, materials[i].amount + delta));
                return;
            }
            if (delta > 0) materials.Add(new MaterialAmount(type, delta));
        }

        /// <summary>
        /// Garantit <paramref name="count"/> presets valides (héros possédés, sans doublon, 5 max)
        /// et recopie l'équipe active dans son preset.
        /// </summary>
        public void NormalizePresets(int count)
        {
            while (teamPresets.Count < count) teamPresets.Add(new TeamPreset());
            if (teamPresets.Count > count) teamPresets.RemoveRange(count, teamPresets.Count - count);
            activePreset = Math.Max(0, Math.Min(activePreset, count - 1));
            foreach (var preset in teamPresets)
            {
                var seen = new HashSet<string>();
                preset.heroes.RemoveAll(id => GetHero(id) == null || !seen.Add(id));
                if (preset.heroes.Count > Progression.TeamSize) preset.heroes.RemoveRange(Progression.TeamSize, preset.heroes.Count - Progression.TeamSize);
            }
            teamPresets[activePreset].heroes = new List<string>(team);
        }

        public BannerPity GetPity(string bannerId)
        {
            foreach (var p in pity) if (p.bannerId == bannerId) return p;
            var created = new BannerPity { bannerId = bannerId };
            pity.Add(created);
            return created;
        }

        public DungeonProgress GetDungeon(string id)
        {
            foreach (var d in dungeons) if (d.dungeonId == id) return d;
            var created = new DungeonProgress { dungeonId = id };
            dungeons.Add(created);
            return created;
        }
    }
}
