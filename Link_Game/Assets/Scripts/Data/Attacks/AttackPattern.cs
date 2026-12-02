using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>Un coup porté à un ennemi par un pattern.</summary>
    public struct AttackHit
    {
        public EnemyUnit Target;
        /// <summary>Multiplicateur appliqué aux dégâts de base du héros, pour CHAQUE coup.</summary>
        public float DamageMultiplier;
        /// <summary>Nombre de coups (ex. nombre de flèches d'un archer).</summary>
        public int Strikes;
        /// <summary>Affiché comme un projectile (flèche) plutôt qu'un impact direct. Les projectiles partent en fin de marche.</summary>
        public bool Projectile;
        /// <summary>
        /// Index de la case du chemin où le coup part (dégâts PENDANT la marche).
        /// -1 = à la fin de la marche (rayons depuis la case d'arrivée, flèches, ultimes…).
        /// </summary>
        public int Step;
    }

    /// <summary>Données d'entrée d'un pattern : plateau, chemin parcouru (du départ au cercle), héros.</summary>
    public class AttackContext
    {
        public LinkBoard Board;
        public HeroUnit Hero;
        /// <summary>Cases parcourues dans l'ordre de la marche (index 0 = case de départ).</summary>
        public IReadOnlyList<Vector2Int> Path;
        public IReadOnlyList<EnemyUnit> Enemies;
        /// <summary>Cible choisie par le joueur (ultimes mono-cible), sinon null.</summary>
        public EnemyUnit ChosenTarget;

        public Vector2Int End => Path[Path.Count - 1];
    }

    /// <summary>Résultat cumulé de tous les patterns d'un héros.</summary>
    public class AttackOutcome
    {
        public readonly List<AttackHit> Hits = new List<AttackHit>();
        /// <summary>Cases à faire clignoter (zone d'effet).</summary>
        public readonly HashSet<Vector2Int> Area = new HashSet<Vector2Int>();
        /// <summary>Soin en fraction des dégâts de base du héros.</summary>
        public float HealRatio;
        /// <summary>Soin en fraction des PV max de l'équipe (ultimes de soigneur).</summary>
        public float HealPartyRatio;
        /// <summary>Rayon de portée affiché autour du héros pendant sa marche (0 = aucun).</summary>
        public float FollowRadius;
        /// <summary>Rayons de guerrier (ligne / colonne) affichés en rectangle pendant la marche.</summary>
        public bool BeamRow, BeamColumn;
        /// <summary>Rayon de l'aura tournante affichée autour du héros pendant sa marche (0 = aucune).</summary>
        public float AuraRadius;

        public void Clear()
        {
            Hits.Clear();
            Area.Clear();
            HealRatio = 0f;
            HealPartyRatio = 0f;
            FollowRadius = 0f;
            BeamRow = BeamColumn = false;
            AuraRadius = 0f;
        }

        /// <param name="step">Case du chemin où le coup part (-1 = fin de marche).</param>
        public void AddHit(EnemyUnit e, float multiplier, int strikes = 1, bool projectile = false, int step = -1)
        {
            if (e == null || e.IsDead || strikes <= 0) return;
            Hits.Add(new AttackHit { Target = e, DamageMultiplier = multiplier, Strikes = strikes, Projectile = projectile, Step = step });
        }
    }

    /// <summary>
    /// Brique de comportement d'attaque (asset réutilisable). Pour créer un nouveau type d'attaque :
    /// hérite de cette classe, implémente <see cref="Evaluate"/>, ajoute un [CreateAssetMenu], puis
    /// crée l'asset et glisse-le dans la liste « attacks » d'un <see cref="HeroData"/>.
    /// </summary>
    public abstract class AttackPattern : ScriptableObject
    {
        [Tooltip("Texte affiché dans la fiche du héros.")]
        public string displayName = "Attaque";
        [TextArea(2, 4)] public string description;

        /// <summary>Ajoute à <paramref name="outcome"/> les coups / soins / zones produits par ce pattern.</summary>
        public abstract void Evaluate(AttackContext ctx, AttackOutcome outcome);

        public enum Metric { Manhattan, Chebyshev, Euclidean }

        /// <summary>Distance d'une case à l'ennemi le plus proche de ses cases (un boss géant occupe 2×2 cases).</summary>
        protected static float DistanceTo(Vector2Int p, EnemyUnit e, Metric metric)
        {
            float best = float.MaxValue;
            for (int dx = 0; dx < e.Size; dx++)
                for (int dy = 0; dy < e.Size; dy++)
                    best = Mathf.Min(best, Distance(p, new Vector2Int(e.Pos.x + dx, e.Pos.y + dy), metric));
            return best;
        }

        protected static float Distance(Vector2Int a, Vector2Int b, Metric metric)
        {
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            switch (metric)
            {
                case Metric.Manhattan: return dx + dy;
                case Metric.Chebyshev: return Mathf.Max(dx, dy);
                default: return Mathf.Sqrt(dx * dx + dy * dy);
            }
        }
    }
}
