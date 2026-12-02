using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Frappe les N ennemis choisis selon une priorité (sans tenir compte du chemin).
    /// Pensé pour les ultimes : « 300 % sur une cible », « 2 flèches sur 3 cibles »…
    /// </summary>
    [CreateAssetMenu(menuName = "Link Game/Attaques/Cibles choisies (ultime)", fileName = "Attack_Target")]
    public class TargetAttack : AttackPattern
    {
        public enum Priority
        {
            HighestHp,      // le plus résistant (boss en premier)
            LowestHp,       // achever les blessés
            NextToAttack    // le plus dangereux : compte à rebours le plus bas
        }

        public Priority priority = Priority.HighestHp;
        [Min(1)] public int targets = 1;
        [Min(1)] public int strikes = 1;
        [Min(0f)] public float damageMultiplier = 3f;
        [Tooltip("Affiché comme des flèches lancées depuis le héros.")]
        public bool projectile;
        [Tooltip("Avec 1 seule cible : le joueur touche l'ennemi à frapper (la priorité ne sert qu'au mode auto).")]
        public bool playerChoosesTarget = true;

        /// <summary>Le joueur doit désigner la cible avant le lancement.</summary>
        public bool NeedsTarget => playerChoosesTarget && targets == 1;

        readonly List<EnemyUnit> sorted = new List<EnemyUnit>();

        public override void Evaluate(AttackContext ctx, AttackOutcome outcome)
        {
            if (NeedsTarget && ctx.ChosenTarget != null && !ctx.ChosenTarget.IsDead)
            {
                outcome.AddHit(ctx.ChosenTarget, damageMultiplier, strikes, projectile);
                foreach (var c in ctx.ChosenTarget.Cells()) outcome.Area.Add(c);
                return;
            }
            sorted.Clear();
            foreach (var e in ctx.Enemies) if (!e.IsDead) sorted.Add(e);
            sorted.Sort(Compare);
            for (int i = 0; i < sorted.Count && i < targets; i++)
            {
                outcome.AddHit(sorted[i], damageMultiplier, strikes, projectile);
                foreach (var c in sorted[i].Cells()) outcome.Area.Add(c);
            }
        }

        int Compare(EnemyUnit a, EnemyUnit b)
        {
            switch (priority)
            {
                case Priority.LowestHp: return a.Hp.CompareTo(b.Hp);
                case Priority.NextToAttack:
                    int c = a.Countdown.CompareTo(b.Countdown);
                    return c != 0 ? c : b.Spec.Attack.CompareTo(a.Spec.Attack);
                default: return b.Hp.CompareTo(a.Hp);
            }
        }
    }
}
