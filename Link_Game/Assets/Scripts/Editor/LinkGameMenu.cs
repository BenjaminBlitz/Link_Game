using System.IO;
using UnityEditor;
using UnityEngine;

namespace LinkGame.EditorTools
{
    /// <summary>Menus d'outils : export des données par défaut en assets, validation des cartes, sauvegarde.</summary>
    public static class LinkGameMenu
    {
        const string DataRoot = "Assets/GameData";
        const string ResourcesDir = "Assets/Resources";

        /// <summary>
        /// Enregistre le contenu par défaut en ScriptableObjects modifiables (héros, ennemis, attaques, cartes,
        /// niveaux, donjons) + Assets/Resources/GameDatabase.asset, chargé automatiquement au lancement.
        /// </summary>
        [MenuItem("Link Game/Générer les données par défaut", priority = 20)]
        public static void ExportDefaultContent()
        {
            if (File.Exists(ResourcesDir + "/GameDatabase.asset") &&
                !EditorUtility.DisplayDialog("Base de données existante",
                    "Assets/Resources/GameDatabase.asset existe déjà. Le remplacer par le contenu par défaut ?\n" +
                    "(Les assets existants dans Assets/GameData du même nom seront écrasés.)", "Remplacer", "Annuler"))
                return;

            var db = DefaultContent.CreateDatabase();
            Ensure(DataRoot); Ensure(ResourcesDir);
            foreach (var sub in new[] { "Attacks", "Ultimates", "Heroes", "Enemies", "Maps", "Stages", "Dungeons" }) Ensure($"{DataRoot}/{sub}");

            // Les attaques et ultimes sont référencés par les héros : on les collecte via les héros.
            foreach (var h in db.heroes)
            {
                foreach (var a in h.attacks)
                    if (a != null && !AssetDatabase.Contains(a)) Create(a, $"{DataRoot}/Attacks/{a.name}.asset");
                if (h.ultimate == null || AssetDatabase.Contains(h.ultimate)) continue;
                foreach (var fx in h.ultimate.effects)
                    if (fx != null && !AssetDatabase.Contains(fx)) Create(fx, $"{DataRoot}/Ultimates/{fx.name}.asset");
                Create(h.ultimate, $"{DataRoot}/Ultimates/{h.ultimate.name}.asset");
            }
            foreach (var h in db.heroes) Create(h, $"{DataRoot}/Heroes/{h.name}.asset");
            foreach (var e in db.enemies) Create(e, $"{DataRoot}/Enemies/{e.name}.asset");
            foreach (var m in db.maps) Create(m, $"{DataRoot}/Maps/{m.name}.asset");
            Ensure($"{DataRoot}/Dialogues");
            foreach (var c in db.campaign)
                foreach (var s in c.stages)
                {
                    foreach (var d in new[] { s.dialogueBefore, s.dialogueAfter })
                        if (d != null && !AssetDatabase.Contains(d)) Create(d, $"{DataRoot}/Dialogues/{d.name}.asset");
                    Create(s, $"{DataRoot}/Stages/{s.name}.asset");
                }
            foreach (var d in db.dungeons) Create(d, $"{DataRoot}/Dungeons/{d.name}.asset");
            Ensure($"{DataRoot}/Summons");
            foreach (var b in db.banners) Create(b, $"{DataRoot}/Summons/{b.name}.asset");
            Create(db, $"{ResourcesDir}/GameDatabase.asset");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = db;
            Debug.Log("[Link Game] Données par défaut générées dans Assets/GameData + Assets/Resources/GameDatabase.asset.");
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

        static void Create(Object asset, string path)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(asset, path);
        }

        static void Ensure(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
