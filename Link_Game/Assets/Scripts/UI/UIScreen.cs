using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Écran plein (Hub, Combat…). Construit une seule fois à la première ouverture puis réutilisé
    /// (activé / désactivé) : aucun chargement de scène, transitions instantanées sur mobile.
    /// Chaque écran a son propre Canvas imbriqué : modifier un écran ne force pas la reconstruction des autres.
    /// </summary>
    public abstract class UIScreen : MonoBehaviour
    {
        bool built;

        public RectTransform Rect => (RectTransform)transform;

        internal void EnsureBuilt()
        {
            if (built) return;
            built = true;
            Build();
        }

        /// <summary>Crée l'interface de l'écran (appelé une seule fois).</summary>
        protected abstract void Build();

        /// <summary>Appelé à chaque affichage, avec un argument optionnel.</summary>
        public virtual void OnShow(object args) { }

        public virtual void OnHide() { }

        /// <summary>Bouton retour Android / Échap. Retourne true si l'écran l'a géré.</summary>
        public virtual bool OnBack() => false;
    }
}
