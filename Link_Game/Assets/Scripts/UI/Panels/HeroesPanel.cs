using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>
    /// Onglet Héros : équipe (5 places, 5 équipes enregistrées), inventaire de matériaux, puis deux vues :
    ///  - « Mes héros » : héros possédés ;
    ///  - « Collection » : TOUS les héros du jeu avec leur rareté (non possédés grisés).
    ///
    /// Gestion d'équipe : toucher un héros affiche sous son portrait « Infos » + « Retirer » (s'il est dans l'équipe)
    /// ou « Infos » + « Ajouter ». Ajouter avec une équipe pleine passe en mode remplacement : le héros choisi
    /// et ceux de l'équipe oscillent, on touche celui de l'équipe à remplacer.
    /// </summary>
    public class HeroesPanel : HubPanel
    {
        enum View { Owned, Collection }

        static readonly Vector2 TeamCardSize = new Vector2(186, 240);
        static readonly Vector2 ListCardSize = new Vector2(240, 320);

        RectTransform teamRow, grid;
        Text teamLabel, materialsText;
        Button ownedTab, collectionTab;
        readonly List<Button> presetButtons = new List<Button>();
        View view = View.Owned;
        bool dirty = true;
        PopupManager.Popup detail;
        OwnedHero detailHero;

        /// <summary>Héros touché (actions affichées sous son portrait) ; <see cref="selectedInTeam"/> = carte de la rangée d'équipe.</summary>
        string selectedId;
        bool selectedInTeam;
        /// <summary>Héros à faire entrer dans l'équipe pleine : on attend qu'on touche celui à remplacer.</summary>
        string replacingId;

        protected override void OnBuild()
        {
            Title("Héros");
            var top = new Vector2(0.5f, 1f);

            teamLabel = LinkUI.NewText("TeamLabel", Root, "", 28, Palette.MutedText, TextAnchor.MiddleLeft);
            teamLabel.resizeTextForBestFit = true;
            teamLabel.resizeTextMinSize = 18;
            teamLabel.resizeTextMaxSize = 28;
            LinkUI.Place(teamLabel.rectTransform, top, new Vector2(-250, -125), new Vector2(540, 60));

            // Équipes enregistrées 1 à 5.
            var presets = LinkUI.NewRect("Presets", Root);
            LinkUI.Place(presets, top, new Vector2(270, -125), new Vector2(500, 64));
            var ph = presets.gameObject.AddComponent<HorizontalLayoutGroup>();
            ph.spacing = 10;
            ph.childControlWidth = ph.childControlHeight = true;
            ph.childForceExpandWidth = ph.childForceExpandHeight = true;
            for (int i = 0; i < HeroService.PresetCount; i++)
            {
                int index = i;
                presetButtons.Add(LinkUI.NewButton("Preset" + i, presets, (i + 1).ToString(), Palette.PanelLight, () => SelectPreset(index), 30));
            }

            teamRow = LinkUI.NewRect("Team", Root);
            LinkUI.Place(teamRow, top, new Vector2(0, -300), new Vector2(1000, 250));
            var h = teamRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = false;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            materialsText = LinkUI.NewText("Materials", Root, "", 24, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Normal);
            LinkUI.Place(materialsText.rectTransform, top, new Vector2(0, -482), new Vector2(1040, 100));

            // Onglets internes : mes héros / collection complète.
            ownedTab = LinkUI.NewButton("OwnedTab", Root, "", Palette.Accent, () => SetView(View.Owned), 30);
            LinkUI.Place((RectTransform)ownedTab.transform, top, new Vector2(-255, -572), new Vector2(490, 66));
            collectionTab = LinkUI.NewButton("CollectionTab", Root, "", Palette.PanelLight, () => SetView(View.Collection), 30);
            LinkUI.Place((RectTransform)collectionTab.transform, top, new Vector2(255, -572), new Vector2(490, 66));

            var scroll = LinkUI.NewScrollList("Heroes", Root, out var content, 0f, 10);
            LinkUI.Stretch((RectTransform)scroll.transform, 0f, 0f, 0f, 615f);
            grid = LinkUI.NewRect("Grid", content);
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = ListCardSize;
            g.spacing = new Vector2(16, 16);
            g.childAlignment = TextAnchor.UpperCenter;
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 4;

            GameEvents.HeroesChanged += MarkDirty;
            GameEvents.TeamChanged += MarkDirty;
            GameEvents.WalletChanged += MarkDirty;
        }

        void OnDestroy()
        {
            GameEvents.HeroesChanged -= MarkDirty;
            GameEvents.TeamChanged -= MarkDirty;
            GameEvents.WalletChanged -= MarkDirty;
        }

        void MarkDirty()
        {
            dirty = true;
            if (isActiveAndEnabled) Refresh(); // onglet visible : mise à jour immédiate
        }

        public override void OnOpen()
        {
            // En revenant sur l'onglet, on repart sans sélection ni remplacement en cours.
            if (selectedId != null || replacingId != null) { ClearSelection(); dirty = true; }
            if (dirty) Refresh();
        }

        void SetView(View v)
        {
            if (view == v) return;
            view = v;
            if (!selectedInTeam) selectedId = null;
            Refresh();
        }

        void ClearSelection()
        {
            selectedId = null;
            replacingId = null;
        }

        static string NameOf(string heroId)
        {
            var d = Game.Data.GetHero(heroId);
            return d != null ? d.displayName : heroId;
        }

        // ------------------------------------------------------------------ affichage

        void Refresh()
        {
            dirty = false;
            var p = Game.Player;
            if (replacingId != null && (!HeroService.TeamFull || HeroService.IsInTeam(replacingId))) replacingId = null;

            for (int i = 0; i < presetButtons.Count; i++)
                ((Image)presetButtons[i].targetGraphic).color = i == p.activePreset ? Palette.Accent : Palette.PanelLight;
            teamLabel.text = replacingId != null
                ? $"<color=#FFD65A>Touche le héros à remplacer par {NameOf(replacingId)}</color>"
                : $"Équipe {p.activePreset + 1}  •  {p.team.Count} / {Progression.TeamSize}  •  touche un héros";

            // --- Équipe (+ places libres)
            LinkUI.ClearChildren(teamRow);
            foreach (var id in p.team)
            {
                var owned = p.GetHero(id);
                var data = Game.Data.GetHero(id);
                if (owned == null || data == null) continue;
                string heroId = id;
                var card = HeroCardUI.Create(teamRow, data, owned, TeamCardSize, () => OnTeamCardClicked(heroId));
                if (replacingId != null) card.gameObject.AddComponent<Wiggle>();
                else if (selectedInTeam && selectedId == id) AddActions(card, owned, TeamCardSize);
            }
            for (int i = p.team.Count; i < Progression.TeamSize; i++) EmptySlot();

            // --- Matériaux (3 lignes)
            var sb = new StringBuilder();
            foreach (MaterialType m in System.Enum.GetValues(typeof(MaterialType)))
            {
                if (sb.Length > 0) sb.Append(m == MaterialType.LightCrystal || m == MaterialType.TranscendEssence ? "\n" : "   ");
                sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(Palette.Material(m))}>{GameText.MaterialName(m)}</color> {GameText.Number(p.GetMaterial(m))}");
            }
            materialsText.text = sb.ToString();

            // --- Liste
            LinkUI.SetButtonLabel(ownedTab, $"Mes héros ({p.heroes.Count})");
            LinkUI.SetButtonLabel(collectionTab, $"Collection {p.heroes.Count} / {Game.Data.heroes.Count}");
            ((Image)ownedTab.targetGraphic).color = view == View.Owned ? Palette.Accent : Palette.PanelLight;
            ((Image)collectionTab.targetGraphic).color = view == View.Collection ? Palette.Accent : Palette.PanelLight;

            LinkUI.ClearChildren(grid);
            if (view == View.Owned) FillOwned(); else FillCollection();
            LayoutRebuilder.MarkLayoutForRebuild(grid);

            if (detail != null && detailHero != null) FillDetail(); // fiche ouverte : mise à jour en place
        }

        void EmptySlot()
        {
            var slot = LinkUI.NewImage("Empty", teamRow, LinkUI.Rounded, Palette.WithAlpha(Palette.PanelLight, 0.45f), raycast: true);
            slot.rectTransform.sizeDelta = TeamCardSize;
            var plus = LinkUI.NewText("Plus", slot.rectTransform, "+", 80, Palette.MutedText);
            LinkUI.Stretch(plus.rectTransform);
            var b = slot.gameObject.AddComponent<Button>();
            b.targetGraphic = slot;
            b.onClick.AddListener(() => Game.Popups.Toast("Touche un héros de la liste, puis « Ajouter »."));
        }

        /// <summary>Carte d'un héros possédé dans la liste (vue « Mes héros » ou « Collection »).</summary>
        void ListCard(HeroData data, OwnedHero owned, string badge)
        {
            string id = owned.heroId;
            var card = HeroCardUI.Create(grid, data, owned, ListCardSize, () => OnListCardClicked(id), badge);
            if (replacingId == id)
            {
                card.gameObject.AddComponent<Wiggle>();
                AddCancel(card);
            }
            else if (!selectedInTeam && selectedId == id) AddActions(card, owned, ListCardSize);
        }

        void FillOwned()
        {
            var sorted = new List<OwnedHero>(Game.Player.heroes);
            sorted.Sort((a, b) =>
            {
                var da = Game.Data.GetHero(a.heroId); var db = Game.Data.GetHero(b.heroId);
                int c = db.rarity.CompareTo(da.rarity);
                return c != 0 ? c : b.level.CompareTo(a.level);
            });
            foreach (var owned in sorted)
            {
                string badge = HeroService.IsInTeam(owned.heroId) ? "Équipe" : owned.copies > 0 ? $"x{owned.copies + 1}" : null;
                ListCard(Game.Data.GetHero(owned.heroId), owned, badge);
            }
        }

        /// <summary>Tous les héros du jeu, du plus rare au plus commun ; ceux qu'on n'a pas sont grisés.</summary>
        void FillCollection()
        {
            var all = new List<HeroData>();
            foreach (var hd in Game.Data.heroes) if (hd != null) all.Add(hd);
            all.Sort((a, b) =>
            {
                int c = b.rarity.CompareTo(a.rarity);
                return c != 0 ? c : string.CompareOrdinal(a.displayName, b.displayName);
            });
            foreach (var data in all)
            {
                var owned = Game.Player.GetHero(data.Id);
                if (owned != null) { ListCard(data, owned, HeroService.IsInTeam(data.Id) ? "Équipe" : "Possédé"); continue; }
                var d = data;
                // owned = null → la carte affiche la rareté au lieu du niveau.
                var card = HeroCardUI.Create(grid, data, null, ListCardSize, () => ShowCollectionEntry(d));
                card.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f;
            }
        }

        // ------------------------------------------------------------------ actions sous le portrait

        /// <summary>Barre « Infos » + « Retirer / Ajouter » en bas de la carte sélectionnée.</summary>
        void AddActions(RectTransform card, OwnedHero owned, Vector2 size)
        {
            bool small = size.x < 200f;
            float buttonHeight = small ? 46f : 56f;
            int font = small ? 24 : 28;
            var bar = ActionBar(card, buttonHeight * 2f + 18f);
            LinkUI.NewButton("Infos", bar, "Infos", Palette.Accent, () =>
            {
                selectedId = null;
                Refresh();
                ShowDetail(owned);
            }, font);
            if (HeroService.IsInTeam(owned.heroId))
                LinkUI.NewButton("Remove", bar, "Retirer", Palette.Darken(Palette.Hurt, 0.3f), () => Remove(owned.heroId), font);
            else
                LinkUI.NewButton("Add", bar, "Ajouter", Palette.Darken(Palette.Heal, 0.45f), () => Add(owned.heroId), font);
        }

        void AddCancel(RectTransform card)
        {
            var bar = ActionBar(card, 68f);
            LinkUI.NewButton("Cancel", bar, "Annuler", Palette.PanelLight, () => { replacingId = null; Refresh(); }, 28);
        }

        static RectTransform ActionBar(RectTransform card, float height)
        {
            var bar = LinkUI.NewImage("Actions", card, LinkUI.Rounded, new Color(0.05f, 0.04f, 0.08f, 0.88f), raycast: true);
            var rt = bar.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(-12f, height);
            rt.anchoredPosition = new Vector2(0f, 6f);
            var v = bar.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(6, 6, 6, 6);
            v.spacing = 6;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = v.childForceExpandHeight = true;
            return rt;
        }

        void OnTeamCardClicked(string id)
        {
            if (replacingId != null)
            {
                string incoming = replacingId;
                replacingId = null;
                if (HeroService.ReplaceInTeam(id, incoming, out var reason)) Game.Popups.Toast($"{NameOf(incoming)} remplace {NameOf(id)}");
                else { Game.Popups.Toast(reason); Refresh(); }
                return;
            }
            if (selectedInTeam && selectedId == id) selectedId = null;
            else { selectedId = id; selectedInTeam = true; }
            Refresh();
        }

        void OnListCardClicked(string id)
        {
            if (replacingId != null)
            {
                bool same = replacingId == id;
                replacingId = null;
                if (same) { Refresh(); return; } // retoucher le héros choisi annule
            }
            if (!selectedInTeam && selectedId == id) selectedId = null;
            else { selectedId = id; selectedInTeam = false; }
            Refresh();
        }

        void Add(string id)
        {
            selectedId = null;
            if (HeroService.TeamFull)
            {
                replacingId = id; // équipe pleine : on choisit qui remplacer
                Refresh();
                return;
            }
            if (!HeroService.AddToTeam(id, out var reason)) { Game.Popups.Toast(reason); Refresh(); }
        }

        void Remove(string id)
        {
            selectedId = null;
            if (!HeroService.RemoveFromTeam(id, out var reason)) { Game.Popups.Toast(reason); Refresh(); }
        }

        void SelectPreset(int index)
        {
            ClearSelection();
            if (index == Game.Player.activePreset) { Refresh(); return; }
            HeroService.SelectPreset(index);
            Game.Popups.Toast($"Équipe {index + 1} chargée");
        }

        // ------------------------------------------------------------------ fiches

        void ShowCollectionEntry(HeroData data)
        {
            var owned = Game.Player.GetHero(data.Id);
            if (owned != null) { ShowDetail(owned); return; }

            var p = Game.Popups.Open(data.displayName, 980f, 1200f, closeCross: true);
            var token = LinkUI.HeroToken(p.Body, data.element, data.heroClass, data.Portrait, 220f);
            token.anchorMin = token.anchorMax = new Vector2(0.5f, 1f);
            token.anchoredPosition = new Vector2(0, -115);
            var stars = LinkUI.Stars(p.Body, Progression.BaseStars(data.rarity), 40f, Palette.Gold);
            stars.anchorMin = stars.anchorMax = new Vector2(0.5f, 1f);
            stars.anchoredPosition = new Vector2(0, -250);

            var sb = new StringBuilder();
            AppendIdentity(sb, data);
            sb.Append($"ATK de base {data.baseAttack}   •   PV de base {data.baseHp}\n");
            AppendCombatStats(sb, data, data.baseElement);
            sb.Append('\n');
            AppendAttacks(sb, data);
            sb.Append("\n<color=#AAA0B9>Pas encore obtenu : invoque-le dans l'onglet Invocation.</color>");
            var text = LinkUI.NewParagraph("Details", p.Body, sb.ToString(), 31, Palette.Text, TextAnchor.UpperLeft);
            LinkUI.Stretch(text.rectTransform, 10f, 0f, 10f, 290f);
            Game.Popups.AddButton(p, "Fermer", Palette.PanelLight, null);
        }

        void ShowDetail(OwnedHero owned)
        {
            detailHero = owned;
            detail = Game.Popups.Open(Game.Data.GetHero(owned.heroId).displayName, 980f, 1700f, closeCross: true);
            detail.OnClosed = () => { detail = null; detailHero = null; };
            FillDetail();
        }

        void FillDetail()
        {
            var owned = detailHero;
            var data = Game.Data.GetHero(owned.heroId);
            LinkUI.ClearChildren(detail.Body);
            LinkUI.ClearChildren(detail.Buttons);

            var token = LinkUI.HeroToken(detail.Body, data.element, data.heroClass, data.Portrait, 220f);
            token.anchorMin = token.anchorMax = new Vector2(0.5f, 1f);
            token.anchoredPosition = new Vector2(0, -115);
            var stars = LinkUI.Stars(detail.Body, owned.stars, 40f, Palette.Gold, owned.transcend, Palette.Transcend);
            stars.anchorMin = stars.anchorMax = new Vector2(0.5f, 1f);
            stars.anchoredPosition = new Vector2(0, -250);
            if (owned.awakenPlus > 0) HeroCardUI.PlusBadge(stars, owned.awakenPlus, 40f);

            int maxLevel = HeroService.MaxLevel(owned);
            var sb = new StringBuilder();
            AppendIdentity(sb, data);
            string xp = owned.level < maxLevel ? $"  <color=#78F08C>(XP {owned.xp} / {Progression.XpToNext(owned.level)})</color>" : "";
            sb.Append($"Niveau {owned.level} / {maxLevel}{xp}   •   ATK {HeroService.Attack(owned)}   •   PV {HeroService.Hp(owned)}\n");
            AppendCombatStats(sb, data, HeroService.ElementDamage(owned));
            sb.Append($"Puissance {GameText.Number(HeroService.Power(owned))}   •   Copies en réserve : {owned.copies}\n\n");
            AppendAttacks(sb, data);
            if (!string.IsNullOrEmpty(data.description)) sb.Append($"\n<i>{data.description}</i>\n");

            sb.Append("\n<color=#AAA0B9>");
            if (owned.level < maxLevel)
                sb.Append($"Niveau suivant : {Progression.LevelUpGold(owned.level)} or + {Progression.LevelUpPotions(owned.level)} potion(s) d'XP\n");
            if (HeroService.AwakenMaxed(owned))
            {
                sb.Append($"Éveil : au maximum ({HeroService.StarsLabel(owned)}).");
            }
            else
            {
                var c = HeroService.CostOfAscend(owned);
                string next = owned.stars < Progression.MaxStars ? $"{owned.stars + 1}*" : $"{owned.stars}* +{owned.awakenPlus + 1}";
                sb.Append($"Éveil {HeroService.StarsLabel(owned)} → {next} : {c.CopiesNeeded} copie(s) du héros (réserve : {owned.copies})");
                if (c.Stones > 0)
                    sb.Append($"\n   copies manquantes remplacées par {c.Stones} Pierres d'éveil (tu en as {Inventory.Material(MaterialType.AwakeningStone)})");
                if (c.Crystals > 0)
                    sb.Append($"\n   + {c.Crystals} {GameText.MaterialName(c.Crystal)} (tu en as {Inventory.Material(c.Crystal)})");
            }
            sb.Append("</color>\n");
            AppendTranscend(sb, owned);

            var text = LinkUI.NewParagraph("Details", detail.Body, sb.ToString(), 29, Palette.Text, TextAnchor.UpperLeft);
            LinkUI.Stretch(text.rectTransform, 10f, 0f, 10f, 290f);

            bool inTeam = HeroService.IsInTeam(owned.heroId);
            bool needsReplace = !inTeam && HeroService.TeamFull;
            // Équipe pleine : la fiche se ferme et on choisit le héros à remplacer (cartes qui oscillent).
            var team = Game.Popups.AddButton(detail, inTeam ? "Retirer" : "Ajouter", Palette.PanelLight, () =>
            {
                if (inTeam) Remove(owned.heroId);
                else Add(owned.heroId);
            }, closeOnClick: needsReplace);
            var lvl = Game.Popups.AddButton(detail, "Niveau +1", Palette.Accent, () =>
            {
                if (!HeroService.TryLevelUp(owned, out var reason)) Game.Popups.Toast(reason);
            }, closeOnClick: false);
            var asc = Game.Popups.AddButton(detail, "Éveil", Palette.RarityColor(Rarity.Epic), () =>
            {
                if (!HeroService.TryAscend(owned, out var reason)) Game.Popups.Toast(reason);
                else Game.Popups.Toast($"{data.displayName} passe à {HeroService.StarsLabel(owned)} !");
            }, closeOnClick: false);
            var tr = Game.Popups.AddButton(detail, "Transcender", Palette.Darken(Palette.Transcend, 0.3f), () =>
            {
                if (!HeroService.TryTranscend(owned, out var reason)) Game.Popups.Toast(reason);
                else Game.Popups.Toast($"{data.displayName} : transcendance {owned.transcend} !");
            }, closeOnClick: false);
            foreach (var b in new[] { team, lvl, asc, tr }) b.GetComponentInChildren<Text>().fontSize = 32; // 4 boutons sur une ligne
            if (!HeroService.CanLevelUp(owned, out _)) ((Image)lvl.targetGraphic).color = Palette.PanelLight;
            if (!HeroService.CanAscend(owned, out _)) ((Image)asc.targetGraphic).color = Palette.PanelLight;
            if (!HeroService.CanTranscend(owned, out _)) ((Image)tr.targetGraphic).color = Palette.PanelLight;
        }

        static void AppendTranscend(StringBuilder sb, OwnedHero owned)
        {
            string violet = ColorUtility.ToHtmlStringRGB(Palette.Transcend);
            int max = HeroService.MaxTranscend(owned);
            int bonus = Mathf.RoundToInt(Progression.TranscendBonus * 100f);
            sb.Append($"<color=#{violet}>Transcendance {owned.transcend} / {max}</color> <color=#AAA0B9>(+{bonus} % ATK et PV par étoile violette)");
            if (owned.transcend >= Progression.MaxStars) sb.Append("\n   au maximum.");
            else if (owned.transcend >= max) sb.Append($"\n   éveille le héros à {owned.stars + 1} étoiles pour aller plus loin.");
            else
            {
                var c = HeroService.CostOfTranscend(owned);
                sb.Append($"\n   suivante : {c.Essence} {GameText.MaterialName(MaterialType.TranscendEssence)} (tu en as {Inventory.Material(MaterialType.TranscendEssence)}) + {GameText.Number(c.Gold)} or");
            }
            sb.Append("</color>");
        }

        /// <summary>Critique, dégâts élémentaires, chance d'effet et effet de l'élément.</summary>
        static void AppendCombatStats(StringBuilder sb, HeroData data, int elementDamage)
        {
            string elemColor = ColorUtility.ToHtmlStringRGB(Palette.Lighten(Palette.Element(data.element), 0.25f));
            sb.Append($"Crit {data.critChance} %   •   <color=#{elemColor}>Élément {elementDamage}</color>   •   Effet {data.effectChance} %\n");
            sb.Append($"<color=#AAA0B9>Effet {GameText.ColorName(data.element)} : {LinkRules.EffectDescription(data.element)}</color>\n");
        }

        static void AppendIdentity(StringBuilder sb, HeroData data)
        {
            sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(Palette.RarityColor(data.rarity))}>{GameText.RarityName(data.rarity)}</color>  •  ");
            sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(Palette.Element(data.element))}>{GameText.ColorName(data.element)}</color>  •  {GameText.ClassName(data.heroClass)}\n");
        }

        static void AppendAttacks(StringBuilder sb, HeroData data)
        {
            sb.Append("<color=#FFD65A>Attaques</color>\n");
            foreach (var a in data.attacks)
                if (a != null) sb.Append($"• <b>{a.displayName}</b> : {a.description}\n");
            if (data.ultimate != null)
                sb.Append($"<color=#FFD65A>Ultime</color> (jauge de {LinkRules.UltimateCharge}) : <b>{data.ultimate.displayName}</b> — {data.ultimate.description}\n");
        }
    }
}
