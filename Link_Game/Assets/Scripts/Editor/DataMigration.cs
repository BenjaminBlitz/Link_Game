using UnityEditor;
using UnityEngine;

namespace LinkGame.EditorTools
{
    /// <summary>
    /// Migration automatique (une seule fois) : si Assets/Resources/GameDatabase.asset est absente ou VIDE,
    /// tout le contenu du jeu est enregistré en assets dans les dossiers de Resources et la base est remplie.
    /// Ensuite, plus rien n'est automatique : on modifie les assets, ou on relance le menu
    /// « Link Game > Migrer le contenu en assets » (qui demande confirmation avant d'écraser).
    /// </summary>
    [InitializeOnLoad]
    static class DataMigration
    {
        static DataMigration()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(LinkGameMenu.DatabasePath);
                bool empty = db == null || (db.heroes.Count == 0 && db.enemies.Count == 0 && db.campaign.Count == 0);
                if (!empty) return;
                Debug.Log("[Link Game] GameDatabase vide : migration automatique du contenu en assets…");
                LinkGameMenu.Migrate(askConfirmation: false);
            };
        }
    }
}
