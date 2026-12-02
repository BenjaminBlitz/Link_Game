using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LinkGame
{
    /// <summary>
    /// Combat « link » :
    ///  - la carte (cases de sol) est fixe pour le niveau ;
    ///  - à chaque round, chaque héros apparaît sur une case de départ et a un cercle d'arrivée de sa couleur ;
    ///  - le joueur trace (4 directions) un chemin du héros jusqu'à son cercle, par les cases libres ;
    ///  - sans relâcher, il peut entrer sur l'extrémité voisine d'un autre héros et continuer (lien, 4 héros max) ;
    ///  - au relâchement, chaque héros relié marche sur son chemin et frappe selon son rôle ;
    ///  - le round se termine quand tous les héros ont joué ou qu'aucun ne peut plus rejoindre son cercle ;
    ///  - carte entièrement remplie = PERFECT, et si tous les héros étaient dans un seul trait = FULL LINK ;
    ///  - ensuite les ennemis attaquent, et un nouveau round redistribue les héros sur la même carte.
    /// L'interface est construite par code au lancement : il suffit de ce composant dans la scène.
    /// </summary>
    public class LinkBattleController : MonoBehaviour
    {
        [Header("Carte du niveau ('#' = case, '.' = trou), une ligne par rangée, de haut en bas")]
        [SerializeField, TextArea(4, 10)] string mapLayout = "#####\n#####\n#####\n#####\n#####\n#####";
        [Tooltip("0 = aléatoire à chaque partie.")]
        [SerializeField] int randomSeed = 0;

        [Header("Règles")]
        [SerializeField, Range(1, 5)] int maxLinkedHeroes = 4;
        [Tooltip("Probabilité qu'un round soit construit pour permettre un FULL LINK (tous les héros en un trait + carte pleine).")]
        [SerializeField, Range(0f, 1f)] float fullLinkChance = 0.4f;
        [Tooltip("Probabilité qu'un cœur (soin) apparaisse sur la carte à chaque round.")]
        [SerializeField, Range(0f, 1f)] float heartChance = 0.35f;

        [Header("Équipe (une couleur différente par héros)")]
        [SerializeField] List<HeroDefinition> heroes = DefaultHeroes();

        [Header("Vagues d'ennemis")]
        [SerializeField] List<WaveDefinition> waves = DefaultWaves();

        [Header("Animation")]
        [SerializeField, Range(0.02f, 0.3f)] float stepDuration = 0.06f;

        // ------------------------------------------------------------------ état
        LinkBoard board;
        LinkStroke stroke;
        int activePointerId = int.MinValue;
        bool busy;
        bool battleOver;
        int waveIndex;
        int round;
        int partyHp;
        int partyMaxHp;
        bool fullLinkLayout;
        bool allHeroesInOneStroke;
        int runningAnimations;

        class StrokeVisual
        {
            public readonly List<Vector2Int> Points = new List<Vector2Int>();
            public readonly List<Color> Colors = new List<Color>();
        }
        readonly List<StrokeVisual> committedStrokes = new List<StrokeVisual>();

        // ------------------------------------------------------------------ interface
        static readonly Color BackgroundColor = new Color32(21, 18, 28, 255);
        static readonly Color PanelColor = new Color32(35, 29, 43, 255);
        static readonly Color FloorA = new Color32(74, 64, 80, 255);
        static readonly Color FloorB = new Color32(62, 53, 68, 255);
        static readonly Color TextColor = new Color32(240, 234, 246, 255);
        static readonly Color MutedText = new Color32(170, 160, 185, 255);
        static readonly Color DamageColor = new Color32(255, 214, 90, 255);
        static readonly Color HealColor = new Color32(120, 240, 140, 255);
        static readonly Color HurtColor = new Color32(255, 90, 80, 255);
        static readonly Color EnemyBodyColor = new Color32(50, 30, 45, 255);

        RectTransform canvasRect;
        RectTransform boardRect;
        RectTransform cellsLayer, flashLayer, pathLayer, unitsLayer, fxLayer;
        Vector2 boardSize;
        float boardCenterY;
        float cellSize;
        Vector2 hpBarPos;

        Image[,] slotImages, fillImages, ringImages, heartImages;

        readonly Dictionary<HeroUnit, UnitView> heroViews = new Dictionary<HeroUnit, UnitView>();
        readonly Dictionary<EnemyUnit, UnitView> enemyViews = new Dictionary<EnemyUnit, UnitView>();
        readonly Dictionary<HeroDefinition, HeroCard> heroCards = new Dictionary<HeroDefinition, HeroCard>();
        readonly List<Image> pathLines = new List<Image>();
        readonly List<Image> pathDots = new List<Image>();

        Text waveText, roundText, infoText, hpText, bannerText;
        RectTransform hpFill;
        CanvasGroup bannerGroup, topBannerGroup;
        Text topBannerText;
        Coroutine topBannerRoutine;
        GameObject endScreen;
        Text endTitle, endSubtitle;
        Image screenFlash;

        class UnitView
        {
            public RectTransform Root;
            public Image Ring, Border, Body, Icon, BadgeBg;
            public Text Letter, Label, Badge, Preview;
            public RectTransform HpFill;
        }

        class HeroCard
        {
            public Image Frame;
            public CanvasGroup Group;
            public Text Status;
        }

        // ================================================================== cycle de vie

        void Start()
        {
            EnsureEventSystem();
            board = new LinkBoard(mapLayout, randomSeed);
            BuildInterface();
            StartBattle();
        }

        void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        public void StartBattle()
        {
            StopAllCoroutines();
            ClearStroke();
            foreach (var v in heroViews.Values) Destroy(v.Root.gameObject);
            foreach (var v in enemyViews.Values) Destroy(v.Root.gameObject);
            heroViews.Clear();
            enemyViews.Clear();
            for (int i = fxLayer.childCount - 1; i >= 0; i--) Destroy(fxLayer.GetChild(i).gameObject);
            for (int i = flashLayer.childCount - 1; i >= 0; i--) Destroy(flashLayer.GetChild(i).gameObject);

            board = new LinkBoard(mapLayout, randomSeed);
            for (int i = 0; i < heroes.Count; i++)
                if (heroes[i] != null) board.Heroes.Add(new HeroUnit(heroes[i], board.Heroes.Count));

            partyMaxHp = 0;
            foreach (var h in board.Heroes) partyMaxHp += h.Def.maxHp;
            partyHp = partyMaxHp;
            waveIndex = 0;
            round = 1;
            battleOver = false;
            busy = false;
            runningAnimations = 0;
            topBannerRoutine = null;
            topBannerGroup.alpha = 0f;
            endScreen.SetActive(false);
            screenFlash.color = Color.clear;

            foreach (var h in board.Heroes) heroViews[h] = CreateHeroView(h);
            SpawnWave(0);
            BeginRound();
            StartCoroutine(ShowBanner(WaveLabel(), 1.1f));
        }

        void BeginRound()
        {
            board.ClearFills();
            board.ClearHearts();
            committedStrokes.Clear();
            allHeroesInOneStroke = false;
            fullLinkLayout = LinkPuzzleGenerator.GenerateRound(board, fullLinkChance);
            if (board.HamiltonianSeed == null)
            {
                busy = true;
                infoText.text = "<color=#FF5A50>Carte invalide : impossible de remplir toutes les cases.\nVérifie le champ « Map Layout ».</color>";
                return;
            }

            if (board.Rng.NextDouble() < heartChance)
            {
                var options = new List<Vector2Int>();
                foreach (var p in board.FloorCells())
                    if (board[p].Enemy == null && board.EndpointOwner(p) == null) options.Add(p);
                if (options.Count > 0) board[options[board.Rng.Next(options.Count)]].Heart = true;
            }

            foreach (var kv in heroViews)
            {
                kv.Value.Root.anchoredPosition = CellPos(kv.Key.Start);
                StartCoroutine(GrowIn(kv.Value.Root, 0.25f));
            }
            RefreshAll();
        }

        // ================================================================== saisie

        void OnBoardDown(PointerEventData e)
        {
            if (busy || battleOver || stroke != null) return;
            if (!TryGetCell(e, false, out var cell)) return;
            var owner = board.EndpointOwner(cell);
            if (owner == null || owner.Done) return;
            stroke = new LinkStroke(board, owner, cell, maxLinkedHeroes);
            activePointerId = e.pointerId;
            RefreshStrokeVisuals();
        }

        void OnBoardDrag(PointerEventData e)
        {
            if (stroke == null || e.pointerId != activePointerId) return;
            if (!TryGetCell(e, true, out var target) || target == stroke.Head) return;

            bool changed = false;
            if (stroke.Path.Contains(target))
            {
                changed = stroke.RewindTo(target);
            }
            else
            {
                // Avance case par case (4 directions) vers la case visée : gère les gestes rapides.
                for (int guard = 0; guard < 16 && stroke.Head != target; guard++)
                {
                    var d = target - stroke.Head;
                    var stepX = stroke.Head + new Vector2Int(Math.Sign(d.x), 0);
                    var stepY = stroke.Head + new Vector2Int(0, Math.Sign(d.y));
                    bool xFirst = Mathf.Abs(d.x) >= Mathf.Abs(d.y);
                    bool stepped = d.x != 0 && xFirst && stroke.TryStep(stepX);
                    if (!stepped && d.y != 0) stepped = stroke.TryStep(stepY);
                    if (!stepped && d.x != 0 && !xFirst) stepped = stroke.TryStep(stepX);
                    if (!stepped) break;
                    changed = true;
                }
            }
            if (changed) RefreshStrokeVisuals();
        }

        void OnBoardUp(PointerEventData e)
        {
            if (stroke == null || e.pointerId != activePointerId) return;
            var done = stroke.CompletedSegments();
            ClearStroke();
            if (done.Count > 0) CommitStroke(done);
            else RefreshAll();
        }

        void ClearStroke()
        {
            stroke = null;
            activePointerId = int.MinValue;
        }

        bool TryGetCell(PointerEventData e, bool strict, out Vector2Int cell)
        {
            cell = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(boardRect, e.position, e.pressEventCamera, out var local))
                return false;
            float fx = (local.x + boardSize.x * 0.5f) / cellSize;
            float fy = (local.y + boardSize.y * 0.5f) / cellSize;
            cell = new Vector2Int(Mathf.FloorToInt(fx), Mathf.FloorToInt(fy));
            if (!board.IsFloor(cell)) return false;
            if (strict && new Vector2(fx - cell.x - 0.5f, fy - cell.y - 0.5f).magnitude > 0.45f) return false;
            return true;
        }

        // ================================================================== résolution

        /// <summary>
        /// Valide un trait : les cases sont verrouillées tout de suite, les héros partent tous en même temps,
        /// et le joueur peut immédiatement tracer le trait suivant pendant l'animation.
        /// </summary>
        void CommitStroke(List<StrokeSegment> segments)
        {
            var visual = new StrokeVisual();
            foreach (var seg in segments)
            {
                seg.Hero.Done = true;
                var col = LinkRules.ToColor(seg.Hero.Def.color);
                foreach (var c in seg.Cells)
                {
                    board[c].FillOwner = seg.Hero.Index;
                    visual.Points.Add(c);
                    visual.Colors.Add(col);
                }
            }
            committedStrokes.Add(visual);
            if (segments.Count == board.Heroes.Count) allHeroesInOneStroke = true;

            float linkMult = LinkRules.LinkMultiplier(segments.Count);
            if (segments.Count > 1)
                ShowTopBanner($"LIEN x{segments.Count}  (+{Mathf.RoundToInt((linkMult - 1f) * 100)}%)");

            StartCoroutine(AnimateStroke(segments, linkMult));
            RefreshAll();
            CheckRoundOver();
        }

        class Counter { public int Value; }

        IEnumerator AnimateStroke(List<StrokeSegment> segments, float linkMult)
        {
            runningAnimations++;
            var remaining = new Counter { Value = segments.Count };
            foreach (var seg in segments)
                StartCoroutine(HeroWalkAndAttack(seg, linkMult, remaining));
            while (remaining.Value > 0) yield return null;
            runningAnimations--;
            RefreshView();
            CheckRoundOver();
        }

        IEnumerator HeroWalkAndAttack(StrokeSegment seg, float linkMult, Counter remaining)
        {
            var hero = seg.Hero;
            var view = heroViews[hero];
            view.Root.SetAsLastSibling();
            var walk = seg.WalkPath();
            for (int i = 0; i < walk.Count; i++)
            {
                if (i > 0) yield return MoveView(view.Root, CellPos(walk[i]), stepDuration);
                var cell = board[walk[i]];
                if (cell.Heart)
                {
                    cell.Heart = false;
                    RefreshCell(walk[i]);
                    Heal(Mathf.RoundToInt(partyMaxHp * LinkRules.HeartHealRatio));
                }
            }
            if (AliveEnemies() > 0) yield return HeroAttack(hero, walk, linkMult);
            remaining.Value--;
        }

        /// <summary>Le round se termine si tous les héros ont joué, si plus aucun ne peut rejoindre son cercle, ou si la vague est vaincue.</summary>
        void CheckRoundOver()
        {
            if (busy || battleOver) return;
            bool allDone = true, anyPossible = false;
            foreach (var h in board.Heroes)
            {
                if (h.Done) continue;
                allDone = false;
                if (board.CanStillConnect(h)) anyPossible = true;
            }
            bool waveCleared = AliveEnemies() == 0;
            if (!waveCleared && !allDone && anyPossible) return;

            busy = true; // plus de nouveau trait : on attend la fin des animations puis on termine le round
            if (stroke != null) { ClearStroke(); RefreshAll(); }
            StartCoroutine(EndRoundWhenIdle(!allDone && !waveCleared));
        }

        IEnumerator EndRoundWhenIdle(bool pathsCut)
        {
            while (runningAnimations > 0) yield return null;
            yield return EndRound(pathsCut);
        }

        /// <summary>Rafraîchit l'affichage sans effacer le trait en cours de dessin.</summary>
        void RefreshView()
        {
            if (stroke != null) RefreshStrokeVisuals();
            else RefreshAll();
        }

        IEnumerator HeroAttack(HeroUnit hero, List<Vector2Int> walk, float linkMult)
        {
            var def = hero.Def;
            float baseDamage = def.attack * LinkRules.LengthMultiplier(walk.Count) * linkMult;

            var area = new List<Vector2Int>();
            foreach (var p in board.FloorCells()) if (LinkRules.InAttackArea(def.role, walk, p)) area.Add(p);
            StartCoroutine(FlashCells(area, LinkRules.ToColor(def.color)));
            StartCoroutine(Punch(heroViews[hero].Root, 1.25f, 0.2f));

            if (def.role == HeroRole.Cleric)
                Heal(Mathf.RoundToInt(baseDamage * LinkRules.ClericHealRatio));

            var targets = LinkRules.GetTargets(def.role, walk, board.Enemies);
            foreach (var e in targets)
            {
                float elem = LinkRules.ElementMultiplier(def.color, e.Def.element);
                int dmg = Mathf.Max(1, Mathf.RoundToInt(baseDamage * elem));
                DamageEnemy(e, dmg, elem > 1f ? DamageColor : (elem < 1f ? MutedText : Color.white), elem > 1f);
            }
            yield return new WaitForSeconds(targets.Count > 0 ? 0.35f : 0.12f);
            yield return RemoveDeadEnemies();
        }

        /// <summary>Fin de round : bonus PERFECT / FULL LINK, vague suivante ou attaque ennemie, puis nouveau round.</summary>
        IEnumerator EndRound(bool pathsCut)
        {
            busy = true;
            RefreshAll();
            if (pathsCut) yield return ShowBanner("Chemins coupés !", 0.7f);

            bool perfect = board.FilledCount() == board.FloorCount;
            if (perfect && AliveEnemies() > 0)
            {
                bool full = allHeroesInOneStroke;
                yield return ShowBanner(full ? "FULL LINK !" : "PERFECT !", 0.9f);
                int teamAttack = 0;
                foreach (var h in board.Heroes) teamAttack += h.Def.attack;
                int dmg = Mathf.RoundToInt(teamAttack * (full ? LinkRules.FullLinkMultiplier : LinkRules.PerfectMultiplier));
                StartCoroutine(FlashCells(board.FloorCells(), Color.white));
                foreach (var e in new List<EnemyUnit>(board.Enemies))
                    if (!e.IsDead) DamageEnemy(e, dmg, DamageColor, true);
                yield return new WaitForSeconds(0.5f);
                yield return RemoveDeadEnemies();
            }

            if (AliveEnemies() == 0)
            {
                if (waveIndex + 1 >= waves.Count)
                {
                    EndBattle(true);
                    yield break;
                }
                yield return new WaitForSeconds(0.3f);
                SpawnWave(waveIndex + 1);
                round++;
                BeginRound();
                yield return ShowBanner(WaveLabel(), 1f);
                busy = false;
                RefreshAll();
                yield break;
            }

            yield return EnemyPhase();
            if (partyHp <= 0)
            {
                EndBattle(false);
                yield break;
            }

            yield return new WaitForSeconds(0.2f);
            round++;
            BeginRound();
            busy = false;
            RefreshAll();
        }

        void Heal(int amount)
        {
            amount = Mathf.Min(amount, partyMaxHp - partyHp);
            if (amount <= 0) return;
            partyHp += amount;
            FloatText(hpBarPos, "+" + amount, HealColor, 54);
            RefreshHud();
        }

        void DamageEnemy(EnemyUnit e, int dmg, Color color, bool big)
        {
            e.Hp = Mathf.Max(0, e.Hp - dmg);
            if (!enemyViews.TryGetValue(e, out var v)) return;
            FloatText(BoardToCanvas(CellPos(e.Pos)) + new Vector2(0, cellSize * 0.3f), dmg.ToString(), color, big ? 58 : 46);
            StartCoroutine(Shake(v.Root, CellPos(e.Pos), 12f, 0.25f));
            StartCoroutine(FlashImage(v.Body, Color.white, EnemyBodyColor, 0.15f));
            RefreshEnemyView(e);
        }

        IEnumerator RemoveDeadEnemies()
        {
            var dead = board.Enemies.FindAll(e => e.IsDead);
            if (dead.Count == 0) yield break;
            foreach (var e in dead)
            {
                if (enemyViews.TryGetValue(e, out var v))
                {
                    StartCoroutine(DieAndDestroy(v.Root));
                    enemyViews.Remove(e);
                }
                board.RemoveEnemy(e);
            }
            yield return new WaitForSeconds(0.25f);
        }

        IEnumerator EnemyPhase()
        {
            yield return new WaitForSeconds(0.15f);
            foreach (var e in new List<EnemyUnit>(board.Enemies))
            {
                if (e.IsDead) continue;
                e.Countdown--;
                if (e.Countdown <= 0)
                {
                    e.Countdown = e.Def.attackEvery;
                    if (enemyViews.TryGetValue(e, out var v))
                    {
                        v.Root.SetAsLastSibling();
                        yield return Punch(v.Root, 1.35f, 0.22f);
                    }
                    partyHp = Mathf.Max(0, partyHp - e.Def.attack);
                    FloatText(hpBarPos, "-" + e.Def.attack, HurtColor, 54);
                    StartCoroutine(FlashImage(screenFlash, new Color(1f, 0.1f, 0.1f, 0.25f), Color.clear, 0.25f));
                    RefreshHud();
                    yield return new WaitForSeconds(0.2f);
                    if (partyHp <= 0) yield break;
                }
                RefreshEnemyView(e);
            }
        }

        void SpawnWave(int index)
        {
            waveIndex = index;
            if (waves.Count == 0) return;
            foreach (var e in board.SpawnEnemies(waves[index].enemies, board.Heroes.Count))
            {
                enemyViews[e] = CreateEnemyView(e);
                StartCoroutine(GrowIn(enemyViews[e].Root, 0.3f));
            }
        }

        void EndBattle(bool victory)
        {
            battleOver = true;
            busy = false;
            RefreshAll();
            endTitle.text = victory ? "VICTOIRE" : "DÉFAITE";
            endTitle.color = victory ? DamageColor : HurtColor;
            endSubtitle.text = victory
                ? $"Toutes les vagues vaincues en {round} rounds."
                : $"L'équipe est tombée à la vague {waveIndex + 1}.";
            endScreen.SetActive(true);
            endScreen.transform.SetAsLastSibling();
        }

        int AliveEnemies()
        {
            int n = 0;
            foreach (var e in board.Enemies) if (!e.IsDead) n++;
            return n;
        }

        // ================================================================== rafraîchissement

        void RefreshAll()
        {
            foreach (var p in board.AllPositions()) RefreshCell(p);
            foreach (var kv in heroViews) kv.Value.Ring.enabled = false;
            foreach (var e in board.Enemies) RefreshEnemyView(e);
            foreach (var kv in enemyViews) { kv.Value.Preview.text = ""; kv.Value.Ring.enabled = false; }
            RefreshHeroCards();
            RefreshHud();
            DrawPaths();

            if (battleOver) infoText.text = "";
            else if (busy) infoText.text = "";
            else
            {
                int pending = 0;
                foreach (var h in board.Heroes) if (!h.Done) pending++;
                string hint = fullLinkLayout && committedStrokes.Count == 0 ? "  •  <color=#FFD65A>FULL LINK possible !</color>" : "";
                infoText.text =
                    $"Relie chaque héros à son cercle. Sans relâcher, entre sur un héros voisin pour enchaîner.\n" +
                    $"Carte : {board.FilledCount()} / {board.FloorCount} cases  •  Héros à jouer : {pending}{hint}";
            }
        }

        void RefreshHud()
        {
            waveText.text = WaveLabel();
            roundText.text = "Round " + round;
            hpText.text = $"{partyHp} / {partyMaxHp}";
            float r = partyMaxHp > 0 ? (float)partyHp / partyMaxHp : 0f;
            hpFill.anchorMax = new Vector2(r, 1f);
            hpFill.GetComponent<Image>().color = Color.Lerp(HurtColor, HealColor, r);
        }

        void RefreshHeroCards()
        {
            foreach (var h in board.Heroes)
            {
                if (!heroCards.TryGetValue(h.Def, out var card)) continue;
                bool inStroke = stroke != null && stroke.ContainsHero(h);
                card.Frame.color = inStroke ? Lighten(LinkRules.ToColor(h.Def.color)) : PanelColor;
                card.Group.alpha = h.Done ? 0.45f : 1f;
                card.Status.text = h.Done ? "A JOUÉ" : "";
            }
        }

        string WaveLabel() => $"Vague {Mathf.Min(waveIndex + 1, Mathf.Max(1, waves.Count))} / {Mathf.Max(1, waves.Count)}";

        void RefreshCell(Vector2Int p)
        {
            var c = board[p];
            var slot = slotImages[p.x, p.y];
            var fill = fillImages[p.x, p.y];
            var ring = ringImages[p.x, p.y];
            var heart = heartImages[p.x, p.y];
            if (!c.Floor)
            {
                slot.enabled = fill.enabled = ring.enabled = heart.enabled = false;
                return;
            }

            slot.enabled = true;
            slot.color = (p.x + p.y) % 2 == 0 ? FloorA : FloorB;
            heart.enabled = c.Heart;

            var endpointOwner = board.EndpointOwner(p);
            HeroUnit strokeOwner = stroke != null ? stroke.OwnerOf(p) : null;

            if (c.FillOwner >= 0)
            {
                fill.enabled = true;
                fill.color = LinkRules.ToColor(board.Heroes[c.FillOwner].Def.color);
            }
            else if (strokeOwner != null)
            {
                fill.enabled = true;
                var col = LinkRules.ToColor(strokeOwner.Def.color);
                fill.color = new Color(col.r, col.g, col.b, 0.8f);
            }
            else if (endpointOwner != null)
            {
                fill.enabled = true;
                fill.color = LinkRules.ToColor(endpointOwner.Def.color);
            }
            else fill.enabled = false;

            ring.enabled = endpointOwner != null && !endpointOwner.Done;
        }

        void RefreshEnemyView(EnemyUnit e)
        {
            if (!enemyViews.TryGetValue(e, out var v)) return;
            v.Root.anchoredPosition = CellPos(e.Pos);
            v.HpFill.anchorMax = new Vector2(Mathf.Clamp01((float)e.Hp / e.Def.maxHp), 1f);
            v.Badge.text = e.Countdown.ToString();
            v.BadgeBg.color = e.Countdown <= 1 ? HurtColor : new Color32(70, 60, 85, 255);
        }

        void RefreshStrokeVisuals()
        {
            foreach (var p in board.AllPositions()) RefreshCell(p);
            foreach (var e in board.Enemies) RefreshEnemyView(e);
            DrawPaths();
            RefreshHeroCards();
            RefreshHud();

            // Héros : anneau blanc = dans le trait, anneau coloré = peut être relié maintenant.
            foreach (var kv in heroViews)
            {
                var h = kv.Key;
                var ring = kv.Value.Ring;
                if (stroke.ContainsHero(h)) { ring.enabled = true; ring.color = Color.white; }
                else if (!h.Done && (stroke.CanStep(h.Start) || stroke.CanStep(h.Goal))) { ring.enabled = true; ring.color = DamageColor; }
                else ring.enabled = false;
            }

            // Aperçu des dégâts.
            int linkCount = 0;
            foreach (var s in stroke.Segments) if (s.Complete) linkCount++;
            float linkMult = LinkRules.LinkMultiplier(Mathf.Max(1, linkCount));
            var preview = new Dictionary<EnemyUnit, int>();
            int healPreview = 0, strokeCells = 0;
            foreach (var seg in stroke.Segments)
            {
                strokeCells += seg.Cells.Count;
                var walk = seg.Complete ? seg.WalkPath() : seg.Cells;
                float baseDamage = seg.Hero.Def.attack * LinkRules.LengthMultiplier(walk.Count) * linkMult;
                if (seg.Hero.Def.role == HeroRole.Cleric) healPreview += Mathf.RoundToInt(baseDamage * LinkRules.ClericHealRatio);
                foreach (var e in LinkRules.GetTargets(seg.Hero.Def.role, walk, board.Enemies))
                {
                    int dmg = Mathf.RoundToInt(baseDamage * LinkRules.ElementMultiplier(seg.Hero.Def.color, e.Def.element));
                    preview.TryGetValue(e, out var cur);
                    preview[e] = cur + dmg;
                }
            }
            foreach (var kv in enemyViews)
            {
                bool hit = preview.TryGetValue(kv.Key, out var dmg);
                kv.Value.Ring.enabled = hit;
                kv.Value.Preview.text = hit ? "-" + dmg : "";
            }

            int filled = board.FilledCount() + strokeCells;
            string info = $"Lien : {linkCount} héros (x{linkMult:0.00})   •   Trait : {strokeCells} cases";
            if (healPreview > 0) info += $"   •   Soin : +{healPreview}";
            info += $"\nCarte : {filled} / {board.FloorCount} cases";
            if (stroke.Current.Complete && stroke.Segments.Count < maxLinkedHeroes)
                info += "   •   <color=#FFD65A>Continue sur un héros voisin pour enchaîner !</color>";
            infoText.text = info;
        }

        /// <summary>Dessine les traits validés du round + le trait en cours.</summary>
        void DrawPaths()
        {
            int lineIndex = 0, dotIndex = 0;
            float width = cellSize * 0.12f;

            void Draw(List<Vector2Int> pts, List<Color> cols, float alpha)
            {
                for (int i = 0; i < pts.Count; i++)
                {
                    var dot = GetPooled(pathDots, dotIndex++, LinkUI.Circle);
                    dot.rectTransform.anchoredPosition = CellPos(pts[i]);
                    dot.rectTransform.sizeDelta = Vector2.one * width * 1.8f;
                    dot.color = WithAlpha(Lighten(cols[i]), alpha);
                    if (i == 0) continue;
                    var line = GetPooled(pathLines, lineIndex++, LinkUI.Square);
                    Vector2 a = CellPos(pts[i - 1]), b = CellPos(pts[i]);
                    line.rectTransform.anchoredPosition = (a + b) * 0.5f;
                    line.rectTransform.sizeDelta = new Vector2((b - a).magnitude + width * 0.5f, width);
                    line.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
                    // Les liaisons entre deux héros sont dessinées en blanc.
                    bool link = cols[i] != cols[i - 1];
                    line.color = WithAlpha(link ? Color.white : Lighten(cols[i]), alpha);
                }
            }

            foreach (var s in committedStrokes) Draw(s.Points, s.Colors, 0.75f);
            if (stroke != null)
            {
                var pts = new List<Vector2Int>();
                var cols = new List<Color>();
                foreach (var seg in stroke.Segments)
                {
                    var col = LinkRules.ToColor(seg.Hero.Def.color);
                    foreach (var c in seg.Cells) { pts.Add(c); cols.Add(col); }
                }
                Draw(pts, cols, 1f);
            }

            for (int i = dotIndex; i < pathDots.Count; i++) pathDots[i].gameObject.SetActive(false);
            for (int i = lineIndex; i < pathLines.Count; i++) pathLines[i].gameObject.SetActive(false);
        }

        Image GetPooled(List<Image> pool, int index, Sprite sprite)
        {
            while (pool.Count <= index)
            {
                var img = LinkUI.NewImage("Path", pathLayer, sprite, Color.white);
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                pool.Add(img);
            }
            var r = pool[index];
            r.gameObject.SetActive(true);
            return r;
        }

        static Color Lighten(Color c) => Color.Lerp(c, Color.white, 0.45f);
        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        // ================================================================== construction de l'interface

        void BuildInterface()
        {
            var canvasGo = new GameObject("LinkBattle UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // la zone 1080x1920 est toujours visible
            canvasRect = (RectTransform)canvasGo.transform;

            var bg = LinkUI.NewImage("Background", canvasRect, LinkUI.Square, BackgroundColor);
            LinkUI.Stretch(bg.rectTransform);

            var center = new Vector2(0.5f, 0.5f);

            // --- En-tête
            waveText = LinkUI.NewText("Wave", canvasRect, "", 52, TextColor, TextAnchor.MiddleLeft);
            LinkUI.Place(waveText.rectTransform, center, new Vector2(-250, 900), new Vector2(500, 70));
            roundText = LinkUI.NewText("Round", canvasRect, "", 44, MutedText, TextAnchor.MiddleRight);
            LinkUI.Place(roundText.rectTransform, center, new Vector2(250, 900), new Vector2(500, 70));

            // --- Points de vie de l'équipe
            hpBarPos = new Vector2(0, 838);
            var hpBg = LinkUI.NewImage("PartyHP", canvasRect, LinkUI.Rounded, PanelColor);
            LinkUI.Place(hpBg.rectTransform, center, hpBarPos, new Vector2(960, 48));
            var fill = LinkUI.NewImage("Fill", hpBg.rectTransform, LinkUI.Rounded, HealColor);
            hpFill = fill.rectTransform;
            hpFill.anchorMin = Vector2.zero;
            hpFill.anchorMax = Vector2.one;
            hpFill.offsetMin = new Vector2(4, 4);
            hpFill.offsetMax = new Vector2(-4, -4);
            hpText = LinkUI.NewText("HPText", hpBg.rectTransform, "", 32, Color.white);
            LinkUI.Stretch(hpText.rectTransform);

            // --- Plateau
            int cols = board.Width, rows = board.Height;
            cellSize = Mathf.Floor(Mathf.Min(1000f / cols, 1000f / rows, 200f));
            boardSize = new Vector2(cols * cellSize, rows * cellSize);
            boardCenterY = 780f - boardSize.y * 0.5f;

            var frame = LinkUI.NewImage("BoardFrame", canvasRect, LinkUI.Rounded, PanelColor);
            LinkUI.Place(frame.rectTransform, center, new Vector2(0, boardCenterY), boardSize + Vector2.one * 28f);

            boardRect = LinkUI.NewRect("Board", canvasRect);
            LinkUI.Place(boardRect, center, new Vector2(0, boardCenterY), boardSize);

            cellsLayer = Layer("Cells");
            flashLayer = Layer("Flashes");
            pathLayer = Layer("Paths");
            unitsLayer = Layer("Units");

            slotImages = new Image[cols, rows];
            fillImages = new Image[cols, rows];
            ringImages = new Image[cols, rows];
            heartImages = new Image[cols, rows];
            for (int x = 0; x < cols; x++)
            {
                for (int y = 0; y < rows; y++)
                {
                    var p = new Vector2Int(x, y);
                    var slot = LinkUI.NewImage($"Cell {x},{y}", cellsLayer, LinkUI.Rounded, FloorA);
                    LinkUI.Place(slot.rectTransform, center, CellPos(p), Vector2.one * (cellSize - 4f));
                    var fillImg = LinkUI.NewImage("Fill", slot.rectTransform, LinkUI.Rounded, Color.white);
                    LinkUI.Stretch(fillImg.rectTransform);
                    var ring = LinkUI.NewImage("Ring", slot.rectTransform, LinkUI.Ring, new Color(1f, 1f, 1f, 0.9f));
                    LinkUI.Place(ring.rectTransform, center, Vector2.zero, Vector2.one * cellSize * 0.66f);
                    var heart = LinkUI.NewImage("Heart", slot.rectTransform, LinkUI.Heart, new Color32(255, 110, 160, 255));
                    LinkUI.Place(heart.rectTransform, center, Vector2.zero, Vector2.one * cellSize * 0.45f);
                    slotImages[x, y] = slot;
                    fillImages[x, y] = fillImg;
                    ringImages[x, y] = ring;
                    heartImages[x, y] = heart;
                }
            }

            // Surface de saisie au-dessus de tout le plateau.
            var input = LinkUI.NewImage("Input", boardRect, LinkUI.Square, Color.clear, raycast: true);
            LinkUI.Stretch(input.rectTransform, -20f);
            var surface = input.gameObject.AddComponent<BoardInputSurface>();
            surface.PointerDown = OnBoardDown;
            surface.PointerDrag = OnBoardDrag;
            surface.PointerUp = OnBoardUp;

            // --- Infos
            infoText = LinkUI.NewText("Info", canvasRect, "", 32, TextColor, TextAnchor.MiddleCenter, FontStyle.Normal);
            LinkUI.Place(infoText.rectTransform, center, new Vector2(0, boardCenterY - boardSize.y * 0.5f - 75f), new Vector2(1040, 100));

            BuildHeroCards(center);

            var rules = LinkUI.NewText("Rules", canvasRect,
                "Chemin long = plus de dégâts  •  Chaque héros lié : +25%\n" +
                "Carte pleine = PERFECT  •  Carte pleine + tous liés en un trait = FULL LINK\n" +
                "Feu > Bois > Eau > Feu, Lumière <> Ombre  •  Chiffre ennemi = rounds avant attaque",
                26, MutedText, TextAnchor.MiddleCenter, FontStyle.Normal);
            LinkUI.Place(rules.rectTransform, center, new Vector2(0, -850), new Vector2(1060, 120));

            // --- Effets plein écran
            fxLayer = LinkUI.NewRect("FX", canvasRect);
            LinkUI.Stretch(fxLayer);
            screenFlash = LinkUI.NewImage("ScreenFlash", canvasRect, LinkUI.Square, Color.clear);
            LinkUI.Stretch(screenFlash.rectTransform);

            var banner = LinkUI.NewRect("Banner", canvasRect);
            LinkUI.Place(banner, center, new Vector2(0, boardCenterY), new Vector2(1080, 200));
            bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerGroup.blocksRaycasts = false;
            var bannerBg = LinkUI.NewImage("Bg", banner, LinkUI.Square, new Color(0, 0, 0, 0.55f));
            LinkUI.Stretch(bannerBg.rectTransform);
            bannerText = LinkUI.NewText("Text", banner, "", 84, DamageColor);
            LinkUI.Stretch(bannerText.rectTransform);

            // Bandeau du haut pour les liens : ne gêne pas le tracé du trait suivant.
            var top = LinkUI.NewRect("TopBanner", canvasRect);
            LinkUI.Place(top, center, new Vector2(0, 895), new Vector2(1080, 130));
            topBannerGroup = top.gameObject.AddComponent<CanvasGroup>();
            topBannerGroup.alpha = 0f;
            topBannerGroup.blocksRaycasts = false;
            var topBg = LinkUI.NewImage("Bg", top, LinkUI.Square, new Color(0, 0, 0, 0.7f));
            LinkUI.Stretch(topBg.rectTransform);
            topBannerText = LinkUI.NewText("Text", top, "", 66, DamageColor);
            LinkUI.Stretch(topBannerText.rectTransform);

            BuildEndScreen(center);
        }

        RectTransform Layer(string name)
        {
            var rt = LinkUI.NewRect(name, boardRect);
            LinkUI.Stretch(rt);
            return rt;
        }

        void BuildHeroCards(Vector2 center)
        {
            heroCards.Clear();
            var defs = heroes.FindAll(h => h != null);
            int n = Mathf.Max(1, defs.Count);
            float w = Mathf.Min(250f, 1040f / n - 12f);
            float y = boardCenterY - boardSize.y * 0.5f - 300f;
            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                float x = (i - (n - 1) * 0.5f) * (w + 12f);
                var col = LinkRules.ToColor(def.color);

                var frame = LinkUI.NewImage("HeroCard " + def.name, canvasRect, LinkUI.Rounded, PanelColor);
                LinkUI.Place(frame.rectTransform, center, new Vector2(x, y), new Vector2(w, 320));
                var group = frame.gameObject.AddComponent<CanvasGroup>();
                var inner = LinkUI.NewImage("Inner", frame.rectTransform, LinkUI.Rounded, PanelColor);
                LinkUI.Stretch(inner.rectTransform, 6f);

                var band = LinkUI.NewImage("Band", inner.rectTransform, LinkUI.Rounded, col);
                LinkUI.Place(band.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -42), new Vector2(w - 24, 64));
                var name = LinkUI.NewText("Name", band.rectTransform, def.name, 36, Color.white);
                LinkUI.Stretch(name.rectTransform);

                var role = LinkUI.NewText("Role", inner.rectTransform, $"{LinkRules.RoleName(def.role)}  •  {LinkRules.ColorName(def.color)}", 26, TextColor);
                LinkUI.Place(role.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(w - 20, 40));
                var stats = LinkUI.NewText("Stats", inner.rectTransform, $"ATK {def.attack}   PV {def.maxHp}", 28, DamageColor);
                LinkUI.Place(stats.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -155), new Vector2(w - 20, 40));
                var desc = LinkUI.NewText("Desc", inner.rectTransform, LinkRules.RoleShort(def.role), 25, MutedText, TextAnchor.UpperCenter, FontStyle.Normal);
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                LinkUI.Place(desc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -228), new Vector2(w - 24, 80));
                var status = LinkUI.NewText("Status", inner.rectTransform, "", 28, HealColor);
                LinkUI.Place(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(w - 20, 40));

                heroCards[def] = new HeroCard { Frame = frame, Group = group, Status = status };
            }
        }

        void BuildEndScreen(Vector2 center)
        {
            var dim = LinkUI.NewImage("EndScreen", canvasRect, LinkUI.Square, new Color(0, 0, 0, 0.75f), raycast: true);
            LinkUI.Stretch(dim.rectTransform);
            endScreen = dim.gameObject;

            endTitle = LinkUI.NewText("Title", dim.rectTransform, "", 120, DamageColor);
            LinkUI.Place(endTitle.rectTransform, center, new Vector2(0, 160), new Vector2(1000, 160));
            endSubtitle = LinkUI.NewText("Subtitle", dim.rectTransform, "", 40, TextColor, TextAnchor.MiddleCenter, FontStyle.Normal);
            LinkUI.Place(endSubtitle.rectTransform, center, new Vector2(0, 40), new Vector2(1000, 80));

            var btnImg = LinkUI.NewImage("Replay", dim.rectTransform, LinkUI.Rounded, LinkRules.ToColor(LinkColor.Blue), raycast: true);
            LinkUI.Place(btnImg.rectTransform, center, new Vector2(0, -120), new Vector2(420, 120));
            var btn = btnImg.gameObject.AddComponent<Button>();
            btn.targetGraphic = btnImg;
            btn.onClick.AddListener(StartBattle);
            var label = LinkUI.NewText("Label", btnImg.rectTransform, "REJOUER", 52, Color.white);
            LinkUI.Stretch(label.rectTransform);

            endScreen.SetActive(false);
        }

        UnitView CreateHeroView(HeroUnit h)
        {
            var col = LinkRules.ToColor(h.Def.color);
            float s = cellSize * 0.8f;
            var v = new UnitView { Root = LinkUI.NewRect("Hero " + h.Def.name, unitsLayer) };
            LinkUI.Place(v.Root, new Vector2(0.5f, 0.5f), CellPos(h.Start), Vector2.one * s);

            v.Ring = LinkUI.NewImage("Ring", v.Root, LinkUI.Circle, Color.white);
            LinkUI.Stretch(v.Ring.rectTransform, -9f);
            v.Ring.enabled = false;
            v.Border = LinkUI.NewImage("Border", v.Root, LinkUI.Circle, Color.Lerp(col, Color.black, 0.55f));
            LinkUI.Stretch(v.Border.rectTransform);
            v.Body = LinkUI.NewImage("Body", v.Root, LinkUI.Circle, Lighten(col));
            LinkUI.Stretch(v.Body.rectTransform, 7f);

            if (h.Def.sprite != null)
            {
                v.Icon = LinkUI.NewImage("Sprite", v.Root, h.Def.sprite, Color.white);
                v.Icon.preserveAspect = true;
                LinkUI.Stretch(v.Icon.rectTransform, 6f);
            }
            else
            {
                v.Letter = LinkUI.NewText("Letter", v.Root, LinkRules.RoleName(h.Def.role).Substring(0, 1), Mathf.RoundToInt(cellSize * 0.4f), Color.Lerp(col, Color.black, 0.5f));
                LinkUI.Stretch(v.Letter.rectTransform);
            }
            return v;
        }

        UnitView CreateEnemyView(EnemyUnit e)
        {
            var elem = LinkRules.ToColor(e.Def.element);
            float s = cellSize * 0.76f; // plus petit que la case : on voit que le chemin peut passer dessous
            var v = new UnitView { Root = LinkUI.NewRect("Enemy " + e.Def.name, unitsLayer) };
            LinkUI.Place(v.Root, new Vector2(0.5f, 0.5f), CellPos(e.Pos), Vector2.one * s);

            v.Ring = LinkUI.NewImage("TargetRing", v.Root, LinkUI.Rounded, DamageColor);
            LinkUI.Stretch(v.Ring.rectTransform, -7f);
            v.Ring.enabled = false;
            v.Border = LinkUI.NewImage("Element", v.Root, LinkUI.Rounded, elem);
            LinkUI.Stretch(v.Border.rectTransform);
            v.Body = LinkUI.NewImage("Body", v.Root, LinkUI.Rounded, EnemyBodyColor);
            LinkUI.Stretch(v.Body.rectTransform, 6f);

            if (e.Def.sprite != null)
            {
                v.Icon = LinkUI.NewImage("Sprite", v.Root, e.Def.sprite, Color.white);
                v.Icon.preserveAspect = true;
                LinkUI.Stretch(v.Icon.rectTransform, 12f);
            }
            else
            {
                v.Letter = LinkUI.NewText("Letter", v.Root, e.Def.name.Length > 0 ? e.Def.name.Substring(0, 1) : "?", Mathf.RoundToInt(cellSize * 0.38f), Lighten(elem));
                LinkUI.Stretch(v.Letter.rectTransform);
            }

            v.Label = LinkUI.NewText("Name", v.Root, e.Def.name, Mathf.RoundToInt(cellSize * 0.12f), TextColor);
            LinkUI.Place(v.Label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -s * 0.14f), new Vector2(s, s * 0.2f));

            var hpBg = LinkUI.NewImage("HPBg", v.Root, LinkUI.Square, new Color(0, 0, 0, 0.7f));
            LinkUI.Place(hpBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, s * 0.1f), new Vector2(s * 0.8f, s * 0.09f));
            var hpFillImg = LinkUI.NewImage("HP", hpBg.rectTransform, LinkUI.Square, HurtColor);
            v.HpFill = hpFillImg.rectTransform;
            v.HpFill.anchorMin = Vector2.zero;
            v.HpFill.anchorMax = Vector2.one;
            v.HpFill.offsetMin = v.HpFill.offsetMax = Vector2.zero;

            v.BadgeBg = LinkUI.NewImage("Countdown", v.Root, LinkUI.Circle, HurtColor);
            LinkUI.Place(v.BadgeBg.rectTransform, new Vector2(1f, 1f), new Vector2(-s * 0.05f, -s * 0.05f), Vector2.one * s * 0.32f);
            v.Badge = LinkUI.NewText("N", v.BadgeBg.rectTransform, "", Mathf.RoundToInt(s * 0.22f), Color.white);
            LinkUI.Stretch(v.Badge.rectTransform);

            v.Preview = LinkUI.NewText("Preview", v.Root, "", Mathf.RoundToInt(cellSize * 0.2f), DamageColor);
            LinkUI.Place(v.Preview.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -s * 0.02f), new Vector2(s, s * 0.3f));
            return v;
        }

        // ================================================================== coordonnées

        Vector2 CellPos(Vector2Int p) =>
            new Vector2((p.x + 0.5f) * cellSize - boardSize.x * 0.5f, (p.y + 0.5f) * cellSize - boardSize.y * 0.5f);

        Vector2 BoardToCanvas(Vector2 boardLocal) => boardLocal + new Vector2(0, boardCenterY);

        // ================================================================== animations

        IEnumerator MoveView(RectTransform rt, Vector2 to, float duration)
        {
            Vector2 from = rt.anchoredPosition;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                rt.anchoredPosition = Vector2.Lerp(from, to, t / duration);
                yield return null;
            }
            rt.anchoredPosition = to;
        }

        IEnumerator Punch(RectTransform rt, float scale, float duration)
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

        IEnumerator FlashImage(Image img, Color flash, Color original, float duration)
        {
            if (img == null) yield break;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (img == null) yield break;
                img.color = Color.Lerp(flash, original, t / duration);
                yield return null;
            }
            if (img != null) img.color = original;
        }

        IEnumerator GrowIn(RectTransform rt, float duration)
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

        IEnumerator DieAndDestroy(RectTransform rt)
        {
            var group = rt.gameObject.AddComponent<CanvasGroup>();
            for (float t = 0; t < 0.3f; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                float k = t / 0.3f;
                rt.localScale = Vector3.one * (1f - k * 0.6f);
                rt.localRotation = Quaternion.Euler(0, 0, k * 25f);
                group.alpha = 1f - k;
                yield return null;
            }
            if (rt != null) Destroy(rt.gameObject);
        }

        IEnumerator FlashCells(IEnumerable<Vector2Int> cells, Color color)
        {
            var images = new List<Image>();
            foreach (var p in cells)
            {
                var img = LinkUI.NewImage("Flash", flashLayer, LinkUI.Rounded, color);
                LinkUI.Place(img.rectTransform, new Vector2(0.5f, 0.5f), CellPos(p), Vector2.one * (cellSize - 4f));
                images.Add(img);
            }
            const float duration = 0.4f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float a = Mathf.Lerp(0.5f, 0f, t / duration);
                foreach (var img in images) if (img != null) img.color = WithAlpha(color, a);
                yield return null;
            }
            foreach (var img in images) if (img != null) Destroy(img.gameObject);
        }

        void FloatText(Vector2 canvasPos, string text, Color color, int size)
        {
            StartCoroutine(FloatTextRoutine(canvasPos, text, color, size));
        }

        IEnumerator FloatTextRoutine(Vector2 canvasPos, string text, Color color, int size)
        {
            var t = LinkUI.NewText("Float", fxLayer, text, size, color);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(300, 100);
            const float duration = 0.9f;
            for (float time = 0; time < duration; time += Time.deltaTime)
            {
                float k = time / duration;
                t.rectTransform.anchoredPosition = canvasPos + new Vector2(0, 90f * k);
                t.rectTransform.localScale = Vector3.one * (k < 0.15f ? Mathf.Lerp(0.6f, 1.2f, k / 0.15f) : 1f);
                t.color = WithAlpha(color, k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f);
                yield return null;
            }
            Destroy(t.gameObject);
        }

        void ShowTopBanner(string text)
        {
            if (topBannerRoutine != null) StopCoroutine(topBannerRoutine);
            topBannerRoutine = StartCoroutine(TopBannerRoutine(text));
        }

        IEnumerator TopBannerRoutine(string text)
        {
            topBannerText.text = text;
            topBannerGroup.transform.SetAsLastSibling();
            var rt = (RectTransform)topBannerText.transform;
            for (float t = 0; t < 0.15f; t += Time.deltaTime)
            {
                topBannerGroup.alpha = t / 0.15f;
                rt.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, t / 0.15f);
                yield return null;
            }
            topBannerGroup.alpha = 1f;
            rt.localScale = Vector3.one;
            yield return new WaitForSeconds(0.8f);
            for (float t = 0; t < 0.25f; t += Time.deltaTime) { topBannerGroup.alpha = 1f - t / 0.25f; yield return null; }
            topBannerGroup.alpha = 0f;
            topBannerRoutine = null;
        }

        IEnumerator ShowBanner(string text, float hold)
        {
            bannerText.text = text;
            bannerGroup.transform.SetAsLastSibling();
            for (float t = 0; t < 0.15f; t += Time.deltaTime) { bannerGroup.alpha = t / 0.15f; yield return null; }
            bannerGroup.alpha = 1f;
            yield return new WaitForSeconds(hold);
            for (float t = 0; t < 0.2f; t += Time.deltaTime) { bannerGroup.alpha = 1f - t / 0.2f; yield return null; }
            bannerGroup.alpha = 0f;
        }

        // ================================================================== données par défaut

        static List<HeroDefinition> DefaultHeroes() => new List<HeroDefinition>
        {
            new HeroDefinition { name = "Bran",   color = LinkColor.Red,    role = HeroRole.Warrior, attack = 40, maxHp = 320 },
            new HeroDefinition { name = "Ondine", color = LinkColor.Blue,   role = HeroRole.Mage,    attack = 28, maxHp = 220 },
            new HeroDefinition { name = "Sylve",  color = LinkColor.Green,  role = HeroRole.Archer,  attack = 30, maxHp = 240 },
            new HeroDefinition { name = "Lumen",  color = LinkColor.Yellow, role = HeroRole.Cleric,  attack = 18, maxHp = 260 },
        };

        static List<WaveDefinition> DefaultWaves() => new List<WaveDefinition>
        {
            new WaveDefinition { enemies = new List<EnemyDefinition>
            {
                new EnemyDefinition { name = "Gluant", element = LinkColor.Green, maxHp = 140, attack = 35, attackEvery = 2 },
                new EnemyDefinition { name = "Gluant", element = LinkColor.Green, maxHp = 140, attack = 35, attackEvery = 2 },
                new EnemyDefinition { name = "Chauve-souris", element = LinkColor.Blue, maxHp = 100, attack = 20, attackEvery = 1 },
            }},
            new WaveDefinition { enemies = new List<EnemyDefinition>
            {
                new EnemyDefinition { name = "Gobelin", element = LinkColor.Red, maxHp = 220, attack = 50, attackEvery = 3 },
                new EnemyDefinition { name = "Gobelin", element = LinkColor.Red, maxHp = 220, attack = 50, attackEvery = 3 },
                new EnemyDefinition { name = "Spectre", element = LinkColor.Purple, maxHp = 180, attack = 40, attackEvery = 2 },
            }},
            new WaveDefinition { enemies = new List<EnemyDefinition>
            {
                new EnemyDefinition { name = "Golem", element = LinkColor.Blue, maxHp = 900, attack = 140, attackEvery = 3 },
                new EnemyDefinition { name = "Feu follet", element = LinkColor.Red, maxHp = 120, attack = 30, attackEvery = 2 },
                new EnemyDefinition { name = "Feu follet", element = LinkColor.Red, maxHp = 120, attack = 30, attackEvery = 2 },
            }},
        };
    }
}
