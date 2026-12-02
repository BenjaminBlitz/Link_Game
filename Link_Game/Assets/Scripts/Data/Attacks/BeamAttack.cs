using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Rayon traversant toute la carte : sur la ligne (toute la largeur), la colonne (toute la longueur) ou les deux.
    /// Origine EveryStep (guerriers) : un rayon part à CHAQUE déplacement depuis la case où arrive le héros.
    /// Autres origines : chaque ennemi touché ne reçoit qu'un coup, même à la croisée de plusieurs rayons.
    /// Les rayons traversent aussi les zones noires.
    /// </summary>
    [CreateAssetMenu(menuName = "Link Game/Attaques/Rayon ligne-colonne", fileName = "Attack_Beam")]
    public class BeamAttack : AttackPattern
    {
        public enum Origin
        {
            EndCell,    // depuis la case d'arrivée (cercle)
            StartCell,  // depuis la case de départ
            EveryCell,  // depuis chaque case du chemin, un seul coup par ennemi
            EveryStep   // un rayon à chaque déplacement : un coup par case parcourue
        }

        [Tooltip("Rayon horizontal : toute la largeur de la carte.")]
        public bool row = true;
        [Tooltip("Rayon vertical : toute la longueur de la carte.")]
        public bool column;
        public Origin origin = Origin.EndCell;
        [Min(0f)] public float damageMultiplier = 0.8f;

        readonly HashSet<int> rows = new HashSet<int>();
        readonly HashSet<int> cols = new HashSet<int>();

        public override void Evaluate(AttackContext ctx, AttackOutcome outcome)
        {
            rows.Clear();
            cols.Clear();
            outcome.BeamRow |= row;       // rectangles affichés pendant la marche
            outcome.BeamColumn |= column;
            var path = ctx.Path;
            switch (origin)
            {
                case Origin.EndCell: AddOrigin(ctx.End); break;
                case Origin.StartCell: AddOrigin(path[0]); break;
                default: for (int i = 0; i < path.Count; i++) AddOrigin(path[i]); break;
            }

            foreach (var p in ctx.Board.Floor)
                if (rows.Contains(p.y) || cols.Contains(p.x)) outcome.Area.Add(p);

            if (origin == Origin.EveryStep)
            {
                foreach (var e in ctx.Enemies)
                {
                    if (e.IsDead) continue;
                    for (int i = 1; i < path.Count; i++)
                        if ((row && e.InRow(path[i].y)) || (column && e.InColumn(path[i].x)))
                            outcome.AddHit(e, damageMultiplier, step: i);
                }
                return;
            }

            foreach (var e in ctx.Enemies)
            {
                if (e.IsDead || !Touched(e)) continue;
                outcome.AddHit(e, damageMultiplier, step: StepFor(path, e));
            }
        }

        /// <summary>Un rayon passe sur au moins une des cases de l'ennemi (boss géant : 2 lignes / 2 colonnes).</summary>
        bool Touched(EnemyUnit e)
        {
            foreach (int y in rows) if (e.InRow(y)) return true;
            foreach (int x in cols) if (e.InColumn(x)) return true;
            return false;
        }

        /// <summary>Moment du coup : fin de marche (case d'arrivée), début (case de départ) ou 1re case alignée.</summary>
        int StepFor(System.Collections.Generic.IReadOnlyList<Vector2Int> path, EnemyUnit target)
        {
            switch (origin)
            {
                case Origin.EndCell: return -1;
                case Origin.StartCell: return 0;
                default:
                    for (int i = 0; i < path.Count; i++)
                        if ((row && target.InRow(path[i].y)) || (column && target.InColumn(path[i].x))) return i;
                    return -1;
            }
        }

        void AddOrigin(Vector2Int p)
        {
            if (row) rows.Add(p.y);
            if (column) cols.Add(p.x);
        }
    }
}
