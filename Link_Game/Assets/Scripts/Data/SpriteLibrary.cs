using System;
using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Bibliothèque de sprites des personnages (Assets/Resources/SpriteLibrary.asset), générée par
    /// « Link Game > Importer les sprites des personnages » depuis Assets/Sprites/Tiles.
    /// Clés :
    ///  - « hero/&lt;id&gt; » et « enemy/&lt;id&gt; » : sprite attitré d'un héros / ennemi ;
    ///  - « pool/&lt;Classe&gt;/&lt;Genre&gt; » (plusieurs entrées) : sprites possibles pour un héros sans sprite attitré.
    /// Au lancement, <see cref="ApplyTo"/> complète les HeroData / EnemyData dont le sprite est vide :
    /// un sprite posé à la main dans l'inspecteur reste toujours prioritaire.
    /// </summary>
    [CreateAssetMenu(menuName = "Link Game/Bibliothèque de sprites", fileName = "SpriteLibrary")]
    public class SpriteLibrary : ScriptableObject
    {
        public const string ResourcePath = "SpriteLibrary";

        [Serializable]
        public struct Entry
        {
            public string key;
            public Sprite sprite;
        }

        public List<Entry> entries = new List<Entry>();
        [Tooltip("Version des attributions (géré par l'outil d'import).")]
        public int version;

        Dictionary<string, List<Sprite>> index;

        void BuildIndex()
        {
            index = new Dictionary<string, List<Sprite>>();
            foreach (var e in entries)
            {
                if (e.sprite == null || string.IsNullOrEmpty(e.key)) continue;
                if (!index.TryGetValue(e.key, out var list)) index[e.key] = list = new List<Sprite>();
                list.Add(e.sprite);
            }
        }

        public Sprite Get(string key)
        {
            if (index == null) BuildIndex();
            return index.TryGetValue(key, out var list) && list.Count > 0 ? list[0] : null;
        }

        /// <summary>Sprite d'un groupe, choisi de façon stable à partir d'une graine (même héros = même sprite).</summary>
        public Sprite Pick(string key, string seed)
        {
            if (index == null) BuildIndex();
            if (!index.TryGetValue(key, out var list) || list.Count == 0) return null;
            int h = 17;
            foreach (char c in seed ?? "") h = h * 31 + c;
            return list[(h & 0x7fffffff) % list.Count];
        }

        public static string PoolKey(HeroClass c, Gender g) => $"pool/{c}/{g}";

        /// <summary>Donne un sprite aux héros et ennemis qui n'en ont pas.</summary>
        public static void ApplyTo(GameDatabase db)
        {
            if (db == null) return;
            // Optimisation mobile : la bibliothèque référence TOUTES les planches de personnages (beaucoup de textures).
            // On ne la charge que si un héros / ennemi n'a pas de sprite (après migration, ils en ont tous).
            bool missing = false;
            foreach (var h in db.heroes) if (h != null && h.boardSprite == null) { missing = true; break; }
            if (!missing) foreach (var e in db.enemies) if (e != null && e.sprite == null) { missing = true; break; }
            if (!missing) return;

            var lib = Resources.Load<SpriteLibrary>(ResourcePath);
            if (lib == null) return;
            foreach (var h in db.heroes)
            {
                if (h == null || h.boardSprite != null) continue;
                var own = lib.Get("hero/" + h.Id);
                h.boardSprite = own != null ? own : lib.Pick(PoolKey(h.heroClass, h.gender), h.Id);
            }
            foreach (var e in db.enemies)
                if (e != null && e.sprite == null) e.sprite = lib.Get("enemy/" + e.Id);

            if (Application.isPlaying)
            {
                // Libère la bibliothèque et les planches non utilisées (mémoire mobile).
                Resources.UnloadAsset(lib);
                Resources.UnloadUnusedAssets();
            }
        }
    }
}
