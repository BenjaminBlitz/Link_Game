using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Génère, pour chaque round, la position des héros (départ) et de leurs cercles (arrivée) sur la carte fixe.
    /// Garanties :
    ///  - il existe toujours une solution qui remplit TOUTES les cases de la carte ;
    ///  - au moins un lien entre deux héros est toujours possible ;
    ///  - parfois (selon fullLinkChance) un FULL LINK est possible : tous les héros en un seul trait + carte pleine.
    /// Principe : on partitionne les cases en N chemins (un par héros) ; leurs extrémités deviennent départ et cercle.
    /// </summary>
    public static class LinkPuzzleGenerator
    {
        public const int PreferredMinPathLength = 3;

        /// <returns>true si la disposition a été construite pour permettre un FULL LINK.</returns>
        public static bool GenerateRound(LinkBoard board, float fullLinkChance)
        {
            int n = board.Heroes.Count;
            if (n == 0) return false;
            var rng = board.Rng;

            if (board.HamiltonianSeed == null)
            {
                board.HamiltonianSeed = FindHamiltonianPath(board);
                if (board.HamiltonianSeed == null)
                {
                    Debug.LogError("[LinkBattle] Impossible de parcourir toutes les cases de cette carte d'un seul chemin. " +
                                   "Vérifie la carte (cases isolées, couloirs en cul-de-sac…).");
                    return false;
                }
            }

            int total = board.HamiltonianSeed.Count;
            int minLen = total >= n * PreferredMinPathLength ? PreferredMinPathLength : 2;
            int maxLen = Mathf.Max(minLen * 2, Mathf.CeilToInt(total * 2f / n));
            var h = board.HamiltonianSeed;

            bool wantFullLink = rng.NextDouble() < fullLinkChance;
            if (!wantFullLink)
            {
                var paths = TryFreeLayout(board, h, n, minLen, maxLen);
                if (paths != null) { Assign(board, paths); return false; }
            }

            var chained = TryChainedLayout(board, h, n, minLen, requireNoEnemies: true)
                          ?? TryChainedLayout(board, h, n, minLen, requireNoEnemies: false);
            if (chained != null) { Assign(board, chained); return true; }

            Debug.LogError("[LinkBattle] Génération du round impossible (trop de héros pour cette carte ?).");
            return false;
        }

        // ------------------------------------------------------------------ dispositions

        /// <summary>Un seul grand chemin découpé en N morceaux consécutifs : tous les héros peuvent être enchaînés.</summary>
        static List<List<Vector2Int>> TryChainedLayout(LinkBoard b, List<Vector2Int> h, int n, int minLen, bool requireNoEnemies)
        {
            for (int iter = 0; iter < 3000; iter++)
            {
                for (int k = 0; k < 3; k++) Backbite(h, b);
                for (int t = 0; t < 8; t++)
                {
                    var paths = RandomCut(h, n, minLen, b.Rng);
                    if (paths != null && IsValid(b, paths, minLen, requireLink: false, requireNoEnemies)) return paths;
                }
            }
            return null;
        }

        /// <summary>Partition libre : on mélange les chemins entre eux, un FULL LINK n'est plus garanti.</summary>
        static List<List<Vector2Int>> TryFreeLayout(LinkBoard b, List<Vector2Int> h, int n, int minLen, int maxLen)
        {
            for (int k = 0; k < 20; k++) Backbite(h, b);
            var paths = RandomCut(h, n, minLen, b.Rng);
            if (paths == null) return null;
            for (int iter = 0; iter < 20000; iter++)
            {
                CoverMove(paths, b, minLen, maxLen);
                if (iter > 60 && iter % 4 == 0 && IsValid(b, paths, minLen, requireLink: true, requireNoEnemies: true))
                    return paths;
            }
            return null;
        }

        static bool IsValid(LinkBoard b, List<List<Vector2Int>> paths, int minLen, bool requireLink, bool requireNoEnemies)
        {
            foreach (var p in paths)
            {
                if (p.Count < minLen) return false;
                if (requireNoEnemies && (b[p[0]].Enemy != null || b[p[p.Count - 1]].Enemy != null)) return false;
            }
            if (!requireLink) return true;
            for (int i = 0; i < paths.Count; i++)
                for (int j = i + 1; j < paths.Count; j++)
                    if (EndsTouch(paths[i], paths[j])) return true;
            return false;
        }

        static bool EndsTouch(List<Vector2Int> a, List<Vector2Int> c)
        {
            var a0 = a[0]; var a1 = a[a.Count - 1];
            var c0 = c[0]; var c1 = c[c.Count - 1];
            return LinkBoard.Adjacent4(a0, c0) || LinkBoard.Adjacent4(a0, c1) ||
                   LinkBoard.Adjacent4(a1, c0) || LinkBoard.Adjacent4(a1, c1);
        }

        static void Assign(LinkBoard b, List<List<Vector2Int>> paths)
        {
            var heroes = new List<HeroUnit>(b.Heroes);
            b.Shuffle(heroes);
            for (int i = 0; i < heroes.Count && i < paths.Count; i++)
            {
                var p = paths[i];
                bool flip = b.Rng.Next(2) == 0;
                heroes[i].Start = flip ? p[p.Count - 1] : p[0];
                heroes[i].Goal = flip ? p[0] : p[p.Count - 1];
                heroes[i].Done = false;
            }
        }

        // ------------------------------------------------------------------ chemin hamiltonien

        static List<Vector2Int> FindHamiltonianPath(LinkBoard b)
        {
            var floor = b.FloorCells();
            if (floor.Count == 0) return null;
            for (int attempt = 0; attempt < 400; attempt++)
            {
                var start = floor[b.Rng.Next(floor.Count)];
                var path = new List<Vector2Int> { start };
                var visited = new HashSet<Vector2Int> { start };
                int budget = 20000;
                if (Dfs(b, path, visited, floor.Count, ref budget)) return path;
            }
            return null;
        }

        static bool Dfs(LinkBoard b, List<Vector2Int> path, HashSet<Vector2Int> visited, int total, ref int budget)
        {
            if (path.Count == total) return true;
            if (--budget <= 0) return false;

            var head = path[path.Count - 1];
            var options = new List<Vector2Int>();
            var keys = new List<int>();
            foreach (var nb in b.FloorNeighbors(head))
            {
                if (visited.Contains(nb)) continue;
                int degree = 0;
                foreach (var nn in b.FloorNeighbors(nb)) if (!visited.Contains(nn)) degree++;
                options.Add(nb);
                keys.Add(degree * 100 + b.Rng.Next(100)); // heuristique de Warnsdorff + hasard
            }
            for (int i = 1; i < options.Count; i++)
                for (int j = i; j > 0 && keys[j] < keys[j - 1]; j--)
                {
                    (keys[j], keys[j - 1]) = (keys[j - 1], keys[j]);
                    (options[j], options[j - 1]) = (options[j - 1], options[j]);
                }

            foreach (var nb in options)
            {
                visited.Add(nb);
                path.Add(nb);
                if (Dfs(b, path, visited, total, ref budget)) return true;
                path.RemoveAt(path.Count - 1);
                visited.Remove(nb);
                if (budget <= 0) return false;
            }
            return false;
        }

        /// <summary>Mouvement « backbite » : modifie aléatoirement un chemin hamiltonien en restant hamiltonien.</summary>
        static void Backbite(List<Vector2Int> p, LinkBoard b)
        {
            if (b.Rng.Next(2) == 0) p.Reverse();
            var nbs = new List<Vector2Int>(b.FloorNeighbors(p[0]));
            if (nbs.Count == 0) return;
            int k = p.IndexOf(nbs[b.Rng.Next(nbs.Count)]);
            if (k >= 2) p.Reverse(0, k);
        }

        static List<List<Vector2Int>> RandomCut(List<Vector2Int> h, int n, int minLen, System.Random rng)
        {
            int extra = h.Count - n * minLen;
            if (extra < 0) return null;
            var marks = new List<int> { 0, extra };
            for (int i = 0; i < n - 1; i++) marks.Add(rng.Next(extra + 1));
            marks.Sort();
            var paths = new List<List<Vector2Int>>();
            int index = 0;
            for (int i = 0; i < n; i++)
            {
                int len = minLen + marks[i + 1] - marks[i];
                paths.Add(h.GetRange(index, len));
                index += len;
            }
            return paths;
        }

        /// <summary>
        /// Mouvement sur une couverture par N chemins : l'extrémité d'un chemin « mord » une case voisine,
        /// éventuellement dans un autre chemin qui est alors coupé. Toutes les cases restent couvertes.
        /// </summary>
        static void CoverMove(List<List<Vector2Int>> paths, LinkBoard b, int minLen, int maxLen)
        {
            var rng = b.Rng;
            int iP = rng.Next(paths.Count);
            var p = paths[iP];
            if (rng.Next(2) == 0) p.Reverse();
            var nbs = new List<Vector2Int>(b.FloorNeighbors(p[0]));
            if (nbs.Count == 0) return;
            var target = nbs[rng.Next(nbs.Count)];

            int iQ = -1, k = -1;
            for (int i = 0; i < paths.Count; i++)
            {
                k = paths[i].IndexOf(target);
                if (k >= 0) { iQ = i; break; }
            }
            if (iQ < 0) return;

            if (iQ == iP)
            {
                if (k >= 2) p.Reverse(0, k);
                return;
            }

            var q = paths[iQ];
            List<Vector2Int> newP, newQ;
            if (rng.Next(2) == 0)
            {
                // P' = Q[0..k] + P ; Q' = Q[k+1..]
                int rest = q.Count - (k + 1);
                if (rest < minLen || p.Count + k + 1 > maxLen) return;
                newP = q.GetRange(0, k + 1);
                newP.AddRange(p);
                newQ = q.GetRange(k + 1, rest);
            }
            else
            {
                // P' = inverse(Q[k..]) + P ; Q' = Q[0..k-1]
                if (k < minLen || p.Count + q.Count - k > maxLen) return;
                newP = q.GetRange(k, q.Count - k);
                newP.Reverse();
                newP.AddRange(p);
                newQ = q.GetRange(0, k);
            }
            paths[iP] = newP;
            paths[iQ] = newQ;
        }
    }
}
