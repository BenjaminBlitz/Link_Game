using System;
using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>Couleur / élément d'un héros ou d'un ennemi.</summary>
    public enum LinkColor { Red, Blue, Green, Yellow, Purple }

    /// <summary>Rôle d'un héros : définit qui il frappe le long de son chemin.</summary>
    public enum HeroRole
    {
        Warrior, // frappe les ennemis sur son chemin et à côté (4 directions)
        Mage,    // frappe les ennemis dans un rayon de 1 autour du chemin (diagonales comprises)
        Archer,  // frappe les ennemis sur la ligne et la colonne de son cercle d'arrivée
        Cleric   // soigne l'équipe + frappe les ennemis sur son chemin
    }

    [Serializable]
    public class HeroDefinition
    {
        public string name = "Héros";
        public LinkColor color = LinkColor.Red;
        public HeroRole role = HeroRole.Warrior;
        [Min(1)] public int attack = 30;
        [Min(1)] public int maxHp = 250;
        [Tooltip("Optionnel : sprite affiché à la place du jeton coloré.")]
        public Sprite sprite;
    }

    [Serializable]
    public class EnemyDefinition
    {
        public string name = "Monstre";
        [Tooltip("Rouge > Vert > Bleu > Rouge. Jaune et Violet se battent mutuellement.")]
        public LinkColor element = LinkColor.Green;
        [Min(1)] public int maxHp = 120;
        [Min(0)] public int attack = 30;
        [Tooltip("L'ennemi attaque tous les N rounds.")]
        [Min(1)] public int attackEvery = 2;
        public Sprite sprite;
    }

    [Serializable]
    public class WaveDefinition
    {
        public List<EnemyDefinition> enemies = new List<EnemyDefinition>();
    }

    /// <summary>Héros sur le plateau : il se tient sur sa case de départ et doit rejoindre son cercle (Goal).</summary>
    public class HeroUnit
    {
        public readonly HeroDefinition Def;
        public readonly int Index;
        public Vector2Int Start;
        public Vector2Int Goal;
        public bool Done;
        public HeroUnit(HeroDefinition def, int index) { Def = def; Index = index; }
        public bool IsEndpoint(Vector2Int p) => p == Start || p == Goal;
        public Vector2Int OtherEnd(Vector2Int p) => p == Start ? Goal : Start;
    }

    public class EnemyUnit
    {
        public readonly EnemyDefinition Def;
        public Vector2Int Pos;
        public int Hp;
        public int Countdown;
        public bool IsDead => Hp <= 0;

        public EnemyUnit(EnemyDefinition def)
        {
            Def = def;
            Hp = def.maxHp;
            Countdown = def.attackEvery;
        }
    }

    public class Cell
    {
        public bool Floor;
        /// <summary>Index du héros dont le chemin occupe la case, -1 si libre.</summary>
        public int FillOwner = -1;
        public EnemyUnit Enemy;
        public bool Heart;
    }

    /// <summary>Toutes les règles chiffrées, regroupées pour l'équilibrage.</summary>
    public static class LinkRules
    {
        /// <summary>Bonus de dégâts par case du chemin (au-delà de la première).</summary>
        public const float BonusPerCell = 0.10f;
        /// <summary>Bonus par héros supplémentaire relié dans le même trait.</summary>
        public const float BonusPerLinkedHero = 0.25f;
        /// <summary>Frappe d'équipe quand toutes les cases de la carte sont remplies.</summary>
        public const float PerfectMultiplier = 1f;
        /// <summary>Frappe d'équipe quand toutes les cases sont remplies ET tous les héros reliés en un seul trait.</summary>
        public const float FullLinkMultiplier = 2.5f;
        public const float AdvantageMultiplier = 1.5f;
        public const float DisadvantageMultiplier = 0.75f;
        public const float ClericHealRatio = 1.5f;
        /// <summary>Part des PV max rendus par un cœur ramassé.</summary>
        public const float HeartHealRatio = 0.15f;

        public static float LengthMultiplier(int cells) => 1f + BonusPerCell * Mathf.Max(0, cells - 1);
        public static float LinkMultiplier(int heroCount) => 1f + BonusPerLinkedHero * Mathf.Max(0, heroCount - 1);

        public static float ElementMultiplier(LinkColor attacker, LinkColor defender)
        {
            if (Beats(attacker, defender)) return AdvantageMultiplier;
            if (Beats(defender, attacker) && !Beats(attacker, defender)) return DisadvantageMultiplier;
            return 1f;
        }

        static bool Beats(LinkColor a, LinkColor b) =>
            (a == LinkColor.Red && b == LinkColor.Green) ||
            (a == LinkColor.Green && b == LinkColor.Blue) ||
            (a == LinkColor.Blue && b == LinkColor.Red) ||
            (a == LinkColor.Yellow && b == LinkColor.Purple) ||
            (a == LinkColor.Purple && b == LinkColor.Yellow);

        public static int Chebyshev(Vector2Int a, Vector2Int b) => Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));
        public static int Manhattan(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

        /// <summary>Le joueur a-t-il la case p dans la zone d'attaque d'un héros qui parcourt `path` (du départ au cercle) ?</summary>
        public static bool InAttackArea(HeroRole role, IList<Vector2Int> path, Vector2Int p)
        {
            if (path.Count == 0) return false;
            switch (role)
            {
                case HeroRole.Warrior:
                    foreach (var c in path) if (Manhattan(c, p) <= 1) return true;
                    return false;
                case HeroRole.Mage:
                    foreach (var c in path) if (Chebyshev(c, p) <= 1) return true;
                    return false;
                case HeroRole.Archer:
                    var end = path[path.Count - 1];
                    return p.x == end.x || p.y == end.y;
                default: // Cleric
                    foreach (var c in path) if (c == p) return true;
                    return false;
            }
        }

        public static List<EnemyUnit> GetTargets(HeroRole role, IList<Vector2Int> path, IEnumerable<EnemyUnit> enemies)
        {
            var result = new List<EnemyUnit>();
            foreach (var e in enemies)
                if (!e.IsDead && InAttackArea(role, path, e.Pos)) result.Add(e);
            return result;
        }

        public static Color ToColor(LinkColor c)
        {
            switch (c)
            {
                case LinkColor.Red: return new Color32(214, 86, 80, 255);
                case LinkColor.Blue: return new Color32(72, 92, 200, 255);
                case LinkColor.Green: return new Color32(70, 176, 72, 255);
                case LinkColor.Yellow: return new Color32(196, 196, 70, 255);
                default: return new Color32(120, 40, 140, 255);
            }
        }

        public static string ColorName(LinkColor c)
        {
            switch (c)
            {
                case LinkColor.Red: return "Feu";
                case LinkColor.Blue: return "Eau";
                case LinkColor.Green: return "Bois";
                case LinkColor.Yellow: return "Lumière";
                default: return "Ombre";
            }
        }

        public static string RoleName(HeroRole r)
        {
            switch (r)
            {
                case HeroRole.Warrior: return "Guerrier";
                case HeroRole.Mage: return "Mage";
                case HeroRole.Archer: return "Archer";
                default: return "Clerc";
            }
        }

        public static string RoleShort(HeroRole r)
        {
            switch (r)
            {
                case HeroRole.Warrior: return "Frappe sur et à côté du chemin";
                case HeroRole.Mage: return "Zone autour de tout le chemin";
                case HeroRole.Archer: return "Ligne + colonne du cercle";
                default: return "Soigne + frappe sur le chemin";
            }
        }
    }
}
