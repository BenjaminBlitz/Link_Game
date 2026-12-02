using System;
using System.Collections.Generic;

namespace LinkGame
{
    /// <summary>Gestion des héros possédés : stats, montée de niveau, éveil (étoiles), équipe.</summary>
    public static class HeroService
    {
        public static IReadOnlyList<OwnedHero> Owned => Game.Player.heroes;
        public static IReadOnlyList<string> Team => Game.Player.team;

        public static HeroData DataOf(OwnedHero h) => Game.Data.GetHero(h.heroId);
        /// <summary>Étoiles + paliers après 6★ (pour les stats).</summary>
        public static int AwakenLevel(OwnedHero h) => Progression.AwakenLevel(h.stars, h.awakenPlus);
        public static int Attack(OwnedHero h) => DataOf(h).AttackAt(h.level, AwakenLevel(h), h.transcend);
        public static int Hp(OwnedHero h) => DataOf(h).HpAt(h.level, AwakenLevel(h), h.transcend);
        /// <summary>Dégâts élémentaires (ajoutés à chaque coup, modifiés par l'avantage d'élément).</summary>
        public static int ElementDamage(OwnedHero h) => DataOf(h).ElementAt(h.level, AwakenLevel(h), h.transcend);
        /// <summary>Libellé d'éveil : « 4★ » ou « 6★ +2 ».</summary>
        public static string StarsLabel(OwnedHero h) => h.awakenPlus > 0 ? $"{h.stars}* +{h.awakenPlus}" : $"{h.stars}*";
        public static bool AwakenMaxed(OwnedHero h) => h.stars >= Progression.MaxStars && h.awakenPlus >= Progression.MaxAwakenPlus;
        public static int Power(OwnedHero h) => Progression.Power(Attack(h), Hp(h));
        public static int MaxLevel(OwnedHero h) => Progression.MaxLevel(h.stars);

        public static int TeamPower()
        {
            int sum = 0;
            foreach (var id in Team)
            {
                var h = Game.Player.GetHero(id);
                if (h != null) sum += Power(h);
            }
            return sum;
        }

        /// <summary>Ajoute un héros invoqué. Retourne true s'il est nouveau ; sinon il rejoint la réserve de copies (éveil).</summary>
        public static bool AddHero(HeroData data, int amount = 1)
        {
            var existing = Game.Player.GetHero(data.Id);
            if (existing != null)
            {
                existing.copies += amount;
            }
            else
            {
                Game.Player.heroes.Add(new OwnedHero { heroId = data.Id, stars = Progression.BaseStars(data.rarity) });
                if (Game.Player.team.Count < Progression.TeamSize)
                {
                    Game.Player.team.Add(data.Id);
                    SyncPreset();
                }
            }
            Game.Save.MarkDirty();
            GameEvents.RaiseHeroes();
            return existing == null;
        }

        // ------------------------------------------------------------------ niveau

        public static bool CanLevelUp(OwnedHero h, out string reason)
        {
            if (h.level >= MaxLevel(h)) { reason = "Niveau max : éveille le héros pour l'augmenter."; return false; }
            if (Inventory.Gold < Progression.LevelUpGold(h.level)) { reason = "Pas assez d'or."; return false; }
            if (Inventory.Material(MaterialType.XpPotion) < Progression.LevelUpPotions(h.level)) { reason = "Pas assez de potions d'XP (Donjons)."; return false; }
            reason = null;
            return true;
        }

        public static bool TryLevelUp(OwnedHero h, out string reason)
        {
            if (!CanLevelUp(h, out reason)) return false;
            Inventory.TrySpend(Progression.LevelUpGold(h.level), 0);
            Inventory.TrySpendMaterial(MaterialType.XpPotion, Progression.LevelUpPotions(h.level));
            h.level++;
            Game.Save.MarkDirty();
            GameEvents.RaiseHeroes();
            return true;
        }

        /// <summary>Ajoute de l'XP ; monte de niveau automatiquement (jusqu'au niveau max des étoiles). Retourne les niveaux gagnés.</summary>
        public static int GainXp(OwnedHero h, int amount)
        {
            int gained = 0;
            int max = MaxLevel(h);
            if (h.level >= max) { h.xp = 0; return 0; }
            h.xp += amount;
            while (h.level < max && h.xp >= Progression.XpToNext(h.level))
            {
                h.xp -= Progression.XpToNext(h.level);
                h.level++;
                gained++;
            }
            if (h.level >= max) h.xp = 0;
            return gained;
        }

