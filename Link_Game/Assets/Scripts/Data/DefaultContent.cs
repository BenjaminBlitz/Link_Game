using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Contenu de départ (héros, ennemis, attaques, cartes, campagne, donjons), construit en mémoire.
    /// Sert de source à la migration « Link Game > Migrer le contenu en assets » (un asset par objet dans les
    /// dossiers de Resources + GameDatabase), et de secours si la GameDatabase est absente ou vide.
    /// Une fois migré, le jeu utilise les ASSETS : modifier ce fichier ne change plus le jeu (sauf nouvelle migration).
    /// </summary>
    public static class DefaultContent
    {
        public static GameDatabase CreateDatabase()
        {
            var db = ScriptableObject.CreateInstance<GameDatabase>();
            db.name = "GameDatabase";

            // ---------------------------------------------------------------- patterns d'attaque
            // Guerriers : frappent AUTOUR d'eux à chaque déplacement. Mages : rayon magique sur la ligne / colonne
            // à chaque déplacement. Multiplicateurs « par coup », donc faibles (les coups se répètent).
            var cleave = Proximity("Atk_Cleave", "Tourbillon", "À chaque déplacement, frappe les ennemis juste autour du héros (diagonales comprises).", AttackPattern.Metric.Chebyshev, 1f, 0.4f, aura: true, everyStep: true);
            var royalCleave = Proximity("Atk_RoyalCleave", "Tourbillon royal", "À chaque déplacement, frappe fort tout autour du héros.", AttackPattern.Metric.Chebyshev, 1f, 0.55f, aura: true, everyStep: true);
            var holy = Proximity("Atk_Holy", "Coup sacré", "Frappe les ennemis traversés par le chemin.", AttackPattern.Metric.Manhattan, 0f, 1f);
            var heal = Heal("Atk_Heal", "Prière", "Soigne chaque allié.", 1.5f);
            var bigHeal = Heal("Atk_BigHeal", "Grâce divine", "Soin puissant pour chaque allié.", 2.2f);
            var arrows = Trail("Atk_Arrows", "Volée de flèches", "Portée de 2 cases gardée pendant la marche : une flèche par case où l'ennemi est à portée.", 2f, 0.45f);
            var hawk = Trail("Atk_Hawk", "Œil de faucon", "Portée de 2,5 cases pendant la marche, une flèche par case.", 2.5f, 0.42f);
            var rayRow = Beam("Atk_RayRow", "Rayon horizontal", "À chaque déplacement, un rayon magique sur toute la ligne du héros.", true, false, 0.3f);
            var rayCol = Beam("Atk_RayCol", "Rayon vertical", "À chaque déplacement, un rayon magique sur toute la colonne du héros.", false, true, 0.3f);
            var rayCross = Beam("Atk_RayCross", "Croix arcanique", "À chaque déplacement, des rayons sur toute la ligne ET toute la colonne du héros.", true, true, 0.25f);
            var rayInferno = Beam("Atk_RayInferno", "Croix infernale", "À chaque déplacement, de puissants rayons sur la ligne ET la colonne du héros.", true, true, 0.33f);

            // ---------------------------------------------------------------- héros
            var bran = Hero(db, "bran", "Bran", Rarity.Common, LinkColor.Red, HeroClass.Warrior, 32, 300, cleave);
            var ondine = Hero(db, "ondine", "Ondine", Rarity.Common, LinkColor.Blue, HeroClass.Mage, 24, 210, rayRow);
            var sylve = Hero(db, "sylve", "Sylve", Rarity.Common, LinkColor.Green, HeroClass.Archer, 30, 230, arrows);
            var lumen = Hero(db, "lumen", "Lumen", Rarity.Common, LinkColor.Yellow, HeroClass.Healer, 16, 260, holy, heal);
            var garrick = Hero(db, "garrick", "Garrick", Rarity.Common, LinkColor.Green, HeroClass.Warrior, 30, 320, cleave);
            Hero(db, "kael", "Kael", Rarity.Rare, LinkColor.Purple, HeroClass.Warrior, 34, 330, cleave);
            var mira = Hero(db, "mira", "Mira", Rarity.Rare, LinkColor.Red, HeroClass.Mage, 28, 230, rayCol);
            Hero(db, "fenn", "Fenn", Rarity.Rare, LinkColor.Blue, HeroClass.Archer, 33, 250, arrows);
            Hero(db, "iris", "Iris", Rarity.Rare, LinkColor.Green, HeroClass.Healer, 18, 290, holy, heal);
            Hero(db, "thora", "Thora", Rarity.Epic, LinkColor.Yellow, HeroClass.Warrior, 40, 380, royalCleave);
            Hero(db, "nyx", "Nyx", Rarity.Epic, LinkColor.Purple, HeroClass.Mage, 30, 260, rayCross);
            var aelys = Hero(db, "aelys", "Aëlys", Rarity.Epic, LinkColor.Red, HeroClass.Archer, 38, 270, hawk);
            Hero(db, "valkar", "Valkar", Rarity.Legendary, LinkColor.Blue, HeroClass.Warrior, 46, 430, royalCleave);
            Hero(db, "seraphine", "Séraphine", Rarity.Legendary, LinkColor.Purple, HeroClass.Healer, 24, 360, holy, bigHeal);
            var ignis = Hero(db, "ignis", "Ignis", Rarity.Legendary, LinkColor.Red, HeroClass.Mage, 36, 300, rayInferno);
            // Genre (sert au choix automatique des sprites, voir SpriteLibrary).
            var female = new HashSet<string> { "ondine", "sylve", "mira", "iris", "thora", "nyx", "aelys", "seraphine" };
            foreach (var h in db.heroes) h.gender = female.Contains(h.id) ? Gender.Female : Gender.Male;

            // ---------------------------------------------------------------- ultimes (partagés par classe, sauf légendaires)
            var ultBlade = Ultimate("Ult_Blade", "Coup fatal", "300 % de l'ATK sur l'ennemi le plus résistant.",
                Target("UltFx_Blade", TargetAttack.Priority.HighestHp, 1, 1, 3f, false));
            var ultNova = Ultimate("Ult_Nova", "Nova arcanique", "150 % de l'ATK à tous les ennemis.", All("UltFx_Nova", 1.5f));
            var ultRain = Ultimate("Ult_Rain", "Pluie de flèches", "2 flèches de 100 % sur les 3 ennemis les plus dangereux.",
                Target("UltFx_Rain", TargetAttack.Priority.NextToAttack, 3, 2, 1f, true));
            var ultPrayer = Ultimate("Ult_Prayer", "Bénédiction", "Soigne 35 % des PV max de l'équipe.", PartyHeal("UltFx_Prayer", 0.35f));
            var ultExecute = Ultimate("Ult_Execute", "Exécution", "450 % de l'ATK sur l'ennemi le plus résistant.",
                Target("UltFx_Execute", TargetAttack.Priority.HighestHp, 1, 1, 4.5f, false));
            var ultApocalypse = Ultimate("Ult_Apocalypse", "Apocalypse", "220 % de l'ATK à tous les ennemis.", All("UltFx_Apocalypse", 2.2f));
            var ultMiracle = Ultimate("Ult_Miracle", "Miracle", "Soigne 60 % des PV max de l'équipe et frappe tout le monde à 80 %.",
                PartyHeal("UltFx_Miracle", 0.6f), All("UltFx_MiracleHit", 0.8f));
            foreach (var h in db.heroes)
            {
                switch (h.heroClass)
                {
                    case HeroClass.Warrior: h.ultimate = ultBlade; break;
                    case HeroClass.Mage: h.ultimate = ultNova; break;
                    case HeroClass.Archer: h.ultimate = ultRain; break;
                    default: h.ultimate = ultPrayer; break;
                }
            }
            db.heroes.Find(x => x.id == "valkar").ultimate = ultExecute;
            db.heroes.Find(x => x.id == "ignis").ultimate = ultApocalypse;
            db.heroes.Find(x => x.id == "seraphine").ultimate = ultMiracle;

            // ---------------------------------------------------------------- ennemis
            var slime = Enemy(db, "slime", "Gluant", LinkColor.Green, 140, 35, 2);
            var bat = Enemy(db, "bat", "Chauve-souris", LinkColor.Blue, 100, 20, 1);
            var goblin = Enemy(db, "goblin", "Gobelin", LinkColor.Red, 200, 45, 3);
            var specter = Enemy(db, "specter", "Spectre", LinkColor.Purple, 170, 30, 2, aoe: true);
            var undine = Enemy(db, "undine", "Ondin", LinkColor.Blue, 150, 35, 2);
            var wisp = Enemy(db, "wisp", "Feu follet", LinkColor.Red, 110, 24, 2, aoe: true);
            var treant = Enemy(db, "treant", "Tréant", LinkColor.Green, 260, 50, 3);
            var sentinel = Enemy(db, "sentinel", "Sentinelle", LinkColor.Yellow, 240, 45, 3);
            var golem = Enemy(db, "golem", "Golem", LinkColor.Blue, 900, 130, 3, boss: true, aoe: true);
            var lich = Enemy(db, "lich", "Liche", LinkColor.Purple, 1100, 150, 3, boss: true, aoe: true);
            var drake = Enemy(db, "drake", "Dragonnet", LinkColor.Red, 1000, 140, 3, boss: true, aoe: true);
            var guardian = Enemy(db, "guardian", "Gardien", LinkColor.Yellow, 1000, 120, 2, boss: true, aoe: true);
            var elder = Enemy(db, "elder", "Ancien", LinkColor.Green, 1200, 130, 3, boss: true, aoe: true);

            // ---------------------------------------------------------------- cartes (non rectangulaires permises)
            var plain = Map(db, "Plaine", "######\n######\n######\n######\n######\n######");
            var portico = Map(db, "Portique (Pi)", "#######\n#######\n.##.##.\n.##.##.\n.##.##.\n.##.##.");
            var horseshoe = Map(db, "Fer à cheval", "##...##\n##...##\n##...##\n##...##\n#######\n#######");
            var hall = Map(db, "Grand hall", "#######\n#######\n#######\n#######\n#######\n#######");
            var colonnade = Map(db, "Colonnade (H)", "##...##\n##...##\n#######\n#######\n##...##\n##...##\n##...##");
            var crossing = Map(db, "Croisée", "..###..\n..###..\n#######\n#######\n#######\n..###..\n..###..");
            var ring = Map(db, "Anneau", "#######\n#######\n##...##\n##...##\n#######\n#######");

            // ---------------------------------------------------------------- campagne
            var ch1 = new ChapterData { displayName = "Chapitre 1 — Les Cavernes" };
            ch1.stages.Add(Stage(db, "1-1", "Entrée des cavernes", plain, 0, new[] { slime, bat }, null));
            ch1.stages.Add(Stage(db, "1-2", "Le portique effondré", portico, 1, new[] { slime, bat, goblin }, null));
            ch1.stages.Add(Stage(db, "1-3", "Galeries changeantes", null, 2, new[] { bat, goblin, wisp }, null));
            ch1.stages.Add(Stage(db, "1-4", "Le fer à cheval", horseshoe, 3, new[] { goblin, wisp, undine }, null));
            ch1.stages.Add(Stage(db, "1-5", "Antre du Golem", hall, 4, new[] { goblin, undine }, golem));
            var ch2 = new ChapterData { displayName = "Chapitre 2 — La Forêt maudite" };
            ch2.stages.Add(Stage(db, "2-1", "Colonnes de racines", colonnade, 5, new[] { treant, slime, specter }, null));
            ch2.stages.Add(Stage(db, "2-2", "La croisée", crossing, 6, new[] { specter, wisp, treant }, null));
            ch2.stages.Add(Stage(db, "2-3", "Cercle de pierres", ring, 7, new[] { sentinel, specter, undine }, null));
            ch2.stages.Add(Stage(db, "2-4", "Sentiers perdus", null, 8, new[] { treant, sentinel, goblin }, null));
            ch2.stages.Add(Stage(db, "2-5", "Le trône de la Liche", portico, 9, new[] { specter, sentinel }, lich));
            db.campaign.Add(ch1);
            db.campaign.Add(ch2);

            // ---------------------------------------------------------------- dialogues (exemples)
            var intro = Dialogue("Dlg_1-1_Avant")
                .Say(DialogueSide.Left, bran, "Les cavernes... On raconte que plus personne n'en revient.")
                .Say(DialogueSide.Right, lumen, "Alors soyons les premiers. Restez groupés, je veillerai sur vous.")
                .Say(DialogueSide.Left, bran, "Quelque chose bouge là-dedans. En position !")
                .Say(DialogueSide.Right, slime, "Blorp... BLORP !");
            ch1.stages[0].dialogueBefore = intro;
            ch1.stages[0].dialogueAfter = Dialogue("Dlg_1-1_Apres")
                .Say(DialogueSide.Right, ondine, "Ce n'était que l'entrée. L'air devient plus lourd plus loin.")
                .Say(DialogueSide.Left, sylve, "Alors avançons avant que la nuit tombe.");
            ch1.stages[4].dialogueBefore = Dialogue("Dlg_1-5_Avant")
                .Say(DialogueSide.Left, garrick, "Ce grondement... ce n'est pas la montagne.")
                .Say(DialogueSide.Right, golem, "QUI OSE TROUBLER MON SOMMEIL ?")
                .Say(DialogueSide.Left, bran, "Nous. Et on ne repartira pas les mains vides !");

            // ---------------------------------------------------------------- donjons
            Dungeon(db, "dj_xp", "Caverne du savoir", "Potions d'XP pour faire monter tes héros de niveau.", LinkColor.Yellow, MaterialType.XpPotion, 4, 250, new[] { slime, bat, goblin, wisp }, golem);
            Dungeon(db, "dj_awaken", "Tour de l'éveil", "Pierres d'éveil : remplacent les copies manquantes pour éveiller N'IMPORTE quel héros.", LinkColor.Purple, MaterialType.AwakeningStone, 5, 100, new[] { specter, sentinel, goblin, undine }, lich);
            Dungeon(db, "dj_fire", "Forge ardente", "Cristaux de feu (éveil des héros Feu).", LinkColor.Red, MaterialType.FireCrystal, 3, 150, new[] { goblin, wisp }, drake);
            Dungeon(db, "dj_water", "Source abyssale", "Cristaux d'eau (éveil des héros Eau).", LinkColor.Blue, MaterialType.WaterCrystal, 3, 150, new[] { bat, undine }, golem);
            Dungeon(db, "dj_wood", "Cimes venteuses", "Cristaux de vent (éveil des héros Vent).", LinkColor.Green, MaterialType.WindCrystal, 3, 150, new[] { slime, treant }, elder);
            Dungeon(db, "dj_light", "Sanctuaire", "Cristaux de lumière (éveil des héros Lumière).", LinkColor.Yellow, MaterialType.LightCrystal, 3, 150, new[] { sentinel }, guardian);
            Dungeon(db, "dj_shadow", "Abîme", "Cristaux d'ombre (éveil des héros Ombre).", LinkColor.Purple, MaterialType.ShadowCrystal, 3, 150, new[] { specter }, lich);
            // Donjon de fin de jeu : ennemis bien plus forts et plus nombreux, butin rare (transcendance).
            var astral = Dungeon(db, "dj_astral", "Sanctuaire astral", "Le donjon le plus dur. Essence astrale : transcende tes héros (étoiles violettes).",
                LinkColor.Purple, MaterialType.TranscendEssence, 2, 400, new[] { specter, sentinel, treant, wisp, undine }, drake);
            astral.baseEnemyLevel = 18;
            astral.enemyLevelPerTier = 7;
            astral.enemiesPerWave = 4;

            // ---------------------------------------------------------------- invocations
            var classic = Banner(db, GachaService.ClassicId, "Invocation classique", SummonKind.Classic, LinkColor.Blue,
                "Tous les héros. Tes tickets d'invocation sont utilisés en premier, les gemmes complètent.");
            classic.acceptsTickets = true;

            // Évènement limité : taux augmentés, rien d'exclusif (équité de l'arène).
            var festival = Banner(db, "ev_flames", "Festival des flammes", SummonKind.Event, LinkColor.Red,
                "Évènement : Ignis, Aëlys et Mira sortent bien plus souvent. Tous les autres héros restent obtenables.");
            festival.rateUp.AddRange(new[] { ignis, aelys, mira });
            festival.rateUpShare = 0.6f;
            festival.acceptsMaterial = true;
            festival.material = MaterialType.EventToken;
            festival.startDate = "2026-11-20";
            festival.endDate = "2026-12-31";

            // Par élément : uniquement les héros de l'élément. Lumière et Ombre, plus rares, sont ensemble et coûtent plus cher.
            foreach (var (color, elemId, label) in new[] { (LinkColor.Red, "fire", "de feu"), (LinkColor.Blue, "water", "d'eau"), (LinkColor.Green, "wind", "de vent") })
            {
                var b = Banner(db, "el_" + elemId, "Invocation " + label, SummonKind.Element, color, $"Uniquement des héros {GameText.ColorName(color)}.");
                b.elementOnly = true;
                b.elements.Add(color);
            }
            var lightDark = Banner(db, "el_lightdark", "Invocation Lumière & Ombre", SummonKind.Element, LinkColor.Yellow,
                "Uniquement des héros Lumière et Ombre, les éléments les plus rares. Invocation plus chère.");
            lightDark.elementOnly = true;
            lightDark.elements.AddRange(new[] { LinkColor.Yellow, LinkColor.Purple });
            lightDark.gemSingle = 150;
            lightDark.gemMulti = 1500;

            // ---------------------------------------------------------------- départ
            db.start.gold = 2000;
            db.start.gems = 1500;
            db.start.heroes.AddRange(new[] { bran, ondine, sylve, lumen, garrick }); // équipe de 5
            db.start.materials.Add(new MaterialAmount(MaterialType.XpPotion, 10));
            return db;
        }

        // -------------------------------------------------------------------- fabriques

        static PathProximityAttack Proximity(string asset, string label, string desc, AttackPattern.Metric metric, float radius, float mult, bool aura = false, bool everyStep = false)
        {
            var a = ScriptableObject.CreateInstance<PathProximityAttack>();
            a.name = asset; a.displayName = label; a.description = desc;
            a.metric = metric; a.radius = radius; a.damageMultiplier = mult; a.showAura = aura; a.everyStep = everyStep;
            return a;
        }

        static HealAttack Heal(string asset, string label, string desc, float ratio)
        {
            var a = ScriptableObject.CreateInstance<HealAttack>();
            a.name = asset; a.displayName = label; a.description = desc; a.healRatio = ratio;
            return a;
        }

        static RangeTrailAttack Trail(string asset, string label, string desc, float radius, float perArrow)
        {
            var a = ScriptableObject.CreateInstance<RangeTrailAttack>();
            a.name = asset; a.displayName = label; a.description = desc; a.radius = radius; a.damagePerArrow = perArrow;
            return a;
        }

        static BeamAttack Beam(string asset, string label, string desc, bool row, bool column, float mult)
        {
            var a = ScriptableObject.CreateInstance<BeamAttack>();
            a.name = asset; a.displayName = label; a.description = desc;
            a.row = row; a.column = column; a.damageMultiplier = mult; a.origin = BeamAttack.Origin.EveryStep;
            return a;
        }

        static DialogueData Dialogue(string asset)
        {
            var d = ScriptableObject.CreateInstance<DialogueData>();
            d.name = asset;
            return d;
        }

        static UltimateData Ultimate(string asset, string label, string desc, params AttackPattern[] effects)
        {
            var u = ScriptableObject.CreateInstance<UltimateData>();
            u.name = asset; u.displayName = label; u.description = desc;
            u.effects.AddRange(effects);
            return u;
        }

        static TargetAttack Target(string asset, TargetAttack.Priority priority, int targets, int strikes, float mult, bool projectile)
        {
            var a = ScriptableObject.CreateInstance<TargetAttack>();
            a.name = asset; a.displayName = asset;
            a.priority = priority; a.targets = targets; a.strikes = strikes; a.damageMultiplier = mult; a.projectile = projectile;
            return a;
        }

        static AllEnemiesAttack All(string asset, float mult)
        {
            var a = ScriptableObject.CreateInstance<AllEnemiesAttack>();
            a.name = asset; a.displayName = asset; a.damageMultiplier = mult;
            return a;
        }

        static HealAttack PartyHeal(string asset, float ratio)
        {
            var a = ScriptableObject.CreateInstance<HealAttack>();
            a.name = asset; a.displayName = asset; a.healRatio = 0f; a.partyHpRatio = ratio;
            return a;
        }

        static HeroData Hero(GameDatabase db, string id, string label, Rarity rarity, LinkColor element, HeroClass cls, int atk, int hp, params AttackPattern[] attacks)
        {
            var h = ScriptableObject.CreateInstance<HeroData>();
            h.name = "Hero_" + id;
            h.id = id; h.displayName = label; h.rarity = rarity; h.element = element; h.heroClass = cls;
            h.baseAttack = atk; h.baseHp = hp;
            // Valeurs par défaut des nouvelles stats (à équilibrer héros par héros dans l'inspecteur).
            h.baseElement = Mathf.RoundToInt(atk * 0.6f);
            switch (cls)
            {
                case HeroClass.Archer: h.critChance = 20; h.effectChance = 20; break;
                case HeroClass.Mage: h.critChance = 10; h.effectChance = 25; h.baseElement = Mathf.RoundToInt(atk * 0.8f); break;
                case HeroClass.Healer: h.critChance = 5; h.effectChance = 15; break;
                default: h.critChance = 12; h.effectChance = 20; break;
            }
            h.attacks.AddRange(attacks);
            db.heroes.Add(h);
            return h;
        }

        static EnemyData Enemy(GameDatabase db, string id, string label, LinkColor element, int hp, int atk, int every, bool boss = false, bool aoe = false)
        {
            var e = ScriptableObject.CreateInstance<EnemyData>();
            e.name = "Enemy_" + id;
            e.id = id; e.displayName = label; e.element = element;
            e.baseHp = hp; e.baseAttack = atk; e.attackEvery = every; e.isBoss = boss; e.attackAllHeroes = aoe;
            db.enemies.Add(e);
            return e;
        }

        static MapData Map(GameDatabase db, string label, string layout)
        {
            var m = ScriptableObject.CreateInstance<MapData>();
            m.name = "Map_" + label.Replace(' ', '_').Replace("(", "").Replace(")", "");
            m.displayName = label;
            m.layout = layout;
            db.maps.Add(m);
            return m;
        }

        /// <summary>
        /// Niveau à 3 vagues (2, 3 puis 3 ennemis). Tous les 5 niveaux (index 4, 9, 14…) : une 4e vague
        /// avec un BOSS GÉANT (2×2 cases, PV et attaque renforcés) accompagné de 2 sbires.
        /// </summary>
        static StageData Stage(GameDatabase db, string id, string label, MapData map, int index, EnemyData[] pool, EnemyData boss)
        {
            var s = ScriptableObject.CreateInstance<StageData>();
            s.name = "Stage_" + id;
            s.id = id;
            s.displayName = $"{id}  {label}";
            s.map = map;
            int level = 1 + index * 2;
            int[] counts = { 2, 3, 3 };
            for (int w = 0; w < counts.Length; w++)
            {
                var wave = new WaveData();
                for (int i = 0; i < counts[w]; i++)
                    wave.enemies.Add(new EnemySpawn { enemy = pool[(w + i) % pool.Length], level = level + w });
                s.waves.Add(wave);
            }
            bool bossStage = boss != null && (index + 1) % 5 == 0;
            if (bossStage)
            {
                var bossWave = new WaveData();
                bossWave.enemies.Add(new EnemySpawn { enemy = boss, level = level + 2, giant = true });
                for (int i = 0; i < 2; i++)
                    bossWave.enemies.Add(new EnemySpawn { enemy = pool[i % pool.Length], level = level + 2 });
                s.waves.Add(bossWave);
            }
            s.reward = new Reward { gold = 200 + 60 * index };
            s.reward.AddMaterial(MaterialType.XpPotion, 2 + index / 3);
            s.firstClearReward = new Reward { gems = boss != null ? 150 : 50 };
            return s;
        }

        static SummonBanner Banner(GameDatabase db, string id, string label, SummonKind kind, LinkColor theme, string desc)
        {
            var b = ScriptableObject.CreateInstance<SummonBanner>();
            b.name = "Banner_" + id;
            b.id = id; b.displayName = label; b.kind = kind; b.theme = theme; b.description = desc;
            db.banners.Add(b);
            return b;
        }

        static DungeonData Dungeon(GameDatabase db, string id, string label, string desc, LinkColor theme, MaterialType material, int perTier, int goldPerTier, EnemyData[] pool, EnemyData boss)
        {
            var d = ScriptableObject.CreateInstance<DungeonData>();
            d.name = "Dungeon_" + id;
            d.id = id; d.displayName = label; d.description = desc; d.theme = theme;
            d.rewardMaterial = material; d.materialPerTier = perTier; d.goldPerTier = goldPerTier;
            d.waves = 4; // 4e vague = boss géant
            d.enemyPool.AddRange(pool);
            d.boss = boss;
            db.dungeons.Add(d);
            return d;
        }
    }
}
