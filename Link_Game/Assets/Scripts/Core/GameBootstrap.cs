using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>
    /// Point d'entrée unique du jeu (seul composant à mettre dans la scène).
    /// Ordre : réglages mobile → base de données → sauvegarde → interface (écrans + popups) → Hub.
    /// Toute l'application tient dans une seule scène : les écrans sont activés/désactivés, jamais rechargés.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class GameBootstrap : MonoBehaviour
    {
        [Tooltip("Optionnel. Sinon : Resources/GameDatabase, sinon contenu par défaut généré en mémoire.")]
        [SerializeField] GameDatabase database = null;
        [Tooltip("Images par seconde visées (60 = fluide, 30 = économie de batterie).")]
        [SerializeField] int targetFrameRate = 60;

        SaveManager save;
        PopupManager popups;
        GameDatabase db;
        RectTransform uiRoot;
        static GameBootstrap instance;

        /// <summary>
        /// Filet de sécurité : si la scène ne contient pas de GameBootstrap (script manquant, mauvaise scène…),
        /// on en crée un au lancement pour que le jeu démarre quand même.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureBootstrapExists()
        {
            if (instance != null || FindAnyObjectByType<GameBootstrap>() != null) return;
            Debug.LogWarning("[Link Game] Aucun GameBootstrap dans la scène : création automatique. " +
                             "Utilise « Link Game > Installer le jeu dans la scène ouverte » pour l'ajouter durablement.");
            new GameObject("Game (auto)").AddComponent<GameBootstrap>();
        }

        void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            ConfigurePlatform();
            EnsureEventSystem();

            // Une seule lecture de Resources : la base, qui charge tous les héros / attaques / niveaux via ses références.
            db = database != null ? database : Resources.Load<GameDatabase>(GameDatabase.ResourcePath);
            if (db == null || db.heroes.Count == 0)
            {
                // Base absente ou vide (pas encore migrée) : contenu par défaut en mémoire, le jeu reste jouable.
                if (db != null) Debug.LogWarning("[Link Game] GameDatabase vide : contenu par défaut utilisé. Menu « Link Game > Migrer le contenu en assets ».");
                db = DefaultContent.CreateDatabase();
            }
            db.BuildIndex();
            SpriteLibrary.ApplyTo(db); // complète seulement les sprites manquants (rien à charger si tout est déjà assigné)

            save = new SaveManager();
            save.Load(db);
            StartUI();
        }

        void StartUI()
        {
            uiRoot = BuildUIRoot(out var screensRoot, out popups);
            Game.Init(db, save, new ScreenManager(screensRoot), popups);
            Game.Screens.Show<HubScreen>();
        }

        /// <summary>
        /// Efface la progression et repart d'une partie neuve, sans relancer l'application :
        /// l'interface est détruite puis reconstruite (aucun écran ne garde d'anciennes données).
        /// </summary>
        public static void ResetEverything()
        {
            if (instance == null) return;
            var old = instance.uiRoot;
            if (old != null)
            {
                old.gameObject.SetActive(false); // invisible tout de suite, détruit en fin de frame
                Destroy(old.gameObject);
            }
            GameEvents.Clear();
            instance.save.ResetToNewGame(instance.db);
            instance.StartUI();
            Debug.Log("[Link Game] Progression réinitialisée.");
        }

        void ConfigurePlatform()
        {
            Application.targetFrameRate = targetFrameRate;
            QualitySettings.vSyncCount = 0;               // sinon targetFrameRate est ignoré sur certains appareils
            Screen.sleepTimeout = SleepTimeout.NeverSleep; // l'écran ne s'éteint pas pendant une partie
            if (Application.isMobilePlatform) Screen.orientation = ScreenOrientation.Portrait;
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            go.GetComponent<EventSystem>().pixelDragThreshold = 8;
        }

        RectTransform BuildUIRoot(out RectTransform screensRoot, out PopupManager popupManager)
        {
            var go = new GameObject("UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false; // coûteux, inutile ici
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // la zone 1080x1920 est toujours visible
            var root = (RectTransform)go.transform;

            var bg = LinkUI.NewImage("Background", root, LinkUI.Square, Palette.Background);
            LinkUI.Stretch(bg.rectTransform);

            screensRoot = LinkUI.NewRect("Screens", root);
            LinkUI.Stretch(screensRoot);
            screensRoot.gameObject.AddComponent<SafeArea>(); // évite l'encoche et la barre de gestes

            // Dialogues : au-dessus des écrans, sous les popups.
            var dialogueRoot = LinkUI.NewRect("Dialogues", root);
            LinkUI.Stretch(dialogueRoot);
            var dialogueCanvas = dialogueRoot.gameObject.AddComponent<Canvas>();
            dialogueCanvas.overrideSorting = true;
            dialogueCanvas.sortingOrder = 50;
            dialogueRoot.gameObject.AddComponent<GraphicRaycaster>();
            dialogueRoot.gameObject.AddComponent<SafeArea>();
            Game.Dialogue = dialogueRoot.gameObject.AddComponent<DialogueManager>();

            var popupRoot = LinkUI.NewRect("Popups", root);
            LinkUI.Stretch(popupRoot);
            var popupCanvas = popupRoot.gameObject.AddComponent<Canvas>();
            popupCanvas.overrideSorting = true;
            popupCanvas.sortingOrder = 100;
            popupRoot.gameObject.AddComponent<GraphicRaycaster>();
            popupManager = popupRoot.gameObject.AddComponent<PopupManager>();
            return root;
        }

        void Update()
        {
            // Bouton retour Android (= Échap sur PC) : ferme la popup du dessus, sinon délègue à l'écran.
            if (popups == null) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (!popups.CloseTop()) Game.Screens.Current?.OnBack();
            }
        }

        void LateUpdate() => save?.Flush(); // au plus une écriture par frame, seulement si nécessaire

        void OnApplicationPause(bool paused)
        {
            if (paused) save?.SaveNow(); // sur mobile, l'app peut être tuée en arrière-plan sans OnApplicationQuit
        }

        void OnApplicationQuit() => save?.SaveNow();

        void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            GameEvents.Clear();
        }
    }
}