        /// <summary>XP de fin de combat pour les héros engagés. Retourne un résumé (« Bran nv 5 → 6 »…) ou null.</summary>
        public static string GrantBattleXp(IEnumerable<string> heroIds, int amount)
        {
            if (amount <= 0) return null;
            var sb = new System.Text.StringBuilder();
            foreach (var id in heroIds)
            {
                var h = Game.Player.GetHero(id);
                if (h == null) continue;
                int before = h.level;
                if (GainXp(h, amount) > 0)
                    sb.Append($"\n<color=#78F08C>{DataOf(h).displayName} : niveau {before} → {h.level}</color>");
            }
            Game.Save.MarkDirty();
            GameEvents.RaiseHeroes();
            return sb.ToString();
        }

        // ------------------------------------------------------------------ éveil

        /// <summary>Coût du prochain éveil : copies prises dans la réserve, pierres pour les copies manquantes, cristaux.</summary>
        public struct AscendCost
        {
            public int CopiesNeeded, CopiesUsed, Stones, Crystals;
            public MaterialType Crystal;
        }

        public static AscendCost CostOfAscend(OwnedHero h)
        {
            var data = DataOf(h);
            // Après 6★ (paliers +1 à +5) : le coût ne monte plus, c'est celui du passage 5★ → 6★.
            int costStars = Math.Min(h.stars, Progression.MaxStars - 1);
            var c = new AscendCost
            {
                CopiesNeeded = Progression.AscendCopies(costStars),
                Crystal = Progression.CrystalFor(data.element),
                Crystals = Progression.AscendCrystals(costStars),
            };
            c.CopiesUsed = System.Math.Min(h.copies, c.CopiesNeeded);
            c.Stones = (c.CopiesNeeded - c.CopiesUsed) * Progression.StonesPerCopy(data.rarity);
            return c;
        }

        public static bool CanAscend(OwnedHero h, out string reason)
        {
            if (AwakenMaxed(h)) { reason = $"Éveil au maximum ({Progression.MaxStars}* +{Progression.MaxAwakenPlus})."; return false; }
            var c = CostOfAscend(h);
            if (Inventory.Material(MaterialType.AwakeningStone) < c.Stones)
            {
                reason = $"Il manque {c.CopiesNeeded - c.CopiesUsed} copie(s) : invoque ce héros ou farme des Pierres d'éveil ({c.Stones} nécessaires).";
                return false;
            }
            if (Inventory.Material(c.Crystal) < c.Crystals) { reason = $"Pas assez de {GameText.MaterialName(c.Crystal)} ({c.Crystals} nécessaires)."; return false; }
            reason = null;
            return true;
        }

        public static bool TryAscend(OwnedHero h, out string reason)
        {
            if (!CanAscend(h, out reason)) return false;
            var c = CostOfAscend(h);
            Inventory.TrySpendMaterial(MaterialType.AwakeningStone, c.Stones);
            Inventory.TrySpendMaterial(c.Crystal, c.Crystals);
            h.copies -= c.CopiesUsed;
            if (h.stars < Progression.MaxStars) h.stars++;
            else h.awakenPlus++; // 6* +1 … +5
            Game.Save.MarkDirty();
            GameEvents.RaiseHeroes();
            return true;
        }

        // ------------------------------------------------------------------ transcendance

        public struct TranscendCost { public int Essence, Gold; }

        public static int MaxTranscend(OwnedHero h) => Progression.MaxTranscend(h.stars);

        public static TranscendCost CostOfTranscend(OwnedHero h) => new TranscendCost
        {
            Essence = Progression.TranscendEssence(h.transcend),
            Gold = Progression.TranscendGold(h.transcend),
        };

        public static bool CanTranscend(OwnedHero h, out string reason)
        {
            if (h.transcend >= Progression.MaxTranscend(Progression.MaxStars)) { reason = "Transcendance au maximum."; return false; }
            if (h.transcend >= MaxTranscend(h)) { reason = $"Éveille d'abord le héros à {h.stars + 1} étoiles (transcendance max = étoiles d'éveil)."; return false; }
            var c = CostOfTranscend(h);
            if (Inventory.Material(MaterialType.TranscendEssence) < c.Essence)
            {
                reason = $"Pas assez d'{GameText.MaterialName(MaterialType.TranscendEssence)} ({c.Essence} nécessaires, donjon Sanctuaire astral).";
                return false;
            }
            if (Inventory.Gold < c.Gold) { reason = $"Pas assez d'or ({GameText.Number(c.Gold)} nécessaires)."; return false; }
            reason = null;
            return true;
        }

