using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Modèle logique du plateau (aucune dépendance à l'affichage). La carte (cases de sol / zones noires)
    /// est fixe pour tout le combat ; les positions des héros et de leurs cercles changent à chaque round.
    /// (0,0) = coin bas-gauche.
    /// </summary>
    public class LinkBoard
    {
        public readonly int Width;
        public readonly int Height;
        public readonly List<HeroUnit> Heroes = new List<HeroUnit>();
        public readonly List<EnemyUnit> Enemies = new List<EnemyUnit>();
        public readonly System.Random Rng;
        /// <summary>Cases de sol (calculées une fois, à réutiliser plutôt que de reparcourir la grille).</summary>
        public readonly List<Vector2Int> Floor = new List<Vector2Int>();
        /// <summary>Texte normalisé de la carte (clé de cache).</summary>
        public readonly string LayoutKey;

        /// <summary>
        /// Couverture de toutes les cases par au plus N chemins (cache du générateur) :
        /// c'est la preuve qu'on peut toujours remplir toute la carte.
        /// </summary>
        public List<List<Vector2Int>> CoverSeed;
        /// <summary>Nombre de chemins pour lequel <see cref="CoverSeed"/> a été calculée (change si un héros tombe).</summary>
        public int CoverSeedPaths;

        /// <summary>
        /// Round « FULL LINK » : ordre des héros dont les chemins solution se suivent bout à bout
        /// (chaque <see cref="HeroUnit.Solution"/> est dans le sens de la chaîne). null sinon.
        /// </summary>
        public List<HeroUnit> SolutionChain;

        readonly Cell[,] cells;

        public static readonly Vector2Int[] Dirs4 = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        public int FloorCount => Floor.Count;

        /// <summary>
        /// Carte décrite par du texte : une ligne par rangée (de haut en bas),
        /// '#' (ou X, O) = case de sol, '.' ou espace = zone noire.
        /// </summary>
        public LinkBoard(string layout, int seed = 0)
        {
            Rng = seed == 0 ? new System.Random() : new System.Random(seed);
            var lines = ParseLines(layout);
            LayoutKey = string.Join("\n", lines);
            Height = lines.Count;
            foreach (var l in lines) Width = Mathf.Max(Width, l.Length);
            cells = new Cell[Width, Height];
            for (int row = 0; row < Height; row++)
            {
                int y = Height - 1 - row;
                for (int x = 0; x < Width; x++)
                {
                    char ch = x < lines[row].Length ? lines[row][x] : '.';
                    bool floor = IsFloorChar(ch);
                    cells[x, y] = new Cell { Floor = floor };
                }
            }
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    if (cells[x, y].Floor) Floor.Add(new Vector2Int(x, y));
        }

        public static bool IsFloorChar(char ch) => ch == '#' || ch == 'X' || ch == 'x' || ch == 'O' || ch == 'o';

        public static List<string> ParseLines(string layout)
        {
            var lines = new List<string>();
            foreach (var raw in (layout ?? "").Replace("\r", "").Split('\n'))
            {
                var l = raw.TrimEnd();
                if (l.Length > 0) lines.Add(l);
            }
            if (lines.Count == 0) lines.AddRange(new[] { "#####", "#####", "#####", "#####", "#####", "#####" });
            return lines;
        }

        public Cell this[Vector2Int p] => cells[p.x, p.y];
        public bool InBounds(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < Width && p.y < Height;
        public bool IsFloor(Vector2Int p) => InBounds(p) && cells[p.x, p.y].Floor;
        public static bool Adjacent4(Vector2Int a, Vector2Int b) => LinkRules.Manhattan(a, b) == 1;

        public IEnumerable<Vector2Int> AllPositions()
        {
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    yield return new Vector2Int(x, y);
        }

        /// <summary>Remplit <paramref name="buffer"/> avec les voisins de sol (sans allocation). Retourne le nombre.</summary>
        public int FloorNeighbors(Vector2Int p, Vector2Int[] buffer)
        {
            int n = 0;
            for (int i = 0; i < 4; i++)
            {
                var q = p + Dirs4[i];
                if (IsFloor(q)) buffer[n++] = q;
            }
            return n;
        }

        /// <summary>Héros dont p est la case de départ ou le cercle.</summary>
        public HeroUnit EndpointOwner(Vector2Int p)
        {
            for (int i = 0; i < Heroes.Count; i++)
                if (!Heroes[i].IsDead && Heroes[i].IsEndpoint(p)) return Heroes[i]; // un héros K.O. n'a plus d'extrémités
            return null;
        }

        /// <summary>Héros encore debout.</summary>
        public List<HeroUnit> AliveHeroes() => Heroes.FindAll(h => !h.IsDead);

        public int FilledCount()
        {
            int n = 0;
            foreach (var p in Floor) if (this[p].FillOwner >= 0) n++;
            return n;
        }

        public void ClearFills() { foreach (var p in Floor) this[p].FillOwner = -1; }
        public void ClearHearts() { foreach (var p in Floor) this[p].Heart = false; }

        /// <summary>Place les ennemis d'une vague sur des cases de sol aléatoires (en laissant de la place aux héros).</summary>
        public List<EnemyUnit> SpawnEnemies(IList<EnemySpec> specs)
        {
            var spawned = new List<EnemyUnit>();

            // 1) Boss géants d'abord : il leur faut un bloc de Size × Size cases de sol libres.
            var singles = new List<EnemyUnit>();
            foreach (var spec in specs)
            {
                if (spec == null) continue;
                var e = new EnemyUnit(spec);
                if (e.Size <= 1) { singles.Add(e); continue; }
                var blocks = new List<Vector2Int>();
                foreach (var p in Floor)
                    if (BlockFree(p, e.Size)) blocks.Add(p);
                if (blocks.Count == 0) { e.Size = 1; singles.Add(e); continue; } // carte trop étroite : boss sur 1 case
                e.Pos = blocks[Rng.Next(blocks.Count)];
                Place(e, spawned);
            }

            // 2) Ennemis normaux sur des cases libres (en laissant de la place aux héros).
            var free = new List<Vector2Int>();
            foreach (var p in Floor) if (this[p].Enemy == null) free.Add(p);
            Shuffle(free);
            int max = Mathf.Max(0, free.Count - Heroes.Count * 2 - 2);
            for (int i = 0; i < singles.Count && i < max; i++)
            {
                singles[i].Pos = free[i];
                Place(singles[i], spawned);
            }
            return spawned;
        }

        bool BlockFree(Vector2Int origin, int size)
        {
            for (int dx = 0; dx < size; dx++)
                for (int dy = 0; dy < size; dy++)
                {
                    var q = new Vector2Int(origin.x + dx, origin.y + dy);
                    if (!IsFloor(q) || this[q].Enemy != null) return false;
                }
            return true;
        }

        void Place(EnemyUnit e, List<EnemyUnit> spawned)
        {
            foreach (var c in e.Cells()) this[c].Enemy = e;
            Enemies.Add(e);
            spawned.Add(e);
        }

        public void RemoveEnemy(EnemyUnit e)
        {
            foreach (var c in e.Cells())
                if (InBounds(c) && this[c].Enemy == e) this[c].Enemy = null;
            Enemies.Remove(e);
        }

        public int AliveEnemies()
        {
            int n = 0;
            foreach (var e in Enemies) if (!e.IsDead) n++;
            return n;
        }

        readonly Vector2Int[] nbBuffer = new Vector2Int[4];
        readonly Queue<Vector2Int> bfsQueue = new Queue<Vector2Int>();
        readonly HashSet<Vector2Int> bfsSeen = new HashSet<Vector2Int>();

        /// <summary>Le héros peut-il encore relier son départ à son cercle avec les cases libres restantes ?</summary>
        public bool CanStillConnect(HeroUnit hero)
        {
            bfsSeen.Clear();
            bfsQueue.Clear();
            bfsSeen.Add(hero.Start);
            bfsQueue.Enqueue(hero.Start);
            while (bfsQueue.Count > 0)
            {
                var p = bfsQueue.Dequeue();
                int n = FloorNeighbors(p, nbBuffer);
                for (int i = 0; i < n; i++)
                {
                    var q = nbBuffer[i];
                    if (q == hero.Goal) return true;
                    if (bfsSeen.Contains(q) || this[q].FillOwner >= 0 || EndpointOwner(q) != null) continue;
                    bfsSeen.Add(q);
                    bfsQueue.Enqueue(q);
                }
            }
            return false;
        }

        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }

    // ======================================================================== trait du joueur

    /// <summary>Portion d'un trait jouée par un héros : de l'extrémité où l'on est entré jusqu'à l'autre.</summary>
    public class StrokeSegment
    {
        public HeroUnit Hero;
        public Vector2Int Entry;
        public readonly List<Vector2Int> Cells = new List<Vector2Int>();
        public Vector2Int Exit => Hero.OtherEnd(Entry);
        public bool Complete => Cells.Count >= 2 && Cells[Cells.Count - 1] == Exit;

        /// <summary>Le chemin dans le sens de la marche du héros : de sa case de départ vers son cercle.</summary>
        public List<Vector2Int> WalkPath()
        {
            var list = new List<Vector2Int>(Cells);
            if (Entry != Hero.Start) list.Reverse();
            return list;
        }
    }

    /// <summary>
    /// Un trait continu : on part d'une extrémité d'un héros, on rejoint son autre extrémité,
    /// puis, sans relâcher, on peut entrer sur une extrémité adjacente d'un autre héros et continuer (lien).
    /// </summary>
    public class LinkStroke
    {
        public readonly List<StrokeSegment> Segments = new List<StrokeSegment>();
        public readonly List<Vector2Int> Path = new List<Vector2Int>();
        readonly LinkBoard board;
        readonly int maxHeroes;

        public LinkStroke(LinkBoard board, HeroUnit hero, Vector2Int entry, int maxHeroes)
        {
            this.board = board;
            this.maxHeroes = Mathf.Max(1, maxHeroes);
            AddSegment(hero, entry);
        }

        public Vector2Int Head => Path[Path.Count - 1];
        public StrokeSegment Current => Segments[Segments.Count - 1];
        public bool CanLinkMore => Segments.Count < maxHeroes;

        public int CompletedCount()
        {
            int n = 0;
            foreach (var s in Segments) if (s.Complete) n++;
            return n;
        }

        public List<StrokeSegment> CompletedSegments()
        {
            var list = new List<StrokeSegment>();
            foreach (var s in Segments) if (s.Complete) list.Add(s);
            return list;
        }

        public bool ContainsHero(HeroUnit h)
        {
            foreach (var s in Segments) if (s.Hero == h) return true;
            return false;
        }

        public HeroUnit OwnerOf(Vector2Int p)
        {
            foreach (var s in Segments) if (s.Cells.Contains(p)) return s.Hero;
            return null;
        }

        public bool CanStep(Vector2Int p)
        {
            if (!board.IsFloor(p) || !LinkBoard.Adjacent4(Head, p) || Path.Contains(p)) return false;
            if (board[p].FillOwner >= 0) return false;
            var owner = board.EndpointOwner(p);

            if (Current.Complete)
                // Lien : on ne peut continuer que sur l'extrémité d'un autre héros pas encore joué.
                return owner != null && !owner.Done && !ContainsHero(owner) && CanLinkMore;
            if (owner == null) return true;                     // case libre (avec ou sans ennemi)
            return owner == Current.Hero && p == Current.Exit;  // on ne traverse pas les cercles des autres
        }

        public bool TryStep(Vector2Int p)
        {
            if (!CanStep(p)) return false;
            if (Current.Complete) AddSegment(board.EndpointOwner(p), p);
            else
            {
                Current.Cells.Add(p);
                Path.Add(p);
            }
            return true;
        }

        /// <summary>
        /// Retour en arrière en glissant (approximativement) sur son trait, sans devoir viser chaque case :
        ///  - doigt sur une case plus ancienne du trait « en le remontant » → le trait est coupé d'un coup jusqu'à elle
        ///    (gère les gestes rapides et les virages) ;
        ///  - doigt simplement proche de la case précédente (à <paramref name="snapRadius"/> de son centre, en cases)
        ///    → on recule d'une case, même si le doigt déborde un peu sur une case voisine.
        /// Toucher une ancienne case en bouclant (ex. revenir sur le départ par un autre chemin) ne remonte pas
        /// le trait : rien n'est effacé, le trait reste bloqué.
        /// </summary>
        /// <param name="finger">Position du doigt en coordonnées de grille (la case (x, y) couvre [x, x+1[ × [y, y+1[).</param>
        public bool Retrace(Vector2 finger, float snapRadius)
        {
            if (Path.Count < 2) return false;
            var cell = new Vector2Int(Mathf.FloorToInt(finger.x), Mathf.FloorToInt(finger.y));
            int index = Path.IndexOf(cell);
            if (index >= 0 && index < Path.Count - 1 && IsAlongTrail(index)) return RewindTo(cell);

            var prev = Path[Path.Count - 2];
            if ((finger - new Vector2(prev.x + 0.5f, prev.y + 0.5f)).magnitude > snapRadius) return false;
            StepBack();
            return true;
        }

        /// <summary>
        /// Vrai si revenir à Path[index] revient à remonter le trait : le doigt a parcouru au moins autant de
        /// cases que le trait entre la tête et cette case. Une boucle (case voisine mais loin dans le trait) échoue.
        /// </summary>
        bool IsAlongTrail(int index) => Path.Count - 1 - index <= LinkRules.Manhattan(Head, Path[index]);

        /// <summary>Retour en arrière vers une case précise (doigt au centre de la case, sans aimantation).</summary>
        public bool StepBackToward(Vector2Int target) => Retrace(new Vector2(target.x + 0.5f, target.y + 0.5f), 0f);

        public bool RewindTo(Vector2Int p)
        {
            int index = Path.IndexOf(p);
            if (index < 0 || index == Path.Count - 1) return false;
            while (Path.Count - 1 > index) StepBack();
            return true;
        }

        void StepBack()
        {
            if (Path.Count <= 1) return;
            if (Current.Cells.Count > 1) Current.Cells.RemoveAt(Current.Cells.Count - 1);
            else Segments.RemoveAt(Segments.Count - 1);
            Path.RemoveAt(Path.Count - 1);
        }

        void AddSegment(HeroUnit hero, Vector2Int entry)
        {
            var seg = new StrokeSegment { Hero = hero, Entry = entry };
            seg.Cells.Add(entry);
            Segments.Add(seg);
            Path.Add(entry);
        }
    }
}
