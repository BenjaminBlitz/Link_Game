using UnityEngine;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>
    /// Onglet Arène : cote, adversaires, combats. Les adversaires viennent de <see cref="ArenaService.Provider"/>
    /// (local pour l'instant ; à remplacer par un fournisseur serveur pour du vrai joueur contre joueur).
    /// </summary>
    public class ArenaPanel : HubPanel
    {
        Text ratingText;
        RectTransform list;

        protected override void OnBuild()
        {
            Title("Arène", "Affronte les équipes d'autres invocateurs pour gagner des points.");
            ratingText = LinkUI.NewText("Rating", Root, "", 40, Palette.Text);
            LinkUI.Place(ratingText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -200), new Vector2(1000, 60));

            var refresh = LinkUI.NewButton("Refresh", Root, "Actualiser", Palette.PanelLight, () => { ArenaService.Refresh(); Rebuild(); }, 32);
            LinkUI.Place((RectTransform)refresh.transform, new Vector2(0.5f, 1f), new Vector2(0, -280), new Vector2(300, 80));

            var scroll = LinkUI.NewScrollList("Opponents", Root, out list, 18f, 24);
            LinkUI.Stretch((RectTransform)scroll.transform, 0f, 0f, 0f, 340f);
            GameEvents.ProgressChanged += OnProgress;
        }

        void OnDestroy() => GameEvents.ProgressChanged -= OnProgress;
        void OnProgress() { if (isActiveAndEnabled) Rebuild(); }

        public override void OnOpen() => Rebuild();

        void Rebuild()
        {
            var p = Game.Player;
            ratingText.text = $"Cote : <color=#FFD65A>{p.arenaRating}</color>   •   {p.arenaWins} V / {p.arenaLosses} D   •   Ton équipe : {GameText.Number(HeroService.TeamPower())}";
            LinkUI.ClearChildren(list);
            foreach (var opp in ArenaService.Opponents) OpponentRow(opp);
        }

        void OpponentRow(ArenaOpponent opp)
        {
            var row = LinkUI.NewImage("Opponent " + opp.Name, list, LinkUI.Rounded, Palette.Panel);
            LinkUI.SetPreferred(row, 260);
            var name = LinkUI.NewText("Name", row.rectTransform, $"{opp.Name}  <size=30><color=#AAA0B9>cote {opp.Rating}  •  puissance {GameText.Number(opp.Power())}</color></size>", 40, Palette.Text, TextAnchor.MiddleLeft);
            LinkUI.Stretch(name.rectTransform, 30f, 170f, 30f, 20f);

            for (int i = 0; i < opp.Team.Count; i++)
            {
                var d = Game.Data.GetHero(opp.Team[i].heroId);
                if (d == null) continue;
                var token = LinkUI.HeroToken(row.rectTransform, d.element, d.heroClass, d.Portrait, 110f);
                token.anchorMin = token.anchorMax = new Vector2(0f, 0f);
                token.anchoredPosition = new Vector2(90 + i * 130, 90);
                var lvl = LinkUI.NewText("Lvl", token, $"nv{opp.Team[i].level}", 24, Color.white);
                LinkUI.Place(lvl.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, -8), new Vector2(110, 30));
            }

            var fight = LinkUI.NewButton("Fight", row.rectTransform, "Défier", Palette.Accent, () =>
                Game.Screens.Show<BattleScreen>(ArenaService.BuildRequest(opp)), 38);
            LinkUI.Place((RectTransform)fight.transform, new Vector2(1f, 0f), new Vector2(-140, 90), new Vector2(220, 100));
        }
    }
}
