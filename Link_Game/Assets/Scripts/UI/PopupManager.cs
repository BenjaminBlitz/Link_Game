using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>
    /// Fenêtres modales (message, confirmation, contenu personnalisé) + toasts.
    /// Vit sur son propre Canvas, au-dessus de tous les écrans. Plusieurs popups peuvent s'empiler.
    /// </summary>
    public class PopupManager : MonoBehaviour
    {
        public class Popup
        {
            public GameObject Root;
            public RectTransform Panel;
            /// <summary>Zone de contenu libre (entre le titre et les boutons).</summary>
            public RectTransform Body;
            public RectTransform Buttons;
            public Text Title;
            public Action OnClosed;
            /// <summary>false = seul un bouton de la fenêtre peut la fermer (ni clic extérieur, ni bouton retour).</summary>
            public bool Dismissable = true;
        }

        readonly List<Popup> stack = new List<Popup>();
        Text toastText;
        CanvasGroup toastGroup;
        Coroutine toastRoutine;

        public bool HasOpen => stack.Count > 0;

        void Awake()
        {
            var toast = LinkUI.NewRect("Toast", transform);
            LinkUI.Place(toast, new Vector2(0.5f, 0.5f), new Vector2(0, 600), new Vector2(980, 110));
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            var bg = LinkUI.NewImage("Bg", toast, LinkUI.Rounded, new Color(0, 0, 0, 0.8f));
            LinkUI.Stretch(bg.rectTransform);
            toastText = LinkUI.NewText("Text", toast, "", 38, Palette.Text);
            LinkUI.Stretch(toastText.rectTransform, 12f);
        }

        /// <summary>Ouvre une popup vide : remplis <see cref="Popup.Body"/> et ajoute des boutons.</summary>
        /// <param name="closeCross">Ajoute une croix de fermeture en haut à droite.</param>
        /// <param name="dismissOnOutside">Toucher en dehors de la fenêtre la ferme (comportement mobile habituel).
        /// À désactiver pour les fenêtres qui exigent un choix (résultat de combat…).</param>
        public Popup Open(string title, float width = 960f, float height = 1000f, bool closeCross = false, bool dismissOnOutside = true)
        {
            // Racine → [fond assombri, fenêtre] : la fenêtre est SŒUR du fond (pas enfant), sinon un clic
            // sur la fenêtre remonterait jusqu'au bouton du fond et la fermerait.
            var root = LinkUI.NewRect("Popup " + title, transform);
            LinkUI.Stretch(root);
            var dim = LinkUI.NewImage("Dim", root, LinkUI.Square, new Color(0, 0, 0, 0.7f), raycast: true);
            LinkUI.Stretch(dim.rectTransform);

            var panel = LinkUI.NewImage("Panel", root, LinkUI.Rounded, Palette.Panel, raycast: true);
            LinkUI.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));
            var outline = panel.gameObject.AddComponent<Outline>();
            outline.effectColor = Palette.PanelLight;
            outline.effectDistance = new Vector2(4, -4);

            var titleText = LinkUI.NewText("Title", panel.rectTransform, title, 56, Palette.Gold);
            LinkUI.Place(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(width - 40, 90));

            var body = LinkUI.NewRect("Body", panel.rectTransform);
            LinkUI.Stretch(body, 30f, 150f, 30f, 120f);

            var buttons = LinkUI.NewRect("Buttons", panel.rectTransform);
            buttons.anchorMin = new Vector2(0, 0);
            buttons.anchorMax = new Vector2(1, 0);
            buttons.pivot = new Vector2(0.5f, 0);
            buttons.offsetMin = new Vector2(30, 30);
            buttons.offsetMax = new Vector2(-30, 140);
            var layout = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 20;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            layout.childControlWidth = true;
            layout.childControlHeight = true;

            var popup = new Popup { Root = root.gameObject, Panel = panel.rectTransform, Body = body, Buttons = buttons, Title = titleText, Dismissable = dismissOnOutside || closeCross };
            if (dismissOnOutside)
            {
                var outside = dim.gameObject.AddComponent<Button>();
                outside.transition = Selectable.Transition.None;
                outside.onClick.AddListener(() => Close(popup));
            }
            if (closeCross)
            {
                var close = LinkUI.NewButton("Close", panel.rectTransform, "", Palette.PanelLight, () => Close(popup));
                LinkUI.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-62, -62), new Vector2(92, 92));
                LinkUI.Cross(close.transform, 50f, 9f, Palette.Text, diagonal: true);
            }
            stack.Add(popup);
            StartCoroutine(PopIn(panel.rectTransform));
            return popup;
        }

        public Button AddButton(Popup p, string label, Color color, Action onClick, bool closeOnClick = true)
        {
            return LinkUI.NewButton(label, p.Buttons, label, color, () =>
            {
                if (closeOnClick) Close(p);
                onClick?.Invoke();
            }, 42);
        }

        public void Close(Popup p)
        {
            if (p == null || !stack.Remove(p)) return;
            Destroy(p.Root);
            p.OnClosed?.Invoke();
        }

        /// <summary>Ferme la popup du dessus (bouton retour). Retourne false s'il n'y en a pas.</summary>
        public bool CloseTop()
        {
            if (stack.Count == 0) return false;
            var top = stack[stack.Count - 1];
            if (top.Dismissable) Close(top); // sinon : retour ignoré, il faut choisir un bouton
            return true;
        }

        public Popup Message(string title, string body, string button = "OK", Action onOk = null, float height = 700f)
        {
            var p = Open(title, 960f, height, dismissOnOutside: onOk == null); // avec une action : il faut valider
            var text = LinkUI.NewParagraph("Text", p.Body, body, 38, Palette.Text, TextAnchor.MiddleCenter);
            LinkUI.Stretch(text.rectTransform);
            AddButton(p, button, Palette.Accent, onOk);
            return p;
        }

        public Popup Confirm(string title, string body, string yes, Action onYes, string no = "Annuler")
        {
            var p = Open(title, 960f, 700f);
            var text = LinkUI.NewParagraph("Text", p.Body, body, 38, Palette.Text, TextAnchor.MiddleCenter);
            LinkUI.Stretch(text.rectTransform);
            AddButton(p, no, Palette.PanelLight, null);
            AddButton(p, yes, Palette.Accent, onYes);
            return p;
        }

        /// <summary>Message court et non bloquant en haut de l'écran.</summary>
        public void Toast(string message)
        {
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(message));
        }

        IEnumerator ToastRoutine(string message)
        {
            toastText.text = message;
            toastGroup.transform.SetAsLastSibling();
            for (float t = 0; t < 0.15f; t += Time.unscaledDeltaTime) { toastGroup.alpha = t / 0.15f; yield return null; }
            toastGroup.alpha = 1f;
            yield return Waits.Seconds(1.6f);
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime) { toastGroup.alpha = 1f - t / 0.3f; yield return null; }
            toastGroup.alpha = 0f;
            toastRoutine = null;
        }

        static IEnumerator PopIn(RectTransform rt)
        {
            for (float t = 0; t < 0.15f; t += Time.unscaledDeltaTime)
            {
                if (rt == null) yield break;
                rt.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, t / 0.15f);
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
        }
    }
}
