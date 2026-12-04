using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DMD.Core
{
    /// <summary>
    /// Loads every PNG under Content/ by name ("enemies/minion_1_husk_crawler") and builds derived textures
    /// (corruption tiers, locked silhouettes). Loading is incremental so the boot screen can show real progress.
    /// </summary>
    public static class Assets
    {
        static readonly Dictionary<string, Texture2D> Tex = new();
        static GraphicsDevice _gd;
        static List<string> _pending;
        static int _total;
        public static string Root;
        public static bool Done { get; private set; }
        public static float Progress => _total == 0 ? 0 : 1f - (_pending?.Count ?? 0) / (float)_total;

        public static readonly string[] EnemyIds =
        {
            "minion_1_husk_crawler", "minion_3_scrap_ghoul", "minion_2_void_wisp",
            "large_1_carapace_brute", "large_2_bone_strider", "large_3_rift_hulk",
            "boss_1_hollow_leviathan", "boss_2_bone_colossus", "boss_3_deviant_prime",
        };

        public static void Begin(GraphicsDevice gd)
        {
            _gd = gd;
            Root = Path.Combine(AppContext.BaseDirectory, "Content");
            _pending = new List<string>(Directory.GetFiles(Root, "*.png", SearchOption.AllDirectories));
            _pending.Sort(StringComparer.Ordinal);
            _total = _pending.Count + EnemyIds.Length + 1;
        }

        /// <summary>Loads up to <paramref name="budget"/> files; returns true when everything is ready.</summary>
        public static bool Step(int budget)
        {
            if (Done) return true;
            while (budget-- > 0 && _pending.Count > 0)
            {
                var f = _pending[^1];
                _pending.RemoveAt(_pending.Count - 1);
                var key = Path.GetRelativePath(Root, f).Replace('\\', '/');
                key = key.Substring(0, key.Length - 4);
                using var s = File.OpenRead(f);
                var t = Texture2D.FromStream(_gd, s);
                Premultiply(t);
                Tex[key] = t;
            }
            if (_pending.Count == 0 && !Done)
            {
                BuildDerived();
                Done = true;
            }
            return Done;
        }

        public static Texture2D Get(string key)
        {
            if (Tex.TryGetValue(key, out var t)) return t;
            // Missing art never crashes the game: show a magenta square instead.
            var m = new Texture2D(_gd, 8, 8);
            var d = new Color[64];
            for (int i = 0; i < 64; i++) d[i] = ((i / 8 + i) & 1) == 0 ? Color.Magenta : Color.Black;
            m.SetData(d);
            Tex[key] = m;
            return m;
        }

        public static bool Has(string key) => Tex.ContainsKey(key);

        static void Premultiply(Texture2D t)
        {
            var d = new Color[t.Width * t.Height];
            t.GetData(d);
            for (int i = 0; i < d.Length; i++)
            {
                var c = d[i];
                if (c.A == 255) continue;
                d[i] = new Color(c.R * c.A / 255, c.G * c.A / 255, c.B * c.A / 255, c.A);
            }
            t.SetData(d);
        }

        static void BuildDerived()
        {
            // Corruption tiers 1-3 for every enemy (depth 2, 3, 4+). Same enemy, visibly worse.
            foreach (var id in EnemyIds)
            {
                var src = Get("enemies/" + id);
                for (int lvl = 1; lvl <= 3; lvl++)
                    Tex[$"enemies/{id}@c{lvl}"] = Corrupt(src, lvl, id.GetHashCode());
            }
            // Locked silhouettes for the unit slot bar.
            foreach (var h in new[] { "warden", "witch", "tinker", "revenant" })
                for (int t = 1; t <= 5; t++)
                    Tex[$"units/{h}_t{t}@locked"] = Silhouette(Get($"units/{h}_t{t}"), Pal.Void3);
        }

        static Texture2D Silhouette(Texture2D src, Color col)
        {
            var d = new Color[src.Width * src.Height];
            src.GetData(d);
            for (int i = 0; i < d.Length; i++)
                if (d[i].A > 0) d[i] = new Color(col.R * d[i].A / 255, col.G * d[i].A / 255, col.B * d[i].A / 255, d[i].A);
            var t = new Texture2D(_gd, src.Width, src.Height);
            t.SetData(d);
            return t;
        }

        static Texture2D Corrupt(Texture2D src, int level, int seed)
        {
            int w = src.Width, h = src.Height;
            var d = new Color[w * h];
            src.GetData(d);
            var rng = new Rng(seed ^ (level * 7919));
            bool Opaque(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && d[y * w + x].A > 200;
            int Luma(Color c) => (c.R * 3 + c.G * 6 + c.B) / 10;

            // 1: violet cracks through the dark body
            int cracks = 2 + level * 2 + (w > 40 ? 4 : 0);
            for (int k = 0; k < cracks; k++)
            {
                int x = rng.Range(2, w - 3), y = rng.Range(2, h - 3);
                for (int tries = 0; tries < 30 && !(Opaque(x, y) && Luma(d[y * w + x]) < 50); tries++)
                { x = rng.Range(2, w - 3); y = rng.Range(2, h - 3); }
                int len = rng.Range(3, 6 + level);
                for (int s = 0; s < len; s++)
                {
                    if (Opaque(x, y) && Luma(d[y * w + x]) < 70)
                        d[y * w + x] = s % 3 == 0 ? Pal.Dm3 : Pal.Dm2;
                    x += rng.Range(-1, 1);
                    y += rng.Next() % 2 == 0 ? 1 : 0;
                }
            }
            if (level >= 2)
            {
                // 2: amber eyes turn violet
                for (int i = 0; i < d.Length; i++)
                {
                    var c = d[i];
                    if (c.A > 200 && c.R > 120 && c.R > c.B + 40 && c.G > 90 && c.G < c.R - 15)
                        d[i] = new Color(0x9a, 0x78, 0xc8);
                }
            }
            if (level >= 3)
            {
                // 3: bleached bone + a dark-matter haze rim
                var copy = (Color[])d.Clone();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var c = copy[y * w + x];
                        if (c.A > 200 && Luma(c) > 110 && Math.Abs(c.R - c.G) < 25)
                            d[y * w + x] = Color.Lerp(c, new Color(0xdd, 0xd4, 0xbe), 0.5f);
                        if (c.A == 0 && (Opaque(x - 1, y) || Opaque(x + 1, y) || Opaque(x, y - 1)) && rng.Chance(0.35f))
                            d[y * w + x] = new Color(0x2e * 160 / 255, 0x1a * 160 / 255, 0x47 * 160 / 255, 160);
                    }
                for (int k = 0; k < 6; k++)
                {
                    int x = rng.Range(0, w - 1), y = rng.Range(0, h / 2);
                    if (d[y * w + x].A == 0) d[y * w + x] = Pal.Dm3;
                }
            }
            var t = new Texture2D(_gd, w, h);
            t.SetData(d);
            return t;
        }

        // ---- tileset helpers (atlas is 8 x 5 tiles of 16 px) ----
        public static readonly string[] TilesetKeys =
        {
            "chars/10_deck_tileset_atlas", "chars/11_ossuary_tileset_atlas", "chars/12_rift_tileset_atlas",
            "chars/13_foundry_tileset_atlas", "chars/14_ashen_tileset_atlas", "chars/15_atrium_tileset_atlas",
        };
        public static readonly string[] DepthNames =
        {
            "DERELICT DECK", "OSSUARY VAULT", "CRYSTAL RIFT", "RUST FOUNDRY", "ASHEN BARROW", "DROWNED ATRIUM",
        };

        public static Rectangle TileRect(int index) => new((index % 8) * 16, (index / 8) * 16, 16, 16);
        public const int TFloorA = 0, TFloorB = 1, TFloorC = 2, TPad = 3, TPropA = 4, TPropB = 5, TSpawn = 6, TCore = 7;
        public static int TPath(int mask) => 8 + mask;
        public static int TVoid(int mask) => 24 + mask;
    }
}
