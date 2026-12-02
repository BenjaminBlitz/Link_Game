using UnityEngine;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>
    /// Panneau de triche pour tester : donne des ressources, débloque héros / campagne.
    /// Le bouton n'apparaît que dans l'éditeur et les builds « Development » (<see cref="Enabled"/>) :
    /// il disparaît tout seul d'une build de production.
    /// </summary>
    public static class DebugMenu
    {
        public static bool Enabled => Application.isEditor || Debug.isDebugBuild;

        static InputField amountField;

        public static void Open()
        {
            var p = Game.Popups.Open("Debug", 1000f, 1760f, closeCross: true);

            // --- Quantité (saisie libre + raccourcis)
            var label = LinkUI.NewText("Label", p.Body, "Quantité", 34, Palette.MutedText, TextAnchor.MiddleLeft);
            LinkUI.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(100, -45), new Vector2(200, 80));
            amountField = NewIntField(p.Body, 1000);
            LinkUI.Place((RectTransform)amountField.transform, new Vector2(0f, 1f), new Vector2(370, -45), new Vector2(320, 84));

            var presets = Grid(p.Body, 4, new Vector2(212, 76), -110f, 90f);
            foreach (var v in new[] { 10, 1000, 100000, 9999999 })
            {
                int value = v;
                LinkUI.NewButton("Preset", presets, GameText.Number(value), Palette.PanelLight, () => amountField.text = value.ToString(), 30);
            }

            // --- Ressources
            var header = LinkUI.NewText("Give", p.Body, "Donner (quantité ci-dessus)", 32, Palette.Gold);
            LinkUI.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -235), new Vector2(900, 50));
            var give = Grid(p.Body, 3, new Vector2(290, 90), -270f, 540f);
            AddGive(give, "Or", Palette.Gold, n => new Reward { gold = n });
            AddGive(give, "Gemmes", Palette.Gem, n => new Reward { gems = n });
            foreach (MaterialType m in System.Enum.GetValues(typeof(MaterialType)))
            {
                var type = m;
                AddGive(give, GameText.MaterialName(m), Palette.Darken(Palette.Material(m), 0.35f), n => new Reward().AddMaterial(type, n));
            }
            LinkUI.NewButton("All", give, "Tout", Palette.Accent, () =>
            {
                int n = Amount();
                var r = new Reward { gold = n, gems = n };
                foreach (MaterialType m in System.Enum.GetValues(typeof(MaterialType))) r.AddMaterial(m, n);
                Inventory.Grant(r);
                Game.Popups.Toast($"+{GameText.Number(n)} de chaque ressource");
            }, 30);

            // --- Héros / progression
            var header2 = LinkUI.NewText("Unlock", p.Body, "Héros et progression", 32, Palette.Gold);
            LinkUI.Place(header2.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -845), new Vector2(900, 50));
            var misc = Grid(p.Body, 2, new Vector2(440, 90), -880f, 440f);
            LinkUI.NewButton("AllHeroes", misc, "Tous les héros", Palette.RarityColor(Rarity.Legendary), UnlockAllHeroes, 30);
            LinkUI.NewButton("Copies", misc, "+copies (quantité, max 99)", Palette.PanelLight, () =>
            {
                int n = Mathf.Clamp(Amount(), 1, 99);
                foreach (var h in Game.Player.heroes) h.copies += n;
                HeroesChanged();
                Game.Popups.Toast($"+{n} copie(s) pour chaque héros possédé");
            }, 28);
            LinkUI.NewButton("MaxLevel", misc, "Héros au niveau max", Palette.PanelLight, () =>
            {
                foreach (var h in Game.Player.heroes) h.level = HeroService.MaxLevel(h);
                HeroesChanged();
                Game.Popups.Toast("Héros au niveau max");
            }, 30);
            LinkUI.NewButton("MaxStars", misc, $"Héros {Progression.MaxStars}* +{Progression.MaxAwakenPlus}", Palette.PanelLight, () =>
            {
                foreach (var h in Game.Player.heroes) { h.stars = Progression.MaxStars; h.awakenPlus = Progression.MaxAwakenPlus; }
                HeroesChanged();
                Game.Popups.Toast("Héros éveillés au maximum");
            }, 30);
            LinkUI.NewButton("MaxTranscend", misc, "Transcendance max", Palette.Darken(Palette.Transcend, 0.35f), () =>
            {
                foreach (var h in Game.Player.heroes) h.transcend = Progression.MaxTranscend(h.stars);
                HeroesChanged();
                Game.Popups.Toast("Transcendance au maximum (selon les étoiles)");
            }, 30);
            LinkUI.NewButton("Campaign", misc, "Finir la campagne", Palette.PanelLight, CompleteCampaign, 30);
            LinkUI.NewButton("Dungeons", misc, "Débloquer les donjons", Palette.PanelLight, UnlockDungeons, 30);
            LinkUI.NewButton("Dialogue", misc, "Tester un dialogue", Palette.PanelLight, () =>
            {
                // Premier dialogue trouvé dans la campagne.
                foreach (var s in Game.Data.StagesInOrder)
                    if (s != null && s.dialogueBefore != null) { Game.Popups.CloseTop(); Game.Dialogue.Play(s.dialogueBefore); return; }
                Game.Popups.Toast("Aucun dialogue dans la campagne.");
            }, 30);

            // --- Réinitialisation complète (confirmation obligatoire)
            var reset = LinkUI.NewButton("Reset", p.Body, "TOUT RÉINITIALISER", Palette.Hurt, () =>
                Game.Popups.Confirm("Tout réinitialiser ?",
                    "Héros, ressources, campagne, donjons et arène reviennent au début.\nCette action est définitive.",
                    "Réinitialiser", GameBootstrap.ResetEverything), 34);
            var rrt = (RectTransform)reset.transform;
            rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 1f);
            rrt.pivot = new Vector2(0.5f, 1f);
            rrt.anchoredPosition = new Vector2(0, -1320f);
            rrt.sizeDelta = new Vector2(600f, 96f);

            Game.Popups.AddButton(p, "Fermer", Palette.PanelLight, null);
        }

        // ------------------------------------------------------------------ actions

        static int Amount() => int.TryParse(amountField != null ? amountField.text : "", out int n) ? Mathf.Max(0, n) : 0;

        static void AddGive(Transform parent, string label, Color color, System.Func<int, Reward> make)
        {
            LinkUI.NewButton(label, parent, label, color, () =>
            {
                int n = Amount();
                if (n <= 0) { Game.Popups.Toast("Quantité invalide."); return; }
                Inventory.Grant(make(n));
                Game.Popups.Toast($"+{GameText.Number(n)} {label}");
            }, 28);
        }

        static void UnlockAllHeroes()
        {
            int added = 0;
            foreach (var h in Game.Data.heroes)
                if (h != null && Game.Player.GetHero(h.Id) == null && HeroService.AddHero(h)) added++;
            Game.Popups.Toast(added > 0 ? $"{added} héros ajouté(s)" : "Tous les héros sont déjà possédés");
        }

        static void CompleteCampaign()
        {
            foreach (var s in Game.Data.StagesInOrder)
                if (s != null && !Game.Player.clearedStages.Contains(s.Id)) Game.Player.clearedStages.Add(s.Id);
            Game.Save.MarkDirty();
            GameEvents.RaiseProgress();
            Game.Popups.Toast("Campagne terminée");
        }

        static void UnlockDungeons()
        {
            foreach (var d in Game.Data.dungeons)
                if (d != null) Game.Player.GetDungeon(d.Id).highestTierCleared = d.tiers;
            Game.Save.MarkDirty();
            GameEvents.RaiseProgress();
            Game.Popups.Toast("Tous les paliers de donjon débloqués");
        }

        static void HeroesChanged()
        {
            Game.Save.MarkDirty();
            GameEvents.RaiseHeroes();
        }

        // ------------------------------------------------------------------ construction

        static RectTransform Grid(Transform parent, int columns, Vector2 cell, float top, float height)
        {
            var rt = LinkUI.NewRect("Grid", parent);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0, top);
            rt.sizeDelta = new Vector2(0, height);
            var g = rt.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = cell;
            g.spacing = new Vector2(14, 14);
            g.childAlignment = TextAnchor.UpperCenter;
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = columns;
            return rt;
        }

        static InputField NewIntField(Transform parent, int value)
        {
            var bg = LinkUI.NewImage("Amount", parent, LinkUI.Rounded, Palette.Background, raycast: true);
            var text = LinkUI.NewText("Text", bg.rectTransform, "", 40, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold, shadow: false);
            text.supportRichText = false;
            LinkUI.Stretch(text.rectTransform, 14f);
            var field = bg.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            field.textComponent = text;
            field.contentType = InputField.ContentType.IntegerNumber;
            field.characterLimit = 9;
            field.text = value.ToString();
            return field;
        }
    }
}
