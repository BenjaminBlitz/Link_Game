using UnityEngine;

namespace LinkGame
{
    /// <summary>Frappe TOUS les ennemis de la carte (ultimes de mage : « 150 % à tout le monde »).</summary>
    [CreateAssetMenu(menuName = "Link Game/Attaques/Toute la carte (ultime)", fileName = "Attack_All")]
    public class AllEnemiesAttack : AttackPattern
    {
        [Min(0f)] public float damageMultiplier = 1.5f;

        public override void Evaluate(AttackContext ctx, AttackOutcome outcome)
        {
            foreach (var p in ctx.Board.Floor) outcome.Area.Add(p);
            foreach (var e in ctx.Enemies) outcome.AddHit(e, damageMultiplier);
        }
    }
}
