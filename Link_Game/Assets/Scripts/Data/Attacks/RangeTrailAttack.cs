using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Archer : le héros garde un cercle de portée autour de lui pendant sa marche.
    /// À chaque case atteinte, chaque ennemi dans la portée gagne une flèche.
    /// À la fin du déplacement, chaque ennemi reçoit autant de flèches que de fois où il a été dans la portée.
    /// Ex. : 2 cases parcourues avec un monstre à portée sur les 2 = 2 flèches.
    /// </summary>
    [CreateAssetMenu(menuName = "Link Game/Attaques/Portée pendant la marche (archer)", fileName = "Attack_RangeTrail")]
    public class RangeTrailAttack : AttackPattern
    {
        [Tooltip("Rayon du cercle de portée, en cases (distance euclidienne).")]
        [Min(0.5f)] public float radius = 2f;
        [Tooltip("Compter aussi la case de départ (avant de bouger).")]
        public bool countStartCell = false;
        [Tooltip("Dégâts de chaque flèche, en fraction des dégâts de base.")]
        [Min(0f)] public float damagePerArrow = 0.45f;

        // Réutilisé pour éviter les allocations à chaque évaluation.
        readonly Dictionary<EnemyUnit, int> counts = new Dictionary<EnemyUnit, int>();

        public override void Evaluate(AttackContext ctx, AttackOutcome outcome)
        {
            outcome.FollowRadius = Mathf.Max(outcome.FollowRadius, radius);
            counts.Clear();
            var path = ctx.Path;
            for (int i = countStartCell ? 0 : 1; i < path.Count; i++)
            {
                foreach (var e in ctx.Enemies)
                {
                    if (e.IsDead || DistanceTo(path[i], e, Metric.Euclidean) > radius + 0.001f) continue;
                    counts.TryGetValue(e, out int n);
                    counts[e] = n + 1;
                }
            }
            foreach (var kv in counts) outcome.AddHit(kv.Key, damagePerArrow, kv.Value, projectile: true);
            foreach (var p in ctx.Board.Floor)
                if (Distance(ctx.End, p, Metric.Euclidean) <= radius + 0.001f) outcome.Area.Add(p);
        }
    }
}
