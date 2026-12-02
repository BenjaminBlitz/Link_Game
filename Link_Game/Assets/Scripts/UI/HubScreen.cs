using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>Onglets du footer du hub. Pour ajouter une fonctionnalité : une valeur ici + un HubPanel + une ligne dans HubScreen.Tabs.</summary>
    public enum HubTab { Summon, Campaign, Dungeons, Heroes, Arena }

    /// <summary>
    /// Hub principal : en-tête (monnaies), contenu (onglet actif), footer avec les fonctionnalités.
    /// Les panneaux sont construits à leur première ouverture puis gardés en mémoire (désactivés quand cachés).
    /// </summary>
    public class HubScreen : UIScreen
    {
        const float HeaderHeight = 150f;
        const float FooterHeight = 190f;

        static readonly (HubTab tab, string label)[] Tabs =
        {
            (HubTab.Summon, "Invocation"),
            (HubTab.Campaign, "Campagne"),
            (HubTab.Dungeons, "Donjons"),
            (HubTab.Heroes, "Héros"),
            (HubTab.Arena, "Arène"),
        };

        RectTransform content;
        Text goldText, gemText, powerText;
        readonly Dictionary<HubTab, HubPanel> panels = new Dictionary<HubTab, HubPanel>();
        readonly Dictionary<HubTab, Image> tabButtons = new Dictionary<HubTab, Image>();
        HubTab current = HubTab.Campaign;
        HubPanel currentPanel;

        protected override void Build()
        {
            // --- En-tête (ancré en haut de l'écran)
            var header = LinkUI.NewImage("Header", transform, LinkUI.Square, Palette.Panel);
            var h = header.rectTransform;
            h.anchorMin = new Vector2(0, 1);
            h.anchorMax = new Vector2(1, 1);
            h.pivot = new Vector2(0.5f, 1);
            h.sizeDelta = new Vector2(0, HeaderHeight);
            h.anchoredPosition = Vector2.zero;

            powerText = LinkUI.NewText("Power", h, "", 34, Palette.Text, TextAnchor.MiddleLeft);
            Anchor(powerText.rectTransform, 0f, 40f, 420f);
            goldText = Currency(h, "Gold", LinkUI.Circle, Palette.Gold, 0.5f, -40f);
            gemText = Currency(h, "Gems", LinkUI.Diamond, Palette.Gem, 1f, -300f);

            // --- Footer (ancré en bas)
            var footer = LinkUI.NewImage("Footer", transform, LinkUI.Square, Palette.Panel);
            var f = footer.rectTransform;
            f.anchorMin = new Vector2(0, 0);
            f.anchorMax = new Vector2(1, 0);
            f.pivot = new Vector2(0.5f, 0);
            f.sizeDelta = new Vector2(0, FooterHeight);
            var layout = f.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 14, 14);
            layout.spacing = 10;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            foreach (var (tab, label) in Tabs)
            {
                var t = tab;
                var b = LinkUI.NewButton("Tab " + label, f, label, Palette.PanelLight, () => SelectTab(t), 32);
                tabButtons[tab] = (Image)b.targetGraphic;
            }

            // --- Contenu (entre les deux)
            content = LinkUI.NewRect("Content", transform);
            LinkUI.Stretch(content, 0f, FooterHeight, 0f, HeaderHeight);

            // --- Bouton Debug (éditeur / build Development uniquement), sous l'en-tête à droite.
            if (DebugMenu.Enabled)
            {
                var dbg = LinkUI.NewButton("Debug", transform, "DEBUG", new Color(0.75f, 0.2f, 0.2f, 0.9f), DebugMenu.Open, 26);
                var rt = (RectTransform)dbg.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-16f, -HeaderHeight - 12f);
                rt.sizeDelta = new Vector2(140f, 64f);
            }
        }

        static void Anchor(RectTransform rt, float anchorX, float x, float width)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(anchorX, 0.5f);
            rt.pivot = new Vector2(anchorX, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0);
            rt.sizeDelta = new Vector2(width, 80);
        }

        static Text Currency(RectTransform parent, string name, Sprite icon, Color color, float anchorX, float x)
        {
            var box = LinkUI.NewImage(name, parent, LinkUI.Rounded, Palette.Background);
            var rt = box.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(anchorX, 0.5f);
            rt.pivot = new Vector2(anchorX, 0.5f);
            rt.anchoredPosition = new Vector2(anchorX >= 1f ? -30f : x, 0);
            rt.sizeDelta = new Vector2(250, 76);
            var ic = LinkUI.NewImage("Icon", rt, icon, color);
            LinkUI.Place(ic.rectTransform, new Vector2(0, 0.5f), new Vector2(40, 0), new Vector2(52, 52));
            var t = LinkUI.NewText("Amount", rt, "0", 36, Palette.Text, TextAnchor.MiddleRight);
            LinkUI.Stretch(t.rectTransform, 70f, 0f, 20f, 0f);
            return t;
        }

        void OnEnable()
        {
            GameEvents.WalletChanged += RefreshHeader;
            GameEvents.HeroesChanged += RefreshHeader;
            GameEvents.TeamChanged += RefreshHeader;
        }

        void OnDisable()
        {
            GameEvents.WalletChanged -= RefreshHeader;
            GameEvents.HeroesChanged -= RefreshHeader;
            GameEvents.TeamChanged -= RefreshHeader;
        }

        public override void OnShow(object args)
        {
            if (args is HubTab tab) current = tab;
            RefreshHeader();
            SelectTab(current, force: true);
        }

        public override bool OnBack()
        {
            if (current == HubTab.Campaign) return false;
            SelectTab(HubTab.Campaign);
            return true;
        }

        void RefreshHeader()
        {
            if (!Game.IsReady) return;
            goldText.text = GameText.Number(Inventory.Gold);
            gemText.text = GameText.Number(Inventory.Gems);
            powerText.text = $"{Game.Player.playerName}\n<size=26><color=#AAA0B9>Puissance d'équipe {GameText.Number(HeroService.TeamPower())}</color></size>";
        }

        public void SelectTab(HubTab tab, bool force = false)
        {
            if (!force && tab == current && currentPanel != null) return;
            if (currentPanel != null)
            {
                currentPanel.OnClose();
                currentPanel.gameObject.SetActive(false);
            }
            current = tab;
            currentPanel = GetPanel(tab);
            currentPanel.gameObject.SetActive(true);
            currentPanel.OnOpen();
            foreach (var kv in tabButtons) kv.Value.color = kv.Key == tab ? Palette.Accent : Palette.PanelLight;
        }

        HubPanel GetPanel(HubTab tab)
        {
            if (panels.TryGetValue(tab, out var p)) return p;
            var rt = LinkUI.NewRect(tab + "Panel", content);
            LinkUI.Stretch(rt);
            rt.gameObject.AddComponent<Canvas>();            // chaque onglet se reconstruit isolément
            rt.gameObject.AddComponent<GraphicRaycaster>();
            switch (tab)
            {
                case HubTab.Summon: p = rt.gameObject.AddComponent<SummonPanel>(); break;
                case HubTab.Dungeons: p = rt.gameObject.AddComponent<DungeonPanel>(); break;
                case HubTab.Heroes: p = rt.gameObject.AddComponent<HeroesPanel>(); break;
                case HubTab.Arena: p = rt.gameObject.AddComponent<ArenaPanel>(); break;
                default: p = rt.gameObject.AddComponent<CampaignPanel>(); break;
            }
            p.Build(rt);
            panels[tab] = p;
            return p;
        }
    }

    /// <summary>Contenu d'un onglet du hub.</summary>
    public abstract class HubPanel : MonoBehaviour
    {
        protected RectTransform Root;

        public void Build(RectTransform root)
        {
            Root = root;
            OnBuild();
        }

        /// <summary>Construit l'interface fixe du panneau (une fois).</summary>
        protected abstract void OnBuild();

        /// <summary>Appelé à chaque ouverture de l'onglet : rafraîchir les données ici.</summary>
        public virtual void OnOpen() { }
        public virtual void OnClose() { }

        /// <summary>Titre standard en haut du panneau.</summary>
        protected Text Title(string text, string subtitle = null)
        {
            var t = LinkUI.NewText("Title", Root, text, 60, Palette.Gold);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(0, 90);
            rt.anchoredPosition = new Vector2(0, -20);
            if (subtitle != null)
            {
                var s = LinkUI.NewText("Subtitle", Root, subtitle, 30, Palette.MutedText, TextAnchor.MiddleCenter, FontStyle.Normal);
                var srt = s.rectTransform;
                srt.anchorMin = new Vector2(0, 1);
                srt.anchorMax = new Vector2(1, 1);
                srt.pivot = new Vector2(0.5f, 1);
                srt.sizeDelta = new Vector2(-40, 50);
                srt.anchoredPosition = new Vector2(0, -105);
            }
            return t;
        }
    }
}
