using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>Directions des planches de personnages : une ligne par direction (de haut en bas).</summary>
    public enum Facing { Down = 0, Left = 1, Right = 2, Up = 3 }

    /// <summary>
    /// Accès aux frames d'une planche 3 colonnes × 4 lignes à partir de N'IMPORTE quel sprite de la planche
    /// (ex. le sprite « face » mis dans HeroData). Les frames manquantes sont créées une fois puis mises en cache
    /// (Sprite.Create ne demande pas que la texture soit lisible).
    ///  - personnages : ligne = direction (bas, gauche, droite, haut), colonnes = pas de marche (1 = immobile) ;
    ///  - planche « Boss » : ligne = un boss différent, colonnes = son animation.
    /// </summary>
    public static class SheetFrames
    {
        public const int Columns = 3, Rows = 4;
        static readonly Dictionary<(Texture2D, int, int), Sprite> cache = new Dictionary<(Texture2D, int, int), Sprite>();

        /// <summary>Le sprite fait-il partie d'une planche 3×4 (frame = 1/3 de la largeur, 1/4 de la hauteur) ?</summary>
        public static bool IsSheet(Sprite s)
        {
            if (s == null || s.texture == null) return false;
            var r = s.rect;
            return Mathf.Abs(s.texture.width - r.width * Columns) < 0.5f && Mathf.Abs(s.texture.height - r.height * Rows) < 0.5f;
        }

        /// <summary>Ligne de la planche (0 = en haut) où se trouve ce sprite.</summary>
        public static int RowOf(Sprite s) => Rows - 1 - Mathf.RoundToInt(s.rect.y / s.rect.height);

        /// <summary>Frame (ligne, colonne) de la planche du sprite. Si ce n'est pas une planche, renvoie le sprite tel quel.</summary>
        public static Sprite Get(Sprite any, int row, int col)
        {
            if (!IsSheet(any)) return any;
            var tex = any.texture;
            var key = (tex, row, col);
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            float w = any.rect.width, h = any.rect.height;
            var rect = new Rect(col * w, tex.height - (row + 1) * h, w, h);
            s = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), w, 0, SpriteMeshType.FullRect);
            s.name = $"{tex.name}_{row * Columns + col}";
            cache[key] = s;
            return s;
        }

        /// <summary>Colonne de l'animation de marche / d'attente : 0, 1, 2, 1, 0…</summary>
        public static int WalkColumn(float time, float frameDuration = 0.16f)
        {
            int i = Mathf.FloorToInt(time / frameDuration) & 3;
            return i == 3 ? 1 : i;
        }

        public static Facing FacingFor(Vector2Int delta)
        {
            if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)) return delta.x >= 0 ? Facing.Right : Facing.Left;
            return delta.y >= 0 ? Facing.Up : Facing.Down; // y du plateau vers le haut
        }
    }
}
