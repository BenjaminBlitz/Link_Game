namespace LinkGame
{
    /// <summary>
    /// Point d'accès central aux managers (service locator minimal), initialisé par <see cref="GameBootstrap"/>.
    /// Exemple : <c>Game.Player.gold</c>, <c>Game.Screens.Show&lt;HubScreen&gt;()</c>, <c>Game.Popups.Message(...)</c>.
    /// </summary>
    public static class Game
    {
        public static GameDatabase Data { get; private set; }
        public static SaveManager Save { get; private set; }
        public static ScreenManager Screens { get; private set; }
        public static PopupManager Popups { get; private set; }
        /// <summary>Dialogues (texte en bas de l'écran, personnages à gauche / à droite).</summary>
        public static DialogueManager Dialogue { get; internal set; }

        public static PlayerData Player => Save.Data;
        public static bool IsReady => Data != null && Save != null;

        internal static void Init(GameDatabase data, SaveManager save, ScreenManager screens, PopupManager popups)
        {
            Data = data;
            Save = save;
            Screens = screens;
            Popups = popups;
        }
    }
}
