using System;
using System.IO;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Charge / sauvegarde <see cref="PlayerData"/> en JSON dans <c>Application.persistentDataPath</c>.
    /// Écriture atomique (fichier temporaire puis remplacement) pour ne jamais corrompre la sauvegarde
    /// si le téléphone coupe l'application en plein enregistrement.
    /// </summary>
    public class SaveManager
    {
        const string FileName = "save.json";

        public PlayerData Data { get; private set; }
        bool dirty;

        public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

        public void Load(GameDatabase db)
        {
            try
            {
                if (File.Exists(SavePath))
                {
                    Data = JsonUtility.FromJson<PlayerData>(File.ReadAllText(SavePath));
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Sauvegarde illisible, nouvelle partie. {e.Message}");
                Data = null;
            }

            if (Data == null)
            {
                Data = CreateNewGame(db);
                SaveNow();
            }
            Sanitize(db);
        }

        /// <summary>Marque la sauvegarde à écrire (fait au prochain <see cref="Flush"/>).</summary>
        public void MarkDirty() => dirty = true;

        /// <summary>Écrit si quelque chose a changé. Appelé par le bootstrap (fin de frame, pause, fermeture).</summary>
        public void Flush()
        {
            if (dirty) SaveNow();
        }

        public void SaveNow()
        {
            if (Data == null) return;
            try
            {
                string tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Data));
                if (File.Exists(SavePath)) File.Delete(SavePath);
                File.Move(tmp, SavePath);
                dirty = false;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Échec de sauvegarde : {e.Message}");
            }
        }

        /// <summary>Remplace la progression par une partie neuve et l'écrit immédiatement.</summary>
        public void ResetToNewGame(GameDatabase db)
        {
            Data = CreateNewGame(db);
            SaveNow();
        }

        public static void DeleteSave()
        {
            if (File.Exists(SavePath)) File.Delete(SavePath);
        }

        static PlayerData CreateNewGame(GameDatabase db)
        {
            var data = new PlayerData { gold = db.start.gold, gems = db.start.gems };
            foreach (var h in db.start.heroes)
            {
                if (h == null || data.GetHero(h.Id) != null) continue;
                data.heroes.Add(new OwnedHero { heroId = h.Id, stars = Progression.BaseStars(h.rarity) });
                if (data.team.Count < Progression.TeamSize) data.team.Add(h.Id);
            }
            foreach (var m in db.start.materials) data.AddMaterial(m.type, m.amount);
            data.NormalizePresets(HeroService.PresetCount);
            return data;
        }

        /// <summary>Nettoie les références vers des héros supprimés de la base de données.</summary>
        void Sanitize(GameDatabase db)
        {
            Data.heroes.RemoveAll(h => db.GetHero(h.heroId) == null);
            foreach (var h in Data.heroes)
            {
                // Migration v1 → v2 : les fragments d'éveil deviennent des copies (environ 10 fragments = 1 copie).
                if (h.fragments <= 0) continue;
                h.copies += Mathf.Max(1, h.fragments / 10);
                h.fragments = 0;
                dirty = true;
            }
            foreach (var h in Data.heroes)
            {
                h.transcend = Mathf.Clamp(h.transcend, 0, Progression.MaxTranscend(h.stars));
                h.awakenPlus = h.stars >= Progression.MaxStars ? Mathf.Clamp(h.awakenPlus, 0, Progression.MaxAwakenPlus) : 0;
            }
            Data.team.RemoveAll(id => Data.GetHero(id) == null);
            if (Data.team.Count == 0 && Data.heroes.Count > 0)
                for (int i = 0; i < Data.heroes.Count && i < Progression.TeamSize; i++) Data.team.Add(Data.heroes[i].heroId);
            Data.NormalizePresets(HeroService.PresetCount); // anciennes sauvegardes : l'équipe devient le preset 1
            if (Data.summonsSinceLegendary > 0)
            {
                // Ancienne garantie unique → compteur de l'invocation classique.
                Data.GetPity(GachaService.ClassicId).count += Data.summonsSinceLegendary;
                Data.summonsSinceLegendary = 0;
                dirty = true;
            }
        }
    }
}
