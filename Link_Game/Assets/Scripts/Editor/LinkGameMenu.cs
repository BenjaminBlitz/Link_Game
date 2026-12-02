using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LinkGame.EditorTools
{
    /// <summary>Menus d'outils : migration des données en assets, validation des cartes, sauvegarde.</summary>
    public static class LinkGameMenu
    {
        // ------------------------------------------------------------------ dossiers des données du jeu
        // Un dossier par type d'objet. Seule la GameDatabase est chargée au lancement (Resources.Load) :
        // tout le reste est chargé via ses références, jamais par Resources.LoadAll.
        public const string ResourcesDir = "Assets/Resources";
        public const string DatabasePath = ResourcesDir + "/GameDatabase.asset";
        public const string AttacksDir = ResourcesDir + "/Attacks";
        public const string UltimatesDir = ResourcesDir + "/Ultimates";
        public const string HeroesDir = ResourcesDir + "/Heros";
        public const string EnemiesDir = ResourcesDir + "/Enemies";
        public const string MapsDir = ResourcesDir + "/Layouts";
        public const string StagesDir = ResourcesDir + "/Campain_levels";
        public const string DialoguesDir = ResourcesDir + "/Dialogues";
        public const string DungeonsDir = ResourcesDir + "/Dungeons";
        public const string SummonsDir = ResourcesDir + "/Summons";

        /// <summary>
        /// Migration : enregistre tout le contenu du jeu (DefaultContent) en ScriptableObjects modifiables,
        /// chacun dans son dossier de Resources, puis remplit Assets/Resources/GameDatabase.asset avec ces assets.
        /// La GameDatabase existante est mise à jour EN PLACE (même GUID : les références de scène restent valides).
        /// Les sprites des personnages sont « cuits » dans les assets : plus de recherche de sprite au lancement.
        /// </summary>
        [MenuItem("Link Game/Migrer le contenu en assets (GameDatabase)", priority = 20)]
        public static void ExportDefaultContent() => Migrate(askConfirmation: true);

        public static void Migrate(bool askConfirmation)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (askConfirmation && existing != null && existing.heroes.Count > 0 &&
                !EditorUtility.DisplayDialog("Base de données existante",
                    "La GameDatabase contient déjà des données. Les remplacer par le contenu par défaut ?\n" +
                    "Les assets du même nom dans les dossiers de Resources seront écrasés.", "Remplacer", "Annuler"))
                return;

            var db = DefaultContent.CreateDatabase();
            SpriteLibrary.ApplyTo(db); // sprites enregistrés directement dans les héros / ennemis

            foreach (var dir in new[] { AttacksDir, UltimatesDir, HeroesDir, EnemiesDir, MapsDir, StagesDir, DialoguesDir, DungeonsDir, SummonsDir })
                Ensure(dir);

            var created = new HashSet<string>();
            try
            {
                EditorUtility.DisplayProgressBar("Link Game", "Migration du contenu en assets…", 0.5f);
                // Les attaques et ultimes d'abord (référencés par les héros). Une attaque partagée = un seul asset.
                foreach (var h in db.heroes)
                {
                    foreach (var a in h.attacks) Save(a, AttacksDir, created);
                    if (h.ultimate == null) continue;
                    foreach (var fx in h.ultimate.effects) Save(fx, UltimatesDir, created);
                    Save(h.ultimate, UltimatesDir, created);
                }
                foreach (var h in db.heroes) Save(h, HeroesDir, created);
                foreach (var e in db.enemies) Save(e, EnemiesDir, created);
                foreach (var m in db.maps) Save(m, MapsDir, created);
                foreach (var c in db.campaign)
                    foreach (var s in c.stages)
                    {
                        if (s == null) continue;
                        Save(s.map, MapsDir, created);
                        Save(s.dialogueBefore, DialoguesDir, created);
                        Save(s.dialogueAfter, DialoguesDir, created);
                        Save(s, StagesDir, created);
                    }
                foreach (var d in db.dungeons) Save(d, DungeonsDir, created);
                foreach (var b in db.banners) Save(b, SummonsDir, created);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            // GameDatabase : mise à jour en place si elle existe (garde son GUID), sinon création.
            if (existing != null)
            {
                EditorUtility.CopySerialized(db, existing);
                existing.name = "GameDatabase";
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(db);
                db = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(db, DatabasePath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = db;
            Debug.Log($"[Link Game] Migration terminée : {created.Count} assets dans Assets/Resources (Heros, Attacks, Ultimates, Enemies, " +
                      "Layouts, Campain_levels, Dialogues, Dungeons, Summons) + GameDatabase remplie.");
        }

        /// <summary>Enregistre un objet (s'il ne l'est pas déjà) dans <paramref name="folder"/>, sous son nom.</summary>
        static void Save(Object obj, string folder, HashSet<string> created)
        {
            if (obj == null || AssetDatabase.Contains(obj)) return;
            string path = $"{folder}/{SafeFileName(obj.name)}.asset";
            // Deux objets du même nom dans cette migration : suffixe. Un ancien asset au même chemin : remplacé.
            for (int i = 2; created.Contains(path); i++) path = $"{folder}/{SafeFileName(obj.name)}_{i}.asset";
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(obj, path);
            created.Add(path);
        }

        static string SafeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return string.IsNullOrWhiteSpace(name) ? "Asset" : name;
        }

        /// <summary>Nettoie les scripts manquants et ajoute un objet « Game » avec GameBootstrap à la scène ouverte.</summary>
        [MenuItem("Link Game/Installer le jeu dans la scène ouverte", priority = 1)]
        public static void InstallInOpenScene()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            int removed = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);

            var existing = Object.FindAnyObjectByType<GameBootstrap>();
            if (existing == null)
            {
                var go = new GameObject("Game");
                Undo.RegisterCreatedObjectUndo(go, "Installer Link Game");
                existing = go.AddComponent<GameBootstrap>();
            }
            Selection.activeGameObject = existing.gameObject;
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Link Game] Scène prête ({removed} script(s) manquant(s) retiré(s)). Appuie sur Play.");
        }

        [MenuItem("Link Game/Valider toutes les cartes", priority = 21)]
        public static void ValidateMaps()
        {
            int ok = 0, ko = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:MapData"))
            {
                var m = AssetDatabase.LoadAssetAtPath<MapData>(AssetDatabase.GUIDToAssetPath(guid));
                for (int heroes = 2; heroes <= Progression.TeamSize; heroes++)
                {
                    if (LinkPuzzleGenerator.ValidateLayout(m.layout, heroes, 3, out var error)) { ok++; continue; }
                    ko++;
                    Debug.LogWarning($"[Cartes] {m.name} invalide avec {heroes} héros : {error}", m);
                }
            }
            Debug.Log($"[Cartes] Validation terminée : {ok} OK, {ko} problème(s).");
        }

        [MenuItem("Link Game/Supprimer la sauvegarde", priority = 40)]
        public static void DeleteSave()
        {
            if (!EditorUtility.DisplayDialog("Supprimer la sauvegarde", $"Supprimer définitivement {SaveManager.SavePath} ?", "Supprimer", "Annuler")) return;
            SaveManager.DeleteSave();
            Debug.Log("[Link Game] Sauvegarde supprimée.");
        }

        [MenuItem("Link Game/Ouvrir le dossier de sauvegarde", priority = 41)]
        public static void OpenSaveFolder() => EditorUtility.RevealInFinder(Application.persistentDataPath);

        public static void Ensure(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
