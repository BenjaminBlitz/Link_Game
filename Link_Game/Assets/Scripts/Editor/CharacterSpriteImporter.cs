using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace LinkGame.EditorTools
{
    /// <summary>
    /// Importe les planches de personnages d'Assets/Sprites/Tiles (3 colonnes × 4 lignes : bas, gauche, droite, haut)
    /// et construit Assets/Resources/SpriteLibrary.asset :
    ///  1. réglages pixel art (filtre Point, sans compression, sans mipmaps) ;
    ///  2. découpe propre en grille 3×4 (noms « Fichier_0 » à « Fichier_11 », 0 = en haut à gauche) ;
    ///  3. sprite « face » (ligne du haut, colonne du milieu) attribué à chaque héros / ennemi ;
    ///  4. groupes par classe + genre pour les héros ajoutés plus tard sans sprite.
    /// Lancé automatiquement une fois (si la bibliothèque n'existe pas), sinon via le menu.
    /// </summary>
    [InitializeOnLoad]
    public static class CharacterSpriteImporter
    {
        const string Root = "Assets/Sprites/Tiles";
        const string LibraryPath = "Assets/Resources/SpriteLibrary.asset";
        static readonly string[] SheetFolders = { "Male", "Female", "Soldier", "Enemy", "Animal", "Boss" };
        /// <summary>Index de la frame « face, immobile » dans la grille (ligne 0, colonne 1).</summary>
        const int FrontFrame = 1;

        // ------------------------------------------------------------------ attribution

        /// <summary>Sprite attitré de chaque héros par défaut (classe, genre et couleur cohérents).</summary>
        static readonly Dictionary<string, string> HeroArt = new Dictionary<string, string>
        {
            // Guerriers
            { "bran", "Male/Male 01-1" }, { "garrick", "Male/Male 09-1" }, { "kael", "Male/Male 02-4" },
            { "valkar", "Male/Male 15-2" }, { "thora", "Female/Female 02-2" },
            // Mages
            { "ondine", "Female/Female 13-1" }, { "mira", "Female/Female 04-1" }, { "nyx", "Female/Female 09-1" },
            { "ignis", "Male/Male 07-1" },
            // Archers
            { "sylve", "Female/Female 03-1" }, { "fenn", "Male/Male 16-1" }, { "aelys", "Female/Female 12-2" },
            // Soigneurs
            { "lumen", "Male/Male 05-2" }, { "iris", "Female/Female 05-1" }, { "seraphine", "Female/Female 23-1" },
        };

        static readonly Dictionary<string, string> EnemyArt = new Dictionary<string, string>
        {
            { "slime", "Enemy/Enemy 16-4" }, { "bat", "Enemy/Enemy 16-6" }, { "goblin", "Enemy/Enemy 18" },
            { "specter", "Enemy/Enemy 15-6" }, { "undine", "Enemy/Enemy 11-1" }, { "wisp", "Enemy/Enemy 16-2" },
            { "treant", "Enemy/Enemy 15-4" }, { "sentinel", "Enemy/Enemy 04-1" },
            // Boss : la planche « Boss 01 » contient 4 boss (un par ligne, 3 frames d'animation) → « #index » de la frame.
            { "golem", "Boss/Boss 01#7" }, { "lich", "Boss/Boss 01#4" }, { "drake", "Boss/Boss 01#10" },
            { "guardian", "Boss/Boss 01#1" }, { "elder", "Enemy/Enemy 21" },
        };

        /// <summary>À augmenter quand les attributions changent : la bibliothèque est alors reconstruite au chargement.</summary>
        const int LibraryVersion = 2;

        /// <summary>Planches possibles par classe et genre (préfixes : toutes les variantes -1 à -4 sont prises).</summary>
        static readonly Dictionary<(HeroClass, Gender), string[]> Pools = new Dictionary<(HeroClass, Gender), string[]>
        {
            { (HeroClass.Warrior, Gender.Male), new[] { "Male/Male 01-", "Male/Male 02-", "Male/Male 09-", "Male/Male 15-" } },
            { (HeroClass.Warrior, Gender.Female), new[] { "Female/Female 01-", "Female/Female 02-", "Female/Female 24-" } },
            { (HeroClass.Mage, Gender.Male), new[] { "Male/Male 04-", "Male/Male 07-" } },
            { (HeroClass.Mage, Gender.Female), new[] { "Female/Female 04-", "Female/Female 09-", "Female/Female 13-", "Female/Female 19-", "Female/Female 25-" } },
            { (HeroClass.Archer, Gender.Male), new[] { "Male/Male 03-", "Male/Male 16-", "Male/Male 17-", "Male/Male 18-" } },
            { (HeroClass.Archer, Gender.Female), new[] { "Female/Female 03-", "Female/Female 08-", "Female/Female 12-" } },
            { (HeroClass.Healer, Gender.Male), new[] { "Male/Male 05-", "Male/Male 08-", "Male/Male 12-" } },
            { (HeroClass.Healer, Gender.Female), new[] { "Female/Female 05-", "Female/Female 06-", "Female/Female 11-", "Female/Female 23-" } },
        };

        // ------------------------------------------------------------------ lancement

        static CharacterSpriteImporter()
        {
            // Première fois : on prépare tout automatiquement (après le chargement de l'éditeur).
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || !AssetDatabase.IsValidFolder(Root)) return;
                if (!File.Exists(LibraryPath)) { ImportAll(); return; }
                var lib = AssetDatabase.LoadAssetAtPath<SpriteLibrary>(LibraryPath);
                if (lib != null && lib.version < LibraryVersion) BuildLibrary(); // attributions modifiées
            };
        }

        [MenuItem("Link Game/Importer les sprites des personnages", priority = 22)]
        public static void ImportAll()
        {
            if (!AssetDatabase.IsValidFolder(Root)) { Debug.LogWarning($"[Sprites] Dossier introuvable : {Root}"); return; }

            var sheets = new List<string>();
            foreach (var folder in SheetFolders)
            {
                string dir = $"{Root}/{folder}";
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
                    sheets.Add(AssetDatabase.GUIDToAssetPath(guid));
            }

            int sliced = 0;
            try
            {
                AssetDatabase.StartAssetEditing();
                for (int i = 0; i < sheets.Count; i++)
                {
                    EditorUtility.DisplayProgressBar("Sprites des personnages", sheets[i], (float)i / sheets.Count);
                    if (SliceSheet(sheets[i])) sliced++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
            }

            BuildLibrary();
            Debug.Log($"[Sprites] {sliced} planche(s) découpée(s) en 3×4, bibliothèque créée : {LibraryPath}");
        }

        // ------------------------------------------------------------------ découpe

        /// <summary>Découpe une planche (si besoin) et renvoie son sprite « face » (pour le créateur de héros).</summary>
        public static Sprite PrepareSheet(string path)
        {
            if (!SliceSheet(path)) return null;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            string wanted = $"{Path.GetFileNameWithoutExtension(path)}_{FrontFrame}";
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is Sprite s && s.name == wanted) return s;
            return null;
        }

        /// <summary>Découpe une planche en grille 3×4 (en gardant les identifiants existants pour ne casser aucune référence).</summary>
        static bool SliceSheet(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return false;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Point;                         // pixel art net
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            // Taille réelle de l'image (sans dépendre de la texture importée).
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            if (width % 3 != 0 || height % 4 != 0) return false;
            int fw = width / 3, fh = height / 4;
            importer.spritePixelsPerUnit = fw;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var existing = provider.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);

            string baseName = Path.GetFileNameWithoutExtension(path);
            var rects = new List<SpriteRect>();
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 3; col++)
                {
                    string name = $"{baseName}_{row * 3 + col}";
                    rects.Add(new SpriteRect
                    {
                        name = name,
                        rect = new Rect(col * fw, height - (row + 1) * fh, fw, fh), // ligne 0 = en haut
                        alignment = SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f),
                        spriteID = existing.TryGetValue(name, out var id) ? id : GUID.Generate(),
                    });
                }
            provider.SetSpriteRects(rects.ToArray());
            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            names?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());
            provider.Apply();
            importer.SaveAndReimport();
            return true;
        }

        // ------------------------------------------------------------------ bibliothèque

        static void BuildLibrary()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            var lib = AssetDatabase.LoadAssetAtPath<SpriteLibrary>(LibraryPath);
            bool created = lib == null;
            if (created) lib = ScriptableObject.CreateInstance<SpriteLibrary>();
            lib.entries.Clear();
            lib.version = LibraryVersion;

            foreach (var kv in HeroArt) Add(lib, "hero/" + kv.Key, Front(kv.Value));
            foreach (var kv in EnemyArt) Add(lib, "enemy/" + kv.Key, Front(kv.Value));
            foreach (var kv in Pools)
            {
                string key = SpriteLibrary.PoolKey(kv.Key.Item1, kv.Key.Item2);
                foreach (var prefix in kv.Value)
                    for (int variant = 1; variant <= 4; variant++)
                        Add(lib, key, Front(prefix + variant));
            }

            if (created) AssetDatabase.CreateAsset(lib, LibraryPath);
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
        }

        static void Add(SpriteLibrary lib, string key, Sprite sprite)
        {
            if (sprite != null) lib.entries.Add(new SpriteLibrary.Entry { key = key, sprite = sprite });
        }

        /// <summary>Frame « face » d'une planche (chemin relatif à Sprites/Tiles, sans extension ; « #n » = frame n).</summary>
        static Sprite Front(string relative)
        {
            int frame = FrontFrame;
            int hash = relative.IndexOf('#');
            if (hash >= 0)
            {
                frame = int.Parse(relative.Substring(hash + 1));
                relative = relative.Substring(0, hash);
            }
            string path = $"{Root}/{relative}.png";
            string wanted = $"{Path.GetFileNameWithoutExtension(path)}_{frame}";
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is Sprite s && s.name == wanted) return s;
            return null;
        }
    }
}
