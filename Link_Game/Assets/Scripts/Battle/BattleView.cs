using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>Trait validé, gardé pour l'affichage jusqu'à la fin du round.</summary>
    public class StrokeVisual
    {
        public readonly List<Vector2Int> Points = new List<Vector2Int>();
        public readonly List<Color> Colors = new List<Color>();
    }

    /// <summary>
    /// Toute la partie VISUELLE du combat : plateau, unités, traits, HUD, effets.
    /// Ne contient aucune règle : <see cref="BattleController"/> décide, la vue affiche.
    /// Optimisations mobile :
    ///  - interface construite une seule fois, cases réutilisées d'un combat à l'autre ;
    ///  - pools pour les textes flottants, flashs, projectiles et segments de trait (aucun Instantiate en combat) ;
    ///  - un Canvas imbriqué par couche (cases / traits / unités / effets) : ce qui bouge ne reconstruit pas le reste.
    /// </summary>
    public class BattleView : MonoBehaviour
    {
        public event Action<PointerEventData> PointerDown, PointerDrag, PointerUp;
        /// <summary>Carte d'un héros touchée (déclenche son ultime si la jauge est pleine).</summary>
        public event Action<HeroUnit> TeamCardClicked;

        const float BoardTop = 760f;
        const float HpBarY = 805f;

        // ------------------------------------------------------------------ éléments
        RectTransform root, boardRect, frameRect;
        RectTransform cellsLayer, flashLayer, pathLayer, unitsLayer, fxLayer;
        Text titleText, waveText, roundText, infoText, hpText, bannerText, topBannerText, chainText;
        RectTransform[] gridGroups;
        int chainShown;
        readonly List<RectTransform> pendingEnemies = new List<RectTransform>();
        RectTransform hpFill;
        Image hpFillImage, screenFlash;
        CanvasGroup bannerGroup, topBannerGroup;
        Coroutine topBannerRoutine;
        RectTransform teamRow;

        Vector2 boardSize;
        float boardCenterY;
        public float CellSize { get; private set; }
        public Vector2 HpBarPos => new Vector2(0, HpBarY);

        class CellView { public Image Slot, Fill, Ring, Heart; }
        class UnitView
        {
            public RectTransform Root;
            public Image Ring, Body, BadgeBg;
            public Text Badge, Preview;
            /// <summary>Effets d'élément en cours (ennemis) : brûlure, étourdi, gel, marques.</summary>
            public Text Status;
            public RectTransform HpFill;
            public Image HpFillImage;
            /// <summary>Sprite affiché (animé si c'est une planche 3×4) ; null = jeton / lettre de secours.</summary>
            public Image Art;
            public Sprite BaseSprite;
            public bool Animated;
            public Facing Facing = Facing.Down;
            public bool Walking;
            public int LastFrame = -1;
            public float RingAlpha = 1f;
        }
        class TeamCard
        {
            public Image Frame, GaugeFill, HpFill;
            public RectTransform Gauge;
            public Text ReadyLabel, KoLabel;
            public CanvasGroup Group;
            public bool InStroke, Ready, Dead;
            public Color LinkColor;
        }

        readonly List<CellView> cellPool = new List<CellView>();
        CellView[,] cells;
        readonly Dictionary<HeroUnit, UnitView> heroViews = new Dictionary<HeroUnit, UnitView>();
        readonly Dictionary<EnemyUnit, UnitView> enemyViews = new Dictionary<EnemyUnit, UnitView>();
        readonly Dictionary<HeroUnit, TeamCard> teamCards = new Dictionary<HeroUnit, TeamCard>();

        /// <summary>Indicateurs affichés pendant la marche d'un héros (créés à la 1re utilisation, puis réutilisés).</summary>
        class WalkFx
        {
            public Image Range;            // archers : cercle de portée
            public RectTransform Aura;     // mages : cercle tournant
            public Image BeamRow, BeamCol; // guerriers : rectangles des rayons
            public Color Color;
        }
        readonly Dictionary<HeroUnit, WalkFx> walkFx = new Dictionary<HeroUnit, WalkFx>();
        const int AuraRunes = 8;

        ComponentPool<Image> linePool, dotPool, flashPool, projectilePool;
        ComponentPool<Text> floatPool;

        // ================================================================== construction (une fois)

        public void Build(RectTransform parent)
        {
            root = parent;
            var center = new Vector2(0.5f, 0.5f);

            titleText = LinkUI.NewText("Title", root, "", 32, Palette.MutedText);
            LinkUI.Place(titleText.rectTransform, center, new Vector2(0, 858), new Vector2(900, 50));
            waveText = LinkUI.NewText("Wave", root, "", 50, Palette.Text, TextAnchor.MiddleLeft);
            LinkUI.Place(waveText.rectTransform, center, new Vector2(-100, 910), new Vector2(500, 70)); // à gauche : bouton AUTO
            roundText = LinkUI.NewText("Round", root, "", 42, Palette.MutedText, TextAnchor.MiddleRight);
            LinkUI.Place(roundText.rectTransform, center, new Vector2(170, 910), new Vector2(300, 70));

            var hpBg = LinkUI.NewImage("PartyHP", root, LinkUI.Rounded, Palette.Panel);
            LinkUI.Place(hpBg.rectTransform, center, HpBarPos, new Vector2(960, 44));
            hpFillImage = LinkUI.NewImage("Fill", hpBg.rectTransform, LinkUI.Rounded, Palette.Heal);
            hpFill = hpFillImage.rectTransform;
            LinkUI.Stretch(hpFill, 4f);
            hpText = LinkUI.NewText("HP", hpBg.rectTransform, "", 30, Color.white);
            LinkUI.Stretch(hpText.rectTransform);

            var frame = LinkUI.NewImage("BoardFrame", root, LinkUI.Rounded, Palette.Hole);
            frameRect = frame.rectTransform;
            boardRect = LinkUI.NewRect("Board", root);
            cellsLayer = Layer("Cells", boardRect);
            flashLayer = Layer("Flashes", boardRect);
            pathLayer = Layer("Paths", boardRect);
            unitsLayer = Layer("Units", boardRect);

            // Ce qui forme la « grille » (cadre, cases, traits, flashs) : masqué / révélé pendant les scènes d'entrée.
            gridGroups = new[] { frameRect, cellsLayer, flashLayer, pathLayer };
            foreach (var g in gridGroups)
            {
                var cg = g.gameObject.AddComponent<CanvasGroup>();
                cg.blocksRaycasts = false;
            }

            var input = LinkUI.NewImage("Input", boardRect, LinkUI.Square, Color.clear, raycast: true);
            LinkUI.Stretch(input.rectTransform, -20f);
            var surface = input.gameObject.AddComponent<BoardInputSurface>();
            surface.PointerDown = e => PointerDown?.Invoke(e);
            surface.PointerDrag = e => PointerDrag?.Invoke(e);
            surface.PointerUp = e => PointerUp?.Invoke(e);

            infoText = LinkUI.NewText("Info", root, "", 30, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Normal);
            teamRow = LinkUI.NewRect("Team", root);

            var rules = LinkUI.NewText("Rules", root,
                "Chemin long = plus de dégâts  •  Chaque héros lié : +25%\n" +
                "Carte pleine = PERFECT  •  Carte pleine + tous liés en un trait = FULL LINK\n" +
                "Feu > Vent > Eau > Feu, Lumière <> Ombre  •  Chiffre ennemi = rounds avant attaque (ZONE = toute l'équipe)",
                25, Palette.MutedText, TextAnchor.MiddleCenter, FontStyle.Normal);
            LinkUI.Place(rules.rectTransform, center, new Vector2(0, -870), new Vector2(1060, 120));

            fxLayer = Layer("FX", root);

            // Compteur de chaîne affiché au bout du trait (« 3Chain x1.3 »).
            chainText = LinkUI.NewText("Chain", fxLayer, "", 50, Palette.Gold);
            chainText.fontStyle = FontStyle.BoldAndItalic;
            chainText.rectTransform.anchorMin = chainText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            chainText.rectTransform.sizeDelta = new Vector2(420, 80);
            var chainOutline = chainText.gameObject.AddComponent<Outline>();
            chainOutline.effectColor = new Color(0.25f, 0.05f, 0.2f, 0.9f);
            chainOutline.effectDistance = new Vector2(3, -3);
            chainText.enabled = false;

            screenFlash = LinkUI.NewImage("ScreenFlash", root, LinkUI.Square, Color.clear);
            LinkUI.Stretch(screenFlash.rectTransform);

            var banner = LinkUI.NewRect("Banner", root);
            bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerGroup.blocksRaycasts = false;
            var bannerBg = LinkUI.NewImage("Bg", banner, LinkUI.Square, new Color(0, 0, 0, 0.6f));
            LinkUI.Stretch(bannerBg.rectTransform);
            bannerText = LinkUI.NewText("Text", banner, "", 84, Palette.Gold);
            LinkUI.Stretch(bannerText.rectTransform);

            // Bandeau du haut pour les liens : ne gêne pas le tracé du trait suivant.
            var top = LinkUI.NewRect("TopBanner", root);
            LinkUI.Place(top, center, new Vector2(0, 880), new Vector2(1080, 130));
            topBannerGroup = top.gameObject.AddComponent<CanvasGroup>();
            topBannerGroup.alpha = 0f;
            topBannerGroup.blocksRaycasts = false;
            var topBg = LinkUI.NewImage("Bg", top, LinkUI.Square, new Color(0, 0, 0, 0.75f));
            LinkUI.Stretch(topBg.rectTransform);
            topBannerText = LinkUI.NewText("Text", top, "", 64, Palette.Gold);
            LinkUI.Stretch(topBannerText.rectTransform);

            // Pools (pré-chauffés pour éviter des créations pendant le premier combat).
            linePool = new ComponentPool<Image>(() => PoolImage("Line", pathLayer, LinkUI.Square), 24);
            dotPool = new ComponentPool<Image>(() => PoolImage("Dot", pathLayer, LinkUI.Circle), 28);
            flashPool = new ComponentPool<Image>(() => PoolImage("Flash", flashLayer, LinkUI.Rounded), 30);
            projectilePool = new ComponentPool<Image>(() => PoolImage("Arrow", fxLayer, LinkUI.Diamond), 10);
            floatPool = new ComponentPool<Text>(() =>
            {
                var t = LinkUI.NewText("Float", fxLayer, "", 46, Color.white);
                t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                t.rectTransform.sizeDelta = new Vector2(300, 100);
                return t;
            }, 12);
        }

        static RectTransform Layer(string name, RectTransform parent)
        {
            var rt = LinkUI.NewRect(name, parent);
            LinkUI.Stretch(rt);
            rt.gameObject.AddComponent<Canvas>(); // couche isolée : ses changements ne reconstruisent qu'elle
            return rt;
        }

        static Image PoolImage(string name, RectTransform parent, Sprite sprite)
        {
            var img = LinkUI.NewImage(name, parent, sprite, Color.white);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            return img;
        }

        // ================================================================== mise en place d'un combat

        /// <summary>Dimensionne le plateau pour cette carte et réutilise les cases existantes.</summary>
        public void SetupBoard(LinkBoard board)
        {
            StopAllCoroutines();
            ClearUnits();
            foreach (var go in transientFx) if (go != null) Destroy(go);
            transientFx.Clear();
            pendingEnemies.Clear();
            chainText.enabled = false;
            chainShown = 0;
            linePool.ReleaseAll();
            dotPool.ReleaseAll();
            flashPool.ReleaseAll();
            projectilePool.ReleaseAll();
            floatPool.ReleaseAll();
            bannerGroup.alpha = 0f;
            topBannerGroup.alpha = 0f;
            screenFlash.color = Color.clear;

            CellSize = Mathf.Floor(Mathf.Min(1000f / board.Width, 960f / board.Height, 190f));
            boardSize = new Vector2(board.Width * CellSize, board.Height * CellSize);
            boardCenterY = BoardTop - boardSize.y * 0.5f;
            var center = new Vector2(0.5f, 0.5f);
            LinkUI.Place(frameRect, center, new Vector2(0, boardCenterY), boardSize + Vector2.one * 24f);
            LinkUI.Place(boardRect, center, new Vector2(0, boardCenterY), boardSize);
            LinkUI.Place(infoText.rectTransform, center, new Vector2(0, boardCenterY - boardSize.y * 0.5f - 62f), new Vector2(1040, 90));
            LinkUI.Place(((RectTransform)bannerGroup.transform), center, new Vector2(0, boardCenterY), new Vector2(1080, 200));

            cells = new CellView[board.Width, board.Height];
            int needed = board.Width * board.Height;
            while (cellPool.Count < needed) cellPool.Add(CreateCellView());
            int index = 0;
            for (int x = 0; x < board.Width; x++)
                for (int y = 0; y < board.Height; y++)
                {
                    var c = cellPool[index++];
                    c.Slot.gameObject.SetActive(true);
                    LinkUI.Place(c.Slot.rectTransform, center, CellPos(new Vector2Int(x, y)), Vector2.one * (CellSize - 4f));
                    c.Ring.rectTransform.sizeDelta = Vector2.one * CellSize * 0.66f;
                    c.Heart.rectTransform.sizeDelta = Vector2.one * CellSize * 0.45f;
                    cells[x, y] = c;
                }
            for (int i = index; i < cellPool.Count; i++) cellPool[i].Slot.gameObject.SetActive(false);
        }

        CellView CreateCellView()
        {
            var center = new Vector2(0.5f, 0.5f);
            var slot = LinkUI.NewImage("Cell", cellsLayer, LinkUI.Rounded, Palette.FloorA);
            var fill = LinkUI.NewImage("Fill", slot.rectTransform, LinkUI.Rounded, Color.white);
            LinkUI.Stretch(fill.rectTransform);
            var ring = LinkUI.NewImage("Ring", slot.rectTransform, LinkUI.Ring, new Color(1f, 1f, 1f, 0.9f));
            LinkUI.Place(ring.rectTransform, center, Vector2.zero, Vector2.one * 100f);
            var heart = LinkUI.NewImage("Heart", slot.rectTransform, LinkUI.Heart, new Color32(255, 110, 160, 255));
            LinkUI.Place(heart.rectTransform, center, Vector2.zero, Vector2.one * 60f);
            return new CellView { Slot = slot, Fill = fill, Ring = ring, Heart = heart };
        }

        public void SetupTeamCards(IReadOnlyList<HeroUnit> heroes)
        {
            LinkUI.ClearChildren(teamRow);
            teamCards.Clear();
            var center = new Vector2(0.5f, 0.5f);
            float y = boardCenterY - boardSize.y * 0.5f - 230f;
            LinkUI.Place(teamRow, center, new Vector2(0, y), new Vector2(1040, 220));
            int n = Mathf.Max(1, heroes.Count);
            float w = Mathf.Min(250f, 1040f / n - 12f);
            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i];
                float x = (i - (n - 1) * 0.5f) * (w + 12f);
                var frame = LinkUI.NewImage("Card " + h.Spec.Name, teamRow, LinkUI.Rounded, Palette.Panel, raycast: true);
                LinkUI.Place(frame.rectTransform, center, new Vector2(x, 0), new Vector2(w, 210));
                var button = frame.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None; // la couleur du cadre est gérée à la main
                var unit = h;
                button.onClick.AddListener(() => TeamCardClicked?.Invoke(unit));
                var group = frame.gameObject.AddComponent<CanvasGroup>();
                var inner = LinkUI.NewImage("Inner", frame.rectTransform, LinkUI.Rounded, Palette.Panel);
                LinkUI.Stretch(inner.rectTransform, 6f);

                // Jeton à la couleur de LIEN (celle des cases), l'élément réel est écrit en dessous.
                var token = LinkUI.HeroToken(inner.rectTransform, h.Color, h.Spec.Class, h.Spec.Sprite, 76f);
                token.anchorMin = token.anchorMax = new Vector2(0.5f, 1f);
                token.anchoredPosition = new Vector2(0, -48);
                var name = LinkUI.NewText("Name", inner.rectTransform, h.Spec.Name, 26, Palette.Text);
                LinkUI.Place(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 92), new Vector2(w - 10, 32));
                var elem = $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.Lighten(Palette.Element(h.Element), 0.25f))}>{GameText.ColorName(h.Element)}</color>";
                var info = LinkUI.NewText("Info", inner.rectTransform, $"{elem} • ATK {h.Spec.Attack}", 21, Palette.MutedText, TextAnchor.MiddleCenter, FontStyle.Normal);
                LinkUI.Place(info.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 62), new Vector2(w - 10, 26));

                // PV du héros.
                var hpBg = LinkUI.NewImage("HP", inner.rectTransform, LinkUI.Square, new Color(0, 0, 0, 0.55f));
                LinkUI.Place(hpBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 38), new Vector2(w - 34, 14));
                var hpFill = LinkUI.NewImage("Fill", hpBg.rectTransform, LinkUI.Square, Palette.Heal);
                LinkUI.Stretch(hpFill.rectTransform);
                var ko = LinkUI.NewText("KO", inner.rectTransform, "K.O.", 44, Palette.Hurt);
                LinkUI.Place(ko.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -48), new Vector2(w, 60));
                ko.enabled = false;

                // Jauge d'ultime.
                var gauge = LinkUI.NewImage("Gauge", inner.rectTransform, LinkUI.Square, new Color(0, 0, 0, 0.55f));
                LinkUI.Place(gauge.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 16), new Vector2(w - 34, 12));
                var fill = LinkUI.NewImage("Fill", gauge.rectTransform, LinkUI.Square, Palette.Lighten(Palette.Element(h.Color)));
                LinkUI.Stretch(fill.rectTransform);
                fill.rectTransform.anchorMax = new Vector2(0f, 1f);
                var ready = LinkUI.NewText("Ready", inner.rectTransform, "ULTIME !", 30, Palette.Gold);
                LinkUI.Place(ready.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -26), new Vector2(w, 40));
                ready.enabled = false;
                gauge.gameObject.SetActive(h.Spec.Ultimate != null);

                teamCards[h] = new TeamCard
                {
                    Frame = frame, Group = group, Gauge = gauge.rectTransform, GaugeFill = fill, HpFill = hpFill,
                    ReadyLabel = ready, KoLabel = ko, LinkColor = Palette.Element(h.Color),
                };
                SetUltimate(h, h.Spec.Ultimate != null ? (float)h.Charge / LinkRules.UltimateCharge : 0f, h.UltimateReady);
                UpdateHeroHp(h);
            }
        }

        public void UpdateTeamCard(HeroUnit h, bool inStroke)
        {
            if (!teamCards.TryGetValue(h, out var card)) return;
            card.InStroke = inStroke;
            if (!card.Ready) card.Frame.color = inStroke ? Palette.Lighten(card.LinkColor) : Palette.Panel;
            card.Group.alpha = CardAlpha(h, card);
        }

        static float CardAlpha(HeroUnit h, TeamCard card) => card.Dead ? 0.35f : (h.Done && !card.Ready ? 0.45f : 1f);

        /// <summary>Barre de PV du héros (carte d'équipe + sous son sprite) ; K.O. à 0.</summary>
        public void UpdateHeroHp(HeroUnit h)
        {
            float r = h.MaxHp > 0 ? Mathf.Clamp01((float)h.Hp / h.MaxHp) : 0f;
            var col = Color.Lerp(Palette.Hurt, Palette.Heal, r);
            if (teamCards.TryGetValue(h, out var card))
            {
                card.HpFill.rectTransform.anchorMax = new Vector2(r, 1f);
                card.HpFill.color = col;
                card.Dead = h.IsDead;
                card.KoLabel.enabled = h.IsDead;
                card.Group.alpha = CardAlpha(h, card);
            }
            if (heroViews.TryGetValue(h, out var v) && v.HpFill != null)
            {
                v.HpFill.anchorMax = new Vector2(r, 1f);
                v.HpFillImage.color = col;
            }
        }

        /// <summary>Met à jour la jauge d'ultime (0..1) ; prête = cadre doré clignotant + « ULTIME ! ».</summary>
        public void SetUltimate(HeroUnit h, float ratio, bool ready)
        {
            if (!teamCards.TryGetValue(h, out var card)) return;
            card.GaugeFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            card.GaugeFill.color = ready ? Palette.Gold : Palette.Lighten(card.LinkColor);
            card.ReadyLabel.enabled = ready;
            if (card.Ready && !ready) card.Frame.color = card.InStroke ? Palette.Lighten(card.LinkColor) : Palette.Panel;
            card.Ready = ready;
            card.Group.alpha = CardAlpha(h, card);
        }

        // ================================================================== HUD

        public void SetTitle(string t) => titleText.text = t;
        public void SetHeader(string wave, string round) { waveText.text = wave; roundText.text = round; }
        public void SetInfo(string t) => infoText.text = t;

        public void SetPartyHp(int hp, int max)
        {
            hpText.text = $"{hp} / {max}";
            float r = max > 0 ? (float)hp / max : 0f;
            hpFill.anchorMax = new Vector2(r, 1f);
            hpFillImage.color = Color.Lerp(Palette.Hurt, Palette.Heal, r);
        }

        // ================================================================== cases

        public Vector2 CellPos(Vector2Int p) =>
            new Vector2((p.x + 0.5f) * CellSize - boardSize.x * 0.5f, (p.y + 0.5f) * CellSize - boardSize.y * 0.5f);

        public Vector2 BoardToCanvas(Vector2 boardLocal) => boardLocal + new Vector2(0, boardCenterY);

        /// <summary>Position du doigt en coordonnées de grille (la case (x, y) couvre [x, x+1[ × [y, y+1[).</summary>
        public bool TryGetBoardPoint(PointerEventData e, out Vector2 point)
        {
            point = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(boardRect, e.position, e.pressEventCamera, out var local))
                return false;
            point = new Vector2((local.x + boardSize.x * 0.5f) / CellSize, (local.y + boardSize.y * 0.5f) / CellSize);
            return true;
        }

        public bool TryGetCell(PointerEventData e, LinkBoard board, bool strict, out Vector2Int cell)
        {
            cell = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(boardRect, e.position, e.pressEventCamera, out var local))
                return false;
            float fx = (local.x + boardSize.x * 0.5f) / CellSize;
            float fy = (local.y + boardSize.y * 0.5f) / CellSize;
            cell = new Vector2Int(Mathf.FloorToInt(fx), Mathf.FloorToInt(fy));
            if (!board.IsFloor(cell)) return false;
            // En glissant, il faut être proche du centre de la case : évite les changements de direction involontaires.
            if (strict && new Vector2(fx - cell.x - 0.5f, fy - cell.y - 0.5f).sqrMagnitude > 0.45f * 0.45f) return false;
            return true;
        }

        public void RefreshCells(LinkBoard board, LinkStroke stroke)
        {
            for (int x = 0; x < board.Width; x++)
                for (int y = 0; y < board.Height; y++)
                    RefreshCell(board, stroke, new Vector2Int(x, y));
        }

        public void RefreshCell(LinkBoard board, LinkStroke stroke, Vector2Int p)
        {
            var v = cells[p.x, p.y];
            var c = board[p];
            if (!c.Floor)
            {
                v.Slot.enabled = v.Fill.enabled = v.Ring.enabled = v.Heart.enabled = false;
                return;
            }
            v.Slot.enabled = true;
            v.Slot.color = (p.x + p.y) % 2 == 0 ? Palette.FloorA : Palette.FloorB;
            v.Heart.enabled = c.Heart;

            var endpointOwner = board.EndpointOwner(p);
            var strokeOwner = stroke != null ? stroke.OwnerOf(p) : null;
            if (c.FillOwner >= 0)
            {
                v.Fill.enabled = true;
                v.Fill.color = Palette.Element(board.Heroes[c.FillOwner].Color);
            }
            else if (strokeOwner != null)
            {
                v.Fill.enabled = true;
                v.Fill.color = Palette.WithAlpha(Palette.Element(strokeOwner.Color), 0.8f);
            }
            else if (endpointOwner != null)
            {
                v.Fill.enabled = true;
                v.Fill.color = Palette.Element(endpointOwner.Color);
            }
            else v.Fill.enabled = false;

            v.Ring.enabled = endpointOwner != null && !endpointOwner.Done;
        }

        // ================================================================== traits

        public void DrawPaths(List<StrokeVisual> committed, LinkStroke stroke)
        {
            linePool.ReleaseAll();
            dotPool.ReleaseAll();
            foreach (var s in committed) DrawPolyline(s.Points, s.Colors, 0.75f);
            if (stroke == null) return;
            strokePoints.Clear();
            strokeColors.Clear();
            foreach (var seg in stroke.Segments)
            {
                var col = Palette.Element(seg.Hero.Color);
                foreach (var c in seg.Cells) { strokePoints.Add(c); strokeColors.Add(col); }
            }
            DrawPolyline(strokePoints, strokeColors, 1f);
        }

        readonly List<Vector2Int> strokePoints = new List<Vector2Int>();
        readonly List<Color> strokeColors = new List<Color>();

        void DrawPolyline(List<Vector2Int> pts, List<Color> cols, float alpha)
        {
            float width = CellSize * 0.12f;
            for (int i = 0; i < pts.Count; i++)
            {
                var dot = dotPool.Get();
                dot.rectTransform.anchoredPosition = CellPos(pts[i]);
                dot.rectTransform.sizeDelta = Vector2.one * width * 1.8f;
                dot.color = Palette.WithAlpha(Palette.Lighten(cols[i]), alpha);
                if (i == 0) continue;
                var line = linePool.Get();
                Vector2 a = CellPos(pts[i - 1]), b = CellPos(pts[i]);
                line.rectTransform.anchoredPosition = (a + b) * 0.5f;
                line.rectTransform.sizeDelta = new Vector2((b - a).magnitude + width * 0.5f, width);
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
                bool link = cols[i] != cols[i - 1]; // passage d'un héros à l'autre : trait blanc
                line.color = Palette.WithAlpha(link ? Color.white : Palette.Lighten(cols[i]), alpha);
            }
        }

        // ================================================================== unités

        public void ClearUnits()
        {
            foreach (var v in heroViews.Values) if (v.Root != null) Destroy(v.Root.gameObject);
            foreach (var v in enemyViews.Values) if (v.Root != null) Destroy(v.Root.gameObject);
            foreach (var fx in walkFx.Values)
            {
                if (fx.Range != null) Destroy(fx.Range.gameObject);
                if (fx.Aura != null) Destroy(fx.Aura.gameObject);
                if (fx.BeamRow != null) Destroy(fx.BeamRow.gameObject);
                if (fx.BeamCol != null) Destroy(fx.BeamCol.gameObject);
            }
            heroViews.Clear();
            enemyViews.Clear();
            walkFx.Clear();
        }

        /// <summary>
        /// Héros sur le plateau : son sprite seul, en entier (sans rond), tourné vers sa direction de marche.
        /// Sans sprite : jeton rond de secours à la couleur de lien.
        /// </summary>
        public RectTransform CreateHeroView(HeroUnit h)
        {
            bool hasArt = h.Spec.Sprite != null;
            float s = CellSize * (hasArt ? 1f : 0.8f);
            var v = new UnitView { Root = LinkUI.NewRect("Hero " + h.Spec.Name, unitsLayer) };
            LinkUI.Place(v.Root, new Vector2(0.5f, 0.5f), CellPos(h.Start), Vector2.one * s);
            v.Ring = LinkUI.NewImage("Ring", v.Root, hasArt ? LinkUI.Ring : LinkUI.Circle, Color.white);
            LinkUI.Stretch(v.Ring.rectTransform, hasArt ? 2f : -9f);
            v.Ring.enabled = false;
            if (hasArt)
            {
                v.BaseSprite = h.Spec.Sprite;
                v.Animated = SheetFrames.IsSheet(v.BaseSprite);
                v.Art = LinkUI.NewImage("Sprite", v.Root, SheetFrames.Get(v.BaseSprite, (int)Facing.Down, 1), Color.white);
                v.Art.preserveAspect = true;
                LinkUI.Stretch(v.Art.rectTransform);

                // Petite barre de PV sous les pieds.
                var hpBg = LinkUI.NewImage("HPBg", v.Root, LinkUI.Square, new Color(0, 0, 0, 0.7f));
                LinkUI.Place(hpBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, s * 0.03f), new Vector2(s * 0.7f, s * 0.07f));
                v.HpFillImage = LinkUI.NewImage("HP", hpBg.rectTransform, LinkUI.Square, Palette.Heal);
                v.HpFill = v.HpFillImage.rectTransform;
                LinkUI.Stretch(v.HpFill);
            }
            else
            {
                var token = LinkUI.HeroToken(v.Root, h.Color, h.Spec.Class, null, s); // couleur de lien unique
                LinkUI.Stretch(token);
            }
            heroViews[h] = v;
            UpdateHeroHp(h);
            return v.Root;
        }

        public RectTransform HeroRect(HeroUnit h) => heroViews.TryGetValue(h, out var v) ? v.Root : null;

        /// <summary>Anneau autour d'un héros : blanc = dans le trait, couleur = peut être relié. null = caché.</summary>
        public void SetHeroRing(HeroUnit h, Color? color)
        {
            if (!heroViews.TryGetValue(h, out var v)) return;
            v.Ring.enabled = color.HasValue;
            if (color.HasValue) v.Ring.color = color.Value;
        }

        /// <summary>Oriente le héros (ligne de sa planche) et lance / arrête l'animation de marche.</summary>
        public void SetHeroFacing(HeroUnit h, Facing facing, bool walking)
        {
            if (!heroViews.TryGetValue(h, out var v)) return;
            v.Facing = facing;
            v.Walking = walking;
        }

        /// <summary>Héros touché par un ennemi : tremblement + flash rouge + dégâts affichés au-dessus.</summary>
        public void HitHero(HeroUnit h, int damage)
        {
            if (!heroViews.TryGetValue(h, out var v)) return;
            StartCoroutine(Shake(v.Root, v.Root.anchoredPosition, 10f, 0.25f));
            if (v.Art != null) StartCoroutine(FlashGraphic(v.Art, new Color(1f, 0.3f, 0.3f), Color.white, 0.3f));
            FloatText(BoardToCanvas(v.Root.anchoredPosition) + new Vector2(0, CellSize * 0.35f), "-" + damage, Palette.Hurt, 46);
            UpdateHeroHp(h);
        }

        /// <summary>Héros K.O. : il s'efface du plateau (sa carte d'équipe affiche « K.O. »).</summary>
        public void KillHero(HeroUnit h)
        {
            UpdateHeroHp(h);
            if (!heroViews.TryGetValue(h, out var v)) return;
            HideWalkFx(h);
            StartCoroutine(FadeOutHero(v.Root));
        }

        static IEnumerator FadeOutHero(RectTransform rt)
        {
            var group = rt.GetComponent<CanvasGroup>();
            if (group == null) group = rt.gameObject.AddComponent<CanvasGroup>();
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                group.alpha = 1f - t / 0.5f;
                rt.localRotation = Quaternion.Euler(0, 0, 90f * t / 0.5f);
                yield return null;
            }
            if (rt != null) rt.gameObject.SetActive(false);
        }

        /// <summary>Centre (coordonnées plateau) d'un ennemi, qu'il occupe 1 case ou 2×2.</summary>
        public Vector2 EnemyCenter(EnemyUnit e) => CellPos(e.Pos) + Vector2.one * ((e.Size - 1) * 0.5f * CellSize);

        /// <param name="reveal">false = caché (échelle 0) jusqu'à <see cref="RevealEnemies"/>.</param>
        public void CreateEnemyView(EnemyUnit e, bool reveal = true)
        {
            var elem = Palette.Element(e.Spec.Element);
            bool hasArt = e.Spec.Sprite != null;
            // Avec sprite : le monstre seul, sans fond. Un boss géant couvre ses 2×2 cases.
            float s = e.Size > 1 ? CellSize * (e.Size - 0.1f) : CellSize * (hasArt ? 0.95f : (e.Spec.IsBoss ? 0.86f : 0.76f));
            var v = new UnitView { Root = LinkUI.NewRect("Enemy " + e.Spec.Name, unitsLayer) };
            LinkUI.Place(v.Root, new Vector2(0.5f, 0.5f), EnemyCenter(e), Vector2.one * s);

            // Cadre de ciblage (aperçu des dégâts / choix de cible d'ultime), discret derrière un sprite.
            v.Ring = LinkUI.NewImage("TargetRing", v.Root, LinkUI.Rounded, Palette.Gold);
            LinkUI.Stretch(v.Ring.rectTransform, hasArt ? 0f : -7f);
            v.RingAlpha = hasArt ? 0.4f : 1f;
            v.Ring.enabled = false;

            if (hasArt)
            {
                v.BaseSprite = e.Spec.Sprite;
                v.Animated = SheetFrames.IsSheet(v.BaseSprite);
                v.Art = LinkUI.NewImage("Sprite", v.Root, v.BaseSprite, Color.white);
                v.Art.preserveAspect = true;
                LinkUI.Stretch(v.Art.rectTransform);
            }
            else
            {
                var border = LinkUI.NewImage("Element", v.Root, LinkUI.Rounded, elem);
                LinkUI.Stretch(border.rectTransform);
                v.Body = LinkUI.NewImage("Body", v.Root, LinkUI.Rounded, Palette.EnemyBody);
                LinkUI.Stretch(v.Body.rectTransform, e.Spec.IsBoss ? 9f : 6f);
                var letter = LinkUI.NewText("Letter", v.Root, e.Spec.Name.Length > 0 ? e.Spec.Name.Substring(0, 1) : "?", Mathf.RoundToInt(s * 0.45f), Palette.Lighten(elem));
                LinkUI.Stretch(letter.rectTransform);
                var label = LinkUI.NewText("Name", v.Root, e.Spec.Name, Mathf.RoundToInt(CellSize * (e.Size > 1 ? 0.2f : 0.115f)), Palette.Text);
                LinkUI.Place(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -s * 0.14f), new Vector2(s, s * 0.2f));
            }

            var hpBg = LinkUI.NewImage("HPBg", v.Root, LinkUI.Square, new Color(0, 0, 0, 0.7f));
            LinkUI.Place(hpBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, s * (hasArt ? 0.04f : 0.1f)), new Vector2(s * 0.8f, s * (e.Size > 1 ? 0.05f : 0.08f)));
            var hp = LinkUI.NewImage("HP", hpBg.rectTransform, LinkUI.Square, Palette.Hurt);
            v.HpFill = hp.rectTransform;
            LinkUI.Stretch(v.HpFill);

            // Compte à rebours d'attaque ; « ZONE » = cet ennemi frappe toute l'équipe.
            float badge = CellSize * 0.3f;
            v.BadgeBg = LinkUI.NewImage("Countdown", v.Root, LinkUI.Circle, Palette.Hurt);
            LinkUI.Place(v.BadgeBg.rectTransform, new Vector2(1f, 1f), new Vector2(-badge * 0.25f, -badge * 0.25f), Vector2.one * badge);
            if (e.Spec.AttackAll)
            {
                var zone = LinkUI.NewText("Zone", v.BadgeBg.rectTransform, "ZONE", Mathf.RoundToInt(badge * 0.32f), Palette.Gold);
                LinkUI.Place(zone.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, -badge * 0.2f), new Vector2(badge * 2f, badge * 0.4f));
            }
            v.Badge = LinkUI.NewText("N", v.BadgeBg.rectTransform, "", Mathf.RoundToInt(badge * 0.68f), Color.white);
            LinkUI.Stretch(v.Badge.rectTransform);

            v.Preview = LinkUI.NewText("Preview", v.Root, "", Mathf.RoundToInt(CellSize * 0.2f), Palette.Gold);
            LinkUI.Place(v.Preview.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -s * 0.02f), new Vector2(s, s * 0.3f));

            // Effets en cours, empilés au-dessus de l'ennemi.
            v.Status = LinkUI.NewText("Status", v.Root, "", Mathf.RoundToInt(CellSize * 0.14f), Color.white, TextAnchor.LowerCenter);
            var srt = v.Status.rectTransform;
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 1f);
            srt.pivot = new Vector2(0.5f, 0f);
            srt.anchoredPosition = new Vector2(0, -s * 0.05f);
            srt.sizeDelta = new Vector2(s * 1.4f, CellSize * 0.6f);
            v.Status.horizontalOverflow = HorizontalWrapMode.Overflow;
            v.Status.verticalOverflow = VerticalWrapMode.Overflow;

            enemyViews[e] = v;
            if (reveal) StartCoroutine(GrowIn(v.Root, 0.3f));
            else { v.Root.localScale = Vector3.zero; pendingEnemies.Add(v.Root); }
            UpdateEnemy(e);
        }

        /// <summary>Fait surgir les ennemis cachés (après l'apparition de la grille).</summary>
        public void RevealEnemies()
        {
            for (int i = 0; i < pendingEnemies.Count; i++)
                if (pendingEnemies[i] != null) StartCoroutine(GrowInDelayed(pendingEnemies[i], i * 0.07f));
            pendingEnemies.Clear();
        }

        IEnumerator GrowInDelayed(RectTransform rt, float delay)
        {
            if (delay > 0f) yield return Waits.Seconds(delay);
            yield return GrowIn(rt, 0.3f);
        }

        // ------------------------------------------------------------------ scènes d'entrée / sortie

        public void SetGridAlpha(float alpha)
        {
            foreach (var g in gridGroups)
            {
                g.GetComponent<CanvasGroup>().alpha = alpha;
                g.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, alpha);
            }
        }

        public IEnumerator FadeGrid(float from, float to, float duration)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                SetGridAlpha(Mathf.Lerp(from, to, k * k * (3f - 2f * k)));
                yield return null;
            }
            SetGridAlpha(to);
        }

        /// <summary>Position juste sous le plateau, dans la colonne de la case (départ de la marche d'entrée).</summary>
        public Vector2 BelowBoard(Vector2Int cell) => new Vector2(CellPos(cell).x, -boardSize.y * 0.5f - CellSize * 0.9f);

        /// <summary>Position juste au-dessus du plateau (sortie de fin de vague).</summary>
        public Vector2 AboveBoard(Vector2 from) => new Vector2(from.x, boardSize.y * 0.5f + CellSize * 0.9f);

        public void SetHeroAlpha(HeroUnit h, float alpha)
        {
            if (!heroViews.TryGetValue(h, out var v)) return;
            var cg = v.Root.GetComponent<CanvasGroup>();
            if (cg == null) cg = v.Root.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = alpha;
        }

        /// <summary>Compteur de chaîne au bout du trait. <paramref name="head"/> null ou chaîne &lt; 2 : caché.</summary>
        public void SetChain(Vector2Int? head, int count, float multiplier)
        {
            if (head == null || count < 2)
            {
                chainText.enabled = false;
                chainShown = 0;
                return;
            }
            chainText.enabled = true;
            chainText.text = $"{count}Chain  x{multiplier:0.0#}";
            chainText.color = count >= Progression.TeamSize ? Palette.Gold : Color.Lerp(new Color32(255, 170, 230, 255), Palette.Gold, (count - 2) / 3f);
            chainText.rectTransform.anchoredPosition = BoardToCanvas(CellPos(head.Value)) + new Vector2(0, CellSize * 0.75f);
            if (count != chainShown) StartCoroutine(Punch(chainText.rectTransform, 1.35f, 0.2f)); // petit « pop » à chaque nouveau lien
            chainShown = count;
        }

        public RectTransform EnemyRect(EnemyUnit e) => enemyViews.TryGetValue(e, out var v) ? v.Root : null;

        public void UpdateEnemy(EnemyUnit e)
        {
            if (!enemyViews.TryGetValue(e, out var v)) return;
            v.HpFill.anchorMax = new Vector2(Mathf.Clamp01((float)e.Hp / e.Spec.MaxHp), 1f);
            v.Badge.text = e.Countdown.ToString();
            v.BadgeBg.color = e.Countdown <= 1 ? Palette.Hurt : (Color)new Color32(70, 60, 85, 255);
            v.BadgeBg.gameObject.SetActive(!e.IsDead);
            v.Status.text = e.IsDead ? "" : StatusText(e);
            if (v.Art != null) v.Art.color = EnemyTint(e);
        }

        static string StatusText(EnemyUnit e)
        {
            var sb = new System.Text.StringBuilder();
            void Add(string label, string hex) { if (sb.Length > 0) sb.Append('\n'); sb.Append($"<color=#{hex}>{label}</color>"); }
            if (e.FreezeTurns > 0) Add("Gelé", "96D7FF");
            if (e.StunTurns > 0) Add("Étourdi", "AAF082");
            if (e.BurnTurns > 0) Add($"Brûlure {e.BurnTurns}", "FF8C3C");
            if (e.DarkMark) Add("Marque d'ombre", "C88CFF");
            if (e.LightMark) Add("Marque de lumière", "FFE68C");
            return sb.ToString();
        }

        /// <summary>Teinte du sprite selon l'effet : bleuté (gel), verdâtre (étourdi), violet / doré (marques).</summary>
        static Color EnemyTint(EnemyUnit e)
        {
            if (e.FreezeTurns > 0) return new Color(0.6f, 0.85f, 1f);
            if (e.StunTurns > 0) return new Color(0.85f, 1f, 0.7f);
            if (e.DarkMark) return new Color(0.85f, 0.65f, 1f);
            if (e.LightMark) return new Color(1f, 0.97f, 0.75f);
            return Color.white;
        }

        /// <summary>
        /// Ennemi à 0 PV : il reste affiché (grisé) jusqu'à la fin du round, le temps que les déplacements
        /// et les animations (PERFECT, FULL LINK…) se terminent. <see cref="KillEnemy"/> le retire ensuite.
        /// </summary>
        public void SetEnemyDefeated(EnemyUnit e)
        {
            if (!enemyViews.TryGetValue(e, out var v)) return;
            var group = v.Root.GetComponent<CanvasGroup>();
            if (group == null) group = v.Root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0.5f;
            v.Ring.enabled = false;
            v.Preview.text = "";
            UpdateEnemy(e);
        }

        /// <summary>Aperçu des dégâts pendant le tracé (0 = cacher).</summary>
        public void SetEnemyPreview(EnemyUnit e, int damage)
        {
            if (!enemyViews.TryGetValue(e, out var v)) return;
            v.Ring.enabled = damage > 0;
            v.Ring.color = Palette.WithAlpha(Palette.Gold, v.RingAlpha);
            v.Preview.text = damage > 0 ? "-" + damage : "";
        }

        public void ClearEnemyPreviews()
        {
            foreach (var v in enemyViews.Values)
            {
                v.Ring.enabled = false;
                v.Ring.color = Palette.WithAlpha(Palette.Gold, v.RingAlpha);
                v.Preview.text = "";
            }
        }

        /// <summary>Choix de cible d'un ultime : cadre rouge sur les ennemis touchables (null = fin du choix).</summary>
        public void HighlightTargets(IEnumerable<EnemyUnit> targets)
        {
            ClearEnemyPreviews();
            if (targets == null) return;
            foreach (var e in targets)
            {
                if (e.IsDead || !enemyViews.TryGetValue(e, out var v)) continue;
                v.Ring.enabled = true;
                v.Ring.color = Palette.WithAlpha(Palette.Hurt, Mathf.Max(0.6f, v.RingAlpha));
                v.Preview.text = "CIBLE ?";
            }
        }

        public void HitEnemy(EnemyUnit e)
        {
            if (!enemyViews.TryGetValue(e, out var v)) return;
            StartCoroutine(Shake(v.Root, EnemyCenter(e), 12f, 0.25f));
            if (v.Art != null) StartCoroutine(FlashGraphic(v.Art, new Color(1f, 0.45f, 0.45f), EnemyTint(e), 0.15f));
            else StartCoroutine(FlashGraphic(v.Body, Color.white, Palette.EnemyBody, 0.15f));
            UpdateEnemy(e);
        }

        public void KillEnemy(EnemyUnit e)
        {
            if (!enemyViews.TryGetValue(e, out var v)) return;
            enemyViews.Remove(e);
            StartCoroutine(DieAndDestroy(v.Root));
        }

        // ------------------------------------------------------------------ indicateurs de marche

        /// <summary>
        /// Affiche ce que le héros va toucher pendant qu'il marche, d'après ses patterns :
        /// portée (archer), aura tournante (mage), rectangles de rayon ligne / colonne (guerrier).
        /// </summary>
        public void ShowWalkFx(HeroUnit h, AttackOutcome o)
        {
            if (!walkFx.TryGetValue(h, out var fx)) walkFx[h] = fx = new WalkFx();
            fx.Color = Palette.Element(h.Color);
            var light = Palette.Lighten(fx.Color);

            if (o.FollowRadius > 0f)
            {
                if (fx.Range == null)
                {
                    fx.Range = FxImage("Range", LinkUI.Circle);
                    var ring = LinkUI.NewImage("Edge", fx.Range.rectTransform, LinkUI.Ring, Color.white);
                    LinkUI.Stretch(ring.rectTransform);
                }
                fx.Range.color = Palette.WithAlpha(fx.Color, 0.16f);
                fx.Range.transform.GetChild(0).GetComponent<Image>().color = Palette.WithAlpha(light, 0.7f);
                fx.Range.rectTransform.sizeDelta = Vector2.one * (2f * o.FollowRadius + 1f) * CellSize;
                fx.Range.gameObject.SetActive(true);
            }

            if (o.AuraRadius > 0f)
            {
                if (fx.Aura == null) fx.Aura = CreateAura();
                float size = (2f * o.AuraRadius + 1f) * CellSize;
                fx.Aura.sizeDelta = Vector2.one * size;
                fx.Aura.GetChild(0).GetComponent<Image>().color = Palette.WithAlpha(fx.Color, 0.14f);
                fx.Aura.GetChild(1).GetComponent<Image>().color = Palette.WithAlpha(light, 0.55f);
                for (int i = 0; i < AuraRunes; i++)
                {
                    var rune = (RectTransform)fx.Aura.GetChild(2 + i);
                    float a = i * Mathf.PI * 2f / AuraRunes;
                    rune.anchoredPosition = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * size * 0.45f;
                    rune.sizeDelta = Vector2.one * CellSize * 0.18f;
                    rune.GetComponent<Image>().color = Palette.WithAlpha(Color.Lerp(light, Color.white, 0.5f), 0.9f);
                }
                fx.Aura.gameObject.SetActive(true);
            }

            if (o.BeamRow)
            {
                if (fx.BeamRow == null) fx.BeamRow = FxImage("BeamRow", LinkUI.Square);
                fx.BeamRow.rectTransform.sizeDelta = new Vector2(boardSize.x, CellSize * 0.86f);
                fx.BeamRow.gameObject.SetActive(true);
            }
            if (o.BeamColumn)
            {
                if (fx.BeamCol == null) fx.BeamCol = FxImage("BeamCol", LinkUI.Square);
                fx.BeamCol.rectTransform.sizeDelta = new Vector2(CellSize * 0.86f, boardSize.y);
                fx.BeamCol.gameObject.SetActive(true);
            }

            var rt = HeroRect(h);
            if (rt != null) MoveWalkFx(h, rt.anchoredPosition);
        }

        /// <summary>Place les indicateurs sur la position (plateau) du héros. Appelé à chaque frame de la marche.</summary>
        public void MoveWalkFx(HeroUnit h, Vector2 pos)
        {
            if (!walkFx.TryGetValue(h, out var fx)) return;
            if (fx.Range != null) fx.Range.rectTransform.anchoredPosition = pos;
            if (fx.Aura != null) fx.Aura.anchoredPosition = pos;
            if (fx.BeamRow != null) fx.BeamRow.rectTransform.anchoredPosition = new Vector2(0f, pos.y);   // toute la largeur
            if (fx.BeamCol != null) fx.BeamCol.rectTransform.anchoredPosition = new Vector2(pos.x, 0f);   // toute la hauteur
        }

        public void HideWalkFx(HeroUnit h)
        {
            if (!walkFx.TryGetValue(h, out var fx)) return;
            if (fx.Range != null) fx.Range.gameObject.SetActive(false);
            if (fx.Aura != null) fx.Aura.gameObject.SetActive(false);
            if (fx.BeamRow != null) fx.BeamRow.gameObject.SetActive(false);
            if (fx.BeamCol != null) fx.BeamCol.gameObject.SetActive(false);
        }

        Image FxImage(string name, Sprite sprite)
        {
            var img = LinkUI.NewImage(name, flashLayer, sprite, Color.white);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            return img;
        }

        /// <summary>Aura de mage : disque léger + anneau + petites runes sur le bord (c'est elles qui montrent la rotation).</summary>
        RectTransform CreateAura()
        {
            var root = LinkUI.NewRect("Aura", flashLayer);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            var disc = LinkUI.NewImage("Disc", root, LinkUI.Circle, Color.white);
            LinkUI.Stretch(disc.rectTransform);
            var ring = LinkUI.NewImage("Ring", root, LinkUI.Ring, Color.white);
            LinkUI.Stretch(ring.rectTransform);
            for (int i = 0; i < AuraRunes; i++)
            {
                var rune = LinkUI.NewImage("Rune", root, LinkUI.Diamond, Color.white);
                rune.rectTransform.anchorMin = rune.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            }
            return root;
        }

        /// <summary>Animation continue des indicateurs visibles (rotation des auras, pulsation des rayons).</summary>
        void Update()
        {
            float t = Time.time;

            // Cartes dont l'ultime est prêt : cadre doré qui clignote.
            float glow = 0.5f + 0.5f * Mathf.Sin(t * 6f);
            foreach (var card in teamCards.Values)
                if (card.Ready) card.Frame.color = Color.Lerp(Palette.Gold, Color.white, glow * 0.6f);

            // Sprites animés : héros (direction + pas de marche), monstres (animation d'attente de leur ligne).
            foreach (var v in heroViews.Values)
                if (v.Animated) SetFrame(v, (int)v.Facing, v.Walking ? SheetFrames.WalkColumn(t, 0.1f) : 1);
            foreach (var v in enemyViews.Values)
                if (v.Animated) SetFrame(v, SheetFrames.RowOf(v.BaseSprite), SheetFrames.WalkColumn(t, 0.22f));

            if (walkFx.Count == 0) return;
            var spin = Quaternion.Euler(0f, 0f, -t * 150f);
            float pulse = 0.2f + 0.08f * Mathf.Sin(t * 10f);
            foreach (var fx in walkFx.Values)
            {
                if (fx.Aura != null && fx.Aura.gameObject.activeSelf) fx.Aura.localRotation = spin;
                if (fx.BeamRow != null && fx.BeamRow.gameObject.activeSelf) fx.BeamRow.color = Palette.WithAlpha(Palette.Lighten(fx.Color, 0.2f), pulse);
                if (fx.BeamCol != null && fx.BeamCol.gameObject.activeSelf) fx.BeamCol.color = Palette.WithAlpha(Palette.Lighten(fx.Color, 0.2f), pulse);
            }
        }

        static void SetFrame(UnitView v, int row, int col)
        {
            int frame = row * SheetFrames.Columns + col;
            if (frame == v.LastFrame || v.Art == null) return; // ne change le sprite que si nécessaire
            v.LastFrame = frame;
            v.Art.sprite = SheetFrames.Get(v.BaseSprite, row, col);
        }

        /// <summary>Petite croix verte de soin qui apparaît au-dessus d'un allié (position plateau).</summary>
        public void HealCross(Vector2 boardPos) => StartCoroutine(HealCrossRoutine(BoardToCanvas(boardPos)));

        readonly List<GameObject> transientFx = new List<GameObject>(); // détruits si le combat est relancé en pleine animation

        IEnumerator HealCrossRoutine(Vector2 canvasPos)
        {
            var root = LinkUI.NewRect("HealCross", fxLayer);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = canvasPos;
            root.localScale = Vector3.zero;
            transientFx.Add(root.gameObject);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            float s = CellSize * 0.42f;
            LinkUI.Cross(root, s + 10f, s * 0.36f + 10f, new Color32(20, 90, 40, 255)); // contour
            LinkUI.Cross(root, s, s * 0.36f, Palette.Heal);

            const float duration = 1f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                root.anchoredPosition = canvasPos + new Vector2(0, CellSize * (0.35f + 0.3f * k));
                root.localScale = Vector3.one * (k < 0.2f ? Mathf.Lerp(0.2f, 1.2f, k / 0.2f) : Mathf.Lerp(1.2f, 1f, Mathf.Min(1f, (k - 0.2f) / 0.15f)));
                group.alpha = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
                yield return null;
            }
            transientFx.Remove(root.gameObject);
            Destroy(root.gameObject);
        }

        // ================================================================== effets

        public void FlashCells(IEnumerable<Vector2Int> area, Color color) => StartCoroutine(FlashCellsRoutine(area, color));

        IEnumerator FlashCellsRoutine(IEnumerable<Vector2Int> area, Color color)
        {
            var images = new List<Image>();
            foreach (var p in area)
            {
                var img = flashPool.Get();
                img.rectTransform.anchoredPosition = CellPos(p);
                img.rectTransform.sizeDelta = Vector2.one * (CellSize - 4f);
                images.Add(img);
            }
            const float duration = 0.4f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                var c = Palette.WithAlpha(color, Mathf.Lerp(0.5f, 0f, t / duration));
                for (int i = 0; i < images.Count; i++) images[i].color = c;
                yield return null;
            }
            foreach (var img in images) flashPool.Release(img);
        }

        public void FloatText(Vector2 canvasPos, string text, Color color, int size) => StartCoroutine(FloatRoutine(canvasPos, text, color, size));

        IEnumerator FloatRoutine(Vector2 canvasPos, string text, Color color, int size)
        {
            var t = floatPool.Get();
            t.text = text;
            t.fontSize = size;
            t.transform.SetAsLastSibling();
            const float duration = 0.9f;
            for (float time = 0; time < duration; time += Time.deltaTime)
            {
                float k = time / duration;
                t.rectTransform.anchoredPosition = canvasPos + new Vector2(0, 90f * k);
                t.rectTransform.localScale = Vector3.one * (k < 0.15f ? Mathf.Lerp(0.6f, 1.2f, k / 0.15f) : 1f);
                t.color = Palette.WithAlpha(color, k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f);
                yield return null;
            }
            floatPool.Release(t);
        }

        /// <summary>Projectile (flèche) d'une case vers une position du plateau (ex. <see cref="EnemyCenter"/>). À attendre avec yield return.</summary>
        public IEnumerator Projectile(Vector2Int from, Vector2 toBoardPos, Color color, float duration)
        {
            var img = projectilePool.Get();
            img.color = Palette.Lighten(color, 0.3f);
            img.rectTransform.sizeDelta = new Vector2(CellSize * 0.32f, CellSize * 0.14f);
            Vector2 a = BoardToCanvas(CellPos(from)), b = BoardToCanvas(toBoardPos);
            img.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                img.rectTransform.anchoredPosition = Vector2.Lerp(a, b, k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * CellSize * 0.4f;
                yield return null;
            }
            projectilePool.Release(img);
        }

        public void ScreenFlash(Color color) => StartCoroutine(FlashGraphic(screenFlash, color, Color.clear, 0.25f));

        public IEnumerator Banner(string text, float hold)
        {
            bannerText.text = text;
            bannerGroup.transform.SetAsLastSibling();
            for (float t = 0; t < 0.15f; t += Time.deltaTime) { bannerGroup.alpha = t / 0.15f; yield return null; }
            bannerGroup.alpha = 1f;
            yield return Waits.Seconds(hold);
            for (float t = 0; t < 0.2f; t += Time.deltaTime) { bannerGroup.alpha = 1f - t / 0.2f; yield return null; }
            bannerGroup.alpha = 0f;
        }

        /// <summary>Bandeau en haut de l'écran (liens) : n'empêche pas de tracer.</summary>
        public void TopBanner(string text)
        {
            if (topBannerRoutine != null) StopCoroutine(topBannerRoutine);
            topBannerRoutine = StartCoroutine(TopBannerRoutine(text));
        }

        IEnumerator TopBannerRoutine(string text)
        {
            topBannerText.text = text;
            topBannerGroup.transform.SetAsLastSibling();
            var rt = topBannerText.rectTransform;
            for (float t = 0; t < 0.15f; t += Time.deltaTime)
            {
                topBannerGroup.alpha = t / 0.15f;
                rt.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, t / 0.15f);
                yield return null;
            }
            topBannerGroup.alpha = 1f;
            rt.localScale = Vector3.one;
            yield return Waits.Seconds(0.8f);
            for (float t = 0; t < 0.25f; t += Time.deltaTime) { topBannerGroup.alpha = 1f - t / 0.25f; yield return null; }
            topBannerGroup.alpha = 0f;
            topBannerRoutine = null;
        }

        // ------------------------------------------------------------------ petites animations

        /// <summary>Déplace un élément ; <paramref name="onMove"/> (optionnel) reçoit la position à chaque frame.</summary>
        public IEnumerator MoveTo(RectTransform rt, Vector2 to, float duration, Action<Vector2> onMove = null)
        {
            Vector2 from = rt.anchoredPosition;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                rt.anchoredPosition = Vector2.Lerp(from, to, t / duration);
                onMove?.Invoke(rt.anchoredPosition);
                yield return null;
            }
            rt.anchoredPosition = to;
            onMove?.Invoke(to);
        }

        public IEnumerator Punch(RectTransform rt, float scale, float duration)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                rt.localScale = Vector3.one * Mathf.Lerp(1f, scale, Mathf.Sin(t / duration * Mathf.PI));
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
        }

        IEnumerator Shake(RectTransform rt, Vector2 home, float amount, float duration)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                rt.anchoredPosition = home + UnityEngine.Random.insideUnitCircle * amount * (1f - t / duration);
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = home;
        }

        static IEnumerator FlashGraphic(Graphic g, Color flash, Color original, float duration)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (g == null) yield break;
                g.color = Color.Lerp(flash, original, t / duration);
                yield return null;
            }
            if (g != null) g.color = original;
        }

        public IEnumerator GrowIn(RectTransform rt, float duration)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                float k = t / duration;
                rt.localScale = Vector3.one * (k < 0.7f ? Mathf.Lerp(0f, 1.12f, k / 0.7f) : Mathf.Lerp(1.12f, 1f, (k - 0.7f) / 0.3f));
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
        }

        static IEnumerator DieAndDestroy(RectTransform rt)
        {
            var group = rt.GetComponent<CanvasGroup>();
            if (group == null) group = rt.gameObject.AddComponent<CanvasGroup>();
            float startAlpha = group.alpha;
            for (float t = 0; t < 0.3f; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                float k = t / 0.3f;
                rt.localScale = Vector3.one * (1f - k * 0.6f);
                rt.localRotation = Quaternion.Euler(0, 0, k * 25f);
                group.alpha = startAlpha * (1f - k);
                yield return null;
            }
            if (rt != null) Destroy(rt.gameObject);
        }
    }
}
