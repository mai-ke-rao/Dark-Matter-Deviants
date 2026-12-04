using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DMD.Audio;
using DMD.Core;
using DMD.Data;

namespace DMD.UI
{
    /// <summary>Immediate-mode widgets drawn in the gothic iron &amp; bronze style of the UI sheets.</summary>
    public static class Ui
    {
        static object _hoverId;

        public static Texture2D Heavy => Assets.Get("ui/02_frame_heavy_9slice_24");
        public static Texture2D Light => Assets.Get("ui/02_frame_light_9slice_16");

        public static void Panel(Rectangle r, bool heavy = true, Color? fill = null)
        {
            Gfx.Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), fill ?? Pal.Void1);
            Gfx.NineSlice(heavy ? Heavy : Light, r, heavy ? 4 : 3);
        }

        /// <summary>Dark-metal plate background (tiles every 32 px).</summary>
        public static void Plate(Rectangle r, float alpha = 1f)
        {
            var t = Assets.Get("ui/02_plate_tile_32");
            for (int y = r.Y; y < r.Bottom; y += 32)
                for (int x = r.X; x < r.Right; x += 32)
                {
                    int w = Math.Min(32, r.Right - x), h = Math.Min(32, r.Bottom - y);
                    Gfx.SB.Draw(t, new Rectangle(x, y, w, h), new Rectangle(0, 0, w, h), Color.White * alpha);
                }
        }

        public static void TitlePlate(int cx, int y, string text, Color? col = null)
        {
            int w = Gfx.Measure(text) + 20;
            var r = new Rectangle(cx - w / 2, y, w, 15);
            Gfx.Rect(r, Pal.Bronze0);
            Gfx.RectOutline(r, Pal.Bronze3);
            Gfx.Rect(r.X + 1, r.Y + 1, r.Width - 2, 1, Pal.Bronze2);
            Gfx.TextC(text, cx, y + 4, col ?? Pal.Bronze4);
        }

        static void Hovered(object id)
        {
            if (!Equals(_hoverId, id)) { _hoverId = id; AudioManager.Play("hover"); }
        }

        /// <summary>Menu button: normal / selected (bronze + diamonds) / pressed / disabled.</summary>
        public static bool Button(Rectangle r, string text, bool enabled = true, bool selected = false, bool small = false)
        {
            bool hover = enabled && Input.Hover(r);
            if (hover) Hovered(r);
            bool lit = enabled && (hover || selected);
            bool pressed = hover && Input.LeftDown;
            Gfx.Rect(r, pressed ? Pal.Void0 : lit ? Pal.Void3 : Pal.Void2);
            Gfx.RectOutline(r, lit ? Pal.Bronze3 : Pal.Iron1);
            Gfx.Rect(r.X + 1, r.Y + 1, r.Width - 2, 1, lit ? Pal.Bronze2 : Pal.Iron0);
            if (lit)
            {
                Diamond(r.X + 7, r.Center.Y, Pal.Bronze4);
                Diamond(r.Right - 8, r.Center.Y, Pal.Bronze4);
            }
            var col = !enabled ? Pal.Iron1 : lit ? Pal.Bone2 : Pal.Bone1;
            int ty = r.Center.Y - (small ? 2 : 3) + (pressed ? 1 : 0);
            if (small) Gfx.TinyC(text, r.Center.X, ty, col); else Gfx.TextC(text, r.Center.X, ty, col);
            if (hover && Input.Click) { Input.Consume(); AudioManager.Play("click"); return true; }
            return false;
        }

        public static void Diamond(int cx, int cy, Color c)
        {
            Gfx.Rect(cx, cy - 2, 1, 5, c);
            Gfx.Rect(cx - 1, cy - 1, 3, 3, c);
            Gfx.Rect(cx - 2, cy, 5, 1, c);
        }

        public static bool Tab(Rectangle r, string text, bool active, bool enabled = true)
        {
            bool hover = enabled && Input.Hover(r);
            if (hover) Hovered(r);
            Gfx.Rect(r, active ? Pal.Void2 : Pal.Void1);
            Gfx.Rect(r.X, r.Y, r.Width, 1, active ? Pal.Bronze3 : hover ? Pal.Iron2 : Pal.Iron1);
            Gfx.Rect(r.X, r.Y, 1, r.Height, active ? Pal.Bronze2 : Pal.Iron1);
            Gfx.Rect(r.Right - 1, r.Y, 1, r.Height, active ? Pal.Bronze2 : Pal.Iron1);
            Gfx.TinyC(text, r.Center.X, r.Y + (r.Height - 5) / 2, !enabled ? Pal.Iron1 : active ? Pal.Bone2 : hover ? Pal.Bone1 : Pal.Bone0);
            if (hover && Input.Click) { Input.Consume(); AudioManager.Play("click"); return true; }
            return false;
        }

        public static bool Slider(Rectangle r, ref float v, object id)
        {
            bool hover = Input.Hover(new Rectangle(r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6));
            bool changed = false;
            if (hover && Input.LeftDown)
            {
                float nv = MathHelper.Clamp((Input.Mouse.X - r.X) / (float)r.Width, 0, 1);
                nv = MathF.Round(nv * 20) / 20f;
                if (MathF.Abs(nv - v) > 0.001f) { v = nv; changed = true; }
                Input.Consume();
            }
            Gfx.Rect(r, Pal.Void0);
            Gfx.RectOutline(r, Pal.Iron0);
            int fw = (int)((r.Width - 2) * v);
            Gfx.Rect(r.X + 1, r.Y + 1, fw, r.Height - 2, Pal.Bronze2);
            Gfx.Rect(r.X + 1, r.Y + 1, fw, 1, Pal.Bronze3);
            for (int i = 1; i < 10; i++) Gfx.Rect(r.X + r.Width * i / 10, r.Bottom - 2, 1, 1, Pal.Iron1);
            int kx = r.X + 1 + fw;
            Gfx.Rect(kx - 2, r.Y - 2, 5, r.Height + 4, hover ? Pal.Bronze4 : Pal.Bronze3);
            Gfx.Rect(kx - 1, r.Y - 1, 3, r.Height + 2, Pal.Bronze2);
            return changed;
        }

        public static bool Toggle(Rectangle r, ref bool v)
        {
            bool hover = Input.Hover(r);
            Gfx.Rect(r, Pal.Void0);
            Gfx.RectOutline(r, hover ? Pal.Bronze3 : Pal.Iron1);
            var knob = v ? new Rectangle(r.Right - r.Height + 1, r.Y + 1, r.Height - 2, r.Height - 2) : new Rectangle(r.X + 1, r.Y + 1, r.Height - 2, r.Height - 2);
            if (v) Gfx.Rect(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2, Pal.Dm1);
            Gfx.Rect(knob, v ? Pal.Bronze3 : Pal.Iron2);
            Gfx.Rect(knob.X, knob.Y, knob.Width, 1, v ? Pal.Bronze4 : Pal.Iron3);
            if (hover && Input.Click) { Input.Consume(); v = !v; AudioManager.Play("click"); return true; }
            return false;
        }

        public static bool Checkbox(Rectangle r, ref bool v)
        {
            bool hover = Input.Hover(r);
            Gfx.Rect(r, Pal.Void0);
            Gfx.RectOutline(r, hover ? Pal.Bronze3 : Pal.Iron2);
            if (v) Diamond(r.Center.X, r.Center.Y, Pal.Dm3);
            if (hover && Input.Click) { Input.Consume(); v = !v; AudioManager.Play("click"); return true; }
            return false;
        }

        /// <summary>Returns -1 / +1 when an arrow is clicked.</summary>
        public static int Selector(Rectangle r, string text)
        {
            Gfx.Rect(r, Pal.Void0);
            Gfx.RectOutline(r, Pal.Iron1);
            var la = new Rectangle(r.X, r.Y, 12, r.Height);
            var ra = new Rectangle(r.Right - 12, r.Y, 12, r.Height);
            Arrow(la, -1);
            Arrow(ra, 1);
            Gfx.TinyC(text, r.Center.X, r.Center.Y - 2, Pal.Bone2);
            if (Input.Hover(la) && Input.Click) { Input.Consume(); AudioManager.Play("click"); return -1; }
            if (Input.Hover(ra) && Input.Click) { Input.Consume(); AudioManager.Play("click"); return 1; }
            return 0;
        }

        static void Arrow(Rectangle r, int dir)
        {
            var c = Input.Hover(r) ? Pal.Bronze4 : Pal.Bronze3;
            int cx = r.Center.X, cy = r.Center.Y;
            for (int i = 0; i < 4; i++) Gfx.Rect(cx + (dir > 0 ? i - 2 : 1 - i), cy - (3 - i), 1, (3 - i) * 2 + 1, c);
        }

        public static void Padlock(int x, int y, Color c)
        {
            Gfx.Rect(x + 1, y, 3, 1, c);
            Gfx.Rect(x, y + 1, 1, 2, c);
            Gfx.Rect(x + 4, y + 1, 1, 2, c);
            Gfx.Rect(x - 1, y + 3, 7, 4, c);
            Gfx.Rect(x + 2, y + 4, 1, 2, Pal.Void0);
        }

        public static Texture2D ResIcon(int i) => Assets.Get($"ui/11_resource_icon_{i + 1}");
        public static readonly Color[] ResColor = { Pal.DmText, Pal.ScrapText, Pal.PlText, Pal.RelicText };

        /// <summary>Draws a cost as icon+number pairs; red where unaffordable. Returns width.</summary>
        public static int CostTag(int x, int y, Cost c, Sim.World w, bool right = false)
        {
            var parts = new List<(int icon, int n, bool ok)>();
            if (c.Dm > 0) parts.Add((0, c.Dm, w == null || w.Dm >= c.Dm));
            if (c.Scrap > 0) parts.Add((1, c.Scrap, w == null || w.Scrap >= c.Scrap));
            if (c.Plasma > 0) parts.Add((2, c.Plasma, w == null || w.Plasma >= c.Plasma));
            if (c.Relic > 0) parts.Add((3, c.Relic, w == null || w.Relic >= c.Relic));
            int total = 0;
            foreach (var p in parts) total += 11 + Gfx.MeasureTiny(p.n.ToString()) + 4;
            int cx = right ? x - total : x;
            foreach (var p in parts)
            {
                Gfx.SB.Draw(ResIcon(p.icon), new Vector2(cx, y - 2), Color.White);
                cx += 11;
                Gfx.Tiny(p.n.ToString(), cx, y, p.ok ? ResColor[p.icon] : Pal.Bad);
                cx += Gfx.MeasureTiny(p.n.ToString()) + 4;
            }
            return total;
        }

        public static void Spinner(Vector2 c, float t, float scale = 1f)
        {
            var tex = Assets.Get("chars/22_spinner_strip_8f_28px");
            int f = (int)(t * 10) % 8;
            Gfx.SB.Draw(tex, c, new Rectangle(f * 28, 0, 28, 28), Color.White, 0, new Vector2(14, 14), scale, SpriteEffects.None, 0);
        }

        public static void ProgressBar(Rectangle r, float v, float t)
        {
            Gfx.Rect(r, Pal.Void0);
            Gfx.RectOutline(r, Pal.Iron1);
            int fw = (int)((r.Width - 2) * MathHelper.Clamp(v, 0, 1));
            Gfx.Rect(r.X + 1, r.Y + 1, fw, r.Height - 2, Pal.Dm2);
            Gfx.Rect(r.X + 1, r.Y + 1, fw, 2, Pal.Dm3);
            for (int x = 0; x < fw - 3; x += 8)
            {
                int sx = r.X + 1 + (x + (int)(t * 20)) % Math.Max(1, fw - 3);
                Gfx.Rect(sx, r.Y + 3, 3, r.Height - 5, Pal.Dm3 * 0.6f);
            }
            for (int y = r.Y + 1; y < r.Bottom - 1; y++)
                for (int x = r.X + 1 + fw + (y & 1); x < r.Right - 1; x += 4) Gfx.Rect(x, y, 1, 1, Pal.Void3);
        }
    }

    /// <summary>
    /// The pillared liminal pool hall behind every menu, built at runtime from the Drowned Atrium tileset,
    /// with drifting dark-matter motes and a slow vignette breath.
    /// </summary>
    public sealed class Backdrop
    {
        const int TW = 40, TH = 23;
        readonly int[,] _floor = new int[TW, TH];
        readonly bool[,] _water = new bool[TW, TH];
        readonly List<(Vector2 p, Vector2 v, float life, float max)> _motes = new();
        readonly Random _r = new(7);
        float _t;
        public int Tileset = 5;

        public Backdrop()
        {
            for (int x = 0; x < TW; x++)
                for (int y = 0; y < TH; y++)
                {
                    bool border = x < 3 || x >= TW - 3 || y < 2 || y >= TH - 3;
                    _water[x, y] = border;
                    int h = (x * 73 + y * 151) % 17;
                    _floor[x, y] = h < 11 ? 0 : h < 15 ? 1 : 2;
                }
            for (int i = 0; i < 60; i++) Spawn(true);
        }

        void Spawn(bool anywhere)
        {
            var p = new Vector2((float)_r.NextDouble() * 640, anywhere ? (float)_r.NextDouble() * 360 : 370);
            var v = new Vector2(((float)_r.NextDouble() - 0.5f) * 6, -4 - (float)_r.NextDouble() * 10);
            float life = 6 + (float)_r.NextDouble() * 10;
            _motes.Add((p, v, life, life));
        }

        public void Update(float dt)
        {
            _t += dt;
            for (int i = _motes.Count - 1; i >= 0; i--)
            {
                var m = _motes[i];
                m.p += m.v * dt;
                m.p.X += MathF.Sin(_t * 0.7f + i) * 3 * dt;
                m.life -= dt;
                if (m.life <= 0 || m.p.Y < -10) { _motes.RemoveAt(i); Spawn(false); }
                else _motes[i] = m;
            }
        }

        public void Draw(float dim = 0.55f)
        {
            var tex = Assets.Get(Assets.TilesetKeys[Tileset]);
            int ox = -(TW * 16 - 640) / 2, oy = -(TH * 16 - 360) / 2;
            for (int x = 0; x < TW; x++)
                for (int y = 0; y < TH; y++)
                {
                    var dst = new Rectangle(ox + x * 16, oy + y * 16, 16, 16);
                    Gfx.SB.Draw(tex, dst, Assets.TileRect(_floor[x, y]), Color.White);
                    if (_water[x, y])
                    {
                        int m = 0;
                        if (y > 0 && _water[x, y - 1]) m |= 1;
                        if (x < TW - 1 && _water[x + 1, y]) m |= 2;
                        if (y < TH - 1 && _water[x, y + 1]) m |= 4;
                        if (x > 0 && _water[x - 1, y]) m |= 8;
                        if (y == 0) m |= 1; if (x == TW - 1) m |= 2; if (y == TH - 1) m |= 4; if (x == 0) m |= 8;
                        Gfx.SB.Draw(tex, dst, Assets.TileRect(Assets.TVoid(m)), Color.White);
                    }
                }
            // pillars in two colonnades
            for (int i = 0; i < 6; i++)
            {
                int px = 6 + i * 6 - (i >= 3 ? 0 : 0);
                foreach (int py in new[] { 5, 16 })
                {
                    int gx = i < 3 ? 5 + i * 5 : 20 + (i - 3) * 5 + 4;
                    var dst = new Rectangle(ox + gx * 16, oy + py * 16, 16, 16);
                    Gfx.SB.Draw(tex, dst, Assets.TileRect(Assets.TPropA), Color.White);
                }
            }
            Gfx.Rect(0, 0, 640, 360, Pal.Void0 * dim);
            // drifting dark-matter motes
            foreach (var m in _motes)
            {
                float a = MathF.Min(1, m.life / 2f) * MathF.Min(1, (m.max - m.life) / 2f);
                Gfx.Rect((int)m.p.X, (int)m.p.Y, 1, 1, Pal.Dm3 * a);
                if (((int)(m.max * 10)) % 3 == 0) Gfx.Rect((int)m.p.X, (int)m.p.Y - 1, 1, 1, Pal.Dm2 * a * 0.6f);
            }
            Vignette(0.85f + 0.1f * MathF.Sin(_t * 0.4f));
        }

        public static void Vignette(float strength)
        {
            // dithered liminal fog at the edges
            for (int i = 0; i < 6; i++)
            {
                float a = strength * (1 - i / 6f) * 0.35f;
                Gfx.Rect(0, i * 4, 640, 4, Pal.Void0 * a);
                Gfx.Rect(0, 356 - i * 4, 640, 4, Pal.Void0 * a);
                Gfx.Rect(i * 6, 0, 6, 360, Pal.Void0 * a);
                Gfx.Rect(634 - i * 6, 0, 6, 360, Pal.Void0 * a);
            }
        }
    }
}
