using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LinkGame
{
    /// <summary>
    /// Règles et déroulement du combat « link » :
    ///  - la carte est fixe pour tout le combat ; à chaque round, chaque héros reçoit un départ et un cercle ;
    ///  - chaque héros a une couleur de lien UNIQUE dans l'équipe (son élément réel sert toujours aux dégâts) ;
    ///  - le joueur trace (4 directions) du héros à son cercle, puis peut enchaîner sur un héros voisin (lien) ;
    ///  - au relâchement, les cases sont verrouillées, les héros liés marchent EN MÊME TEMPS et le joueur
    ///    peut déjà tracer le trait suivant ;
    ///  - les dégâts tombent PENDANT la marche, dès qu'un ennemi est à portée (les flèches et les rayons
    ///    partant du cercle, eux, partent à la fin) ;
    ///  - un ennemi à 0 PV reste affiché jusqu'à la fin du round (après PERFECT / FULL LINK) ;
    ///  - chaque case parcourue charge la jauge d'ultime du héros, + un bonus pour tous en fin de round ;
    ///    jauge pleine : toucher la carte du héros lance son ultime ;
    ///  - mode auto : rejoue la solution du round (toujours PERFECT, FULL LINK une fois sur deux si possible).
    /// </summary>
    public class BattleController : MonoBehaviour
    {
        /// <summary>Fin du combat : (requête, victoire).</summary>
        public event Action<BattleRequest, bool> Finished;

        /// <summary>Probabilité que le mode auto tente le FULL LINK quand le round le permet.</summary>
        const double AutoFullLinkChance = 0.5;
        /// <summary>Temps de tracé d'une case en mode auto.</summary>
        const float AutoCellDelay = 0.035f;

        BattleView view;
        BattleRequest request;
        LinkBoard board;
        LinkStroke stroke;
        int activePointerId = int.MinValue;
        /// <summary>Distance (en cases) à laquelle le doigt « aimante » le retour sur la case précédente du trait.</summary>
        const float RetraceSnap = 0.72f;

        bool busy;          // fin de round en cours : pas de nouveau trait
        bool battleOver;
        int waveIndex;
        int round;
        /// <summary>XP gagnée par chaque héros : niveaux des ennemis VAINCUS (fuir tout de suite ne rapporte rien).</summary>
        public int EarnedXp { get; private set; }
        bool fullLinkLayout;
        bool allHeroesInOneStroke;
        /// <summary>Plus longue chaîne (héros liés en un trait) du round : décide du coup final si la carte est pleine.</summary>
        int maxChainThisRound;
        int runningAnimations;
        bool autoTryFullLink;
        readonly System.Random autoRng = new System.Random();
        /// <summary>Héros dont l'ultime attend que le joueur touche une cible (null = pas de choix en cours).</summary>
        HeroUnit targetingHero;

        readonly List<StrokeVisual> committedStrokes = new List<StrokeVisual>();

        // Objets réutilisés pour l'aperçu pendant le tracé (appelé à chaque case : zéro allocation inutile).
        readonly AttackContext previewCtx = new AttackContext();
        readonly AttackOutcome previewOutcome = new AttackOutcome();
        readonly Dictionary<EnemyUnit, int> previewDamage = new Dictionary<EnemyUnit, int>();
        readonly List<Vector2Int> previewPath = new List<Vector2Int>();

        public bool IsRunning => board != null && !battleOver;
        /// <summary>Mode auto : l'IA trace les traits et lance les ultimes.</summary>
        public bool Auto { get; private set; }

        public void Init(BattleView battleView)
        {
            view = battleView;
            view.PointerDown += OnPointerDown;
            view.PointerDrag += OnPointerDrag;
            view.PointerUp += OnPointerUp;
            view.TeamCardClicked += OnTeamCardClicked;
        }

        // ================================================================== démarrage

        /// <summary>Lance un combat. Retourne false (avec un message) si la requête est injouable.</summary>
        public bool Begin(BattleRequest r, out string error)
        {
            StopAllCoroutines();
            error = null;
            request = r;
            stroke = null;
            activePointerId = int.MinValue;
            committedStrokes.Clear();
            runningAnimations = 0;
            busy = false;
            battleOver = false;
            targetingHero = null;

            if (r.Team.Count == 0) { error = "Ton équipe est vide."; return false; }
            int maxEnemies = r.MaxEnemiesPerWave();
            string layout = r.MapLayout;
            int giant = r.LargestEnemySize();
            if (!LinkPuzzleGenerator.ValidateLayout(layout, r.Team.Count, maxEnemies, out var mapError, giant))
            {
                Debug.LogWarning($"[Battle] Carte refusée ({mapError}) : carte aléatoire utilisée.");
                layout = MapGenerator.Generate(new System.Random(), r.Team.Count, maxEnemies, giant);
            }

            board = new LinkBoard(layout, r.Seed);
            for (int i = 0; i < r.Team.Count; i++) board.Heroes.Add(new HeroUnit(r.Team[i], i));
            HeroUnit.AssignColors(board.Heroes); // une couleur différente par héros
            EarnedXp = 0;
            waveIndex = 0;
            round = 1;

            view.SetupBoard(board);
            view.SetupTeamCards(board.Heroes);
            view.SetTitle(r.Title);
            foreach (var h in board.Heroes) view.CreateHeroView(h);

            SpawnWave(0, reveal: false);
            if (!BeginRound(placeHeroes: false)) { error = "Impossible de générer ce combat avec cette équipe."; return false; }
            busy = true; // rien n'est jouable avant la fin de la scène d'entrée (le bouton AUTO, lui, reste actif)
            StartCoroutine(Intro(firstWave: true));
            StartCoroutine(AutoLoop());
            return true;
        }

        // ================================================================== mise en scène

        /// <summary>
        /// Scène d'entrée (début du combat et chaque nouvelle vague) : dialogue éventuel, les héros arrivent
        /// par le bas jusqu'à leur case, puis la grille apparaît et les ennemis surgissent.
        /// </summary>
        IEnumerator Intro(bool firstWave)
        {
            busy = true;
            stroke = null;
            view.SetGridAlpha(0f);
            view.SetInfo("");
            var alive = board.AliveHeroes();
            foreach (var h in alive)
            {
                view.HeroRect(h).anchoredPosition = view.BelowBoard(h.Start);
                view.SetHeroAlpha(h, 0f);
                view.SetHeroFacing(h, Facing.Up, true);
            }

            if (firstWave && request.DialogueBefore != null && Game.Dialogue != null)
            {
                bool done = false;
                Game.Dialogue.Play(request.DialogueBefore, () => done = true);
                while (!done) yield return null;
            }

            const float walk = 0.85f, stagger = 0.09f;
            for (int i = 0; i < alive.Count; i++) StartCoroutine(WalkIn(alive[i], i * stagger, walk));
            yield return Waits.Seconds(walk + stagger * alive.Count);

            yield return view.FadeGrid(0f, 1f, 0.35f);
            view.RevealEnemies();
            yield return Waits.Seconds(0.3f);
            yield return view.Banner(WaveLabel(), 0.8f);
            busy = false;
            RefreshAll();
        }

        IEnumerator WalkIn(HeroUnit h, float delay, float duration)
        {
            if (delay > 0f) yield return Waits.Seconds(delay);
            var rt = view.HeroRect(h);
            Vector2 from = rt.anchoredPosition, to = view.CellPos(h.Start);
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                rt.anchoredPosition = Vector2.Lerp(from, to, 1f - (1f - k) * (1f - k)); // ralentit à l'arrivée
                view.SetHeroAlpha(h, Mathf.Clamp01(k * 3f));
                yield return null;
            }
            rt.anchoredPosition = to;
            view.SetHeroAlpha(h, 1f);
            view.SetHeroFacing(h, Facing.Down, false);
        }

        /// <summary>Fin de vague : les héros sortent par le haut pendant que la grille s'efface.</summary>
        IEnumerator Outro()
        {
            view.SetInfo("");
            const float duration = 0.7f;
            foreach (var h in board.AliveHeroes())
            {
                view.SetHeroFacing(h, Facing.Up, true);
                StartCoroutine(WalkOut(h, duration));
            }
            yield return view.FadeGrid(1f, 0f, duration);
        }

        IEnumerator WalkOut(HeroUnit h, float duration)
        {
            var rt = view.HeroRect(h);
            Vector2 from = rt.anchoredPosition, to = view.AboveBoard(from);
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                rt.anchoredPosition = Vector2.Lerp(from, to, k * k);
                view.SetHeroAlpha(h, 1f - Mathf.Clamp01((k - 0.5f) * 2f));
                yield return null;
            }
            view.SetHeroAlpha(h, 0f);
        }

        /// <summary>
        /// Coup final (carte entièrement remplie) : les coups partent un par un, sur tous les ennemis
        /// ou sur un seul ennemi au hasard (chaîne de 5), avec l'ATK cumulée des héros debout.
        /// </summary>
        IEnumerator FinalStrike(LinkRules.FinalStrike strike)
        {
            int teamAttack = 0;
            foreach (var h in board.Heroes) if (!h.IsDead) teamAttack += h.Spec.Attack;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(teamAttack * strike.Power));

            EnemyUnit single = null;
            if (strike.SingleTarget)
            {
                var alive = board.Enemies.FindAll(e => !e.IsDead);
                if (alive.Count > 0) single = alive[board.Rng.Next(alive.Count)];
            }

            for (int k = 0; k < strike.Hits; k++)
            {
                if (single != null)
                {
                    if (single.IsDead) break;
                    view.FlashCells(single.Cells(), Color.white);
                    DamageEnemy(single, dmg, 1f);
                }
                else
                {
                    if (board.AliveEnemies() == 0) break;
                    view.FlashCells(board.Floor, Color.white);
                    foreach (var e in board.Enemies.ToArray()) DamageEnemy(e, dmg, 1f);
                }
                if (strike.Power >= LinkRules.BigStrike) view.ScreenFlash(new Color(1f, 1f, 1f, 0.35f));
                yield return Waits.Seconds(strike.Hits > 1 ? 0.2f : 0.35f);
            }
            yield return Waits.Seconds(0.3f);
        }

        /// <summary>Abandon : compte comme une défaite.</summary>
        public void Forfeit()
        {
            if (!IsRunning) return;
            StopAllCoroutines();
            EndBattle(false);
        }

        public void SetAuto(bool on)
        {
            Auto = on;
            if (on && stroke != null && activePointerId != int.MinValue)
            {
                // Le joueur était en train de tracer : on annule son trait, l'IA prend la main.
                stroke = null;
                activePointerId = int.MinValue;
                if (board != null) RefreshAll();
            }
        }

        /// <param name="placeHeroes">false pendant une scène d'entrée : ce sont les héros qui marchent jusqu'à leur case.</param>
        bool BeginRound(bool placeHeroes = true)
        {
            board.ClearFills();
            board.ClearHearts();
            committedStrokes.Clear();
            allHeroesInOneStroke = false;
            maxChainThisRound = 0;
            // Les marques d'Ombre / de Lumière durent « jusqu'au prochain tour ».
            foreach (var e in board.Enemies) e.DarkMark = e.LightMark = false;
            if (!LinkPuzzleGenerator.GenerateRound(board, request.FullLinkChance, out fullLinkLayout)) return false;
            autoTryFullLink = fullLinkLayout && autoRng.NextDouble() < AutoFullLinkChance;

            if (board.Rng.NextDouble() < request.HeartChance)
            {
                var options = new List<Vector2Int>();
                foreach (var p in board.Floor)
                    if (board[p].Enemy == null && board.EndpointOwner(p) == null) options.Add(p);
                if (options.Count > 0) board[options[board.Rng.Next(options.Count)]].Heart = true;
            }

            foreach (var h in board.Heroes)
            {
                if (h.IsDead || !placeHeroes) continue;
                var rt = view.HeroRect(h);
                rt.anchoredPosition = view.CellPos(h.Start);
                view.SetHeroFacing(h, Facing.Down, false);
                StartCoroutine(view.GrowIn(rt, 0.25f));
            }
            RefreshAll();
            return true;
        }

        /// <param name="reveal">false = ennemis cachés jusqu'à <see cref="BattleView.RevealEnemies"/> (scène d'entrée).</param>
        void SpawnWave(int index, bool reveal = true)
        {
            waveIndex = index;
            if (index >= request.Waves.Count) return;
            foreach (var e in board.SpawnEnemies(request.Waves[index])) view.CreateEnemyView(e, reveal);
        }

        // ================================================================== saisie

        void OnPointerDown(PointerEventData e)
        {
            if (targetingHero != null) { PickUltimateTarget(e); return; }
            if (Auto || busy || battleOver || stroke != null) return;
            if (!view.TryGetCell(e, board, false, out var cell)) return;
            var owner = board.EndpointOwner(cell);
            if (owner == null || owner.Done) return;
            stroke = new LinkStroke(board, owner, cell, request.MaxLinkedHeroes);
            activePointerId = e.pointerId;
            RefreshStrokeVisuals();
        }

        void OnPointerDrag(PointerEventData e)
        {
            if (stroke == null || e.pointerId != activePointerId) return;

            // Retour en arrière tolérant : glisser à peu près sur son trait suffit (aimantation sur la case précédente).
            // Boucler sur une ancienne case (départ…) ne remonte pas le trait : il reste bloqué.
            if (view.TryGetBoardPoint(e, out var finger) && stroke.Retrace(finger, RetraceSnap))
            {
                RefreshStrokeVisuals();
                return;
            }
            if (!view.TryGetCell(e, board, true, out var target) || target == stroke.Head) return;

            bool changed = false;
            if (!stroke.Path.Contains(target))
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

        void OnPointerUp(PointerEventData e)
        {
            if (stroke == null || e.pointerId != activePointerId) return;
            var done = stroke.CompletedSegments();
            stroke = null;
            activePointerId = int.MinValue;
            if (done.Count > 0) CommitStroke(done);
            else RefreshAll();
        }

        void OnTeamCardClicked(HeroUnit h)
        {
            if (targetingHero != null)
            {
                // Toucher la carte pendant le choix : annule (ou passe au héros touché).
                bool same = targetingHero == h;
                CancelTargeting();
                if (same) return;
            }
            if (busy || battleOver || stroke != null) return;
            if (h.IsDead || h.Spec.Ultimate == null) return;
            if (!h.UltimateReady)
            {
                Game.Popups?.Toast($"{h.Spec.Ultimate.displayName} : {h.Charge} / {LinkRules.UltimateCharge}");
                return;
            }
            if (h.Spec.Ultimate.NeedsTarget && board.AliveEnemies() > 0)
            {
                // Ultime mono-cible : le joueur désigne l'ennemi à frapper.
                targetingHero = h;
                RefreshAll();
                return;
            }
            StartCoroutine(UseUltimate(h));
        }

        void PickUltimateTarget(PointerEventData e)
        {
            var hero = targetingHero;
            EnemyUnit target = null;
            if (view.TryGetCell(e, board, false, out var cell)) target = board[cell].Enemy;
            CancelTargeting();
            // Touche ailleurs que sur un ennemi vivant : choix annulé, la jauge reste pleine.
            if (target != null && !target.IsDead && hero.UltimateReady && !busy && !battleOver)
                StartCoroutine(UseUltimate(hero, target));
        }

        void CancelTargeting()
        {
            if (targetingHero == null) return;
            targetingHero = null;
            view.HighlightTargets(null);
            if (board != null) RefreshView();
        }

        // ================================================================== résolution d'un trait

        /// <summary>
        /// Valide un trait : cases verrouillées tout de suite, héros lancés en même temps,
        /// et le joueur peut immédiatement tracer le suivant.
        /// </summary>
        void CommitStroke(List<StrokeSegment> segments)
        {
            var visual = new StrokeVisual();
            foreach (var seg in segments)
            {
                seg.Hero.Done = true;
                var col = Palette.Element(seg.Hero.Color);
                foreach (var c in seg.Cells)
                {
                    board[c].FillOwner = seg.Hero.Index;
                    visual.Points.Add(c);
                    visual.Colors.Add(col);
                }
            }
            committedStrokes.Add(visual);
            if (segments.Count == AliveCount() && segments.Count > 1) allHeroesInOneStroke = true;
            maxChainThisRound = Mathf.Max(maxChainThisRound, segments.Count);

            float linkMult = LinkRules.LinkMultiplier(segments.Count);
            if (segments.Count > 1)
                view.TopBanner($"{segments.Count} Chain   x{linkMult:0.0#}");

            StartCoroutine(AnimateStroke(segments, linkMult));
            RefreshAll();
            CheckRoundOver();
        }

        class Counter { public int Value; }

        IEnumerator AnimateStroke(List<StrokeSegment> segments, float linkMult)
        {
            runningAnimations++;
            var remaining = new Counter { Value = segments.Count };
            foreach (var seg in segments) StartCoroutine(HeroWalkAndAttack(seg, linkMult, remaining));
            while (remaining.Value > 0) yield return null;
            runningAnimations--;
            RefreshView();
            CheckRoundOver();
        }

        /// <summary>
        /// Marche d'un héros. Les coups sont calculés une fois au départ (chemin complet connu), puis
        /// chaque coup tombe à la case où il part (<see cref="AttackHit.Step"/>). Le reste part à l'arrivée.
        /// </summary>
        IEnumerator HeroWalkAndAttack(StrokeSegment seg, float linkMult, Counter remaining)
        {
            var hero = seg.Hero;
            var rt = view.HeroRect(hero);
            rt.SetAsLastSibling();
            var walk = seg.WalkPath();

            var outcome = Evaluate(hero, walk, new AttackContext(), new AttackOutcome());
            float scale = HitScale(walk.Count, linkMult);
            var rolled = new HashSet<EnemyUnit>(); // un seul jet d'effet par cible pour cette attaque

            // Indicateurs pendant la marche : portée (archers), aura (mages), rayons (guerriers).
            view.ShowWalkFx(hero, outcome);
            Action<Vector2> follow = p => view.MoveWalkFx(hero, p);

            float step = Mathf.Lerp(0.07f, 0.045f, Mathf.InverseLerp(4, 14, walk.Count)); // longs chemins un peu plus rapides
            for (int i = 0; i < walk.Count; i++)
            {
                if (i > 0)
                {
                    // Le sprite se tourne vers la case suivante et joue son animation de marche.
                    view.SetHeroFacing(hero, SheetFrames.FacingFor(walk[i] - walk[i - 1]), true);
                    yield return view.MoveTo(rt, view.CellPos(walk[i]), step, follow);
                    AddCharge(hero, LinkRules.ChargePerCell);
                }
                var cell = board[walk[i]];
                if (cell.Heart)
                {
                    cell.Heart = false;
                    view.RefreshCell(board, stroke, walk[i]);
                    foreach (var ally in board.Heroes)
                        if (!ally.IsDead) HealHero(ally, Mathf.RoundToInt(ally.MaxHp * LinkRules.HeartHealRatio));
                }
                StrikeAtStep(hero, outcome, i, scale, rolled);
            }
            if (walk.Count > 1) view.SetHeroFacing(hero, SheetFrames.FacingFor(walk[walk.Count - 1] - walk[walk.Count - 2]), false);
            view.HideWalkFx(hero);

            yield return FinishAttack(hero, walk[walk.Count - 1], outcome, scale, rolled);
            remaining.Value--;
        }

        AttackOutcome Evaluate(HeroUnit hero, List<Vector2Int> walk, AttackContext ctx, AttackOutcome outcome)
        {
            ctx.Board = board;
            ctx.Hero = hero;
            ctx.Path = walk;
            ctx.Enemies = board.Enemies;
            outcome.Clear();
            var attacks = hero.Spec.Attacks;
            if (attacks != null)
                for (int i = 0; i < attacks.Count; i++)
                    if (attacks[i] != null) attacks[i].Evaluate(ctx, outcome);
            return outcome;
        }

        /// <summary>Multiplicateur commun à tous les coups d'une marche : longueur du chemin × chaîne.</summary>
        static float HitScale(int pathLength, float linkMult) => LinkRules.LengthMultiplier(pathLength) * linkMult;

        /// <summary>Partie ATK des dégâts (sert aussi de base aux soins).</summary>
        static float BaseDamage(HeroUnit hero, float scale) => hero.Spec.Attack * scale;

        /// <summary>
        /// Dégâts d'un coup avant critique : ATK × multiplicateur + dégâts ÉLÉMENTAIRES × multiplicateur × avantage d'élément
        /// (seule la partie élémentaire dépend de l'élément), × marque d'ombre éventuelle.
        /// </summary>
        static float RawDamage(HeroUnit hero, EnemyUnit e, float scale, out float elemMult)
        {
            elemMult = LinkRules.ElementMultiplier(hero.Element, e.Spec.Element);
            float raw = hero.Spec.Attack * scale + hero.Spec.ElementDamage * scale * elemMult;
            if (e.DarkMark) raw *= 1f + LinkRules.DarkMarkBonus;
            return raw;
        }

        /// <summary>
        /// Un coup de héros : dégâts (critique possible), soin de la marque de lumière, puis jet d'effet d'élément
        /// (une seule fois par cible et par attaque : <paramref name="rolled"/>).
        /// </summary>
        void HeroHit(HeroUnit hero, EnemyUnit e, float scale, HashSet<EnemyUnit> rolled)
        {
            if (e.IsDead) return;
            float raw = RawDamage(hero, e, scale, out float elemMult);
            bool crit = board.Rng.NextDouble() * 100.0 < hero.Spec.Crit;
            if (crit) raw *= LinkRules.CritMultiplier;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(raw));
            bool lightMark = e.LightMark;
            DamageEnemy(e, dmg, elemMult, crit);
            if (lightMark && !hero.IsDead) HealHero(hero, Mathf.Max(1, Mathf.RoundToInt(dmg * LinkRules.LightMarkHeal)));
            TryApplyEffect(hero, e, rolled);
        }

        void TryApplyEffect(HeroUnit hero, EnemyUnit e, HashSet<EnemyUnit> rolled)
        {
            if (e.IsDead || rolled == null || !rolled.Add(e)) return;
            float chance = hero.Spec.EffectChance / 100f;
            if (e.Spec.IsBoss) chance *= LinkRules.BossEffectResist;
            if (board.Rng.NextDouble() >= chance) return;

            var effect = LinkRules.EffectOf(hero.Element);
            switch (effect)
            {
                case LinkRules.ElementEffect.Burn:
                    e.BurnTurns = LinkRules.BurnTurns; // pas de cumul : la brûlure est rafraîchie
                    e.BurnDamage = Mathf.Max(1, Mathf.RoundToInt(e.Spec.MaxHp * LinkRules.BurnRatio));
                    break;
                case LinkRules.ElementEffect.Stun:
                case LinkRules.ElementEffect.Freeze:
                    if (e.Controlled || e.ControlImmunity > 0) return; // immunité : pas de blocage en boucle
                    if (effect == LinkRules.ElementEffect.Stun) e.StunTurns = LinkRules.ControlTurns;
                    else e.FreezeTurns = LinkRules.ControlTurns;
                    break;
                case LinkRules.ElementEffect.DarkMark:
                    if (e.DarkMark) return;
                    e.DarkMark = true;
                    break;
                default:
                    if (e.LightMark) return;
                    e.LightMark = true;
                    break;
            }
            view.FloatText(view.BoardToCanvas(view.EnemyCenter(e)) + new Vector2(0, view.CellSize * 0.65f),
                LinkRules.EffectName(effect), Palette.Lighten(Palette.Element(hero.Element), 0.35f), 30);
            view.UpdateEnemy(e);
        }

        /// <summary>Coups directs qui partent à cette case de la marche (dégâts pendant le déplacement).</summary>
        void StrikeAtStep(HeroUnit hero, AttackOutcome outcome, int step, float scale, HashSet<EnemyUnit> rolled)
        {
            foreach (var hit in outcome.Hits)
            {
                if (hit.Projectile || hit.Step != step || hit.Target.IsDead) continue;
                Strike(hero, hit, scale, rolled);
                view.FlashCells(hit.Target.Cells(), Palette.Element(hero.Color));
            }
        }

        void Strike(HeroUnit hero, AttackHit hit, float scale, HashSet<EnemyUnit> rolled)
        {
            for (int s = 0; s < hit.Strikes; s++) HeroHit(hero, hit.Target, scale * hit.DamageMultiplier, rolled);
        }

        /// <summary>Fin de marche : soins, coups « à l'arrivée » (rayons depuis le cercle) et projectiles (flèches).</summary>
        IEnumerator FinishAttack(HeroUnit hero, Vector2Int from, AttackOutcome outcome, float scale, HashSet<EnemyUnit> rolled)
        {
            var color = Palette.Element(hero.Color);
            StartCoroutine(view.Punch(view.HeroRect(hero), 1.25f, 0.2f));
            if (outcome.HealRatio > 0f || outcome.HealPartyRatio > 0f) HealAllies(BaseDamage(hero, scale), outcome);

            bool endHits = false;
            var flying = new Counter();
            foreach (var hit in outcome.Hits)
            {
                if (hit.Target.IsDead) continue;
                if (hit.Projectile)
                {
                    endHits = true;
                    for (int s = 0; s < hit.Strikes; s++)
                    {
                        flying.Value++;
                        StartCoroutine(FireProjectile(hero, from, hit.Target, scale * hit.DamageMultiplier, color, s * 0.09f, flying, rolled));
                    }
                }
                else if (hit.Step < 0)
                {
                    endHits = true;
                    Strike(hero, hit, scale, rolled);
                }
            }
            if (endHits) view.FlashCells(outcome.Area, color); // zone visible quand l'attaque part de l'arrivée
            yield return Waits.Seconds(0.25f);
            while (flying.Value > 0) yield return null;
        }

        IEnumerator FireProjectile(HeroUnit hero, Vector2Int from, EnemyUnit target, float scale, Color color, float delay, Counter flying, HashSet<EnemyUnit> rolled)
        {
            if (delay > 0f) yield return Waits.Seconds(delay);
            if (!target.IsDead)
            {
                yield return view.Projectile(from, view.EnemyCenter(target), color, 0.22f);
                if (!target.IsDead) HeroHit(hero, target, scale, rolled);
            }
            flying.Value--;
        }

        /// <summary>Brûlures : dégâts en fin de round (avant le retrait des ennemis vaincus).</summary>
        IEnumerator BurnTicks()
        {
            bool any = false;
            foreach (var e in board.Enemies.ToArray())
            {
                if (e.IsDead || e.BurnTurns <= 0) continue;
                e.BurnTurns--;
                DamageEnemy(e, e.BurnDamage, 1f, false, (Color)new Color32(255, 140, 60, 255));
                any = true;
            }
            if (any) yield return Waits.Seconds(0.4f);
        }

        /// <param name="colorOverride">Couleur du chiffre (ex. orange pour la brûlure) ; sinon selon l'avantage d'élément.</param>
        void DamageEnemy(EnemyUnit e, int dmg, float elem, bool crit = false, Color? colorOverride = null)
        {
            if (e.IsDead) return;
            e.Hp = Mathf.Max(0, e.Hp - dmg);
            Color color = colorOverride ?? (crit ? Palette.Gold : elem > 1f ? (Color)new Color32(255, 230, 150, 255) : (elem < 1f ? Palette.MutedText : Color.white));
            int size = crit ? 62 : elem > 1f ? 52 : 44;
            view.FloatText(view.BoardToCanvas(view.EnemyCenter(e)) + new Vector2(0, view.CellSize * 0.3f), crit ? dmg + " !" : dmg.ToString(), color, size);
            view.HitEnemy(e);
            if (e.IsDead)
            {
                view.SetEnemyDefeated(e); // reste à 0 PV jusqu'à la fin du round
                EarnedXp += e.Spec.Level * Progression.XpPerEnemyLevel; // l'XP vient des ennemis vaincus
            }
        }

        /// <summary>Retire les ennemis à 0 PV (animation de mort). Appelé seulement en fin de round.</summary>
        bool RemoveDeadEnemies()
        {
            bool any = false;
            for (int i = board.Enemies.Count - 1; i >= 0; i--)
            {
                var e = board.Enemies[i];
                if (!e.IsDead) continue;
                view.KillEnemy(e);
                board.RemoveEnemy(e);
                any = true;
            }
            return any;
        }

        /// <summary>Soin de chaque allié debout (croix verte au-dessus de lui).</summary>
        void HealAllies(float baseDamage, AttackOutcome outcome)
        {
            foreach (var ally in board.Heroes)
            {
                if (ally.IsDead) continue;
                HealHero(ally, Mathf.RoundToInt(baseDamage * outcome.HealRatio + ally.MaxHp * outcome.HealPartyRatio));
                var rt = view.HeroRect(ally);
                if (rt != null) view.HealCross(rt.anchoredPosition);
            }
        }

        void HealHero(HeroUnit h, int amount)
        {
            if (h.IsDead) return;
            amount = Mathf.Min(amount, h.MaxHp - h.Hp);
            if (amount <= 0) return;
            h.Hp += amount;
            var rt = view.HeroRect(h);
            if (rt != null) view.FloatText(view.BoardToCanvas(rt.anchoredPosition) + new Vector2(0, view.CellSize * 0.55f), "+" + amount, Palette.Heal, 40);
            view.UpdateHeroHp(h);
            RefreshHud();
        }

        /// <summary>Dégâts d'un ennemi sur un héros ; à 0 PV le héros est K.O. pour le reste du combat.</summary>
        void DamageHero(HeroUnit h, int amount)
        {
            if (h.IsDead || amount <= 0) return;
            h.Hp = Mathf.Max(0, h.Hp - amount);
            view.HitHero(h, amount);
            if (h.Hp == 0)
            {
                h.IsDead = true;
                h.Done = true;
                h.Charge = 0;
                view.SetUltimate(h, 0f, false);
                view.KillHero(h);
                view.TopBanner($"{h.Spec.Name} est K.O. !");
            }
            RefreshHud();
        }

        int AliveCount()
        {
            int n = 0;
            foreach (var h in board.Heroes) if (!h.IsDead) n++;
            return n;
        }

        bool AnyHeroBelow(float ratio)
        {
            foreach (var h in board.Heroes)
                if (!h.IsDead && h.Hp < h.MaxHp * ratio) return true;
            return false;
        }

        // ================================================================== ultimes

        void AddCharge(HeroUnit h, int amount)
        {
            if (h.IsDead || h.Spec.Ultimate == null || amount <= 0) return;
            h.Charge = Mathf.Min(LinkRules.UltimateCharge, h.Charge + amount);
            view.SetUltimate(h, (float)h.Charge / LinkRules.UltimateCharge, h.UltimateReady);
        }

        /// <summary>Calcule l'effet de l'ultime depuis la position actuelle du héros (dégâts de base = ATK).</summary>
        AttackOutcome EvaluateUltimate(HeroUnit h, AttackOutcome outcome, EnemyUnit chosenTarget = null)
        {
            var ctx = new AttackContext
            {
                Board = board, Hero = h, Enemies = board.Enemies, ChosenTarget = chosenTarget,
                Path = new List<Vector2Int> { h.Done ? h.Goal : h.Start },
            };
            outcome.Clear();
            foreach (var fx in h.Spec.Ultimate.effects)
                if (fx != null) fx.Evaluate(ctx, outcome);
            return outcome;
        }

        /// <param name="chosenTarget">Cible désignée par le joueur (ultimes mono-cible) ; null = priorité de l'ultime.</param>
        IEnumerator UseUltimate(HeroUnit h, EnemyUnit chosenTarget = null)
        {
            runningAnimations++; // la fin de round attend la fin de l'ultime
            var ult = h.Spec.Ultimate;
            h.Charge = 0;
            view.SetUltimate(h, 0f, false);

            var color = Palette.Element(h.Color);
            view.TopBanner($"{h.Spec.Name} : {ult.displayName} !");
            view.ScreenFlash(Palette.WithAlpha(Palette.Lighten(color), 0.35f));
            var rt = view.HeroRect(h);
            rt.SetAsLastSibling();
            yield return view.Punch(rt, 1.5f, 0.3f);

            var outcome = EvaluateUltimate(h, new AttackOutcome(), chosenTarget);
            const float scale = 1f; // ultime : ATK et dégâts élémentaires bruts × multiplicateur de l'ultime
            var rolled = new HashSet<EnemyUnit>();
            view.FlashCells(outcome.Area, color);
            if (outcome.HealRatio > 0f || outcome.HealPartyRatio > 0f) HealAllies(BaseDamage(h, scale), outcome);

            var from = h.Done ? h.Goal : h.Start;
            var flying = new Counter();
            foreach (var hit in outcome.Hits)
            {
                if (hit.Target.IsDead) continue;
                if (!hit.Projectile) { Strike(h, hit, scale, rolled); continue; }
                for (int s = 0; s < hit.Strikes; s++)
                {
                    flying.Value++;
                    StartCoroutine(FireProjectile(h, from, hit.Target, scale * hit.DamageMultiplier, color, s * 0.12f, flying, rolled));
                }
            }
            yield return Waits.Seconds(0.35f);
            while (flying.Value > 0) yield return null;

            runningAnimations--;
            RefreshView();
            CheckRoundOver();
        }

        // ================================================================== mode auto

        IEnumerator AutoLoop()
        {
            while (!battleOver)
            {
                if (Auto && !busy && stroke == null && targetingHero == null && board != null)
                {
                    var ult = PickAutoUltimate();
                    if (ult != null)
                    {
                        StartCoroutine(UseUltimate(ult));
                        yield return Waits.Seconds(0.45f);
                        continue;
                    }
                    var cells = AutoPlayer.NextStroke(board, request.MaxLinkedHeroes, autoTryFullLink && committedStrokes.Count == 0, autoRng);
                    if (cells != null && cells.Count >= 2)
                    {
                        yield return DrawAutoStroke(cells);
                        yield return Waits.Seconds(0.12f);
                        continue;
                    }
                }
                yield return null;
            }
        }

        /// <summary>Ultime à lancer en auto : dégâts s'il reste des ennemis, soin seulement si l'équipe est blessée.</summary>
        HeroUnit PickAutoUltimate()
        {
            if (board.AliveEnemies() == 0) return null;
            foreach (var h in board.Heroes)
            {
                if (!h.UltimateReady) continue;
                var o = EvaluateUltimate(h, previewOutcome);
                bool heals = o.HealRatio > 0f || o.HealPartyRatio > 0f;
                if (o.Hits.Count > 0 || (heals && AnyHeroBelow(0.75f))) return h;
            }
            return null;
        }

        /// <summary>Trace un trait case par case comme le ferait un doigt, puis le valide.</summary>
        IEnumerator DrawAutoStroke(List<Vector2Int> cells)
        {
            var owner = board.EndpointOwner(cells[0]);
            if (owner == null || owner.Done) yield break;
            var s = new LinkStroke(board, owner, cells[0], request.MaxLinkedHeroes);
            stroke = s;
            activePointerId = int.MinValue;
            RefreshStrokeVisuals();
            for (int i = 1; i < cells.Count; i++)
            {
                yield return Waits.Seconds(AutoCellDelay);
                if (stroke != s) yield break; // annulé (fin de round…)
                if (!s.TryStep(cells[i])) break;
                RefreshStrokeVisuals();
            }
            if (stroke != s) yield break;
            var done = s.CompletedSegments();
            stroke = null;
            if (done.Count > 0) CommitStroke(done);
            else RefreshAll();
        }

        // ================================================================== fin de round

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
            bool waveCleared = board.AliveEnemies() == 0;
            if (!waveCleared && !allDone && anyPossible) return;

            // Plus de nouveau trait : on laisse finir TOUS les déplacements / ultimes en cours, puis on termine le round.
            busy = true;
            targetingHero = null; // un choix de cible en cours est annulé (la jauge reste pleine)
            if (stroke != null) { stroke = null; activePointerId = int.MinValue; RefreshAll(); }
            StartCoroutine(EndRoundWhenIdle(!allDone && !waveCleared));
        }

        IEnumerator EndRoundWhenIdle(bool pathsCut)
        {
            while (runningAnimations > 0) yield return null;
            yield return EndRound(pathsCut);
        }

        IEnumerator EndRound(bool pathsCut)
        {
            RefreshAll();
            if (pathsCut) yield return view.Banner("Chemins coupés !", 0.7f);

            bool perfect = board.FilledCount() == board.FloorCount;
            if (perfect)
            {
                // Coup final : uniquement si toute la carte est remplie, selon la plus longue chaîne du round.
                int chain = Mathf.Max(1, maxChainThisRound);
                var strike = LinkRules.FinalStrikeFor(chain);
                string title = allHeroesInOneStroke ? "FULL LINK !" : "PERFECT !";
                yield return view.Banner($"{title}\n<size=46>Chaîne max {chain} : {strike.Label}</size>", 1f);
                if (board.AliveEnemies() > 0) yield return FinalStrike(strike);
            }

            yield return BurnTicks(); // brûlures (Feu) : avant le retrait, un ennemi peut en mourir

            // Les ennemis à 0 PV sont restés visibles jusqu'ici : on les retire maintenant.
            if (RemoveDeadEnemies()) yield return Waits.Seconds(0.35f);

            if (board.AliveEnemies() == 0)
            {
                if (waveIndex + 1 >= request.Waves.Count)
                {
                    yield return Waits.Seconds(0.3f);
                    EndBattle(true);
                    yield break;
                }
                // Changement de vague : les héros quittent la salle par le haut, puis la scène d'entrée rejoue.
                yield return Waits.Seconds(0.2f);
                yield return Outro();
                AddRoundCharge();
                SpawnWave(waveIndex + 1, reveal: false);
                round++;
                BeginRound(placeHeroes: false);
                yield return Intro(firstWave: false); // rend la main au joueur à la fin
                yield break;
            }

            yield return EnemyPhase();
            if (AliveCount() == 0)
            {
                yield return Waits.Seconds(0.4f);
                EndBattle(false);
                yield break;
            }

            yield return Waits.Seconds(0.2f);
            AddRoundCharge();
            round++;
            BeginRound();
            busy = false;
            RefreshAll();
        }

        /// <summary>Bonus de jauge pour toute l'équipe à chaque fin de round (même ceux qui n'ont pas bougé).</summary>
        void AddRoundCharge()
        {
            foreach (var h in board.Heroes) if (!h.IsDead) AddCharge(h, LinkRules.ChargePerRound);
        }

        IEnumerator EnemyPhase()
        {
            yield return Waits.Seconds(0.15f);
            foreach (var e in board.Enemies.ToArray())
            {
                if (e.IsDead) continue;
                if (e.Controlled)
                {
                    // Étourdi (Vent) / gelé (Eau) : ne joue pas ce tour (compte à rebours figé), puis immunité 1 tour.
                    bool frozen = e.FreezeTurns > 0;
                    if (frozen) e.FreezeTurns--; else e.StunTurns--;
                    if (!e.Controlled) e.ControlImmunity = LinkRules.ControlImmunityTurns;
                    view.FloatText(view.BoardToCanvas(view.EnemyCenter(e)) + new Vector2(0, view.CellSize * 0.4f),
                        frozen ? "Gelé" : "Étourdi", frozen ? (Color)new Color32(150, 215, 255, 255) : (Color)new Color32(170, 240, 130, 255), 34);
                    view.UpdateEnemy(e);
                    yield return Waits.Seconds(0.15f);
                    continue;
                }
                if (e.ControlImmunity > 0) e.ControlImmunity--;
                e.Countdown--;
                if (e.Countdown <= 0)
                {
                    e.Countdown = e.Spec.AttackEvery;
                    var rt = view.EnemyRect(e);
                    if (rt != null)
                    {
                        rt.SetAsLastSibling();
                        yield return view.Punch(rt, 1.35f, 0.22f);
                    }
                    if (e.Spec.AttackAll)
                    {
                        // Attaque de zone : toute l'équipe, dégâts réduits.
                        int dmg = Mathf.Max(1, Mathf.RoundToInt(e.Spec.Attack * LinkRules.AoeAttackRatio));
                        foreach (var h in board.Heroes) DamageHero(h, dmg);
                        view.ScreenFlash(new Color(1f, 0.1f, 0.1f, 0.3f));
                    }
                    else
                    {
                        // Attaque ciblée : un héros debout au hasard.
                        var alive = board.AliveHeroes();
                        if (alive.Count > 0) DamageHero(alive[board.Rng.Next(alive.Count)], e.Spec.Attack);
                        view.ScreenFlash(new Color(1f, 0.1f, 0.1f, 0.15f));
                    }
                    yield return Waits.Seconds(0.3f);
                    if (AliveCount() == 0) yield break;
                }
                view.UpdateEnemy(e);
            }
        }

        void EndBattle(bool victory)
        {
            if (battleOver) return;
            battleOver = true;
            busy = true;
            stroke = null;
            RefreshAll();
            Finished?.Invoke(request, victory);
        }

        // ================================================================== affichage

        string WaveLabel() => $"Vague {Mathf.Min(waveIndex + 1, Mathf.Max(1, request.Waves.Count))} / {Mathf.Max(1, request.Waves.Count)}";

        void RefreshHud()
        {
            view.SetHeader(WaveLabel(), "Round " + round);
            int hp = 0, max = 0;
            foreach (var h in board.Heroes) { hp += h.Hp; max += h.MaxHp; }
            view.SetPartyHp(hp, max);
        }

        /// <summary>Rafraîchit l'affichage sans effacer le trait en cours de dessin.</summary>
        void RefreshView()
        {
            if (stroke != null) RefreshStrokeVisuals();
            else RefreshAll();
        }

        void RefreshAll()
        {
            view.RefreshCells(board, null);
            view.DrawPaths(committedStrokes, null);
            view.ClearEnemyPreviews();
            view.SetChain(null, 0, 1f);
            foreach (var h in board.Heroes)
            {
                view.SetHeroRing(h, null);
                view.UpdateTeamCard(h, false);
            }
            foreach (var e in board.Enemies) view.UpdateEnemy(e);
            RefreshHud();

            if (battleOver || busy) { view.SetInfo(""); return; }
            if (targetingHero != null)
            {
                view.HighlightTargets(board.Enemies);
                view.UpdateTeamCard(targetingHero, true);
                view.SetInfo($"<color=#FFD65A>{targetingHero.Spec.Name} : {targetingHero.Spec.Ultimate.displayName}</color>\n" +
                             "Touche l'ennemi à frapper  •  Touche la carte du héros pour annuler.");
                return;
            }
            if (Auto) { view.SetInfo("<color=#FFD65A>Mode AUTO</color>  •  Touche AUTO pour reprendre la main."); return; }
            int pending = 0;
            foreach (var h in board.Heroes) if (!h.Done) pending++;
            string hint = fullLinkLayout && committedStrokes.Count == 0 && board.Heroes.Count > 1
                ? "  •  <color=#FFD65A>FULL LINK possible !</color>" : "";
            view.SetInfo("Relie chaque héros à son cercle. Sans relâcher, entre sur un héros voisin pour enchaîner.\n" +
                         $"Carte : {board.FilledCount()} / {board.FloorCount} cases  •  Héros à jouer : {pending}{hint}");
        }

        void RefreshStrokeVisuals()
        {
            view.RefreshCells(board, stroke);
            view.DrawPaths(committedStrokes, stroke);
            RefreshHud();

            foreach (var h in board.Heroes)
            {
                Color? ring = null;
                if (stroke.ContainsHero(h)) ring = Color.white;
                else if (!h.Done && (stroke.CanStep(h.Start) || stroke.CanStep(h.Goal))) ring = Palette.Gold;
                view.SetHeroRing(h, ring);
                view.UpdateTeamCard(h, stroke.ContainsHero(h));
            }

            // Compteur de chaîne au bout du trait (« 3Chain x1.3 »).
            view.SetChain(stroke.Head, stroke.Segments.Count, LinkRules.LinkMultiplier(stroke.Segments.Count));

            // Aperçu des dégâts : mêmes patterns que l'attaque réelle.
            int linkCount = Mathf.Max(1, stroke.CompletedCount());
            float linkMult = LinkRules.LinkMultiplier(linkCount);
            previewDamage.Clear();
            int heal = 0, strokeCells = 0;
            foreach (var seg in stroke.Segments)
            {
                strokeCells += seg.Cells.Count;
                previewPath.Clear();
                previewPath.AddRange(seg.Cells);
                if (seg.Entry != seg.Hero.Start) previewPath.Reverse();
                Evaluate(seg.Hero, previewPath, previewCtx, previewOutcome);
                float scale = HitScale(previewPath.Count, linkMult);
                heal += Mathf.RoundToInt(BaseDamage(seg.Hero, scale) * previewOutcome.HealRatio);
                foreach (var hit in previewOutcome.Hits)
                {
                    // Aperçu sans critique (dégâts « normaux » attendus).
                    int dmg = Mathf.RoundToInt(RawDamage(seg.Hero, hit.Target, scale * hit.DamageMultiplier, out _)) * hit.Strikes;
                    previewDamage.TryGetValue(hit.Target, out int cur);
                    previewDamage[hit.Target] = cur + dmg;
                }
            }
            foreach (var e in board.Enemies)
            {
                previewDamage.TryGetValue(e, out int dmg);
                view.SetEnemyPreview(e, e.IsDead ? 0 : dmg);
            }

            int filled = board.FilledCount() + strokeCells;
            string info = $"Chaîne : {stroke.CompletedCount()} (x{linkMult:0.0#})   •   Trait : {strokeCells} cases";
            if (heal > 0) info += $"   •   Soin : +{heal} par allié";
            info += $"\nCarte : {filled} / {board.FloorCount} cases";
            if (stroke.Current.Complete && stroke.CanLinkMore)
                info += "   •   <color=#FFD65A>Continue sur un héros voisin pour enchaîner !</color>";
            view.SetInfo(info);
        }
    }
}
