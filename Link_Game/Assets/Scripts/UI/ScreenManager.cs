using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>
    /// Gère les écrans : création paresseuse, mise en cache, un seul écran actif à la fois.
    /// Les écrans inactifs sont désactivés (aucun coût de rendu ni d'Update).
    /// </summary>
    public class ScreenManager
    {
        readonly RectTransform root;
        readonly Dictionary<Type, UIScreen> screens = new Dictionary<Type, UIScreen>();

        public UIScreen Current { get; private set; }

        public ScreenManager(RectTransform root) { this.root = root; }

        public T Show<T>(object args = null) where T : UIScreen
        {
            var screen = Get<T>();
            if (Current != null && Current != screen)
            {
                Current.OnHide();
                Current.gameObject.SetActive(false);
            }
            Current = screen;
            screen.gameObject.SetActive(true);
            screen.transform.SetAsLastSibling();
            screen.OnShow(args);
            return screen;
        }

        public T Get<T>() where T : UIScreen
        {
            if (screens.TryGetValue(typeof(T), out var existing)) return (T)existing;

            var rt = LinkUI.NewRect(typeof(T).Name, root);
            LinkUI.Stretch(rt);
            rt.gameObject.AddComponent<Canvas>();          // Canvas imbriqué = reconstruction isolée
            rt.gameObject.AddComponent<GraphicRaycaster>();
            var screen = rt.gameObject.AddComponent<T>();
            screens[typeof(T)] = screen;
            screen.EnsureBuilt();
            rt.gameObject.SetActive(false);
            return screen;
        }
    }
}
