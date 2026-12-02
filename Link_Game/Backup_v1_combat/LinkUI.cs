using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>Petits utilitaires pour construire l'interface uGUI par code (formes générées, textes, images).</summary>
    public static class LinkUI
    {
        static Font font;
        static Sprite rounded, circle, diamond, triangle, square;

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>Carré à coins arrondis, 9-slice (utiliser Image.Type.Sliced).</summary>
        public static Sprite Rounded => rounded != null ? rounded : rounded = MakeSprite(64, 16, (x, y) => RoundedRect(x, y, 64, 16));
        public static Sprite Circle => circle != null ? circle : circle = MakeSprite(128, 0, (x, y) => (new Vector2(x, y) - new Vector2(64, 64)).magnitude <= 62f);
        public static Sprite Diamond => diamond != null ? diamond : diamond = MakeSprite(64, 0, (x, y) => Mathf.Abs(x - 32) + Mathf.Abs(y - 32) <= 30f);
        public static Sprite Triangle => triangle != null ? triangle : triangle = MakeSprite(64, 0, (x, y) => y >= 6 && y <= 58 && Mathf.Abs(x - 32) <= (58 - y) * 0.56f);
        public static Sprite Square => square != null ? square : square = MakeSprite(8, 0, (x, y) => true);

        static Sprite ring, heart;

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

        public static Sprite GlyphFor(LinkColor c)
        {
            switch (c)
            {
                case LinkColor.Red: return Triangle;
                case LinkColor.Blue: return Circle;
                case LinkColor.Green: return Diamond;
                default: return Rounded;
            }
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
            {
                for (int x = 0; x < size; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                            if (inside(x + (sx + 0.5f) / ss, y + (sy + 0.5f) / ss)) hits++;
                    byte a = (byte)(255 * hits / (ss * ss));
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        // ---------------------------------------------------------------- création d'éléments

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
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
            if (sprite != null && sprite.border != Vector4.zero) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        public static Text NewText(string name, Transform parent, string content, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold)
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
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.6f);
            shadow.effectDistance = new Vector2(2, -2);
            return t;
        }

        public static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
    }
}
