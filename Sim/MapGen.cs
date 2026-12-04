using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DMD.Core;

namespace DMD.Sim
{
    public enum Cell : byte { Floor, Path, Void, Gate }

    public sealed class Lane
    {
        public int Front;          // 0 left, 1 right, 2 bottom
        public int Branch;         // fork branch index within a front
        public List<Vector2> Pts;  // centreline in map pixels
        public float[] Cum;
        public float Length;
        public List<Vector2> FlyPts;
        public float[] FlyCum;
        public float FlyLength;

        public void Build()
        {
            (Cum, Length) = Measure(Pts);
            FlyPts = Chaikin(Pts, 3);
            (FlyCum, FlyLength) = Measure(FlyPts);
        }

        static (float[], float) Measure(List<Vector2> p)
        {
            var c = new float[p.Count];
            for (int i = 1; i < p.Count; i++) c[i] = c[i - 1] + Vector2.Distance(p[i - 1], p[i]);
            return (c, c[^1]);
        }

        static List<Vector2> Chaikin(List<Vector2> p, int it)
        {
            var cur = p;
            for (int k = 0; k < it; k++)
            {
                var n = new List<Vector2> { cur[0] };
                for (int i = 0; i < cur.Count - 1; i++)
                {
                    n.Add(Vector2.Lerp(cur[i], cur[i + 1], 0.25f));
                    n.Add(Vector2.Lerp(cur[i], cur[i + 1], 0.75f));
                }
                n.Add(cur[^1]);
                cur = n;
            }
            return cur;
        }

        /// <summary>Point and travel direction at a distance along the lane.</summary>
        public Vector2 At(float d, bool fly, out Vector2 dir)
        {
            var pts = fly ? FlyPts : Pts;
            var cum = fly ? FlyCum : Cum;
            if (d <= 0) { dir = Vector2.Normalize(pts[1] - pts[0]); return pts[0] + dir * d; }
            int lo = 0, hi = cum.Length - 1;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (cum[m] <= d) lo = m; else hi = m; }
            if (d >= cum[^1]) { dir = Vector2.Normalize(pts[^1] - pts[^2]); return pts[^1]; }
            float seg = cum[hi] - cum[lo];
            float t = seg > 0 ? (d - cum[lo]) / seg : 0;
            dir = seg > 0 ? (pts[hi] - pts[lo]) / seg : Vector2.UnitX;
            return Vector2.Lerp(pts[lo], pts[hi], t);
        }

