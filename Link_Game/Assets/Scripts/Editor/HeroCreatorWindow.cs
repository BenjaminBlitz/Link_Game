using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LinkGame.EditorTools
{
    /// <summary>
    /// « Link Game > Créateur de héros » : créer un héros en remplissant un formulaire
    /// (sprite, nom, rareté, élément, classe, stats, compétences, ultime) puis « Créer le héros ».
    /// Le héros est enregistré dans Assets/Resources/Heros (attaques : Attacks, ultimes : Ultimates) et ajouté à la base de données du jeu
    /// (il apparaît dans la Collection et, s'il est invocable, dans l'Invocation).
    /// La colonne de gauche liste les héros existants : clic = modifier, « Dupliquer » = repartir d'un héros.
    /// </summary>
    public class HeroCreatorWindow : EditorWindow
    {
        const string DatabasePath = LinkGameMenu.DatabasePath;

        // ------------------------------------------------------------------ modèles de compétences

        enum SkillTemplate
        {
            [InspectorName("Guerrier : Tourbillon (autour, à chaque pas)")] Tourbillon,
            [InspectorName("Mage : Rayon horizontal (ligne, à chaque pas)")] RayonLigne,
            [InspectorName("Mage : Rayon vertical (colonne, à chaque pas)")] RayonColonne,
            [InspectorName("Mage : Croix arcanique (ligne + colonne)")] RayonCroix,
            [InspectorName("Archer : Volée de flèches (portée 2)")] Fleches,
            [InspectorName("Soigneur : Coup sacré (sur le chemin)")] CoupSacre,
            [InspectorName("Soigneur : Prière (soin de chaque allié)")] Priere,
        }

        enum UltimateTemplate
        {
            [InspectorName("Une cible choisie (% ATK)")] SingleTarget,
            [InspectorName("Tous les ennemis (% ATK)")] AllEnemies,
            [InspectorName("Flèches sur 3 cibles (% ATK × 2)")] Arrows,
            [InspectorName("Soin de l'équipe (% PV max)")] PartyHeal,
        }

        // ------------------------------------------------------------------ état

        GameDatabase db;
        HeroData selected;            // héros existant affiché (null = création)
        Editor selectedEditor;
        Vector2 listScroll, formScroll;
        string search = "";

        // Brouillon du nouveau héros.
        string displayName = "Nouveau héros", id = "", description = "";
        Rarity rarity = Rarity.Common;
        LinkColor element = LinkColor.Red;
        HeroClass heroClass = HeroClass.Warrior;
        Gender gender = Gender.Male;
        bool summonable = true, idEdited;
        Sprite sprite;
        int baseAttack = 30, baseHp = 260, baseElement = 18, critChance = 10, effectChance = 20;
        float growth = 0.08f;
        readonly List<AttackPattern> skills = new List<AttackPattern>();
        readonly Dictionary<AttackPattern, Editor> skillEditors = new Dictionary<AttackPattern, Editor>();
        SkillTemplate skillTemplate = SkillTemplate.Tourbillon;
        UltimateData ultimate;
        bool newUltimate;
        UltimateTemplate ultTemplate = UltimateTemplate.SingleTarget;
        string ultName = "Coup fatal";
        float ultValue = 300f;

        [MenuItem("Link Game/Créateur de héros", priority = 2)]
        public static void Open()
        {
            var w = GetWindow<HeroCreatorWindow>("Créateur de héros");
            w.minSize = new Vector2(820, 560);
        }

        void OnEnable()
        {
            db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (skills.Count == 0) ApplyClassDefaults();
        }

        void OnDisable()
        {
            if (selectedEditor != null) DestroyImmediate(selectedEditor);
            foreach (var e in skillEditors.Values) if (e != null) DestroyImmediate(e);
        }

        // ================================================================== interface

        void OnGUI()
        {
            if (db == null) db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null || db.heroes.Count == 0) { DrawNoDatabase(); return; } // base absente ou pas encore migrée

            EditorGUILayout.BeginHorizontal();
            DrawHeroList();
            EditorGUILayout.BeginVertical();
            formScroll = EditorGUILayout.BeginScrollView(formScroll);
            if (selected != null) DrawExisting();
            else DrawCreationForm();
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }

        void DrawNoDatabase()
        {
            EditorGUILayout.Space(20);
            EditorGUILayout.HelpBox(
                "Le jeu utilise encore son contenu par défaut, construit par le code.\n" +
                "Pour ajouter des héros, il faut d'abord enregistrer ce contenu en assets modifiables " +
                "(dossiers de Assets/Resources + GameDatabase.asset). À faire une seule fois.", MessageType.Info);
            if (GUILayout.Button("Migrer les données du jeu", GUILayout.Height(36)))
            {
                LinkGameMenu.Migrate(askConfirmation: true);
                db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            }
        }

        void DrawHeroList()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(230));
            var newStyle = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
            if (GUILayout.Button("+ Nouveau héros", newStyle, GUILayout.Height(32))) Select(null);
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            listScroll = EditorGUILayout.BeginScrollView(listScroll);
            foreach (var h in db.heroes.Where(x => x != null).OrderByDescending(x => x.rarity).ThenBy(x => x.displayName))
            {
                if (!string.IsNullOrEmpty(search) && h.displayName.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                var old = GUI.backgroundColor;
                GUI.backgroundColor = h == selected ? Color.cyan : Palette.RarityColor(h.rarity);
                if (GUILayout.Button($"{h.displayName}  •  {GameText.ClassName(h.heroClass)}", GUILayout.Height(24))) Select(h);
                GUI.backgroundColor = old;
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        void Select(HeroData h)
        {
            selected = h;
            if (selectedEditor != null) DestroyImmediate(selectedEditor);
            selectedEditor = h != null ? Editor.CreateEditor(h) : null;
            GUI.FocusControl(null);
        }

        // ------------------------------------------------------------------ héros existant

        void DrawExisting()
        {
            EditorGUILayout.LabelField(selected.displayName, EditorStyles.boldLabel);
            DrawSpritePreview(selected.boardSprite);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Dupliquer comme base d'un nouveau héros", GUILayout.Height(26))) CopyIntoDraft(selected);
            if (GUILayout.Button("Sélectionner l'asset", GUILayout.Height(26))) { Selection.activeObject = selected; EditorGUIUtility.PingObject(selected); }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(6);
            selectedEditor?.OnInspectorGUI();
        }

        void CopyIntoDraft(HeroData h)
        {
            displayName = h.displayName + " (copie)";
            idEdited = false;
            id = MakeId(displayName);
            description = h.description;
            rarity = h.rarity; element = h.element; heroClass = h.heroClass; gender = h.gender;
            summonable = h.summonable; sprite = h.boardSprite;
            baseAttack = h.baseAttack; baseHp = h.baseHp; growth = h.growthPerLevel;
            baseElement = h.baseElement; critChance = h.critChance; effectChance = h.effectChance;
            skills.Clear();
            skills.AddRange(h.attacks.Where(a => a != null)); // compétences partagées (mêmes assets)
            ultimate = h.ultimate;
            newUltimate = false;
            Select(null);
        }

        // ------------------------------------------------------------------ création

        void DrawCreationForm()
        {
            EditorGUILayout.LabelField("Nouveau héros", EditorStyles.boldLabel);

            Section("Identité");
            EditorGUI.BeginChangeCheck();
            displayName = EditorGUILayout.TextField("Nom", displayName);
            if (EditorGUI.EndChangeCheck() && !idEdited) id = MakeId(displayName);
            EditorGUI.BeginChangeCheck();
            id = EditorGUILayout.TextField(new GUIContent("Identifiant", "Unique et stable (sauvegarde). Généré depuis le nom."), id);
            if (EditorGUI.EndChangeCheck()) idEdited = true;
            rarity = (Rarity)EditorGUILayout.EnumPopup("Rareté", rarity);
            element = (LinkColor)EditorGUILayout.EnumPopup(new GUIContent("Élément", "Feu (Red), Eau (Blue), Vent (Green), Lumière (Yellow), Ombre (Purple)"), element);
            EditorGUI.BeginChangeCheck();
            heroClass = (HeroClass)EditorGUILayout.EnumPopup("Classe", heroClass);
            if (EditorGUI.EndChangeCheck()) ApplyClassDefaults();
            gender = (Gender)EditorGUILayout.EnumPopup("Genre", gender);
            summonable = EditorGUILayout.Toggle("Invocable", summonable);
            EditorGUILayout.LabelField("Description");
            description = EditorGUILayout.TextArea(description, GUILayout.MinHeight(40));

            Section("Sprite");
            EditorGUI.BeginChangeCheck();
            sprite = (Sprite)EditorGUILayout.ObjectField(new GUIContent("Planche / sprite", "Glisse n'importe quelle image de la planche 3×4 du personnage."), sprite, typeof(Sprite), false);
            if (EditorGUI.EndChangeCheck()) sprite = NormalizeToFront(sprite);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Sprite auto (classe + genre)")) sprite = AutoSprite();
            if (sprite != null && !SheetFrames.IsSheet(sprite) && GUILayout.Button("Découper la planche (3×4)"))
                sprite = CharacterSpriteImporter.PrepareSheet(AssetDatabase.GetAssetPath(sprite)) ?? sprite;
            EditorGUILayout.EndHorizontal();
            DrawSpritePreview(sprite);

            Section("Statistiques (niveau 1)");
            baseAttack = EditorGUILayout.IntSlider("ATK de base", baseAttack, 1, 150);
            baseHp = EditorGUILayout.IntSlider("PV de base", baseHp, 1, 1500);
            baseElement = EditorGUILayout.IntSlider(new GUIContent("Élément de base", "Dégâts élémentaires ajoutés à chaque coup, seuls modifiés par l'avantage d'élément."), baseElement, 0, 150);
            critChance = EditorGUILayout.IntSlider(new GUIContent("Critique (%)", "Chance de coup critique (×1,5)."), critChance, 0, 100);
            effectChance = EditorGUILayout.IntSlider(new GUIContent("Effet (%)", "Chance d'appliquer l'effet de l'élément : " + LinkRules.EffectDescription(element) + "."), effectChance, 0, 100);
            growth = EditorGUILayout.Slider(new GUIContent("Croissance / niveau", "Gain de stats par niveau (fraction des stats de base)."), growth, 0f, 0.3f);
            int stars = Progression.BaseStars(rarity), maxLvl = Progression.MaxLevel(stars);
            float m = Progression.StatMultiplier(maxLvl, stars, growth, rarity);
            EditorGUILayout.HelpBox($"{stars} étoiles de base • niveau max {maxLvl} : ATK {Mathf.RoundToInt(baseAttack * m)} • PV {Mathf.RoundToInt(baseHp * m)}  " +
                                    $"(6 étoiles : ATK {Mathf.RoundToInt(baseAttack * Progression.StatMultiplier(Progression.MaxLevel(6), 6, growth, rarity))})", MessageType.None);

            Section("Compétences (attaques pendant / après la marche)");
            DrawSkills();

            Section("Ultime");
            DrawUltimate();

            EditorGUILayout.Space(12);
            string error = Validate();
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Warning);
            using (new EditorGUI.DisabledScope(error != null))
            {
                var old = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.5f, 0.9f, 0.5f);
                if (GUILayout.Button("Créer le héros", GUILayout.Height(40))) CreateHero();
                GUI.backgroundColor = old;
            }
        }

        void DrawSkills()
        {
            for (int i = 0; i < skills.Count; i++)
            {
                var a = skills[i];
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.BeginHorizontal();
                skills[i] = (AttackPattern)EditorGUILayout.ObjectField(a, typeof(AttackPattern), false);
                if (GUILayout.Button("✕", GUILayout.Width(26))) { skills.RemoveAt(i); EditorGUILayout.EndHorizontal(); EditorGUILayout.EndVertical(); break; }
                EditorGUILayout.EndHorizontal();
                if (a != null)
                {
                    bool shared = AssetDatabase.Contains(a);
                    if (shared) EditorGUILayout.LabelField("Compétence existante (partagée avec d'autres héros)", EditorStyles.miniLabel);
                    if (!skillEditors.TryGetValue(a, out var ed) || ed == null) skillEditors[a] = ed = Editor.CreateEditor(a);
                    ed.OnInspectorGUI();
                }
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.BeginHorizontal();
            skillTemplate = (SkillTemplate)EditorGUILayout.EnumPopup(skillTemplate);
            if (GUILayout.Button("+ Ajouter ce modèle", GUILayout.Width(150))) skills.Add(MakeSkill(skillTemplate));
            if (GUILayout.Button("+ Existante", GUILayout.Width(90))) skills.Add(null); // à choisir dans le champ
            EditorGUILayout.EndHorizontal();
        }

        void DrawUltimate()
        {
            newUltimate = GUILayout.Toolbar(newUltimate ? 1 : 0, new[] { "Ultime existant", "Nouvel ultime" }) == 1;
            if (!newUltimate)
            {
                ultimate = (UltimateData)EditorGUILayout.ObjectField("Ultime", ultimate, typeof(UltimateData), false);
                if (ultimate != null) EditorGUILayout.LabelField(ultimate.description, EditorStyles.wordWrappedMiniLabel);
                return;
            }
            ultName = EditorGUILayout.TextField("Nom", ultName);
            ultTemplate = (UltimateTemplate)EditorGUILayout.EnumPopup("Effet", ultTemplate);
            ultValue = EditorGUILayout.Slider(ultTemplate == UltimateTemplate.PartyHeal ? "% PV max" : "% ATK", ultValue, 10f, 800f);
            EditorGUILayout.LabelField(UltimateDescription(), EditorStyles.wordWrappedMiniLabel);
        }

        static void Section(string title)
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        // ------------------------------------------------------------------ aperçu du sprite

        static void DrawSpritePreview(Sprite s)
        {
            if (s == null) { EditorGUILayout.HelpBox("Aucun sprite : un sprite sera choisi automatiquement selon la classe et le genre.", MessageType.None); return; }
            var rect = GUILayoutUtility.GetRect(4 * 84, 92, GUILayout.ExpandWidth(false));
            if (!SheetFrames.IsSheet(s)) { DrawSpriteFrame(new Rect(rect.x, rect.y, 84, 84), s.texture, s.rect); return; }
            // Les 4 directions (bas, gauche, droite, haut), comme en combat.
            float w = s.rect.width, h = s.rect.height;
            for (int row = 0; row < 4; row++)
            {
                var r = new Rect(rect.x + row * 88, rect.y, 84, 84);
                EditorGUI.DrawRect(r, new Color(0.18f, 0.16f, 0.22f));
                DrawSpriteFrame(r, s.texture, new Rect(w, s.texture.height - (row + 1) * h, w, h));
            }
        }

        static void DrawSpriteFrame(Rect r, Texture2D tex, Rect pixels)
        {
            if (tex == null) return;
            var uv = new Rect(pixels.x / tex.width, pixels.y / tex.height, pixels.width / tex.width, pixels.height / tex.height);
            GUI.DrawTextureWithTexCoords(r, tex, uv);
        }

        /// <summary>Si on a glissé une autre frame de la planche, on prend la frame « face, immobile ».</summary>
        static Sprite NormalizeToFront(Sprite s)
        {
            if (s == null) return null;
            string path = AssetDatabase.GetAssetPath(s);
            int us = s.name.LastIndexOf('_');
            if (us < 0) return s;
            string wanted = s.name.Substring(0, us) + "_1";
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is Sprite f && f.name == wanted && SheetFrames.IsSheet(f)) return f;
            return s;
        }

        Sprite AutoSprite()
        {
            var lib = AssetDatabase.LoadAssetAtPath<SpriteLibrary>("Assets/Resources/SpriteLibrary.asset");
            if (lib == null) { ShowNotification(new GUIContent("Bibliothèque de sprites introuvable")); return sprite; }
            // Graine au hasard : un nouveau tirage à chaque clic.
            return lib.Pick(SpriteLibrary.PoolKey(heroClass, gender), System.Guid.NewGuid().ToString()) ?? sprite;
        }

        // ------------------------------------------------------------------ modèles

        void ApplyClassDefaults()
        {
            // On ne remplace que les compétences créées depuis un modèle (pas celles choisies à la main).
            skills.RemoveAll(a => a == null || !AssetDatabase.Contains(a));
            if (skills.Count > 0) return;
            switch (heroClass)
            {
                case HeroClass.Warrior: skills.Add(MakeSkill(SkillTemplate.Tourbillon)); break;
                case HeroClass.Mage: skills.Add(MakeSkill(SkillTemplate.RayonLigne)); break;
                case HeroClass.Archer: skills.Add(MakeSkill(SkillTemplate.Fleches)); break;
                default: skills.Add(MakeSkill(SkillTemplate.CoupSacre)); skills.Add(MakeSkill(SkillTemplate.Priere)); break;
            }
            // Ultime proposé : celui d'un héros existant de la même classe.
            if (!newUltimate && db != null)
                ultimate = db.heroes.FirstOrDefault(h => h != null && h.heroClass == heroClass && h.ultimate != null)?.ultimate;
        }

        static AttackPattern MakeSkill(SkillTemplate t)
        {
            switch (t)
            {
                case SkillTemplate.Tourbillon:
                    return Proximity("Tourbillon", "À chaque déplacement, frappe les ennemis juste autour du héros.", AttackPattern.Metric.Chebyshev, 1f, 0.4f, true, true);
                case SkillTemplate.RayonLigne: return Beam("Rayon horizontal", "À chaque déplacement, un rayon sur toute la ligne du héros.", true, false, 0.3f);
                case SkillTemplate.RayonColonne: return Beam("Rayon vertical", "À chaque déplacement, un rayon sur toute la colonne du héros.", false, true, 0.3f);
                case SkillTemplate.RayonCroix: return Beam("Croix arcanique", "À chaque déplacement, des rayons sur la ligne ET la colonne du héros.", true, true, 0.25f);
                case SkillTemplate.Fleches:
                {
                    var a = CreateInstance<RangeTrailAttack>();
                    a.displayName = "Volée de flèches";
                    a.description = "Portée de 2 cases pendant la marche : une flèche par case où l'ennemi est à portée.";
                    a.radius = 2f; a.damagePerArrow = 0.45f;
                    return a;
                }
                case SkillTemplate.CoupSacre:
                    return Proximity("Coup sacré", "Frappe les ennemis traversés par le chemin.", AttackPattern.Metric.Manhattan, 0f, 1f, false, false);
                default:
                {
                    var a = CreateInstance<HealAttack>();
                    a.displayName = "Prière";
                    a.description = "Soigne chaque allié.";
                    a.healRatio = 1.5f;
                    return a;
                }
            }
        }

        static PathProximityAttack Proximity(string label, string desc, AttackPattern.Metric metric, float radius, float mult, bool aura, bool everyStep)
        {
            var a = CreateInstance<PathProximityAttack>();
            a.displayName = label; a.description = desc;
            a.metric = metric; a.radius = radius; a.damageMultiplier = mult; a.showAura = aura; a.everyStep = everyStep;
            return a;
        }

        static BeamAttack Beam(string label, string desc, bool row, bool column, float mult)
        {
            var a = CreateInstance<BeamAttack>();
            a.displayName = label; a.description = desc;
            a.row = row; a.column = column; a.damageMultiplier = mult; a.origin = BeamAttack.Origin.EveryStep;
            return a;
        }

        string UltimateDescription()
        {
            switch (ultTemplate)
            {
                case UltimateTemplate.SingleTarget: return $"{ultValue:0} % de l'ATK sur l'ennemi choisi.";
                case UltimateTemplate.AllEnemies: return $"{ultValue:0} % de l'ATK à tous les ennemis.";
                case UltimateTemplate.Arrows: return $"2 flèches de {ultValue:0} % sur les 3 ennemis les plus dangereux.";
                default: return $"Soigne {ultValue:0} % des PV max de chaque allié.";
            }
        }

        // ------------------------------------------------------------------ enregistrement

        string Validate()
        {
            if (string.IsNullOrWhiteSpace(displayName)) return "Donne un nom au héros.";
            if (string.IsNullOrWhiteSpace(id)) return "L'identifiant est vide.";
            if (db.heroes.Any(h => h != null && h.Id == id)) return $"L'identifiant « {id} » existe déjà.";
            if (skills.Count(a => a != null) == 0) return "Ajoute au moins une compétence.";
            return null;
        }

        void CreateHero()
        {
            Ensure(LinkGameMenu.HeroesDir);
            Ensure(LinkGameMenu.AttacksDir);
            Ensure(LinkGameMenu.UltimatesDir);

            var hero = CreateInstance<HeroData>();
            hero.name = "Hero_" + id;
            hero.id = id;
            hero.displayName = displayName.Trim();
            hero.description = description;
            hero.rarity = rarity; hero.element = element; hero.heroClass = heroClass; hero.gender = gender;
            hero.summonable = summonable;
            hero.boardSprite = sprite;
            hero.baseAttack = baseAttack; hero.baseHp = baseHp; hero.growthPerLevel = growth;
            hero.baseElement = baseElement; hero.critChance = critChance; hero.effectChance = effectChance;

            // Compétences : celles créées depuis un modèle deviennent des assets propres au héros.
            int n = 0;
            foreach (var a in skills.Where(x => x != null))
            {
                if (!AssetDatabase.Contains(a))
                {
                    a.name = $"Atk_{id}_{++n}";
                    AssetDatabase.CreateAsset(a, Unique($"{LinkGameMenu.AttacksDir}/{a.name}.asset"));
                }
                hero.attacks.Add(a);
            }

            hero.ultimate = newUltimate ? CreateUltimate() : ultimate;
            AssetDatabase.CreateAsset(hero, Unique($"{LinkGameMenu.HeroesDir}/{hero.name}.asset"));

            Undo.RecordObject(db, "Ajouter un héros");
            db.heroes.Add(hero);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();

            Debug.Log($"[Héros] {hero.displayName} créé ({AssetDatabase.GetAssetPath(hero)}).", hero);
            ShowNotification(new GUIContent($"{hero.displayName} a rejoint le jeu !"));
            ResetDraft();
            Select(hero);
        }

        UltimateData CreateUltimate()
        {
            float v = ultValue / 100f;
            AttackPattern fx;
            switch (ultTemplate)
            {
                case UltimateTemplate.SingleTarget:
                {
                    var t = CreateInstance<TargetAttack>();
                    t.priority = TargetAttack.Priority.HighestHp; t.targets = 1; t.strikes = 1; t.damageMultiplier = v;
                    fx = t; break;
                }
                case UltimateTemplate.Arrows:
                {
                    var t = CreateInstance<TargetAttack>();
                    t.priority = TargetAttack.Priority.NextToAttack; t.targets = 3; t.strikes = 2; t.damageMultiplier = v; t.projectile = true;
                    fx = t; break;
                }
                case UltimateTemplate.AllEnemies:
                {
                    var a = CreateInstance<AllEnemiesAttack>();
                    a.damageMultiplier = v;
                    fx = a; break;
                }
                default:
                {
                    var h = CreateInstance<HealAttack>();
                    h.healRatio = 0f; h.partyHpRatio = Mathf.Clamp01(v);
                    fx = h; break;
                }
            }
            fx.name = $"Ult_{id}_Effet";
            fx.displayName = ultName;
            AssetDatabase.CreateAsset(fx, Unique($"{LinkGameMenu.UltimatesDir}/{fx.name}.asset"));

            var u = CreateInstance<UltimateData>();
            u.name = $"Ult_{id}";
            u.displayName = ultName;
            u.description = UltimateDescription();
            u.effects.Add(fx);
            AssetDatabase.CreateAsset(u, Unique($"{LinkGameMenu.UltimatesDir}/{u.name}.asset"));
            return u;
        }

        void ResetDraft()
        {
            displayName = "Nouveau héros"; id = ""; description = ""; idEdited = false;
            sprite = null; ultimate = null; newUltimate = false;
            skills.Clear();
            ApplyClassDefaults();
        }

        // ------------------------------------------------------------------ utilitaires

        /// <summary>« Élise d'Arc » → « elise_d_arc ».</summary>
        static string MakeId(string name)
        {
            var normalized = (name ?? "").Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char c in normalized)
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
                else if (sb.Length > 0 && sb[sb.Length - 1] != '_') sb.Append('_');
            }
            return sb.ToString().Trim('_');
        }

        static string Unique(string path) => AssetDatabase.GenerateUniqueAssetPath(path);

        static void Ensure(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
