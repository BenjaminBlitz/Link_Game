using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace LinkGame
{
    /// <summary>
    /// Génère des cartes aléatoires, rectangulaires ou non (Pi, U, H, croix, T, anneau, L, rectangle troué).
    /// Chaque carte retournée est validée : connexe et entièrement remplissable avec l'équipe donnée.
    /// </summary>
    public static class MapGenerator
    {
        public enum Shape { Rectangle, Pi, U, H, Cross, T, Ring, L, Carved }

        static readonly Shape[] AllShapes = (Shape[])System.Enum.GetValues(typeof(Shape));

        /// <summary>Carte aléatoire valide pour <paramref name="heroCount"/> héros et <paramref name="enemyCount"/> ennemis.</summary>
        /// <param name="giantSize">2 si un boss géant doit pouvoir se poser (bloc de 2×2 cases).</param>
        public static string Generate(System.Random rng, int heroCount, int enemyCount, int giantSize = 1)
        {
            // La carte grandit avec l'équipe : ~5 cases par héros + la place des ennemis.
            int grow = heroCount >= 5 ? 1 : 0;
            int wantedFloor = heroCount * 5 + enemyCount;
            for (int attempt = 0; attempt < 80; attempt++)
            {
                var shape = AllShapes[rng.Next(AllShapes.Length)];
                string layout = Build(shape, rng, grow);
                if (attempt < 50 && FloorCount(layout) < wantedFloor) continue; // d'abord : cartes assez grandes
                if (LinkPuzzleGenerator.ValidateLayout(layout, heroCount, enemyCount, out _, giantSize)) return layout;
            }
            return Rect(5 + grow, 6 + grow);
        }

        static int FloorCount(string layout)
        {
            int n = 0;
            foreach (char c in layout) if (LinkBoard.IsFloorChar(c)) n++;
            return n;
        }

        /// <summary>Construit une forme donnée, avec des dimensions aléatoires (+<paramref name="grow"/> en largeur et hauteur).</summary>
        public static string Build(Shape shape, System.Random rng, int grow = 0)
        {
            var g = BuildGrid(shape, rng, grow);
            return ToLayout(g);
        }

        static bool[,] BuildGrid(Shape shape, System.Random rng, int grow)
        {
            // Les dimensions tirées ci-dessous sont augmentées de « grow » via ces deux fonctions.
            int W(int min, int max) => rng.Next(min, max) + grow;
            int H(int min, int max) => rng.Next(min, max) + grow;
            int w, h;
            bool[,] g;
            switch (shape)
            {
                case Shape.Pi: // barre en haut + deux jambes en retrait des bords
                {
                    w = W(5, 8); h = H(6, 8);
                    int bar = rng.Next(2, 4);
                    int legW = w >= 7 && rng.Next(2) == 0 ? 2 : 1;
                    g = new bool[w, h];
                    FillRect(g, 0, 0, w, bar);
                    FillRect(g, 1, bar, legW, h - bar);
                    FillRect(g, w - 1 - legW, bar, legW, h - bar);
                    break;
                }
                case Shape.U:
                {
                    w = W(5, 8); h = H(6, 8);
                    int side = rng.Next(1, 3), bottom = rng.Next(2, 3);
                    g = new bool[w, h];
                    FillRect(g, 0, 0, side, h);
                    FillRect(g, w - side, 0, side, h);
                    FillRect(g, 0, h - bottom, w, bottom);
                    break;
                }
                case Shape.H:
                {
                    w = W(5, 8); h = H(6, 8);
                    int side = 2, mid = rng.Next(2, 3);
                    g = new bool[w, h];
                    FillRect(g, 0, 0, side, h);
                    FillRect(g, w - side, 0, side, h);
                    FillRect(g, 0, (h - mid) / 2, w, mid);
                    break;
                }
                case Shape.Cross:
                {
                    w = W(5, 8); h = H(6, 9);
                    int band = rng.Next(2, 4);
                    g = new bool[w, h];
                    FillRect(g, (w - band) / 2, 0, band, h);
                    FillRect(g, 0, (h - band) / 2, w, band);
                    break;
                }
                case Shape.T:
                {
                    w = W(5, 8); h = H(6, 8);
                    int bar = rng.Next(2, 4), stem = rng.Next(2, 4);
                    g = new bool[w, h];
                    FillRect(g, 0, 0, w, bar);
                    FillRect(g, (w - stem) / 2, bar, stem, h - bar);
                    break;
                }
                case Shape.Ring:
                {
                    w = W(5, 8); h = H(6, 8);
                    int t = w >= 6 && h >= 6 && rng.Next(2) == 0 ? 2 : 1;
                    g = new bool[w, h];
                    FillRect(g, 0, 0, w, h);
                    ClearRect(g, t, t, w - 2 * t, h - 2 * t);
                    if (t == 1) FillRect(g, 1, h / 2, w - 2, 1); // barre centrale : évite un simple anneau fin
                    break;
                }
                case Shape.L:
                {
                    w = W(5, 8); h = H(6, 8);
                    int col = rng.Next(2, 4), row = rng.Next(2, 4);
                    g = new bool[w, h];
                    FillRect(g, 0, 0, col, h);
                    FillRect(g, 0, h - row, w, row);
                    break;
                }
                case Shape.Carved:
                {
                    w = W(5, 7); h = H(6, 8);
                    g = new bool[w, h];
                    FillRect(g, 0, 0, w, h);
                    int holes = rng.Next(1, 4);
                    for (int i = 0; i < holes; i++)
                    {
                        // trous symétriques gauche/droite pour un rendu plus « dessiné »
                        int x = rng.Next(0, (w + 1) / 2), y = rng.Next(0, h);
                        g[x, y] = false;
                        g[w - 1 - x, y] = false;
                    }
                    break;
                }
                default:
                {
                    w = W(4, 7); h = H(5, 8);
                    g = new bool[w, h];
                    FillRect(g, 0, 0, w, h);
                    break;
                }
            }
            return g;
        }

        public static string Rect(int w, int h)
        {
            var g = new bool[w, h];
            FillRect(g, 0, 0, w, h);
            return ToLayout(g);
        }

        /// <summary>g[x, row] avec row = 0 en haut.</summary>
        public static string ToLayout(bool[,] g)
        {
            int w = g.GetLength(0), h = g.GetLength(1);
            var sb = new StringBuilder();
            for (int row = 0; row < h; row++)
            {
                for (int x = 0; x < w; x++) sb.Append(g[x, row] ? '#' : '.');
                if (row < h - 1) sb.Append('\n');
            }
            return sb.ToString();
        }

        static void FillRect(bool[,] g, int x0, int y0, int w, int h) => SetRect(g, x0, y0, w, h, true);
        static void ClearRect(bool[,] g, int x0, int y0, int w, int h) => SetRect(g, x0, y0, w, h, false);

        static void SetRect(bool[,] g, int x0, int y0, int w, int h, bool value)
        {
            for (int x = Mathf.Max(0, x0); x < Mathf.Min(g.GetLength(0), x0 + w); x++)
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(g.GetLength(1), y0 + h); y++)
                    g[x, y] = value;
        }
    }
}
