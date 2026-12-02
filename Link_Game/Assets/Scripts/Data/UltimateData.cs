using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Ultime d'un héros (asset partageable : plusieurs héros d'une même classe peuvent avoir le même).
    /// La jauge se remplit d'une charge par case parcourue + un peu à chaque fin de round
    /// (voir <see cref="LinkRules.UltimateCharge"/>) ; elle est gardée d'un round à l'autre.
    /// Quand elle est pleine, toucher la carte du héros en combat déclenche l'ultime.
    /// Les effets réutilisent les <see cref="AttackPattern"/> : dégâts de base = ATK du héros (sans bonus de chemin).
    /// </summary>
    [CreateAssetMenu(menuName = "Link Game/Ultime", fileName = "Ultimate_New")]
    public class UltimateData : ScriptableObject
    {
        public string displayName = "Ultime";
        [TextArea(2, 4)] public string description;
        public List<AttackPattern> effects = new List<AttackPattern>();

        /// <summary>Un effet frappe UNE cible choisie par le joueur : il faut toucher un ennemi après la carte.</summary>
        public bool NeedsTarget
        {
            get
            {
                foreach (var fx in effects)
                    if (fx is TargetAttack t && t.NeedsTarget) return true;
                return false;
            }
        }
    }
}
