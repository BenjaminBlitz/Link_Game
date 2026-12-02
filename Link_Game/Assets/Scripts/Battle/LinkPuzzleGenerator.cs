using System;
using System.Collections.Generic;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Génère, pour chaque round, la position des héros (départ) et de leurs cercles (arrivée) sur la carte fixe.
    /// Garanties :
    ///  - il existe toujours une solution qui remplit TOUTES les cases de la carte ;
    ///  - au moins un lien entre deux héros est toujours possible (si l'équipe a 2 héros ou plus) ;
    ///  - parfois (selon fullLinkChance) un FULL LINK est possible : tous les héros en un seul trait + carte pleine.
    /// Principe : on partitionne les cases en N chemins (un par héros) ; leurs extrémités deviennent départ et cercle.
    /// Fonctionne avec les cartes non rectangulaires (Pi, U, H…) tant qu'elles peuvent être couvertes par N chemins.
    /// </summary>
    public static class LinkPuzzleGenerator
    {
        /// <summary>Couvertures déjà trouvées, par carte et taille d'équipe (le calcul est le plus coûteux).</summary>
        static readonly Dictionary<string, List<List<Vector2Int>>> coverCache = new Dictionary<string, List<List<Vector2Int>>>();

        public static int MinPathLength(int floorCount, int heroCount) => floorCount >= heroCount * 3 ? 3 : 2;

        // ================================================================== validation de carte

        /// <summary>
        /// Vérifie qu'une carte est jouable avec <paramref name="heroCount"/> héros
        /// et <paramref name="enemyCount"/> ennemis (connexe, assez grande, entièrement remplissable).
        /// </summary>
        /// <param name="giantSize">Côté du plus gros ennemi (2 = boss géant) : il faut un bloc de sol de cette taille.</param>
        public static bool ValidateLayout(string layout, int heroCount, int enemyCount, out string error, int giantSize = 1)
        {
            var b = new LinkBoard(layout, 12345);
            if (b.FloorCount == 0) { error = "La carte n'a aucune case."; return false; }
            if (!IsConnected(b)) { error = "Toutes les cases doivent être reliées entre elles."; return false; }
            if (giantSize > 1 && !HasFloorBlock(b, giantSize))
            {
                error = $"Aucun bloc de {giantSize}×{giantSize} cases pour le boss géant.";
                return false;
            }
            int needed = heroCount * MinPathLength(b.FloorCount, heroCount) + enemyCount / 2;
            if (b.FloorCount < Mathf.Max(heroCount * 2 + enemyCount + 2, needed))
            {
                error = $"Carte trop petite ({b.FloorCount} cases) pour {heroCount} héros et {enemyCount} ennemis.";
                return false;
            }
            if (GetCover(b, heroCount) == null)
            {
                error = $"Impossible de remplir toute la carte avec {heroCount} chemin(s) : trop de culs-de-sac ?";
                return false;
            }
            // Simulation d'un round : vérifie aussi qu'au moins un lien entre héros est possible.
            for (int i = 0; i < heroCount; i++) b.Heroes.Add(new HeroUnit(new BattleHeroSpec(), i));
            if (!GenerateRound(b, 0f, out _))
            {
                error = $"Avec {heroCount} héros, aucun lien entre héros n'est possible sur cette forme (trop de culs-de-sac).";
                return false;
            }
            error = null;
            return true;
        }

        public static bool HasFloorBlock(LinkBoard b, int size)
        {
            foreach (var p in b.Floor)
            {
                bool ok = true;
                for (int dx = 0; dx < size && ok; dx++)
                    for (int dy = 0; dy < size && ok; dy++)
                        ok = b.IsFloor(new Vector2Int(p.x + dx, p.y + dy));
                if (ok) return true;
            }
            return false;
        }

        public static bool IsConnected(LinkBoard b)
        {
            if (b.FloorCount == 0) return false;
            var seen = new HashSet<Vector2Int> { b.Floor[0] };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(b.Floor[0]);
            var buffer = new Vector2Int[4];
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                int n = b.FloorNeighbors(p, buffer);
                for (int i = 0; i < n; i++)
                    if (seen.Add(buffer[i])) queue.Enqueue(buffer[i]);
            }
            return seen.Count == b.FloorCount;
        }

        /// <summary>Couverture de la carte par au plus <paramref name="maxPaths"/> chemins (copie, en cache).</summary>
        public static List<List<Vector2Int>> GetCover(LinkBoard b, int maxPaths)
        {
            string key = b.LayoutKey + "|" + maxPaths;
            if (!coverCache.TryGetValue(key, out var cover))
            {
                cover = FindCover(b, maxPaths, MinPathLength(b.FloorCount, maxPaths));
                coverCache[key] = cover; // null est aussi mis en cache : carte invalide pour cette taille d'équipe
            }
            return cover == null ? null : DeepCopy(cover);
        }

        // ================================================================== génération d'un round

        /// <summary>Place les héros et leurs cercles pour un nouveau round.</summary>
        /// <param name="fullLinkLayout">true si la disposition permet à coup sûr un FULL LINK.</param>
        /// <returns>false si la carte ne permet pas de générer un round valide avec cette équipe.</returns>
        public static bool GenerateRound(LinkBoard board, float fullLinkChance, out bool fullLinkLayout)
        {
            // Les héros K.O. ne jouent plus : on génère pour les survivants.
            var alive = board.AliveHeroes();
            foreach (var h in board.Heroes) if (h.IsDead) { h.Done = true; h.Solution = null; }
            if (alive.Count == 0) { fullLinkLayout = false; return false; }
            if (GenerateFor(board, alive, fullLinkChance, out fullLinkLayout)) return true;
            if (alive.Count == board.Heroes.Count) return false;

            // Repli : la carte ne se couvre pas avec moins de chemins (trop de culs-de-sac).
            // On génère pour toute l'équipe et les chemins des héros K.O. deviennent des cases bloquées (déjà remplies) :
            // la carte reste entièrement remplissable par les survivants.
            if (!GenerateFor(board, board.Heroes, fullLinkChance, out fullLinkLayout)) return false;
            fullLinkLayout = false;
            board.SolutionChain = null;
            foreach (var h in board.Heroes)
            {
                if (!h.IsDead) continue;
                foreach (var c in h.Solution) board[c].FillOwner = h.Index;
                h.Done = true;
                h.Solution = null;
            }
            return true;
        }

        static bool GenerateFor(LinkBoard board, List<HeroUnit> heroes, float fullLinkChance, out bool fullLinkLayout)
        {
            fullLinkLayout = false;
            int n = heroes.Count;
            if (n == 0) return false;
            var rng = board.Rng;

            if (board.CoverSeed == null || board.CoverSeedPaths != n)
            {
                board.CoverSeed = GetCover(board, n);
                board.CoverSeedPaths = n;
                if (board.CoverSeed == null) return false;
            }

            var seed = board.CoverSeed;
            int total = board.FloorCount;
            int minLen = MinPathLength(total, n);
            int maxLen = Mathf.Max(minLen * 2, Mathf.CeilToInt(total * 2f / n));

            if (n == 1)
            {
                // Un seul héros : un unique chemin qui passe partout.
                for (int k = 0; k < 40; k++) Backbite(seed[0], board);
                Assign(board, heroes, new List<List<Vector2Int>> { new List<Vector2Int>(seed[0]) }, chained: true);
                fullLinkLayout = true;
                return true;
            }

            bool canChain = seed.Count == 1;
            if (!canChain || rng.NextDouble() >= fullLinkChance)
            {
                var free = TryFreeLayout(board, seed, n, minLen, maxLen, requireNoEnemies: true);
                if (free != null) { Assign(board, heroes, free); return true; }
            }

            if (canChain)
            {
                var chained = TryChainedLayout(board, seed[0], n, minLen, requireNoEnemies: true);
                if (chained != null) { Assign(board, heroes, chained, chained: true); fullLinkLayout = true; return true; }
            }

            var fallback = TryFreeLayout(board, seed, n, minLen, maxLen, requireNoEnemies: false);
            if (fallback != null) { Assign(board, heroes, fallback); return true; }
            return false;
        }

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
        static List<List<Vector2Int>> TryFreeLayout(LinkBoard b, List<List<Vector2Int>> seed, int n, int minLen, int maxLen, bool requireNoEnemies)
        {
            List<List<Vector2Int>> paths;
            if (seed.Count == 1)
            {
                for (int k = 0; k < 20; k++) Backbite(seed[0], b);
                paths = RandomCut(seed[0], n, minLen, b.Rng);
            }
            else
            {
                paths = DeepCopy(seed);
                if (!SplitTo(paths, n, minLen, b.Rng)) return null;
            }
            if (paths == null) return null;

            for (int iter = 0; iter < 20000; iter++)
            {
                CoverMove(paths, b, minLen, maxLen);
                if (iter > 60 && iter % 4 == 0 && IsValid(b, paths, minLen, requireLink: true, requireNoEnemies))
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

        /// <summary>
        /// Donne un chemin à chaque héros (extrémités = départ / cercle) et mémorise la solution.
        /// <paramref name="chained"/> : les chemins se suivent bout à bout dans cet ordre (FULL LINK possible) ;
        /// l'ordre est gardé dans <see cref="LinkBoard.SolutionChain"/>.
        /// </summary>
        static void Assign(LinkBoard b, List<HeroUnit> players, List<List<Vector2Int>> paths, bool chained = false)
        {
            var heroes = new List<HeroUnit>(players);
            b.Shuffle(heroes);
            b.SolutionChain = chained ? new List<HeroUnit>() : null;
            for (int i = 0; i < heroes.Count && i < paths.Count; i++)
            {
                var p = paths[i];
                bool flip = b.Rng.Next(2) == 0;
                heroes[i].Start = flip ? p[p.Count - 1] : p[0];
                heroes[i].Goal = flip ? p[0] : p[p.Count - 1];
                heroes[i].Done = false;
                heroes[i].Solution = new List<Vector2Int>(p);
                b.SolutionChain?.Add(heroes[i]);
            }
        }

        // ================================================================== couverture par chemins

        /// <summary>
        /// Recherche en profondeur (heuristique de Warnsdorff + hasard + redémarrages) d'une couverture de toutes les cases
        /// par au plus <paramref name="maxPaths"/> chemins. Un nouveau chemin n'est commencé que lorsque le courant est bloqué.
        /// </summary>
        static List<List<Vector2Int>> FindCover(LinkBoard b, int maxPaths, int minLen)
        {
            if (b.FloorCount == 0) return null;
            var visited = new bool[b.Width, b.Height];
            for (int attempt = 0; attempt < 300; attempt++)
            {
                Array.Clear(visited, 0, visited.Length);
                var start = PickStart(b, visited, attempt % 2 == 0);
                var paths = new List<List<Vector2Int>> { new List<Vector2Int> { start } };
                visited[start.x, start.y] = true;
                int count = 1;
                int budget = 4000;
                if (CoverDfs(b, paths, visited, ref count, maxPaths, minLen, ref budget)) return paths;
            }
            return null;
        }

        static bool CoverDfs(LinkBoard b, List<List<Vector2Int>> paths, bool[,] visited, ref int count, int maxPaths, int minLen, ref int budget)
        {
            var cur = paths[paths.Count - 1];
            if (count == b.FloorCount) return cur.Count >= minLen;
            if (--budget <= 0) return false;

            var head = cur[cur.Count - 1];
            Span<Vector2Int> opts = stackalloc Vector2Int[4];
            Span<int> keys = stackalloc int[4];
            int n = 0;
            for (int d = 0; d < 4; d++)
            {
                var q = head + LinkBoard.Dirs4[d];
                if (!b.IsFloor(q) || visited[q.x, q.y]) continue;
                opts[n] = q;
                keys[n] = FreeDegree(b, visited, q) * 100 + b.Rng.Next(100);
                n++;
            }
            for (int i = 1; i < n; i++)
                for (int j = i; j > 0 && keys[j] < keys[j - 1]; j--)
                {
                    (keys[j], keys[j - 1]) = (keys[j - 1], keys[j]);
                    (opts[j], opts[j - 1]) = (opts[j - 1], opts[j]);
                }

            if (n > 0)
            {
                for (int i = 0; i < n; i++)
                {
                    var q = opts[i];
                    visited[q.x, q.y] = true;
                    cur.Add(q);
                    count++;
                    if (CoverDfs(b, paths, visited, ref count, maxPaths, minLen, ref budget)) return true;
                    count--;
                    cur.RemoveAt(cur.Count - 1);
                    visited[q.x, q.y] = false;
                    if (budget <= 0) return false;
                }
                return false;
            }

            // Bloqué : on ferme ce chemin et on en commence un nouveau (si permis).
            if (cur.Count < minLen || paths.Count >= maxPaths) return false;
            var candidates = new List<Vector2Int>();
            var candKeys = new List<int>();
            foreach (var p in b.Floor)
            {
                if (visited[p.x, p.y]) continue;
                candidates.Add(p);
                candKeys.Add(FreeDegree(b, visited, p) * 100 + b.Rng.Next(100));
            }
            for (int tries = 0; tries < 3 && candidates.Count > 0; tries++)
            {
                int best = 0;
                for (int i = 1; i < candidates.Count; i++) if (candKeys[i] < candKeys[best]) best = i;
                var s = candidates[best];
                candidates.RemoveAt(best);
                candKeys.RemoveAt(best);

                visited[s.x, s.y] = true;
                paths.Add(new List<Vector2Int> { s });
                count++;
                if (CoverDfs(b, paths, visited, ref count, maxPaths, minLen, ref budget)) return true;
                count--;
                paths.RemoveAt(paths.Count - 1);
                visited[s.x, s.y] = false;
                if (budget <= 0) return false;
            }
            return false;
        }

        static int FreeDegree(LinkBoard b, bool[,] visited, Vector2Int p)
        {
            int degree = 0;
            for (int d = 0; d < 4; d++)
            {
                var q = p + LinkBoard.Dirs4[d];
                if (b.IsFloor(q) && !visited[q.x, q.y]) degree++;
            }
            return degree;
        }

        /// <summary>Départ : de préférence un cul-de-sac (un chemin doit forcément y commencer ou finir).</summary>
        static Vector2Int PickStart(LinkBoard b, bool[,] visited, bool preferDeadEnd)
        {
            if (preferDeadEnd)
            {
                var deadEnds = new List<Vector2Int>();
                foreach (var p in b.Floor) if (FreeDegree(b, visited, p) <= 1) deadEnds.Add(p);
                if (deadEnds.Count > 0) return deadEnds[b.Rng.Next(deadEnds.Count)];
            }
            return b.Floor[b.Rng.Next(b.Floor.Count)];
        }

        // ================================================================== mutations aléatoires

        /// <summary>Mouvement « backbite » : modifie aléatoirement un chemin en gardant les mêmes cases.</summary>
        static readonly Vector2Int[] nb = new Vector2Int[4];

        static void Backbite(List<Vector2Int> p, LinkBoard b)
        {
            if (p.Count < 3) return;
            if (b.Rng.Next(2) == 0) p.Reverse();
            int n = b.FloorNeighbors(p[0], nb);
            if (n == 0) return;
            int k = p.IndexOf(nb[b.Rng.Next(n)]);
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

        /// <summary>Coupe les plus longs chemins jusqu'à en avoir exactement n.</summary>
        static bool SplitTo(List<List<Vector2Int>> paths, int n, int minLen, System.Random rng)
        {
            while (paths.Count < n)
            {
                int longest = 0;
                for (int i = 1; i < paths.Count; i++) if (paths[i].Count > paths[longest].Count) longest = i;
                var p = paths[longest];
                if (p.Count < minLen * 2) return false;
                int cut = rng.Next(minLen, p.Count - minLen + 1);
                paths[longest] = p.GetRange(0, cut);
                paths.Add(p.GetRange(cut, p.Count - cut));
            }
            return true;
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
            int count = b.FloorNeighbors(p[0], nb);
            if (count == 0) return;
            var target = nb[rng.Next(count)];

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

        static List<List<Vector2Int>> DeepCopy(List<List<Vector2Int>> src)
        {
            var copy = new List<List<Vector2Int>>(src.Count);
            foreach (var p in src) copy.Add(new List<Vector2Int>(p));
            return copy;
        }
    }
}
