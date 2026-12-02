using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Cerveau du mode auto (logique pure, sans affichage). Il rejoue les chemins solution mémorisés par
    /// <see cref="LinkPuzzleGenerator"/> : la carte est donc TOUJOURS remplie (PERFECT) si le joueur n'a rien touché.
    /// Les liens sont faits au hasard ; un FULL LINK n'est tenté que si on le lui demande (et si le round le permet).
    /// Si le joueur a joué à la main et cassé une solution, le héros concerné prend le plus court chemin restant.
    /// </summary>
    public static class AutoPlayer
    {
        /// <summary>Probabilité d'enchaîner sur un héros voisin quand c'est possible (sinon le trait s'arrête).</summary>
        const double LinkChance = 0.6;

        /// <summary>
        /// Cases du prochain trait à tracer (la 1re est l'extrémité du 1er héros ; les liens sont inclus).
        /// null si plus aucun héros ne peut jouer.
        /// </summary>
        public static List<Vector2Int> NextStroke(LinkBoard board, int maxLinked, bool tryFullLink, System.Random rng)
        {
            maxLinked = Mathf.Max(1, maxLinked);

            // 1) FULL LINK : la chaîne solution complète, dans l'ordre.
            var chain = board.SolutionChain;
            if (tryFullLink && chain != null && chain.Count <= maxLinked && chain.TrueForAll(h => !h.Done && SolutionIntact(board, h)))
            {
                var all = new List<Vector2Int>();
                foreach (var h in chain) all.AddRange(h.Solution);
                return all;
            }

            // 2) Héros jouables : solution intacte (liable) ou, à défaut, plus court chemin (joué seul).
            var linkable = new List<HeroUnit>();
            List<Vector2Int> fallbackPath = null;
            foreach (var h in board.Heroes)
            {
                if (h.Done) continue;
                if (SolutionIntact(board, h)) linkable.Add(h);
                else if (fallbackPath == null) fallbackPath = ShortestPath(board, h);
            }
            // Les solutions intactes d'abord : jouer un chemin de secours pourrait leur voler des cases.
            if (linkable.Count == 0) return fallbackPath;

            // 3) Trait glouton : un héros au hasard, puis éventuellement un voisin dont une extrémité touche la sortie.
            var cells = new List<Vector2Int>();
            var used = new HashSet<HeroUnit>();
            var current = linkable[rng.Next(linkable.Count)];
            var entry = rng.Next(2) == 0 ? current.Start : current.Goal;
            while (true)
            {
                var path = Oriented(current.Solution, entry);
                cells.AddRange(path);
                used.Add(current);
                if (used.Count >= maxLinked || rng.NextDouble() >= LinkChance) break;

                var exit = path[path.Count - 1];
                HeroUnit next = null;
                Vector2Int nextEntry = default;
                int seen = 0;
                foreach (var h in linkable)
                {
                    if (used.Contains(h)) continue;
                    foreach (var end in new[] { h.Start, h.Goal })
                    {
                        if (!LinkBoard.Adjacent4(exit, end)) continue;
                        // tirage uniforme parmi les candidats (réservoir)
                        if (rng.Next(++seen) == 0) { next = h; nextEntry = end; }
                    }
                }
                if (next == null) break;
                current = next;
                entry = nextEntry;
            }
            return cells;
        }

        /// <summary>Toutes les cases de la solution sont encore libres ?</summary>
        static bool SolutionIntact(LinkBoard board, HeroUnit h)
        {
            if (h.Solution == null || h.Solution.Count < 2) return false;
            foreach (var p in h.Solution) if (board[p].FillOwner >= 0) return false;
            return true;
        }

        /// <summary>Le chemin dans le sens qui commence par <paramref name="entry"/>.</summary>
        static List<Vector2Int> Oriented(List<Vector2Int> path, Vector2Int entry)
        {
            var list = new List<Vector2Int>(path);
            if (list[0] != entry) list.Reverse();
            return list;
        }

        /// <summary>Plus court chemin départ → cercle par les cases libres (sans traverser les extrémités des autres).</summary>
        static List<Vector2Int> ShortestPath(LinkBoard board, HeroUnit h)
        {
            var prev = new Dictionary<Vector2Int, Vector2Int>();
            var queue = new Queue<Vector2Int>();
            var buffer = new Vector2Int[4];
            prev[h.Start] = h.Start;
            queue.Enqueue(h.Start);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                int n = board.FloorNeighbors(p, buffer);
                for (int i = 0; i < n; i++)
                {
                    var q = buffer[i];
                    if (prev.ContainsKey(q)) continue;
                    if (q == h.Goal)
                    {
                        prev[q] = p;
                        var path = new List<Vector2Int> { q };
                        while (path[path.Count - 1] != h.Start) path.Add(prev[path[path.Count - 1]]);
                        path.Reverse();
                        return path;
                    }
                    if (board[q].FillOwner >= 0 || board.EndpointOwner(q) != null) continue;
                    prev[q] = p;
                    queue.Enqueue(q);
                }
            }
            return null;
        }
    }
}
