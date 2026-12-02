using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Frappe les ennemis proches du chemin. Deux modes :
    ///  - <see cref="everyStep"/> = false : un seul coup par ennemi, dès que le héros passe à portée (ex. soigneur, rayon 0) ;
    ///  - <see cref="everyStep"/> = true  : un coup à CHAQUE déplacement sur tous les ennemis autour du héros (mages).
    /// </summary>
    [CreateAssetMenu(menuName = "Link Game/Attaques/Proximité du chemin", fileName = "Attack_Proximity")]
    public class PathProximityAttack : AttackPattern
    {
        public Metric metric = Metric.Manhattan;
        [Min(0f)] public float radius = 1f;
        [Tooltip("Dégâts de chaque coup, en fraction des dégâts de base.")]
        [Min(0f)] public float damageMultiplier = 1f;
        [Tooltip("Un coup à chaque case parcourue (au lieu d'un seul par ennemi).")]
        public bool everyStep;
        [Tooltip("Affiche un cercle tournant autour du héros pendant sa marche (mages).")]
        public bool showAura;

        public override void Evaluate(AttackContext ctx, AttackOutcome outcome)
        {
            if (showAura) outcome.AuraRadius = Mathf.Max(outcome.AuraRadius, radius);
            var path = ctx.Path;

            foreach (var p in ctx.Board.Floor)
                if (NearPath(ctx, p)) outcome.Area.Add(p);

            foreach (var e in ctx.Enemies)
            {
                if (e.IsDead) continue;
                if (everyStep)
                {
                    // Une instance de dégâts par déplacement (case 1 → fin) où l'ennemi est autour du héros.
                    for (int i = 1; i < path.Count; i++)
                        if (DistanceTo(path[i], e, metric) <= radius + 0.001f) outcome.AddHit(e, damageMultiplier, step: i);
                }
                else
                {
                    int step = FirstStepInReach(ctx, e);
                    if (step >= 0) outcome.AddHit(e, damageMultiplier, step: step);
                }
            }
        }

        bool NearPath(AttackContext ctx, Vector2Int p)
        {
            var path = ctx.Path;
            for (int i = 0; i < path.Count; i++)
                if (Distance(path[i], p, metric) <= radius + 0.001f) return true;
            return false;
        }

        /// <summary>Première case du chemin à portée de l'ennemi (n'importe laquelle de ses cases), -1 si aucune.</summary>
        int FirstStepInReach(AttackContext ctx, EnemyUnit e)
        {
            var path = ctx.Path;
            for (int i = 0; i < path.Count; i++)
                if (DistanceTo(path[i], e, metric) <= radius + 0.001f) return i;
            return -1;
        }
    }
}