        /// <summary>Distance along the lane of the point closest to p (used by pull effects and burrowing).</summary>
        public float Project(Vector2 p)
        {
            float best = float.MaxValue, bd = 0;
            for (int i = 0; i < Pts.Count - 1; i++)
            {
                var a = Pts[i]; var b = Pts[i + 1];
                var ab = b - a; float l2 = ab.LengthSquared();
                float t = l2 > 0 ? MathHelper.Clamp(Vector2.Dot(p - a, ab) / l2, 0, 1) : 0;
                var q = a + ab * t;
                float dd = Vector2.DistanceSquared(p, q);
                if (dd < best) { best = dd; bd = Cum[i] + MathF.Sqrt(l2) * t; }
            }
            return bd;
        }
    }

    public sealed class Block
    {
        public int X, Y, UnlockStage, Cluster;
        public int Unit = -1; // occupying unit id
    }

    public sealed class Map
    {
        public const int W = 32, H = 18;
        public int Seed;
        public Cell[,] Cells = new Cell[W, H];
        public byte[,] FloorVar = new byte[W, H];
        public sbyte[,] Prop = new sbyte[W, H];
        public int[,] BlockAt = new int[W, H];
        public List<Block> Blocks = new();
        public List<Lane> Lanes = new();
        public Rectangle GateTiles = new(14, 2, 4, 4);
        public Vector2 GateTarget = new(16 * 16, 6 * 16 + 4);
        public Vector2 HeroPost = new(16 * 16, 7 * 16 + 6);
        public Vector2[] SpawnPos = new Vector2[3];

        public bool In(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
        public bool IsPath(int x, int y) => In(x, y) && Cells[x, y] == Cell.Path;
        public bool IsVoid(int x, int y) => !In(x, y) ? false : Cells[x, y] == Cell.Void;
        public Block BlockOf(int x, int y) => In(x, y) && BlockAt[x, y] >= 0 ? Blocks[BlockAt[x, y]] : null;
        public IEnumerable<Lane> FrontLanes(int front) { foreach (var l in Lanes) if (l.Front == front) yield return l; }
    }

    /// <summary>
    /// Random, mirror-symmetric three-front maps on a 32 x 18 (16:9) tile grid. The left and right lanes bend four times,
    /// the bottom lane forks around a central island, every lane merges one tile below the gate, and the back is sealed.
    /// </summary>
    public static class MapGen
    {
        public static int LastAttempts;

        public static Map Generate(int seed)
        {
            for (int attempt = 0; attempt < 400; attempt++)
            {
                var rng = new Rng(seed + attempt * 7919);
                var m = TryBuild(rng);
                LastAttempts = attempt + 1;
                if (m != null) { m.Seed = seed; return m; }
            }
            // Fallback that is always valid.
            var f = TryBuild(new Rng(1), fixedLayout: true);
            f.Seed = seed;
            LastAttempts = -1;
            return f;
        }

        public static string Ascii(Map m)
        {
            var sb = new System.Text.StringBuilder();
            for (int y = 0; y < Map.H; y++)
            {
                for (int x = 0; x < Map.W; x++)
                {
                    var b = m.BlockOf(x, y);
                    char c = m.Cells[x, y] switch { Cell.Path => '=', Cell.Void => ' ', Cell.Gate => 'G', _ => '.' };
                    if (b != null) c = b.UnlockStage == 1 ? '#' : (char)('0' + b.UnlockStage);
                    sb.Append(c);
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }

        static Map TryBuild(Rng rng, bool fixedLayout = false)
        {
            var m = new Map();
            for (int x = 0; x < Map.W; x++)
                for (int y = 0; y < Map.H; y++) { m.BlockAt[x, y] = -1; m.Prop[x, y] = -1; }

            int d, y1, y2, ys, yb, xa, xc;
            if (fixedLayout) { d = 4; y1 = 16; y2 = 11; ys = 5; yb = 14; xa = 3; xc = 8; }
            else
            {
                d = rng.Range(3, 5);
                y1 = rng.Range(15, 16);
                y2 = rng.Range(11, Math.Min(12, y1 - 3));
                xc = rng.Range(7, 16 - d - 4);
                if (xc - 4 < 3) return null;
                xa = rng.Range(3, xc - 4);
                yb = rng.Chance(0.3f) ? 3 : rng.Range(11, 16);
                var ysOpts = new List<int>();
                for (int v = 4; v <= 16; v++) if (Math.Abs(v - yb) >= 4) ysOpts.Add(v);
                if (ysOpts.Count == 0) return null;
                ys = rng.Pick(ysOpts);
            }

            // centrelines in corner coordinates (tiles); a corner (cx,cy) is the centre of tiles cx-1..cx, cy-1..cy
            var left = new List<Vector2> { new(-0.75f, ys), new(xa, ys), new(xa, yb), new(xc, yb), new(xc, 7), new(16, 7), new(16, 6.25f) };
            var botL = new List<Vector2> { new(16, 18.75f), new(16, y1), new(16 - d, y1), new(16 - d, y2), new(16, y2), new(16, 7), new(16, 6.25f) };

            var paintL = new HashSet<(int, int)>();
            var paintB = new HashSet<(int, int)>();
            // the last point only steps into the gate portal; it is not painted as floor path
            Paint(left.GetRange(0, left.Count - 1), paintL);
            Paint(botL.GetRange(0, botL.Count - 1), paintB);
            // validity: the left lane may only meet the bottom lane at the junction
            foreach (var (x, y) in paintL)
            {
                if (y <= 7 && x >= 13) continue;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (paintB.Contains((x + dx, y + dy))) return null;
            }
            // left lane must not run into the gate or the sealed back
            foreach (var (x, y) in paintL)
                if (y < 2 || (y < 6 && x >= 13)) return null;

            // stamp both halves
            foreach (var (x, y) in paintL) { Set(m, x, y, Cell.Path); Set(m, Map.W - 1 - x, y, Cell.Path); }
            foreach (var (x, y) in paintB) { Set(m, x, y, Cell.Path); Set(m, Map.W - 1 - x, y, Cell.Path); }

            // sealed back (abyss) + stepped corners
            for (int x = 0; x < Map.W; x++) { m.Cells[x, 0] = Cell.Void; m.Cells[x, 1] = Cell.Void; }
            int corner = fixedLayout ? 3 : rng.Range(2, 5);
            for (int x = 0; x < corner; x++)
                for (int y = 2; y < 2 + (corner - x > 1 ? 2 : 1); y++)
                    if (m.Cells[x, y] == Cell.Floor) { m.Cells[x, y] = Cell.Void; m.Cells[Map.W - 1 - x, y] = Cell.Void; }
            for (int x = m.GateTiles.Left; x < m.GateTiles.Right; x++)
                for (int y = m.GateTiles.Top; y < m.GateTiles.Bottom; y++) m.Cells[x, y] = Cell.Gate;

            // void pits for texture (never next to a lane)
            int pits = fixedLayout ? 0 : rng.Range(1, 3);
            for (int p = 0; p < pits; p++)
            {
                int pw = rng.Range(2, 3), ph = rng.Range(2, 3);
                for (int tries = 0; tries < 40; tries++)
                {
                    int px = rng.Range(0, 13 - pw), py = rng.Range(3, Map.H - ph);
                    bool ok = true;
                    for (int x = px - 2; x < px + pw + 2 && ok; x++)
                        for (int y = py - 2; y < py + ph + 2 && ok; y++)
                            if (m.In(x, y) && (m.Cells[x, y] == Cell.Path || m.Cells[x, y] == Cell.Gate)) ok = false;
                    if (!ok) continue;
                    for (int x = px; x < px + pw; x++)
                        for (int y = py; y < py + ph; y++) { m.Cells[x, y] = Cell.Void; m.Cells[Map.W - 1 - x, y] = Cell.Void; }
                    break;
                }
            }

            // lanes in pixel space
            List<Vector2> Px(List<Vector2> c) => c.ConvertAll(v => v * 16f);
            List<Vector2> Mirror(List<Vector2> c) => c.ConvertAll(v => new Vector2(32 - v.X, v.Y));
            void AddLane(int front, int branch, List<Vector2> pts)
            {
                var l = new Lane { Front = front, Branch = branch, Pts = Px(pts) };
                l.Build();
                m.Lanes.Add(l);
            }
            AddLane(0, 0, left);
            AddLane(1, 0, Mirror(left));
            AddLane(2, 0, botL);
            AddLane(2, 1, Mirror(botL));
            m.SpawnPos[0] = new Vector2(0, ys * 16);
            m.SpawnPos[1] = new Vector2(Map.W * 16, ys * 16);
            m.SpawnPos[2] = new Vector2(16 * 16, Map.H * 16);

            PlaceBlocks(m, rng, d, y1, y2);
            if (m.Blocks.Count < 30) return null;

            // floor variety + props, mirrored
            for (int x = 0; x < Map.W / 2; x++)
                for (int y = 0; y < Map.H; y++)
                {
                    float r = rng.NextFloat();
                    byte v = (byte)(r < 0.62f ? 0 : r < 0.86f ? 1 : 2);
                    m.FloorVar[x, y] = v; m.FloorVar[Map.W - 1 - x, y] = v;
                    if (m.Cells[x, y] == Cell.Floor && m.BlockAt[x, y] < 0 && y >= 2 && rng.Chance(0.045f) && !NearPath(m, x, y))
                    {
                        sbyte pr = (sbyte)(rng.Chance(0.5f) ? Assets.TPropA : Assets.TPropB);
                        m.Prop[x, y] = pr; m.Prop[Map.W - 1 - x, y] = pr;
                    }
                }
            return m;
        }

        static bool NearPath(Map m, int x, int y)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (m.IsPath(x + dx, y + dy)) return true;
            return false;
        }

        static void Set(Map m, int x, int y, Cell c) { if (m.In(x, y)) m.Cells[x, y] = c; }

        /// <summary>Stamps a 2-wide lane along axis-aligned corner-coordinate segments.</summary>
        static void Paint(List<Vector2> pts, HashSet<(int, int)> outSet)
        {
            for (int i = 0; i < pts.Count - 1; i++)
            {
                var a = pts[i]; var b = pts[i + 1];
                int ax = (int)MathF.Round(a.X), ay = (int)MathF.Round(a.Y), bx = (int)MathF.Round(b.X), by = (int)MathF.Round(b.Y);
                int sx = Math.Sign(bx - ax), sy = Math.Sign(by - ay);
                int x = ax, y = ay;
                while (true)
                {
                    for (int dx = -1; dx <= 0; dx++)
                        for (int dy = -1; dy <= 0; dy++)
                        {
                            int tx = x + dx, ty = y + dy;
                            if (tx >= 0 && ty >= 0 && tx < Map.W && ty < Map.H) outSet.Add((tx, ty));
                        }
                    if (x == bx && y == by) break;
                    x += sx; y += sy;
                }
            }
        }

        static void PlaceBlocks(Map m, Rng rng, int d, int y1, int y2)
        {
            var taken = new bool[Map.W, Map.H];
            var clusters = new List<List<(int x, int y)>>();

            bool Free(int x, int y, bool allowAxis)
            {
                if (!m.In(x, y) || y < 2) return false;
                if (m.Cells[x, y] != Cell.Floor) return false;
                if (!allowAxis && x > 13) return false;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (m.In(x + dx, y + dy) && taken[x + dx, y + dy]) return false;
                return true;
            }
            float Coverage(int x, int y)
            {
                float c = 0;
                for (int dx = -4; dx <= 4; dx++)
                    for (int dy = -4; dy <= 4; dy++)
                        if (dx * dx + dy * dy <= 12 && m.IsPath(x + dx, y + dy)) c++;
                return c;
            }
            void Take(List<(int, int)> cells)
            {
                foreach (var (x, y) in cells) taken[x, y] = true;
                clusters.Add(cells);
            }

            // centre island cluster inside the bottom fork (self-mirrored, always open)
            int iy = y2 + 1;
            if (y1 - 2 >= iy + 1 && d >= 3)
            {
                var c = new List<(int, int)> { (15, iy), (16, iy), (15, iy + 1), (16, iy + 1) };
                if (c.TrueForAll(p => m.Cells[p.Item1, p.Item2] == Cell.Floor)) Take(c);
            }

            // shapes for the left half: (w, h)
            var shapes = new List<(int w, int h)> { (2, 2), (2, 2), (2, 1), (1, 2), (2, 1), (1, 2), (2, 2), (1, 1), (1, 1), (2, 1), (1, 1), (1, 2), (1, 1) };
            foreach (var (w, h) in shapes)
            {
                float best = -1; List<(int, int)> bestCells = null;
                for (int x = 0; x <= 13 - w + 1; x++)
                    for (int y = 2; y <= Map.H - h; y++)
                    {
                        bool ok = true;
                        var cells = new List<(int, int)>();
                        for (int dx = 0; dx < w && ok; dx++)
                            for (int dy = 0; dy < h && ok; dy++)
                            {
                                if (!Free(x + dx, y + dy, false)) ok = false;
                                cells.Add((x + dx, y + dy));
                            }
                        if (!ok) continue;
                        float cov = 0;
                        foreach (var (cx, cy) in cells) cov += Coverage(cx, cy);
                        cov /= cells.Count;
                        if (cov < 5) continue;
                        // spread clusters apart
                        float spread = 0;
                        foreach (var cl in clusters)
                        {
                            var (ox, oy) = cl[0];
                            float dd = MathF.Sqrt((ox - x) * (ox - x) + (oy - y) * (oy - y));
                            if (dd < 4) spread -= (4 - dd) * 3;
                        }
                        float score = cov + spread + rng.NextFloat() * 6;
                        if (score > best) { best = score; bestCells = cells; }
                    }
                if (bestCells != null) Take(bestCells);
            }

            // choose locks (clusters are mirrored pairs; the centre island stays open)
            int total = 0;
            foreach (var c in clusters) total += c[0].x >= 15 ? c.Count : c.Count * 2;
            var order = new List<int>();
            for (int i = 0; i < clusters.Count; i++) if (clusters[i][0].x < 15) order.Add(i);
            rng.Shuffle(order);
            var unlock = new int[clusters.Count];
            for (int i = 0; i < unlock.Length; i++) unlock[i] = 1;
            int lockedCells = 0, target = total / 3;
            int[] stages = { 2, 3, 5, 8 };
            int si = 0;
            bool keptOpenPad = false;
            foreach (int ci in order)
            {
                if (lockedCells >= target) break;
                var c = clusters[ci];
                if (c.Count == 4 && !keptOpenPad) { keptOpenPad = true; continue; }
                unlock[ci] = stages[Math.Min(si / 2, 3)];
                si++;
                lockedCells += c.Count * 2;
            }

            for (int ci = 0; ci < clusters.Count; ci++)
            {
                var c = clusters[ci];
                bool axis = c[0].x >= 15;
                foreach (var (x, y) in c) AddBlock(m, x, y, unlock[ci], ci * 2);
                if (!axis) foreach (var (x, y) in c) AddBlock(m, Map.W - 1 - x, y, unlock[ci], ci * 2 + 1);
            }
        }

        static void AddBlock(Map m, int x, int y, int stage, int cluster)
        {
            if (m.BlockAt[x, y] >= 0) return;
            m.BlockAt[x, y] = m.Blocks.Count;
            m.Blocks.Add(new Block { X = x, Y = y, UnlockStage = stage, Cluster = cluster });
        }
    }
}
