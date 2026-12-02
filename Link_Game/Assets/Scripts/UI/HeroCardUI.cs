using System;
using UnityEngine;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>Carte de héros réutilisable (invocation, collection, équipe).</summary>
    public static class HeroCardUI
    {
        /// <param name="owned">null = héros non possédé (affiché sans niveau).</param>
        public static RectTransform Create(Transform parent, HeroData data, OwnedHero owned, Vector2 size, Action onClick = null, string badge = null)
        {
            var rarityColor = Palette.RarityColor(data.rarity);
            var frame = LinkUI.NewImage("Hero " + data.displayName, parent, LinkUI.Rounded, rarityColor, raycast: onClick != null);
            var rt = frame.rectTransform;
            rt.sizeDelta = size;
            if (onClick != null)
            {
                var b = frame.gameObject.AddComponent<Button>();
                b.targetGraphic = frame;
                b.onClick.AddListener(() => onClick());
            }

            var inner = LinkUI.NewImage("Inner", rt, LinkUI.Rounded, Palette.Panel);
            LinkUI.Stretch(inner.rectTransform, 6f);

            float tokenSize = Mathf.Min(size.x * 0.62f, size.y * 0.45f);
            var token = LinkUI.HeroToken(inner.rectTransform, data.element, data.heroClass, data.Portrait, tokenSize);
            token.anchorMin = token.anchorMax = new Vector2(0.5f, 1f);
            token.anchoredPosition = new Vector2(0, -tokenSize * 0.5f - 14f);

            int stars = owned != null ? owned.stars : Progression.BaseStars(data.rarity);
            float starSize = Mathf.Min(30f, (size.x - 20f) / Progression.MaxStars);
            int transcend = owned != null ? owned.transcend : 0;
            var starRow = LinkUI.Stars(inner.rectTransform, stars, starSize, Palette.Gold, transcend, Palette.Transcend);
            starRow.anchorMin = starRow.anchorMax = new Vector2(0.5f, 1f);
            starRow.pivot = new Vector2(0.5f, 0.5f);
            starRow.anchoredPosition = new Vector2(0, -tokenSize - 30f);
            if (owned != null && owned.awakenPlus > 0) PlusBadge(starRow, owned.awakenPlus, starSize);

            var name = LinkUI.NewText("Name", inner.rectTransform, data.displayName, Mathf.RoundToInt(Mathf.Clamp(size.x * 0.13f, 22f, 34f)), Palette.Text);
            LinkUI.Place(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 58), new Vector2(size.x - 10, 40));

            string sub = owned != null ? $"Nv {owned.level}  •  {GameText.ClassName(data.heroClass)}" : GameText.RarityName(data.rarity);
            var info = LinkUI.NewText("Info", inner.rectTransform, sub, Mathf.RoundToInt(Mathf.Clamp(size.x * 0.09f, 18f, 26f)), Palette.MutedText, TextAnchor.MiddleCenter, FontStyle.Normal);
            LinkUI.Place(info.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 24), new Vector2(size.x - 10, 30));

            if (!string.IsNullOrEmpty(badge))
            {
                var b = LinkUI.NewImage("Badge", rt, LinkUI.Rounded, Palette.Accent);
                LinkUI.Place(b.rectTransform, new Vector2(1f, 1f), new Vector2(-50, -22), new Vector2(110, 40));
                var bt = LinkUI.NewText("Text", b.rectTransform, badge, 22, Color.white);
                LinkUI.Stretch(bt.rectTransform);
            }
            return rt;
        }

        /// <summary>« +N » à droite d'une rangée d'étoiles (éveil au-delà de 6★).</summary>
        public static void PlusBadge(RectTransform starRow, int plus, float starSize)
        {
            var t = LinkUI.NewText("Plus", starRow, "+" + plus, Mathf.RoundToInt(starSize * 0.9f), Palette.Gold);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(2f, 0f);
            rt.sizeDelta = new Vector2(starSize * 1.6f, starSize * 1.2f);
            t.alignment = TextAnchor.MiddleLeft;
        }
    }
}
