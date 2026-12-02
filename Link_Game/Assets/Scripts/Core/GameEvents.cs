using System;

namespace LinkGame
{
    /// <summary>
    /// Événements globaux : l'interface s'y abonne pour se mettre à jour seulement quand c'est nécessaire
    /// (au lieu de tout rafraîchir à chaque frame — important pour la batterie sur téléphone).
    /// </summary>
    public static class GameEvents
    {
        public static event Action WalletChanged;
        public static event Action HeroesChanged;
        public static event Action TeamChanged;
        public static event Action ProgressChanged;

        public static void RaiseWallet() => WalletChanged?.Invoke();
        public static void RaiseHeroes() => HeroesChanged?.Invoke();
        public static void RaiseTeam() => TeamChanged?.Invoke();
        public static void RaiseProgress() => ProgressChanged?.Invoke();

        /// <summary>Remise à zéro (utile si on recharge le jeu sans relancer le domaine).</summary>
        public static void Clear()
        {
            WalletChanged = null;
            HeroesChanged = null;
            TeamChanged = null;
            ProgressChanged = null;
        }
    }
}
