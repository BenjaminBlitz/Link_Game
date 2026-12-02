using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Écran de combat : héberge <see cref="BattleView"/> (affichage) et <see cref="BattleController"/> (règles),
    /// affiche le résultat et les récompenses, puis renvoie au hub (ou relance le combat).
    /// Argument d'ouverture : un <see cref="BattleRequest"/>.
    /// </summary>
    public class BattleScreen : UIScreen
    {
        BattleView view;
        BattleController controller;

        protected override void Build()
        {
            var content = LinkUI.NewRect("Battle", transform);
            LinkUI.Stretch(content);
            view = content.gameObject.AddComponent<BattleView>();
            view.Build(content);
            controller = content.gameObject.AddComponent<BattleController>();
            controller.Init(view);
            controller.Finished += OnFinished;

            var flee = LinkUI.NewButton("Flee", transform, "Fuir", Palette.PanelLight, AskForfeit, 32);
            LinkUI.Place((RectTransform)flee.transform, new Vector2(0.5f, 0.5f), new Vector2(440, 910), new Vector2(160, 70));

            // Mode auto : toujours PERFECT, FULL LINK de temps en temps ; mémorisé pour farmer en boucle.
            autoButton = LinkUI.NewButton("Auto", transform, "AUTO", Palette.PanelLight, ToggleAuto, 32);
            LinkUI.Place((RectTransform)autoButton.transform, new Vector2(0.5f, 0.5f), new Vector2(-440, 910), new Vector2(160, 70));
        }

        UnityEngine.UI.Button autoButton;

        void ToggleAuto()
        {
            Game.Player.autoBattle = !Game.Player.autoBattle;
            Game.Save.MarkDirty();
            controller.SetAuto(Game.Player.autoBattle);
            RefreshAutoButton();
        }

        void RefreshAutoButton()
        {
            bool on = Game.Player.autoBattle;
            ((UnityEngine.UI.Image)autoButton.targetGraphic).color = on ? Palette.Gold : Palette.PanelLight;
            LinkUI.SetButtonLabel(autoButton, on ? "<color=#231D2B>AUTO</color>" : "AUTO");
        }

        public override void OnShow(object args)
        {
            if (!(args is BattleRequest request)) { Game.Screens.Show<HubScreen>(); return; }
            controller.SetAuto(Game.Player.autoBattle);
            RefreshAutoButton();
            if (!controller.Begin(request, out var error))
            {
                Game.Popups.Message("Combat impossible", error, "OK", () => Game.Screens.Show<HubScreen>(request.ReturnTab));
            }
        }

        public override bool OnBack()
        {
            AskForfeit();
            return true;
        }

        void AskForfeit()
        {
            if (!controller.IsRunning) return;
            Game.Popups.Confirm("Fuir le combat ?", "Le combat sera compté comme une défaite.", "Fuir", controller.Forfeit);
        }

        void OnFinished(BattleRequest request, bool victory)
        {
            // Dialogue de fin (histoire) avant l'écran de récompenses.
            if (victory && request.DialogueAfter != null && Game.Dialogue != null)
                Game.Dialogue.Play(request.DialogueAfter, () => ShowResult(request, victory));
            else
                ShowResult(request, victory);
        }

        void ShowResult(BattleRequest request, bool victory)
        {
            var gained = request.OnFinished?.Invoke(victory);

            // XP = ennemis vaincus pendant le combat (même en cas de défaite), pour TOUTE l'équipe engagée.
            int xp = controller.EarnedXp;
            var ids = new System.Collections.Generic.List<string>();
            foreach (var h in request.Team) ids.Add(h.Id);
            string levelUps = HeroService.GrantBattleXp(ids, xp);
            string xpLine = xp > 0 ? $"\n<color=#78F08C>+{xp} XP par héros</color>{levelUps}" : "";

            string body = victory
                ? "Récompenses :\n\n" + (gained != null && !gained.IsEmpty ? gained.Describe("\n") : "Aucune") + xpLine
                : "Ton équipe est tombée.\nAméliore tes héros (onglet Héros) ou change de composition." + xpLine;
            var p = Game.Popups.Open(victory ? "VICTOIRE" : "DÉFAITE", 900f, 980f, dismissOnOutside: false);
            p.Title.color = victory ? Palette.Gold : Palette.Hurt;
            var text = LinkUI.NewParagraph("Text", p.Body, body, 36, Palette.Text, TextAnchor.MiddleCenter);
            LinkUI.Stretch(text.rectTransform);

            if (request.Replay != null)
                Game.Popups.AddButton(p, "Rejouer", Palette.PanelLight, () => Game.Screens.Show<BattleScreen>(request.Replay()));
            Game.Popups.AddButton(p, "Continuer", Palette.Accent, () => Game.Screens.Show<HubScreen>(request.ReturnTab));
        }
    }
}
