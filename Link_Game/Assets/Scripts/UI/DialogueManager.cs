using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>
    /// Affiche un <see cref="DialogueData"/> : bandeau sombre en bas de l'écran (nom + texte qui s'écrit),
    /// un emplacement de personnage à gauche et un à droite (celui qui parle est éclairé, l'autre assombri).
    /// Toucher l'écran : termine la phrase, puis passe à la suivante. « Passer » saute tout le dialogue.
    /// Vit sur son propre Canvas, au-dessus des écrans et sous les popups. Accès : <c>Game.Dialogue.Play(...)</c>.
    /// </summary>
    public class DialogueManager : MonoBehaviour
    {
        const float CharsPerSecond = 45f;
        static readonly Color Dimmed = new Color(0.4f, 0.4f, 0.45f, 1f);

        GameObject root;
        Image leftPortrait, rightPortrait;
        Text nameText, bodyText, hintText;
        DialogueData current;
        Action onDone;
        int index;
        bool typing;
        Coroutine typeRoutine;

        public bool IsPlaying => current != null;

        void Awake()
        {
            var rt = (RectTransform)transform;
            root = LinkUI.NewRect("Dialogue", rt).gameObject;
            LinkUI.Stretch((RectTransform)root.transform);

            // Toute la surface capte les touchers (et bloque le jeu derrière).
            var catcher = LinkUI.NewImage("Catcher", root.transform, LinkUI.Square, new Color(0, 0, 0, 0.25f), raycast: true);
            LinkUI.Stretch(catcher.rectTransform);
            var tap = catcher.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(Advance);

            leftPortrait = Portrait("Left", new Vector2(0f, 0f), new Vector2(200, 560));
            rightPortrait = Portrait("Right", new Vector2(1f, 0f), new Vector2(-200, 560));

            // Bandeau du bas, plus foncé.
            var panel = LinkUI.NewImage("Panel", root.transform, LinkUI.Square, new Color(0.04f, 0.03f, 0.06f, 0.88f));
            var p = panel.rectTransform;
            p.anchorMin = new Vector2(0, 0);
            p.anchorMax = new Vector2(1, 0);
            p.pivot = new Vector2(0.5f, 0);
            p.sizeDelta = new Vector2(0, 400);
            p.anchoredPosition = Vector2.zero;
            var edge = LinkUI.NewImage("Edge", p, LinkUI.Square, Palette.WithAlpha(Palette.Gold, 0.6f));
            edge.rectTransform.anchorMin = new Vector2(0, 1);
            edge.rectTransform.anchorMax = new Vector2(1, 1);
            edge.rectTransform.pivot = new Vector2(0.5f, 1);
            edge.rectTransform.sizeDelta = new Vector2(0, 4);

            nameText = LinkUI.NewText("Name", p, "", 44, Palette.Gold, TextAnchor.MiddleLeft);
            LinkUI.Stretch(nameText.rectTransform, 50f, 320f, 50f, 20f);
            bodyText = LinkUI.NewParagraph("Text", p, "", 40, Palette.Text, TextAnchor.UpperLeft);
            LinkUI.Stretch(bodyText.rectTransform, 50f, 70f, 50f, 95f);
            hintText = LinkUI.NewText("Hint", p, "Touche pour continuer  ›", 26, Palette.MutedText, TextAnchor.MiddleRight, FontStyle.Italic);
            LinkUI.Stretch(hintText.rectTransform, 50f, 18f, 50f, 340f);

            var skip = LinkUI.NewButton("Skip", root.transform, "Passer", Palette.PanelLight, Finish, 30);
            var srt = (RectTransform)skip.transform;
            srt.anchorMin = srt.anchorMax = new Vector2(1f, 0f);
            srt.pivot = new Vector2(1f, 0f);
            srt.anchoredPosition = new Vector2(-30f, 420f);
            srt.sizeDelta = new Vector2(170f, 70f);

            root.SetActive(false);
        }

        Image Portrait(string name, Vector2 anchor, Vector2 pos)
        {
            var img = LinkUI.NewImage(name, root.transform, null, Color.white);
            img.preserveAspect = true;
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = anchor;
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = new Vector2(330, 330);
            img.enabled = false;
            return img;
        }

        /// <summary>Joue un dialogue ; <paramref name="done"/> est appelé à la fin (ou si le dialogue est vide).</summary>
        public void Play(DialogueData dialogue, Action done = null)
        {
            if (dialogue == null || dialogue.lines.Count == 0) { done?.Invoke(); return; }
            current = dialogue;
            onDone = done;
            index = 0;
            leftPortrait.enabled = rightPortrait.enabled = false;
            // Les deux côtés sont présentés dès le début : premier personnage de chaque côté.
            foreach (var line in dialogue.lines)
            {
                var img = line.side == DialogueSide.Left ? leftPortrait : rightPortrait;
                if (img.enabled) continue;
                SetPortrait(img, line.Portrait);
            }
            root.SetActive(true);
            transform.SetAsLastSibling();
            ShowLine();
        }

        void ShowLine()
        {
            var line = current.lines[index];
            var speaking = line.side == DialogueSide.Left ? leftPortrait : rightPortrait;
            var other = speaking == leftPortrait ? rightPortrait : leftPortrait;
            if (line.Portrait != null) SetPortrait(speaking, line.Portrait);
            speaking.color = Color.white;
            speaking.rectTransform.localScale = Vector3.one * 1.06f;
            other.color = Dimmed;
            other.rectTransform.localScale = Vector3.one;

            nameText.alignment = line.side == DialogueSide.Left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            nameText.text = line.Name;
            if (typeRoutine != null) StopCoroutine(typeRoutine);
            typeRoutine = StartCoroutine(TypeText(line.text ?? ""));
        }

        static void SetPortrait(Image img, Sprite sprite)
        {
            if (sprite == null) { img.enabled = false; return; }
            // Planche de personnage : on prend la frame « face, immobile » de la ligne du sprite.
            img.sprite = SheetFrames.IsSheet(sprite) ? SheetFrames.Get(sprite, SheetFrames.RowOf(sprite), 1) : sprite;
            img.enabled = true;
        }

        IEnumerator TypeText(string full)
        {
            typing = true;
            hintText.enabled = false;
            bodyText.text = "";
            float shown = 0f;
            while (shown < full.Length)
            {
                shown += CharsPerSecond * Time.unscaledDeltaTime;
                bodyText.text = full.Substring(0, Mathf.Min(full.Length, Mathf.FloorToInt(shown)));
                yield return null;
            }
            bodyText.text = full;
            typing = false;
            hintText.enabled = true;
            typeRoutine = null;
        }

        void Advance()
        {
            if (current == null) return;
            if (typing)
            {
                // 1er toucher : affiche toute la phrase.
                if (typeRoutine != null) StopCoroutine(typeRoutine);
                typeRoutine = null;
                typing = false;
                bodyText.text = current.lines[index].text;
                hintText.enabled = true;
                return;
            }
            index++;
            if (index >= current.lines.Count) Finish();
            else ShowLine();
        }

        void Finish()
        {
            if (current == null) return;
            if (typeRoutine != null) StopCoroutine(typeRoutine);
            typeRoutine = null;
            current = null;
            root.SetActive(false);
            var done = onDone;
            onDone = null;
            done?.Invoke();
        }

        void Update()
        {
            if (hintText.enabled) hintText.color = Palette.WithAlpha(Palette.MutedText, 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5f));
        }
    }
}
