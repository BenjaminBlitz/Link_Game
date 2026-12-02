using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>Onglet Campagne : chapitres et niveaux (débloqués dans l'ordre), fiche de niveau puis combat.</summary>
    public class CampaignPanel : HubPanel
    {
        RectTransform list;
        ScrollRect scroll;
        bool dirty = true;

        protected override void OnBuild()
        {
            Title("Campagne", "Termine un niveau pour débloquer le suivant.");
            scroll = LinkUI.NewScrollList("Stages", Root, out list, 18f, 24);
            LinkUI.Stretch((RectTransform)scroll.transform, 0f, 0f, 0f, 160f);
            GameEvents.ProgressChanged += MarkDirty;
        }

        void OnDestroy() => GameEvents.ProgressChanged -= MarkDirty;
        void MarkDirty() => dirty = true;

        public override void OnOpen()
        {
            if (!dirty) return; // la liste n'est reconstruite que si la progression a changé
            dirty = false;
            LinkUI.ClearChildren(list);
            foreach (var chapter in Game.Data.campaign)
            {
                var header = LinkUI.NewText("Chapter", list, chapter.displayName, 40, Palette.Gold, TextAnchor.MiddleLeft);
                LinkUI.SetPreferred(header, 70);
                foreach (var stage in chapter.stages)
                    if (stage != null) StageRow(stage);
            }
        }

        void StageRow(StageData stage)
        {
            bool unlocked = CampaignService.IsUnlocked(stage);
            bool cleared = CampaignService.IsCleared(stage);

            var row = LinkUI.NewImage("Stage " + stage.Id, list, LinkUI.Rounded, unlocked ? Palette.Panel : Palette.Background, raycast: unlocked);
            LinkUI.SetPreferred(row, 150);
            if (unlocked)
            {
                var b = row.gameObject.AddComponent<Button>();
                b.targetGraphic = row;
                b.onClick.AddListener(() => ShowStage(stage));
            }
            var name = LinkUI.NewText("Name", row.rectTransform, stage.displayName, 38, unlocked ? Palette.Text : Palette.MutedText, TextAnchor.MiddleLeft);
            LinkUI.Stretch(name.rectTransform, 30f, 60f, 280f, 10f);
            string mapName = stage.map != null ? stage.map.displayName : "Carte aléatoire";
            var sub = LinkUI.NewText("Sub", row.rectTransform, $"{stage.waves.Count} vagues  •  {mapName}", 28, Palette.MutedText, TextAnchor.MiddleLeft, FontStyle.Normal);
            LinkUI.Stretch(sub.rectTransform, 30f, 10f, 280f, 80f);

            string status = cleared ? "<color=#78F08C>Terminé</color>" : unlocked ? "<color=#FFD65A>Jouer ›</color>" : "Verrouillé";
            var st = LinkUI.NewText("Status", row.rectTransform, status, 36, Palette.MutedText, TextAnchor.MiddleRight);
            LinkUI.Stretch(st.rectTransform, 700f, 0f, 30f, 0f);
        }

        /// <summary>Fiche du niveau : carte, ennemis, récompenses, bouton Combattre.</summary>
        void ShowStage(StageData stage)
        {
            var p = Game.Popups.Open(stage.displayName, 960f, 1300f);
            if (stage.map != null)
            {
                var preview = LinkUI.MapPreview(p.Body, stage.map.layout, 380f);
                preview.anchorMin = preview.anchorMax = new Vector2(0.5f, 1f);
                preview.pivot = new Vector2(0.5f, 1f);
                preview.anchoredPosition = Vector2.zero;
            }
            else
            {
                var t = LinkUI.NewText("Random", p.Body, "Carte aléatoire à chaque combat", 34, Palette.MutedText);
                LinkUI.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(880, 60));
            }

            var sb = new StringBuilder();
            for (int w = 0; w < stage.waves.Count; w++)
            {
                sb.Append($"<color=#AAA0B9>Vague {w + 1} :</color> ");
                var wave = stage.waves[w];
                for (int i = 0; i < wave.enemies.Count; i++)
                {
                    var e = wave.enemies[i];
                    if (e.enemy == null) continue;
                    if (i > 0) sb.Append(", ");
                    sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(Palette.Element(e.enemy.element))}>{e.enemy.displayName}</color> nv{e.level}");
                    if (e.giant) sb.Append(" <color=#FF5A50><b>BOSS GÉANT</b></color>");
                }
                sb.Append('\n');
            }
            sb.Append($"\nRécompenses : {stage.reward.Describe()}");
            if (!CampaignService.IsCleared(stage) && !stage.firstClearReward.IsEmpty)
                sb.Append($"\nPremière victoire : {stage.firstClearReward.Describe()}");
            sb.Append($"\n\nPuissance d'équipe : {GameText.Number(HeroService.TeamPower())}");

            var text = LinkUI.NewParagraph("Details", p.Body, sb.ToString(), 32, Palette.Text, TextAnchor.UpperLeft);
            LinkUI.Stretch(text.rectTransform, 10f, 0f, 10f, 420f);

            Game.Popups.AddButton(p, "Retour", Palette.PanelLight, null);
            Game.Popups.AddButton(p, "Combattre", Palette.Accent, () => Game.Screens.Show<BattleScreen>(CampaignService.BuildRequest(stage)));
        }
    }
}
