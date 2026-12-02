using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>
    /// Onglet Invocation : choix de l'invocation (classique, évènements, éléments), détails (taux, héros mis en avant,
    /// garantie, durée), boutons x1 / x10+1 avec leur prix (tickets puis gemmes, ou jetons), aperçu des héros obtenables.
    /// Le tirage est joué par <see cref="SummonCinematic"/> (portail, silhouettes à révéler, résultats).
    /// </summary>
    public class SummonPanel : HubPanel
    {
        RectTransform tabs, info, poolGrid;
        Text poolLabel;
        RectTransform poolScroll;
        Button singleButton, multiButton, singleMatButton, multiMatButton;
        readonly List<(SummonBanner banner, Button button)> tabButtons = new List<(SummonBanner, Button)>();
        SummonBanner selected;
        bool playing;

        protected override void OnBuild()
        {
            Title("Invocation");
            var top = new Vector2(0.5f, 1f);

            // Onglets des invocations (2 lignes de 4).
            tabs = LinkUI.NewRect("Tabs", Root);
            LinkUI.Place(tabs, top, new Vector2(0, -194), new Vector2(1040, 140));
            var g = tabs.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(250, 64);
            g.spacing = new Vector2(10, 10);
            g.childAlignment = TextAnchor.UpperCenter;
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 4;

            // Détails de l'invocation sélectionnée.
            var box = LinkUI.NewImage("Info", Root, LinkUI.Rounded, Palette.Panel);
            LinkUI.Place(box.rectTransform, top, new Vector2(0, -515), new Vector2(1040, 470));
            info = box.rectTransform;

            singleButton = LinkUI.NewButton("Single", Root, "", Palette.PanelLight, () => Summon(false, SummonPayment.Gems), 34);
            LinkUI.Place((RectTransform)singleButton.transform, top, new Vector2(-262, -830), new Vector2(500, 130));
            multiButton = LinkUI.NewButton("Multi", Root, "", Palette.Accent, () => Summon(true, SummonPayment.Gems), 34);
            LinkUI.Place((RectTransform)multiButton.transform, top, new Vector2(262, -830), new Vector2(500, 130));
            singleMatButton = LinkUI.NewButton("SingleMat", Root, "", Palette.PanelLight, () => Summon(false, SummonPayment.Material), 28);
            LinkUI.Place((RectTransform)singleMatButton.transform, top, new Vector2(-262, -955), new Vector2(500, 90));
            multiMatButton = LinkUI.NewButton("MultiMat", Root, "", Palette.PanelLight, () => Summon(true, SummonPayment.Material), 28);
            LinkUI.Place((RectTransform)multiMatButton.transform, top, new Vector2(262, -955), new Vector2(500, 90));

            poolLabel = LinkUI.NewText("PoolLabel", Root, "", 30, Palette.MutedText);
            var scroll = LinkUI.NewScrollList("Pool", Root, out var content, 0f, 10);
            poolScroll = (RectTransform)scroll.transform;
            poolGrid = LinkUI.NewRect("Grid", content);
            var pg = poolGrid.gameObject.AddComponent<GridLayoutGroup>();
            pg.cellSize = new Vector2(160, 214);
            pg.spacing = new Vector2(10, 10);
            pg.childAlignment = TextAnchor.UpperCenter;
            pg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            pg.constraintCount = 6;

            GameEvents.WalletChanged += OnWalletChanged;
        }

        void OnDestroy() => GameEvents.WalletChanged -= OnWalletChanged;

        void OnWalletChanged()
        {
            if (isActiveAndEnabled && !playing) RefreshButtons();
        }

        public override void OnOpen()
        {
            var banners = Game.Data.ActiveBanners(DateTime.Now);
            if (selected == null || !banners.Contains(selected)) selected = banners.Count > 0 ? banners[0] : null;
            BuildTabs(banners);
            RefreshBanner();
        }

        // ------------------------------------------------------------------ onglets

        static string TabLabel(SummonBanner b)
        {
            switch (b.kind)
            {
                case SummonKind.Classic: return "Classique";
                case SummonKind.Event: return "Évènement";
                default: return b.elementOnly ? b.ElementsLabel() : b.displayName;
            }
        }

        void BuildTabs(List<SummonBanner> banners)
        {
            LinkUI.ClearChildren(tabs);
            tabButtons.Clear();
            foreach (var b in banners)
            {
                var banner = b;
                var button = LinkUI.NewButton("Tab " + b.Id, tabs, TabLabel(b), Palette.PanelLight, () => Select(banner), 26);
                tabButtons.Add((b, button));
            }
        }

        void Select(SummonBanner b)
        {
            selected = b;
            RefreshBanner();
        }

        // ------------------------------------------------------------------ détails

        void RefreshBanner()
        {
            foreach (var (tabBanner, button) in tabButtons)
                ((Image)button.targetGraphic).color = tabBanner == selected ? Palette.Darken(Palette.Element(tabBanner.theme), 0.15f) : Palette.PanelLight;

            LinkUI.ClearChildren(info);
            LinkUI.ClearChildren(poolGrid);
            if (selected == null)
            {
                var none = LinkUI.NewText("None", info, "Aucune invocation disponible.", 34, Palette.MutedText);
                LinkUI.Stretch(none.rectTransform);
                RefreshButtons();
                return;
            }

            var b = selected;
            var theme = Palette.Element(b.theme);
            var band = LinkUI.NewImage("Band", info, LinkUI.Rounded, theme);
            band.rectTransform.anchorMin = new Vector2(0, 1);
            band.rectTransform.anchorMax = new Vector2(1, 1);
            band.rectTransform.pivot = new Vector2(0.5f, 1);
            band.rectTransform.sizeDelta = new Vector2(-20, 12);
            band.rectTransform.anchoredPosition = new Vector2(0, -10);

            var name = LinkUI.NewText("Name", info, b.displayName, 48, Palette.Lighten(theme, 0.35f));
            LinkUI.Place(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(1000, 64));

            float y = -105f;
            var left = b.Remaining(DateTime.Now);
            if (left.HasValue)
            {
                var t = left.Value;
                string remaining = t.TotalDays >= 1 ? $"{(int)t.TotalDays} j {t.Hours} h" : $"{t.Hours} h {t.Minutes} min";
                var time = LinkUI.NewText("Time", info, $"Se termine dans {remaining}", 28, Palette.Gold);
                LinkUI.Place(time.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(1000, 40));
                y -= 42f;
            }

            var desc = LinkUI.NewParagraph("Desc", info, b.description, 28, Palette.MutedText, TextAnchor.UpperCenter);
            LinkUI.Place(desc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, y - 40f), new Vector2(980, 84));
            y -= 100f;

            var c = GachaService.Config;
            float total = Mathf.Max(0.0001f, b.TotalRate(c));
            string Rate(Rarity r) => $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.RarityColor(r))}>{GameText.RarityName(r)} {100f * b.Rate(r, c) / total:0.#}%</color>";
            var rates = LinkUI.NewText("Rates", info, $"{Rate(Rarity.Legendary)}   {Rate(Rarity.Epic)}   {Rate(Rarity.Rare)}   {Rate(Rarity.Common)}", 28, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Normal);
            LinkUI.Place(rates.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(1000, 40));
            y -= 44f;

            // Héros mis en avant (évènements).
            var featured = b.rateUp.FindAll(h => h != null);
            if (featured.Count > 0)
            {
                var label = LinkUI.NewText("RateUp", info, "Taux augmentés :", 28, Palette.Gold, TextAnchor.MiddleRight);
                LinkUI.Place(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(-300, y - 45f), new Vector2(360, 60));
                for (int i = 0; i < featured.Count; i++)
                {
                    var h = featured[i];
                    var token = LinkUI.HeroToken(info, h.element, h.heroClass, h.Portrait, 86f);
                    token.anchorMin = token.anchorMax = new Vector2(0.5f, 1f);
                    token.anchoredPosition = new Vector2(-60 + i * 110, y - 45f);
                }
                y -= 100f;
            }

            string pity = b.pity > 0
                ? $"Légendaire garanti dans {GachaService.PullsUntilPity(b)} invocation(s)  <size=24><color=#AAA0B9>(tous les {b.pity} tirages)</color></size>"
                : "Pas de garantie sur cette invocation.";
            var pityText = LinkUI.NewText("Pity", info, pity, 28, Palette.Gold);
            LinkUI.Place(pityText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 36), new Vector2(1000, 44));

            // Aperçu des héros obtenables.
            var pool = GachaService.Pool(b);
            poolLabel.text = $"Héros obtenables ({pool.Count})";
            foreach (var h in pool)
            {
                var owned = Game.Player.GetHero(h.Id);
                var card = HeroCardUI.Create(poolGrid, h, owned, new Vector2(160, 214), badge: b.rateUp.Contains(h) ? "UP" : null);
                if (owned == null) card.gameObject.AddComponent<CanvasGroup>().alpha = 0.55f;
            }
            LayoutRebuilder.MarkLayoutForRebuild(poolGrid);
            RefreshButtons();
        }

        void RefreshButtons()
        {
            var b = selected;
            bool material = b != null && b.acceptsMaterial;
            singleMatButton.gameObject.SetActive(material);
            multiMatButton.gameObject.SetActive(material);

            // La liste des héros remonte quand il n'y a pas de 2e ligne de boutons.
            float listTop = material ? 1020f : 915f;
            LinkUI.Place(poolLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -listTop - 20f), new Vector2(1000, 44));
            LinkUI.Stretch(poolScroll, 0f, 0f, 0f, listTop + 50f);

            if (b == null)
            {
                singleButton.interactable = multiButton.interactable = false;
                return;
            }
            SetPriceButton(singleButton, "Invoquer x1", GachaService.Price(b, false, SummonPayment.Gems));
            SetPriceButton(multiButton, $"Invoquer x{b.multiCount}" + (b.multiBonus > 0 ? $" + {b.multiBonus}" : ""), GachaService.Price(b, true, SummonPayment.Gems));
            if (material)
            {
                SetPriceButton(singleMatButton, "x1", GachaService.Price(b, false, SummonPayment.Material), inline: true);
                SetPriceButton(multiMatButton, $"x{b.multiCount}" + (b.multiBonus > 0 ? $"+{b.multiBonus}" : ""), GachaService.Price(b, true, SummonPayment.Material), inline: true);
            }
        }

        static void SetPriceButton(Button button, string title, SummonPrice price, bool inline = false)
        {
            string cost = price.Describe();
            LinkUI.SetButtonLabel(button, inline ? $"{title} : <size=24>{cost}</size>" : $"{title}\n<size=26>{cost}</size>");
            button.interactable = price.Affordable;
        }

        // ------------------------------------------------------------------ tirage

        void Summon(bool multi, SummonPayment payment)
        {
            if (selected == null || playing) return;
            var banner = selected;
            var results = GachaService.Summon(banner, multi, payment);
            if (results == null)
            {
                Game.Popups.Toast(payment == SummonPayment.Material
                    ? $"Pas assez de {GameText.MaterialName(banner.material)}."
                    : "Pas assez de gemmes.");
                return;
            }
            playing = true;
            // « Encore » rejoue la même invocation (même nombre, même moyen de paiement).
            SummonCinematic.Play(banner, results,
                againPrice: () => GachaService.Price(banner, multi, payment),
                again: () => Summon(multi, payment),
                closed: () =>
                {
                    playing = false;
                    RefreshBanner();
                });
        }
    }
}
