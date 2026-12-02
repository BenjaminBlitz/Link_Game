using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>
    /// Fabrique d'interface uGUI par code : formes générées (aucun asset requis), textes, boutons, listes défilantes,
    /// jetons de héros, aperçus de carte. Toutes les formes sont créées une seule fois puis partagées.
    /// Quand tu auras tes sprites, remplace simplement les sprites générés ici ou dans les HeroData.
    /// </summary>
    public static class LinkUI
    {
        static Font font;
        static Sprite rounded, circle, square, ring, heart, star, diamond;

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        // ------------------------------------------------------------------ formes générées

        /// <summary>Carré à coins arrondis, 9-slice (Image.Type.Sliced).</summary>
        public static Sprite Rounded => rounded != null ? rounded : rounded = MakeSprite(64, 16, (x, y) => RoundedRect(x, y, 64, 16));
        public static Sprite Circle => circle != null ? circle : circle = MakeSprite(128, 0, (x, y) => (new Vector2(x, y) - new Vector2(64, 64)).magnitude <= 62f);
        public static Sprite Square => square != null ? square : square = MakeSprite(8, 0, (x, y) => true);
        public static Sprite Diamond => diamond != null ? diamond : diamond = MakeSprite(64, 0, (x, y) => Mathf.Abs(x - 32) + Mathf.Abs(y - 32) <= 30f);

        /// <summary>Anneau blanc (cercle d'arrivée d'un héros).</summary>
        public static Sprite Ring => ring != null ? ring : ring = MakeSprite(128, 0, (x, y) =>
        {
            float d = (new Vector2(x, y) - new Vector2(64, 64)).magnitude;
            return d <= 60f && d >= 49f;
        });

        public static Sprite Heart => heart != null ? heart : heart = MakeSprite(128, 0, (x, y) =>
        {
            float u = (x - 64f) / 46f, v = (y - 58f) / 46f;
            float a = u * u + v * v - 1f;
            return a * a * a - u * u * v * v * v <= 0f;
        });

        /// <summary>Étoile à 5 branches.</summary>
        public static Sprite Star => star != null ? star : star = MakeSprite(64, 0, (x, y) => InStar(x - 32f, y - 32f, 30f, 12.5f));

        static bool InStar(float px, float py, float outer, float inner)
        {
            // Point dans un polygone étoilé (10 sommets) par la règle pair-impair.
            bool inside = false;
            for (int i = 0, j = 9; i < 10; j = i++)
            {
                float ai = Mathf.PI / 2f + i * Mathf.PI / 5f, aj = Mathf.PI / 2f + j * Mathf.PI / 5f;
                float ri = i % 2 == 0 ? outer : inner, rj = j % 2 == 0 ? outer : inner;
                float xi = Mathf.Cos(ai) * ri, yi = Mathf.Sin(ai) * ri, xj = Mathf.Cos(aj) * rj, yj = Mathf.Sin(aj) * rj;
                if ((yi > py) != (yj > py) && px < (xj - xi) * (py - yi) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }

        static bool RoundedRect(float x, float y, int size, float r)
        {
            float cx = Mathf.Clamp(x, r, size - r);
            float cy = Mathf.Clamp(y, r, size - r);
            return (new Vector2(x, y) - new Vector2(cx, cy)).magnitude <= r;
        }

        /// <summary>Génère une forme blanche anti-aliasée (sur-échantillonnage 4x4).</summary>
        static Sprite MakeSprite(int size, int border, Func<float, float, bool> inside)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size];
            const int ss = 4;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                            if (inside(x + (sx + 0.5f) / ss, y + (sy + 0.5f) / ss)) hits++;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * hits / (ss * ss)));
                }
            tex.SetPixels32(pixels);
            tex.Apply(false, true); // makeNoLongerReadable : libère la copie CPU de la texture
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        // ------------------------------------------------------------------ éléments de base

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Image NewImage(string name, Transform parent, Sprite sprite, Color color, bool raycast = false)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            return img;
        }

        public static Text NewText(string name, Transform parent, string content, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold, bool shadow = true)
        {
            var rt = NewRect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (shadow)
            {
                var s = rt.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0, 0, 0, 0.6f);
                s.effectDistance = new Vector2(2, -2);
            }
            return t;
        }

        /// <summary>Texte multi-ligne qui revient à la ligne dans sa zone.</summary>
        public static Text NewParagraph(string name, Transform parent, string content, int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var t = NewText(name, parent, content, size, color, anchor, FontStyle.Normal, shadow: false);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        public static Button NewButton(string name, Transform parent, string label, Color color, UnityAction onClick, int fontSize = 40)
        {
            var img = NewImage(name, parent, Rounded, color, raycast: true);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.8f);
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);
            var text = NewText("Label", img.rectTransform, label, fontSize, Color.white);
            Stretch(text.rectTransform, 6f);
            return btn;
        }

        public static void SetButtonLabel(Button b, string label)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.text = label;
        }

        // ------------------------------------------------------------------ mise en page

        public static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>Étire avec des marges distinctes (gauche, bas, droite, haut).</summary>
        public static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        /// <summary>Hauteur préférée pour un élément placé dans un LayoutGroup.</summary>
        public static LayoutElement SetPreferred(Component c, float height, float width = -1f)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            if (width > 0) { le.preferredWidth = width; le.minWidth = width; }
            return le;
        }

        /// <summary>
        /// Liste défilante verticale. RectMask2D (moins coûteux qu'un Mask à stencil) et contenu auto-dimensionné.
        /// </summary>
        public static ScrollRect NewScrollList(string name, Transform parent, out RectTransform content, float spacing = 16f, int padding = 16)
        {
            var root = NewImage(name, parent, Square, new Color(0, 0, 0, 0), raycast: true);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            root.gameObject.AddComponent<RectMask2D>();

            content = NewRect("Content", root.rectTransform);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = root.rectTransform;
            scroll.content = content;
            return scroll;
        }

        public static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        // ------------------------------------------------------------------ composants de jeu

        /// <summary>Jeton rond de héros (couleur d'élément + initiale de classe, ou sprite si fourni).</summary>
        public static RectTransform HeroToken(Transform parent, LinkColor element, HeroClass heroClass, Sprite sprite, float size)
        {
            var col = Palette.Element(element);
            var root = NewRect("Token", parent);
            root.sizeDelta = Vector2.one * size;
            var border = NewImage("Border", root, Circle, Palette.Darken(col, 0.55f));
            Stretch(border.rectTransform);
            var body = NewImage("Body", root, Circle, Palette.Lighten(col));
            Stretch(body.rectTransform, size * 0.06f);
            if (sprite != null)
            {
                var icon = NewImage("Sprite", root, sprite, Color.white);
                icon.preserveAspect = true;
                Stretch(icon.rectTransform, size * 0.05f);
            }
            else
            {
                var letter = NewText("Letter", root, GameText.ClassName(heroClass).Substring(0, 1), Mathf.RoundToInt(size * 0.48f), Palette.Darken(col, 0.5f));
                Stretch(letter.rectTransform);
            }
            return root;
        }

        /// <summary>
        /// Croix faite de deux barres : « + » (soin) ou « × » si <paramref name="diagonal"/> (bouton fermer).
        /// Le parent n'a pas d'Image : on peut colorer les barres via le CanvasGroup / les enfants.
        /// </summary>
        public static RectTransform Cross(Transform parent, float size, float thickness, Color color, bool diagonal = false)
        {
            var root = NewRect("Cross", parent);
            root.sizeDelta = Vector2.one * size;
            for (int i = 0; i < 2; i++)
            {
                var bar = NewImage("Bar", root, Square, color);
                Place(bar.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, thickness));
                bar.rectTransform.localRotation = Quaternion.Euler(0, 0, (diagonal ? 45f : 0f) + i * 90f);
            }
            return root;
        }

        /// <summary>Rangée d'étoiles.</summary>
        public static RectTransform Stars(Transform parent, int count, float size, Color color) =>
            Stars(parent, count, size, color, 0, color);

        /// <summary>Rangée d'étoiles dont les <paramref name="highlighted"/> premières prennent <paramref name="highlightColor"/> (transcendance).</summary>
        public static RectTransform Stars(Transform parent, int count, float size, Color color, int highlighted, Color highlightColor)
        {
            var row = NewRect("Stars", parent);
            row.sizeDelta = new Vector2(count * size, size);
            for (int i = 0; i < count; i++)
            {
                var s = NewImage("Star", row, Star, i < highlighted ? highlightColor : color);
                s.rectTransform.anchorMin = s.rectTransform.anchorMax = new Vector2(0, 0.5f);
                s.rectTransform.pivot = new Vector2(0, 0.5f);
                s.rectTransform.anchoredPosition = new Vector2(i * size, 0);
                s.rectTransform.sizeDelta = Vector2.one * size;
            }
            return row;
        }

        /// <summary>Petit aperçu d'une carte (cases de sol / zones noires).</summary>
        public static RectTransform MapPreview(Transform parent, string layout, float maxSize)
        {
            var lines = LinkBoard.ParseLines(layout);
            int h = lines.Count, w = 0;
            foreach (var l in lines) w = Mathf.Max(w, l.Length);
            float cell = Mathf.Floor(maxSize / Mathf.Max(w, h));
            var root = NewImage("MapPreview", parent, Rounded, Palette.Hole);
            root.rectTransform.sizeDelta = new Vector2(w * cell + 12, h * cell + 12);
            for (int row = 0; row < h; row++)
                for (int x = 0; x < w; x++)
                {
                    if (x >= lines[row].Length || !LinkBoard.IsFloorChar(lines[row][x])) continue;
                    var c = NewImage("C", root.rectTransform, Square, (x + row) % 2 == 0 ? Palette.FloorA : Palette.FloorB);
                    c.rectTransform.anchorMin = c.rectTransform.anchorMax = new Vector2(0, 1);
                    c.rectTransform.pivot = new Vector2(0, 1);
                    c.rectTransform.anchoredPosition = new Vector2(6 + x * cell, -6 - row * cell);
                    c.rectTransform.sizeDelta = Vector2.one * (cell - 2);
                }
            return root.rectTransform;
        }
    }
}
