using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>Onglet Donjons : farm de matériaux d'amélioration, paliers de difficulté débloqués un par un.</summary>
    public class DungeonPanel : HubPanel
    {
        RectTransform list;
        readonly Dictionary<DungeonData, int> selectedTier = new Dictionary<DungeonData, int>();
        bool dirty = true;

        protected override void OnBuild()
        {
            Title("Donjons", "Farme les matériaux pour monter le niveau et éveiller tes héros.");
            var scroll = LinkUI.NewScrollList("Dungeons", Root, out list, 18f, 24);
            LinkUI.Stretch((RectTransform)scroll.transform, 0f, 0f, 0f, 160f);
            GameEvents.ProgressChanged += MarkDirty;
            GameEvents.WalletChanged += MarkDirty;
        }

        void OnDestroy()
        {
            GameEvents.ProgressChanged -= MarkDirty;
            GameEvents.WalletChanged -= MarkDirty;
        }

        void MarkDirty() => dirty = true;

        public override void OnOpen()
        {
            if (!dirty) return;
            dirty = false;
            Rebuild();
        }

        void Rebuild()
        {
            LinkUI.ClearChildren(list);
            foreach (var d in Game.Data.dungeons)
                if (d != null) DungeonRow(d);
        }

        void DungeonRow(DungeonData d)
        {
            int maxTier = DungeonService.MaxPlayableTier(d);
            if (!selectedTier.TryGetValue(d, out int tier) || tier > maxTier) tier = maxTier;
            selectedTier[d] = tier;

            var theme = Palette.Element(d.theme);
            var row = LinkUI.NewImage("Dungeon " + d.Id, list, LinkUI.Rounded, Palette.Panel);
            LinkUI.SetPreferred(row, 300);
            var band = LinkUI.NewImage("Band", row.rectTransform, LinkUI.Rounded, theme);
            band.rectTransform.anchorMin = new Vector2(0, 0);
            band.rectTransform.anchorMax = new Vector2(0, 1);
            band.rectTransform.pivot = new Vector2(0, 0.5f);
            band.rectTransform.sizeDelta = new Vector2(18, -20);
            band.rectTransform.anchoredPosition = new Vector2(10, 0);

            var name = LinkUI.NewText("Name", row.rectTransform, d.displayName, 42, Palette.Lighten(theme, 0.3f), TextAnchor.MiddleLeft);
            LinkUI.Stretch(name.rectTransform, 50f, 220f, 30f, 20f);
            var desc = LinkUI.NewParagraph("Desc", row.rectTransform, d.description, 28, Palette.MutedText, TextAnchor.UpperLeft);
            LinkUI.Stretch(desc.rectTransform, 50f, 140f, 30f, 85f);
            var reward = LinkUI.NewText("Reward", row.rectTransform,
                $"Palier {tier} : {d.RewardFor(tier).Describe()}   •   ennemis nv {d.EnemyLevel(tier)}", 28, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Normal);
            LinkUI.Stretch(reward.rectTransform, 50f, 100f, 30f, 150f);
            var best = LinkUI.NewText("Best", row.rectTransform, $"Meilleur palier : {DungeonService.HighestCleared(d)} / {d.tiers}", 26, Palette.MutedText, TextAnchor.MiddleLeft, FontStyle.Normal);
            LinkUI.Stretch(best.rectTransform, 50f, 20f, 500f, 230f);

            var minus = LinkUI.NewButton("Minus", row.rectTransform, "‹", Palette.PanelLight, () => ChangeTier(d, -1), 48);
            LinkUI.Place((RectTransform)minus.transform, new Vector2(1f, 0f), new Vector2(-500, 60), new Vector2(80, 80));
            var tierText = LinkUI.NewText("Tier", row.rectTransform, $"Palier {tier}", 32, Palette.Text);
            LinkUI.Place(tierText.rectTransform, new Vector2(1f, 0f), new Vector2(-390, 60), new Vector2(140, 80));
            var plus = LinkUI.NewButton("Plus", row.rectTransform, "›", Palette.PanelLight, () => ChangeTier(d, +1), 48);
            LinkUI.Place((RectTransform)plus.transform, new Vector2(1f, 0f), new Vector2(-280, 60), new Vector2(80, 80));
            minus.interactable = tier > 1;
            plus.interactable = tier < maxTier;

            var enter = LinkUI.NewButton("Enter", row.rectTransform, "Entrer", Palette.Accent, () =>
                Game.Screens.Show<BattleScreen>(DungeonService.BuildRequest(d, selectedTier[d])), 36);
            LinkUI.Place((RectTransform)enter.transform, new Vector2(1f, 0f), new Vector2(-120, 60), new Vector2(200, 90));
        }

        void ChangeTier(DungeonData d, int delta)
        {
            selectedTier[d] = Mathf.Clamp(selectedTier[d] + delta, 1, DungeonService.MaxPlayableTier(d));
            Rebuild();
        }
    }
}