        public static bool TryTranscend(OwnedHero h, out string reason)
        {
            if (!CanTranscend(h, out reason)) return false;
            var c = CostOfTranscend(h);
            Inventory.TrySpendMaterial(MaterialType.TranscendEssence, c.Essence);
            Inventory.TrySpend(c.Gold, 0);
            h.transcend++;
            Game.Save.MarkDirty();
            GameEvents.RaiseHeroes();
            return true;
        }

        // ------------------------------------------------------------------ équipe et presets

        /// <summary>Nombre d'équipes enregistrables.</summary>
        public const int PresetCount = 5;

        public static bool IsInTeam(string id) => Game.Player.team.Contains(id);
        public static bool TeamFull => Game.Player.team.Count >= Progression.TeamSize;

        public static bool AddToTeam(string id, out string reason)
        {
            var team = Game.Player.team;
            if (team.Contains(id)) { reason = "Déjà dans l'équipe."; return false; }
            if (team.Count >= Progression.TeamSize) { reason = $"Équipe pleine ({Progression.TeamSize} héros max)."; return false; }
            team.Add(id);
            return TeamChanged(out reason);
        }

        public static bool RemoveFromTeam(string id, out string reason)
        {
            var team = Game.Player.team;
            if (!team.Contains(id)) { reason = "Ce héros n'est pas dans l'équipe."; return false; }
            if (team.Count <= 1) { reason = "L'équipe doit garder au moins un héros."; return false; }
            team.Remove(id);
            return TeamChanged(out reason);
        }

        /// <summary>Remplace <paramref name="oldId"/> par <paramref name="newId"/> à la même place dans l'équipe.</summary>
        public static bool ReplaceInTeam(string oldId, string newId, out string reason)
        {
            var team = Game.Player.team;
            int index = team.IndexOf(oldId);
            if (index < 0 || team.Contains(newId)) { reason = "Remplacement impossible."; return false; }
            team[index] = newId;
            return TeamChanged(out reason);
        }

        /// <summary>Ajoute ou retire un héros de l'équipe. Retourne false si l'équipe est pleine ou deviendrait vide.</summary>
        public static bool ToggleTeam(string id, out string reason) =>
            IsInTeam(id) ? RemoveFromTeam(id, out reason) : AddToTeam(id, out reason);

        public static int ActivePreset => Game.Player.activePreset;
        public static IReadOnlyList<string> PresetHeroes(int index) => Game.Player.teamPresets[index].heroes;

        /// <summary>
        /// Charge l'équipe enregistrée <paramref name="index"/> (l'équipe actuelle reste sauvegardée dans son preset).
        /// Un preset vide démarre comme une copie de l'équipe actuelle.
        /// </summary>
        public static void SelectPreset(int index)
        {
            var p = Game.Player;
            if (index < 0 || index >= PresetCount || index == p.activePreset) return;
            SyncPreset();
            var preset = p.teamPresets[index];
            if (preset.heroes.Count == 0) preset.heroes.AddRange(p.team);
            p.activePreset = index;
            p.team.Clear();
            p.team.AddRange(preset.heroes);
            TeamChanged(out _);
        }

        /// <summary>Recopie l'équipe actuelle dans son preset.</summary>
        static void SyncPreset()
        {
            var p = Game.Player;
            if (p.teamPresets.Count != PresetCount) p.NormalizePresets(PresetCount);
            var heroes = p.teamPresets[p.activePreset].heroes;
            heroes.Clear();
            heroes.AddRange(p.team);
        }

        static bool TeamChanged(out string reason)
        {
            reason = null;
            SyncPreset();
            Game.Save.MarkDirty();
            GameEvents.RaiseTeam();
            return true;
        }

        /// <summary>Stats de combat de l'équipe actuelle.</summary>
        public static List<BattleHeroSpec> BuildBattleTeam()
        {
            var list = new List<BattleHeroSpec>();
            foreach (var id in Team)
            {
                var h = Game.Player.GetHero(id);
                var data = h != null ? DataOf(h) : null;
                if (data != null) list.Add(BattleHeroSpec.From(data, h.level, AwakenLevel(h), h.transcend));
            }
            return list;
        }
    }
}
