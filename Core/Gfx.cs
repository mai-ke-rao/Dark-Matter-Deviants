using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DMD.Core
{
    /// <summary>The shared 36-colour palette from the UI sheet (sheet 1, page 17).</summary>
    public static class Pal
    {
        static Color H(uint rgb) => new Color((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        public static readonly Color Void0 = H(0x060509), Void1 = H(0x0c0a11), Void2 = H(0x141119), Void3 = H(0x1d1924), Void4 = H(0x28222f);
        public static readonly Color Iron0 = H(0x332c39), Iron1 = H(0x463d4b), Iron2 = H(0x5c5260), Iron3 = H(0x776c79);
        public static readonly Color Bronze0 = H(0x2f2416), Bronze1 = H(0x4a3a22), Bronze2 = H(0x6b5430), Bronze3 = H(0x8e7243), Bronze4 = H(0xad935c);
        public static readonly Color Blood0 = H(0x260c10), Blood1 = H(0x431418), Blood2 = H(0x68201f), Blood3 = H(0x8e3329);
        public static readonly Color Mana0 = H(0x0e1a26), Mana1 = H(0x17324a), Mana2 = H(0x255270), Mana3 = H(0x3f7a96);
        public static readonly Color Dm0 = H(0x1b1029), Dm1 = H(0x2e1a47), Dm2 = H(0x472c6b), Dm3 = H(0x6a4a92);
        public static readonly Color En0 = H(0x16200f), En1 = H(0x28381a), En2 = H(0x435a27), En3 = H(0x6a8139);
        public static readonly Color Pl0 = H(0x0f2222), Pl1 = H(0x1a3b3a), Pl2 = H(0x2c5c57);
        public static readonly Color Bone0 = H(0x6f6656), Bone1 = H(0x9a8f7a), Bone2 = H(0xc2b69c);

        // A few brighter accents for readability of tiny text (still in the same hue families).
        public static readonly Color DmText = H(0x9a78c8);
        public static readonly Color PlText = H(0x4f9a90);
        public static readonly Color ScrapText = H(0xa8a0a8);
        public static readonly Color RelicText = H(0xd2b46e);
        public static readonly Color Good = H(0x8fae4a);
        public static readonly Color Bad = H(0xc0443a);

        public static Color HeroColor(int hero) => hero switch
        {
            0 => Blood3,
            1 => Dm3,
            2 => En3,
            _ => Mana3,
        };
        public static Color HeroText(int hero) => hero switch
        {
            0 => H(0xc0443a),
            1 => H(0x9a78c8),
            2 => H(0x8fae4a),
            _ => H(0x5fa2c2),
        };
    }

    /// <summary>Immediate-mode drawing helpers on top of a SpriteBatch.</summary>
    public static class Gfx
    {
        public static SpriteBatch SB;
        public static Texture2D Pixel;
        public static Texture2D Disc;   // 64px filled circle
        public static Texture2D Ring;   // 64px 1px ring
        public static Texture2D Glow;   // 64px radial falloff

        public static void Init(GraphicsDevice gd, SpriteBatch sb)
        {
            SB = sb;
            Pixel = new Texture2D(gd, 1, 1);
            Pixel.SetData(new[] { Color.White });
            Disc = MakeCircle(gd, 64, (d, r) => d <= r ? 1f : 0f);
            Ring = MakeCircle(gd, 64, (d, r) => d <= r && d >= r - 1.5f ? 1f : 0f);
            Glow = MakeCircle(gd, 64, (d, r) => { float t = 1f - d / r; return t <= 0 ? 0 : t * t; });
        }

        private static Texture2D MakeCircle(GraphicsDevice gd, int size, Func<float, float, float> f)
        {
            var data = new Color[size * size];
            float c = (size - 1) / 2f, r = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = MathF.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = MathHelper.Clamp(f(d, r), 0, 1);
                    data[y * size + x] = new Color(a, a, a, a); // premultiplied white
                }
            var t = new Texture2D(gd, size, size);
            t.SetData(data);
            return t;
        }

        public static void Rect(int x, int y, int w, int h, Color c) => SB.Draw(Pixel, new Rectangle(x, y, w, h), c);
        public static void Rect(Rectangle r, Color c) => SB.Draw(Pixel, r, c);

        public static void RectOutline(Rectangle r, Color c, int t = 1)
        {
            Rect(r.X, r.Y, r.Width, t, c);
            Rect(r.X, r.Bottom - t, r.Width, t, c);
            Rect(r.X, r.Y + t, t, r.Height - 2 * t, c);
            Rect(r.Right - t, r.Y + t, t, r.Height - 2 * t, c);
        }

        public static void Line(Vector2 a, Vector2 b, Color c, float thick = 1f)
        {
            var d = b - a;
            float len = d.Length();
            if (len < 0.01f) return;
            SB.Draw(Pixel, a, null, c, MathF.Atan2(d.Y, d.X), new Vector2(0, 0.5f), new Vector2(len, thick), SpriteEffects.None, 0);
        }

        public static void DashedLine(Vector2 a, Vector2 b, Color c, float dash = 3, float gap = 3)
        {
            var d = b - a;
            float len = d.Length();
            if (len < 0.01f) return;
            d /= len;
            for (float t = 0; t < len; t += dash + gap)
                Line(a + d * t, a + d * MathF.Min(len, t + dash), c);
        }

        public static void Circle(Vector2 c, float r, Color col) =>
            SB.Draw(Disc, c, null, col, 0, new Vector2(32, 32), r / 32f, SpriteEffects.None, 0);

        public static void Ellipse(Vector2 c, float rx, float ry, Color col) =>
            SB.Draw(Disc, c, null, col, 0, new Vector2(32, 32), new Vector2(rx / 32f, ry / 32f), SpriteEffects.None, 0);

        public static void GlowAt(Vector2 c, float r, Color col) =>
            SB.Draw(Glow, c, null, col, 0, new Vector2(32, 32), r / 32f, SpriteEffects.None, 0);

        /// <summary>Pixel-crisp dotted ring, used for range rings and targeting circles.</summary>
        public static void DottedRing(Vector2 c, float r, Color col, float rotation = 0, int step = 4)
        {
            int n = Math.Max(12, (int)(MathF.PI * 2 * r / step));
            for (int i = 0; i < n; i++)
            {
                float a = rotation + i * MathF.PI * 2 / n;
                Rect((int)MathF.Round(c.X + MathF.Cos(a) * r), (int)MathF.Round(c.Y + MathF.Sin(a) * r), 1, 1, col);
            }
        }

        public static void SolidRing(Vector2 c, float r, Color col)
        {
            int n = Math.Max(16, (int)(MathF.PI * 2 * r));
            for (int i = 0; i < n; i++)
            {
                float a = i * MathF.PI * 2 / n;
                Rect((int)MathF.Round(c.X + MathF.Cos(a) * r), (int)MathF.Round(c.Y + MathF.Sin(a) * r), 1, 1, col);
            }
        }

        /// <summary>9-slice draw: corners keep their size, edges and centre stretch.</summary>
        public static void NineSlice(Texture2D t, Rectangle dst, int b, Color? tint = null)
        {
            var c = tint ?? Color.White;
            int w = t.Width, h = t.Height;
            int cw = dst.Width - 2 * b, ch = dst.Height - 2 * b;
            if (cw < 0 || ch < 0) { SB.Draw(t, dst, c); return; }
            SB.Draw(t, new Rectangle(dst.X, dst.Y, b, b), new Rectangle(0, 0, b, b), c);
            SB.Draw(t, new Rectangle(dst.Right - b, dst.Y, b, b), new Rectangle(w - b, 0, b, b), c);
            SB.Draw(t, new Rectangle(dst.X, dst.Bottom - b, b, b), new Rectangle(0, h - b, b, b), c);
            SB.Draw(t, new Rectangle(dst.Right - b, dst.Bottom - b, b, b), new Rectangle(w - b, h - b, b, b), c);
            SB.Draw(t, new Rectangle(dst.X + b, dst.Y, cw, b), new Rectangle(b, 0, w - 2 * b, b), c);
            SB.Draw(t, new Rectangle(dst.X + b, dst.Bottom - b, cw, b), new Rectangle(b, h - b, w - 2 * b, b), c);
            SB.Draw(t, new Rectangle(dst.X, dst.Y + b, b, ch), new Rectangle(0, b, b, h - 2 * b), c);
            SB.Draw(t, new Rectangle(dst.Right - b, dst.Y + b, b, ch), new Rectangle(w - b, b, b, h - 2 * b), c);
            SB.Draw(t, new Rectangle(dst.X + b, dst.Y + b, cw, ch), new Rectangle(b, b, w - 2 * b, h - 2 * b), c);
        }

        // ---- text ----
        public static void Text(string s, int x, int y, Color c, int scale = 1, bool shadow = true, PixelFont f = null)
        {
            f ??= PixelFont.Main;
            if (shadow) f.Draw(SB, s, x + scale, y + scale, Pal.Void0 * (c.A / 255f), scale);
            f.Draw(SB, s, x, y, c, scale);
        }
        public static void TextC(string s, int cx, int y, Color c, int scale = 1, bool shadow = true, PixelFont f = null)
        {
            f ??= PixelFont.Main;
            Text(s, cx - f.Measure(s, scale) / 2, y, c, scale, shadow, f);
        }
        public static void TextR(string s, int rx, int y, Color c, int scale = 1, bool shadow = true, PixelFont f = null)
        {
            f ??= PixelFont.Main;
            Text(s, rx - f.Measure(s, scale), y, c, scale, shadow, f);
        }
        public static void Tiny(string s, int x, int y, Color c, bool shadow = true) => Text(s, x, y, c, 1, shadow, PixelFont.Tiny);
        public static void TinyC(string s, int cx, int y, Color c, bool shadow = true) => TextC(s, cx, y, c, 1, shadow, PixelFont.Tiny);
        public static void TinyR(string s, int rx, int y, Color c, bool shadow = true) => TextR(s, rx, y, c, 1, shadow, PixelFont.Tiny);
        public static int Measure(string s, int scale = 1) => PixelFont.Main.Measure(s, scale);
        public static int MeasureTiny(string s) => PixelFont.Tiny.Measure(s);

        /// <summary>Word-wrapped text; returns height used.</summary>
        public static int Wrapped(string s, int x, int y, int width, Color c, bool tiny = false, int lineGap = 2, bool center = false)
        {
            var f = tiny ? PixelFont.Tiny : PixelFont.Main;
            var words = s.Split(' ');
            string line = "";
            int cy = y;
            void Flush()
            {
                if (line.Length == 0) return;
                if (center) TextC(line, x + width / 2, cy, c, 1, true, f); else Text(line, x, cy, c, 1, true, f);
                cy += f.Height + lineGap;
                line = "";
            }
            foreach (var w in words)
            {
                if (w == "\n") { Flush(); continue; }
                string test = line.Length == 0 ? w : line + " " + w;
                if (f.Measure(test) > width && line.Length > 0) { Flush(); line = w; }
                else line = test;
            }
            Flush();
            return cy - y;
        }

        /// <summary>Faceted bar fill (two-tone diagonal steps), the HUD bar look from sheet 1.</summary>
        public static void FacetBar(Rectangle r, float frac, Color dark, Color mid, Color light, Color empty)
        {
            Rect(r, empty);
            // dither the empty part
            for (int y = r.Y; y < r.Bottom; y++)
                for (int x = r.X + ((y - r.Y) & 1); x < r.Right; x += 3)
                    Rect(x, y, 1, 1, Pal.Void0 * 0.5f);
            int fw = (int)MathF.Round(r.Width * MathHelper.Clamp(frac, 0, 1));
            if (fw <= 0) return;
            Rect(r.X, r.Y, fw, r.Height, mid);
            Rect(r.X, r.Y, fw, Math.Max(1, r.Height / 3), light);
            Rect(r.X, r.Bottom - Math.Max(1, r.Height / 3), fw, Math.Max(1, r.Height / 3), dark);
            for (int x = r.X + 2; x < r.X + fw - 1; x += 6) Rect(x, r.Y + 1, 2, Math.Max(1, r.Height / 3), mid);
            if (fw < r.Width) Rect(r.X + fw - 1, r.Y, 1, r.Height, Pal.Bone2);
        }
    }
}
