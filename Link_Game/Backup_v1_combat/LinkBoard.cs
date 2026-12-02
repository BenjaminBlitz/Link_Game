using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Modèle logique du plateau. La carte (cases de sol) est fixe pour un niveau ;
    /// les positions des héros et de leurs cercles sont regénérées à chaque round.
    /// (0,0) = coin bas-gauche.
    /// </summary>
    public class LinkBoard
    {
        public readonly int Width;
        public readonly int Height;
        public readonly int FloorCount;
        public readonly List<HeroUnit> Heroes = new List<HeroUnit>();
        public readonly List<EnemyUnit> Enemies = new List<EnemyUnit>();
        public readonly System.Random Rng;
        /// <summary>Chemin passant par toutes les cases (cache du générateur, garantit une solution).</summary>
        public List<Vector2Int> HamiltonianSeed;

        readonly Cell[,] cells;

        public static readonly Vector2Int[] Dirs4 =
        {
            Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
        };

        /// <summary>
        /// Carte décrite par du texte : une ligne par rangée (de haut en bas),
        /// '#' ou 'X' = case de sol, '.' ou espace = trou.
        /// </summary>
        public LinkBoard(string layout, int seed)
        {
            Rng = seed == 0 ? new System.Random() : new System.Random(seed);
            var lines = new List<string>();
            foreach (var raw in (layout ?? "").Replace("\r", "").Split('\n'))
            {
                var l = raw.TrimEnd();
                if (l.Length > 0) lines.Add(l);
            }
            if (lines.Count == 0) lines.AddRange(new[] { "#####", "#####", "#####", "#####", "#####" });

            Height = lines.Count;
            foreach (var l in lines) Width = Mathf.Max(Width, l.Length);
            cells = new Cell[Width, Height];
            for (int row = 0; row < Height; row++)
            {
                int y = Height - 1 - row;
                for (int x = 0; x < Width; x++)
                {
                    char ch = x < lines[row].Length ? lines[row][x] : '.';
                    bool floor = ch == '#' || ch == 'X' || ch == 'x' || ch == 'O' || ch == 'o';
                    cells[x, y] = new Cell { Floor = floor };
                    if (floor) FloorCount++;
                }
            }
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

        public List<Vector2Int> FloorCells()
        {
            var list = new List<Vector2Int>();
            foreach (var p in AllPositions()) if (this[p].Floor) list.Add(p);
            return list;
        }

        public IEnumerable<Vector2Int> FloorNeighbors(Vector2Int p)
        {
            foreach (var d in Dirs4)
            {
                var n = p + d;
                if (IsFloor(n)) yield return n;
            }
        }

        /// <summary>Héros (encore à jouer ou non) dont p est la case de départ ou le cercle.</summary>
        public HeroUnit EndpointOwner(Vector2Int p)
        {
            foreach (var h in Heroes) if (h.IsEndpoint(p)) return h;
            return null;
        }

        public int FilledCount()
        {
            int n = 0;
            foreach (var p in AllPositions()) if (this[p].Floor && this[p].FillOwner >= 0) n++;
            return n;
        }

        public void ClearFills()
        {
            foreach (var p in AllPositions()) this[p].FillOwner = -1;
        }

        public void ClearHearts()
        {
            foreach (var p in AllPositions()) this[p].Heart = false;
        }

        /// <summary>Place les ennemis d'une vague sur des cases de sol aléatoires.</summary>
        public List<EnemyUnit> SpawnEnemies(IList<EnemyDefinition> defs, int heroCount)
        {
            var free = new List<Vector2Int>();
            foreach (var p in FloorCells()) if (this[p].Enemy == null) free.Add(p);
            Shuffle(free);
            // On laisse toujours assez de cases libres pour les départs et cercles des héros.
            int max = Mathf.Max(0, free.Count - heroCount * 2 - 2);
            var spawned = new List<EnemyUnit>();
            for (int i = 0; i < defs.Count && spawned.Count < max; i++)
            {
                if (defs[i] == null) continue;
                var e = new EnemyUnit(defs[i]) { Pos = free[spawned.Count] };
                this[e.Pos].Enemy = e;
                Enemies.Add(e);
                spawned.Add(e);
            }
            return spawned;
        }

        public void RemoveEnemy(EnemyUnit e)
        {
            if (InBounds(e.Pos) && this[e.Pos].Enemy == e) this[e.Pos].Enemy = null;
            Enemies.Remove(e);
        }

        /// <summary>Le héros peut-il encore relier son départ à son cercle avec les cases libres restantes ?</summary>
        public bool CanStillConnect(HeroUnit hero)
        {
            var seen = new HashSet<Vector2Int> { hero.Start };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(hero.Start);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var n in FloorNeighbors(p))
                {
                    if (n == hero.Goal) return true;
                    if (seen.Contains(n) || this[n].FillOwner >= 0) continue;
                    var owner = EndpointOwner(n);
                    if (owner != null) continue;
                    seen.Add(n);
                    queue.Enqueue(n);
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
            {
                // Lien : on ne peut continuer que sur l'extrémité d'un autre héros pas encore joué.
                return owner != null && !owner.Done && !ContainsHero(owner) && Segments.Count < maxHeroes;
            }
            if (owner == null) return true;               // case de sol libre (avec ou sans ennemi)
            return owner == Current.Hero && p == Current.Exit; // on ne traverse pas les cercles des autres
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
