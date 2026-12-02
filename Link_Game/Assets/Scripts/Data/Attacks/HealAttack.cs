using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Soigne l'équipe :
    ///  - <see cref="healRatio"/> : fraction des dégâts de base du héros (grandit avec le chemin et les liens) ;
    ///  - <see cref="partyHpRatio"/> : fraction des PV max de l'équipe (pratique pour les ultimes).
    /// </summary>
    [CreateAssetMenu(menuName = "Link Game/Attaques/Soin d'équipe", fileName = "Attack_Heal")]
    public class HealAttack : AttackPattern
    {
        [Min(0f)] public float healRatio = 1.5f;
        [Range(0f, 1f)] public float partyHpRatio = 0f;

        public override void Evaluate(AttackContext ctx, AttackOutcome outcome)
        {
            outcome.HealRatio += healRatio;
            outcome.HealPartyRatio += partyHpRatio;
        }
    }
}
