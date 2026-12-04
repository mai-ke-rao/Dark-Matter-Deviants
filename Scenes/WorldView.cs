using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DMD.Audio;
using DMD.Core;
using DMD.Data;
using DMD.Sim;
using DMD.UI;

namespace DMD.Scenes
{
    /// <summary>Draws the map and everything on it, and turns sim events into VFX, sounds and popups.</summary>
    public sealed class WorldView
    {
        public const int OX = 0, OY = 18;
        static readonly string[] HeroSprite = { "chars/01_warden_sprite_24x32", "chars/02_witch_sprite_24x32", "chars/03_tinker_sprite_24x32", "chars/04_revenant_sprite_24x32" };

        sealed class Vfx
        {
            public Fx Kind;
            public Vector2 A, B;
            public float T, Dur, Val;
            public string Key;
            public Color Col;
            public int I;
        }
        struct Particle { public Vector2 P, V; public float Life, Max, Grav; public Color C; public int S; }
        struct Floater { public Vector2 P; public string Text; public Color C; public float T, Dur; public bool Tiny; }

        readonly List<Vfx> _fx = new();
        readonly List<Particle> _parts = new();
        readonly List<Floater> _float = new();
        readonly Random _r = new();
        readonly GameRoot _g;
        public readonly List<(string text, Color c, float t, float dur)> Banners = new();
        public float Time;
        int _prevTileset = -1;
        float _tileFade;
        float _gateFlash;
        public float LeakFlash;
        public (string name, float t)? DepthCard;
        int _coinBudget;

        public WorldView(GameRoot g) { _g = g; }

        public static Vector2 ToScreen(Vector2 map) => new(map.X + OX, map.Y + OY);
        public static Vector2 ToMap(Point screen) => new(screen.X - OX, screen.Y - OY);

        // ------------------------------------------------------------------ events
        public void Consume(World w)
        {
            _coinBudget = 6;
            foreach (var e in w.Events) Handle(w, e);
            w.Events.Clear();
        }

        void Handle(World w, FxEvent e)
        {
            switch (e.Kind)
            {
                case Fx.Sound:
                    AudioManager.PlayVar(e.Text, e.Value, MathHelper.Clamp((e.A.X - 256) / 300f, -0.7f, 0.7f));
                    break;
                case Fx.Shake: _g.AddShake(e.Value); break;
                case Fx.Banner: Banners.Add((e.Text, e.Color, 0, e.Value)); if (Banners.Count > 3) Banners.RemoveAt(0); break;
                case Fx.Damage:
                    if (!_g.Settings.DamageNumbers) break;
                    if (e.Value < 1 && e.I == 0) break;
                    _float.Add(new Floater { P = e.A + new Vector2(_r.Next(-4, 5), 0), Text = ((int)MathF.Ceiling(e.Value)).ToString() + (e.I == 1 ? "!" : ""), C = e.Color, Dur = 0.6f, Tiny = true });
                    break;
                case Fx.Coin:
                    if (_coinBudget-- <= 0) break;
                    _float.Add(new Floater { P = e.A, Text = e.Text, C = e.Color, Dur = 0.9f, Tiny = true });
                    break;
                case Fx.Text:
                case Fx.UnitDown:
                case Fx.LevelUp:
                    _float.Add(new Floater { P = e.A, Text = e.Text, C = e.Color, Dur = 1.6f, Tiny = e.Kind == Fx.UnitDown });
                    if (e.Kind == Fx.LevelUp) Add(Fx.Pulse, w.Map.HeroPost, 20, 0.5f, null, Pal.DmText);
                    break;
                case Fx.Death:
                {
                    int n = e.Value == 0 ? 6 : e.Value == 1 ? 14 : 40;
                    for (int i = 0; i < n; i++)
                    {
                        float a = (float)(_r.NextDouble() * Math.PI * 2), s = 10 + (float)_r.NextDouble() * (e.Value == 2 ? 70 : 35);
                        var col = i % 3 == 0 ? Pal.Dm3 : i % 3 == 1 ? Pal.Bone1 : Pal.Void4;
                        _parts.Add(new Particle { P = e.A + new Vector2(0, -6), V = new Vector2(MathF.Cos(a), MathF.Sin(a) - 0.6f) * s, Life = 0.6f + (float)_r.NextDouble() * 0.5f, Max = 1.1f, Grav = 60, C = col, S = e.Value == 2 && i % 4 == 0 ? 2 : 1 });
                    }
                    Add(Fx.Death, e.A, e.Value, 0.25f, e.Text, Color.White, i: e.I);
                    break;
                }
                case Fx.Spell:
                {
                    var def = e.I == 0 ? w.HeroDef.Q : w.HeroDef.E;
                    float dur = MathF.Max(0.5f, def.Duration);
                    Add(Fx.Spell, e.A, e.Value, dur + 0.35f, e.Text, Color.White);
                    break;
                }
                case Fx.Impact: Add(Fx.Impact, e.A, e.Value, 0.2f, e.Text, Color.White); break;
                case Fx.Slash: Add(Fx.Slash, e.A, e.Value, e.I == 99 ? 0.35f : 0.16f, e.Text, e.Color, e.B, e.I); break;
                case Fx.Tracer: Add(Fx.Tracer, e.A, e.Value, 0.1f, e.Text, Pal.HeroText(3), e.B, e.I); Add(Fx.Impact, e.B, 0, 0.2f, e.Text + "_impact", Color.White); break;
                case Fx.Chain: Add(Fx.Chain, e.A, 0, 0.14f, null, e.Color, e.B); break;
                case Fx.Pulse: Add(Fx.Pulse, e.A, e.Value, 0.35f, null, e.Color); break;
                case Fx.Telegraph: Add(Fx.Telegraph, e.A, e.Value, e.Value, null, e.Color, e.B, e.I); break;
                case Fx.Acid: Add(Fx.Acid, e.A, e.Value, e.I / 10f, null, e.Color); break;
                case Fx.Mark: Add(Fx.Mark, e.A, e.Value, 0.6f, null, Pal.Mana3); break;
                case Fx.Leak: LeakFlash = 0.5f; Add(Fx.Pulse, e.A, 30, 0.4f, null, Pal.Bad); break;
                case Fx.GateHit: Add(Fx.Chain, e.B, 0, 0.4f, null, Pal.Dm3, e.A); LeakFlash = 0.3f; break;
                case Fx.Spawn:
                    for (int i = 0; i < (e.Value > 1 ? 30 : 4); i++)
                        _parts.Add(new Particle { P = e.A + new Vector2(_r.Next(-6, 7), _r.Next(-6, 7)), V = new Vector2(_r.Next(-15, 16), _r.Next(-25, 0)), Life = 0.6f, Max = 0.6f, C = Pal.Dm3, S = 1 });
                    break;
                case Fx.Burrow:
                    for (int i = 0; i < 40; i++)
                        _parts.Add(new Particle { P = e.A + new Vector2(_r.Next(-14, 15), 0), V = new Vector2(_r.Next(-40, 41), -_r.Next(20, 90)), Life = 0.9f, Max = 0.9f, Grav = 160, C = i % 2 == 0 ? Pal.Bone0 : Pal.Void4, S = 2 });
                    break;
                case Fx.Evolve:
                    _gateFlash = 1.2f;
                    for (int i = 0; i < 3; i++) Add(Fx.Pulse, e.A, 30 + i * 18, 0.6f + i * 0.2f, null, Pal.Bronze4);
                    _g.AddShake(4);
                    break;
                case Fx.Depth:
                    DepthCard = ($"DEPTH {(int)e.Value} - {e.Text}", 0f);
                    _prevTileset = (w.TilesetIndex + 5) % 6;
                    _tileFade = 1f;
                    break;
            }
        }

        void Add(Fx k, Vector2 a, float val, float dur, string key, Color col, Vector2? b = null, int i = 0)
            => _fx.Add(new Vfx { Kind = k, A = a, B = b ?? a, Val = val, Dur = dur, Key = key, Col = col, I = i });

        public void Update(float dt)
        {
            Time += dt;
            for (int i = _fx.Count - 1; i >= 0; i--) { _fx[i].T += dt; if (_fx[i].T >= _fx[i].Dur) _fx.RemoveAt(i); }
            for (int i = _parts.Count - 1; i >= 0; i--)
            {
                var p = _parts[i];
                p.Life -= dt; p.V.Y += p.Grav * dt; p.P += p.V * dt; p.V *= 1 - dt * 1.5f;
                if (p.Life <= 0) _parts.RemoveAt(i); else _parts[i] = p;
            }
            for (int i = _float.Count - 1; i >= 0; i--)
            {
                var f = _float[i]; f.T += dt; f.P.Y -= dt * 18;
                if (f.T >= f.Dur) _float.RemoveAt(i); else _float[i] = f;
            }
            for (int i = Banners.Count - 1; i >= 0; i--)
            {
                var b = Banners[i]; b.t += dt;
                if (b.t >= b.dur) Banners.RemoveAt(i); else Banners[i] = b;
            }
            if (_tileFade > 0) _tileFade = MathF.Max(0, _tileFade - dt * 0.5f);
            if (_gateFlash > 0) _gateFlash -= dt;
            if (LeakFlash > 0) LeakFlash -= dt;
            if (DepthCard.HasValue) { var d = DepthCard.Value; d.t += dt; DepthCard = d.t > 4f ? null : d; }
            if (_parts.Count > 1500) _parts.RemoveRange(0, _parts.Count - 1500);
        }

        // ------------------------------------------------------------------ map
        public void DrawMap(World w)
        {
            DrawTiles(w, w.TilesetIndex, 1f);
            if (_tileFade > 0 && _prevTileset >= 0) DrawTiles(w, _prevTileset, _tileFade);
            var map = w.Map;
            var tex = Assets.Get(Assets.TilesetKeys[w.TilesetIndex]);

            // build blocks
            foreach (var b in map.Blocks)
            {
                var dst = new Rectangle(OX + b.X * 16, OY + b.Y * 16, 16, 16);
                bool open = w.BlockOpen(b);
                Gfx.SB.Draw(tex, dst, Assets.TileRect(Assets.TPad), open ? Color.White : new Color(90, 85, 100));
                if (!open)
                {
                    Gfx.Rect(dst, Pal.Void0 * 0.45f);
                    Ui.Padlock(dst.X + 6, dst.Y + 4, Pal.Iron2);
                }
            }
            // spawn rifts with front state
            var plan = w.NextPlan;
            for (int f = 0; f < 3; f++)
            {
                bool open = plan != null && plan.Open[f];
                foreach (var lane in map.FrontLanes(f))
                {
                    var p = ToScreen(lane.Pts[0]);
                    if (f == 2) p.Y -= 10; else p.X += f == 0 ? 10 : -10;
                    float pulse = 0.5f + 0.5f * MathF.Sin(Time * 3 + f);
                    bool surge = plan != null && plan.Surge == f;
                    if (open) Gfx.GlowAt(p, surge ? 30 + pulse * 8 : 18, (surge ? Pal.Dm3 : Pal.Dm2) * (0.35f + 0.25f * pulse));
                    Gfx.SB.Draw(tex, p, Assets.TileRect(Assets.TSpawn), open ? Color.White : Color.Gray * 0.6f, 0, new Vector2(8, 8), 1.6f, SpriteEffects.None, 0);
                    if (open && w.Phase == Phase.Prep) Arrow(p, f, surge ? Pal.DmText : Pal.Bronze4);
                    if (f == 2) break; // one rift for the forked bottom lane
                }
            }
            // the gate
            var gt = Assets.Get(GameData.StageTex[w.Stage]);
            var gpos = new Vector2(OX + map.GateTiles.X * 16, OY + map.GateTiles.Y * 16);
            Gfx.GlowAt(gpos + new Vector2(32, 30), 40 + MathF.Sin(Time * 1.5f) * 4, Pal.Dm2 * (0.25f + w.Stage * 0.03f));
            Gfx.SB.Draw(gt, gpos, Color.White);
            if (_gateFlash > 0) Gfx.SB.Draw(gt, gpos, Color.White * MathF.Min(1, _gateFlash) * 0.6f);
            if (w.Stage >= 9) Gfx.Rect((int)gpos.X + 31, OY, 2, map.GateTiles.Y * 16 + 8, Pal.Dm3 * (0.4f + 0.2f * MathF.Sin(Time * 6)));
        }

        void Arrow(Vector2 p, int front, Color c)
        {
            float o = MathF.Sin(Time * 5) * 2;
            var dir = front == 0 ? new Vector2(1, 0) : front == 1 ? new Vector2(-1, 0) : new Vector2(0, -1);
            var tip = p + dir * (16 + o);
            var perp = new Vector2(-dir.Y, dir.X);
            for (int i = 0; i < 4; i++) Gfx.Line(tip - dir * i + perp * (3 - i), tip - dir * i - perp * (3 - i), c);
        }

        void DrawTiles(World w, int tileset, float alpha)
        {
            var map = w.Map;
            var tex = Assets.Get(Assets.TilesetKeys[tileset]);
            var col = Color.White * alpha;
            for (int x = 0; x < Map.W; x++)
                for (int y = 0; y < Map.H; y++)
                {
                    var dst = new Rectangle(OX + x * 16, OY + y * 16, 16, 16);
                    var c = map.Cells[x, y];
                    if (c == Cell.Void)
                    {
                        int m = 0;
                        if (y == 0 || map.IsVoid(x, y - 1)) m |= 1;
                        if (x == Map.W - 1 || map.IsVoid(x + 1, y)) m |= 2;
                        if (y == Map.H - 1 || map.IsVoid(x, y + 1)) m |= 4;
                        if (x == 0 || map.IsVoid(x - 1, y)) m |= 8;
                        Gfx.Rect(dst, Pal.Void0 * alpha);
                        Gfx.SB.Draw(tex, dst, Assets.TileRect(Assets.TVoid(m)), col);
                        continue;
                    }
                    Gfx.SB.Draw(tex, dst, Assets.TileRect(map.FloorVar[x, y]), col);
                    if (c == Cell.Path)
                    {
                        int m = 0;
                        if (map.IsPath(x, y - 1)) m |= 1;
                        if (map.IsPath(x + 1, y) || x == Map.W - 1) m |= 2;
                        if (map.IsPath(x, y + 1) || y == Map.H - 1) m |= 4;
                        if (map.IsPath(x - 1, y) || x == 0) m |= 8;
                        Gfx.SB.Draw(tex, dst, Assets.TileRect(Assets.TPath(m)), col);
                    }
                    else if (map.Prop[x, y] >= 0) Gfx.SB.Draw(tex, dst, Assets.TileRect(map.Prop[x, y]), col);
                }
        }

        // ------------------------------------------------------------------ entities
        struct DrawItem { public float Y; public int Kind; public object O; }
        readonly List<DrawItem> _items = new();

        public void DrawEntities(World w, Unit selected)
        {
            // ground effects first
            foreach (var f in _fx)
            {
                float k = f.T / f.Dur;
                if (f.Kind == Fx.Acid)
                {
                    float a = MathF.Min(1, (f.Dur - f.T) * 2) * 0.5f;
                    var c = ToScreen(f.A);
                    for (int i = 0; i < 7; i++)
                    {
                        float ang = i * 0.9f, rr = f.Val * (0.2f + (i * 37 % 10) / 14f);
                        Gfx.Ellipse(c + new Vector2(MathF.Cos(ang) * rr, MathF.Sin(ang) * rr * 0.6f), 9, 4, Pal.En2 * a);
                    }
                }
                else if (f.Kind == Fx.Telegraph)
                {
                    float blink = 0.4f + 0.6f * (MathF.Sin(f.T * 20) * 0.5f + 0.5f);
                    if (f.I == 1)
                    {
                        Gfx.Line(ToScreen(f.A), ToScreen(f.B), f.Col * 0.35f * blink, 28);
                        Gfx.DashedLine(ToScreen(f.A), ToScreen(f.B), f.Col * blink);
                    }
                    else Gfx.GlowAt(ToScreen(f.A) + new Vector2(0, -24), 40, f.Col * 0.6f * (1 - k));
                }
            }

            _items.Clear();
            foreach (var u in w.Units) _items.Add(new DrawItem { Y = u.Feet.Y, Kind = 0, O = u });
            foreach (var e in w.Enemies) _items.Add(new DrawItem { Y = e.Pos.Y + (e.Def.Flying ? 12 : 4), Kind = 1, O = e });
            _items.Add(new DrawItem { Y = w.Map.HeroPost.Y, Kind = 2 });
            _items.Sort((a, b) => a.Y.CompareTo(b.Y));
            foreach (var it in _items)
            {
                if (it.Kind == 0) DrawUnit(w, (Unit)it.O, it.O == selected);
                else if (it.Kind == 1) DrawEnemy((Enemy)it.O);
                else DrawHero(w);
            }

            foreach (var p in w.Projectiles)
            {
                var tex = Assets.Get(p.Tex);
                var pos = ToScreen(p.Pos);
                float rot = MathF.Atan2(p.Dir.Y, p.Dir.X);
                if (p.Lob) rot = MathF.Atan2(p.TargetPos.Y - p.Start.Y, p.TargetPos.X - p.Start.X) + (p.LobT / p.LobDur - 0.5f) * 1.6f * Math.Sign(p.TargetPos.X - p.Start.X + 0.01f);
                Gfx.SB.Draw(tex, pos, null, Color.White, rot, new Vector2(30, 16), 1f, SpriteEffects.None, 0);
            }

            foreach (var f in _fx) DrawFx(f);

            foreach (var p in _parts)
                Gfx.Rect((int)(p.P.X + OX), (int)(p.P.Y + OY), p.S, p.S, p.C * MathF.Min(1, p.Life / p.Max * 2));

            foreach (var f in _float)
            {
                float a = MathF.Min(1, (f.Dur - f.T) * 3);
                var p = ToScreen(f.P);
                if (f.Tiny) Gfx.TinyC(f.Text, (int)p.X, (int)p.Y, f.C * a);
                else Gfx.TextC(f.Text, (int)p.X, (int)p.Y, f.C * a);
            }
        }

        void DrawUnit(World w, Unit u, bool selected)
        {
            var tex = Assets.Get(u.Downed ? u.Def.Tex + "@locked" : u.Def.Tex);
            var feet = ToScreen(u.Feet);
            float lunge = u.AnimT > 0 && u.Def.Kind == AttackKind.Melee ? MathF.Sin(u.AnimT / 0.25f * MathF.PI) * 2 * (u.FaceLeft ? -1 : 1) : 0;
            float pop = u.PlaceT > 0 ? 1f + u.PlaceT * 0.8f : 1f;
            if (!u.Downed) Gfx.GlowAt(feet + new Vector2(0, -tex.Height / 2f), 13, Pal.HeroColor(u.Def.Hero) * 0.28f);
            if (selected) Gfx.Ellipse(feet + new Vector2(0, -1), 10, 4, Pal.Bronze3 * 0.6f);
            Gfx.SB.Draw(tex, feet + new Vector2(lunge, 0), null, u.Downed ? Color.White * 0.8f : Color.White, 0,
                new Vector2(tex.Width / 2f, tex.Height), new Vector2(pop, 2f - pop), u.FaceLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
            if (u.BannerMul > 1 && !u.Downed) Gfx.Rect((int)feet.X - 1, (int)feet.Y - tex.Height - 3, 2, 2, Pal.Blood3);
            if (u.Downed) Gfx.TinyC(((int)MathF.Ceiling(u.DownT)).ToString(), (int)feet.X, (int)feet.Y - tex.Height - 7, Pal.Bad);
            else if (u.Hp < u.MaxHp && u.Def.Blocker > 0)
            {
                int bw = 14;
                Gfx.Rect((int)feet.X - bw / 2, (int)feet.Y + 1, bw, 2, Pal.Void0);
                Gfx.Rect((int)feet.X - bw / 2, (int)feet.Y + 1, (int)(bw * u.Hp / u.MaxHp), 2, Pal.En3);
            }
        }

        void DrawEnemy(Enemy e)
        {
            var pos = ToScreen(e.Pos);
            if (e.Burrowed)
            {
                Gfx.Ellipse(pos, 14, 5, Pal.Void0 * 0.7f);
                for (int i = 0; i < 5; i++) Gfx.Rect((int)pos.X - 10 + i * 5, (int)pos.Y - 2 - (int)(MathF.Sin(Time * 8 + i) * 2), 3, 2, Pal.Bone0);
                return;
            }
            string key = "enemies/" + e.Def.Tex;
            if (e.HurtT > 0.05f) key += "_hurt";
            else if (e.Corruption > 0) key += "@c" + e.Corruption;
            var tex = Assets.Get(key);
            bool fly = e.Def.Flying;
            float bob = fly ? MathF.Sin(e.Anim * 4) * 2 - 8 : (e.StunT > 0 || e.FreezeT > 0 ? 0 : MathF.Abs(MathF.Sin(e.Anim * 9)) * -1);
            var feet = pos + new Vector2(0, 5 + bob);
            if (fly) Gfx.Ellipse(pos + new Vector2(0, 5), tex.Width / 3f, 2, Pal.Void0 * 0.5f);
            Color tint = Color.White;
            if (e.FreezeT > 0) tint = new Color(150, 200, 255);
            else if (e.ShredT > 0) tint = new Color(190, 255, 170);
            else if (e.SlowT > 0 || e.AuraSlow > 0) tint = new Color(210, 190, 255);
            if (e.IsBoss)
            {
                if (e.Enraged) Gfx.GlowAt(feet + new Vector2(0, -28), 40, Pal.Dm3 * (0.3f + 0.15f * MathF.Sin(Time * 6)));
                if (e.PauseT > 0 || e.TelegraphT > 0) Gfx.GlowAt(feet + new Vector2(0, -28), 46, Pal.Bad * 0.4f);
            }
            var fx = e.Dir.X < -0.2f ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            Gfx.SB.Draw(tex, feet, null, tint, 0, new Vector2(tex.Width / 2f, tex.Height), 1f, fx, 0);
            if (e.StunT > 0)
                for (int i = 0; i < 3; i++)
                {
                    float a = Time * 6 + i * 2.1f;
                    Gfx.Rect((int)(feet.X + MathF.Cos(a) * 6), (int)(feet.Y - tex.Height - 2 + MathF.Sin(a) * 2), 1, 1, Pal.Bronze4);
                }
            if (e.HeldBy >= 0 && !e.IsBoss) Gfx.Rect((int)feet.X - 1, (int)feet.Y - tex.Height - 4, 2, 2, Pal.Bronze3);
            if (e.Shown && !e.IsBoss && e.Hp < e.MaxHp)
            {
                int bw = e.Def.Tier == EnemyTier.Large ? 22 : 14;
                int bx = (int)feet.X - bw / 2, by = (int)feet.Y - tex.Height - 6;
                Gfx.Rect(bx - 1, by - 1, bw + 2, 4, Pal.Void0);
                Gfx.Rect(bx, by, (int)(bw * MathHelper.Clamp(e.Hp / e.MaxHp, 0, 1)), 2, Pal.Blood3);
                Gfx.Rect(bx, by, (int)(bw * MathHelper.Clamp(e.Hp / e.MaxHp, 0, 1)), 1, new Color(0xb0, 0x4a, 0x3e));
            }
        }

        void DrawHero(World w)
        {
            var tex = Assets.Get(HeroSprite[w.HeroDef.Index]);
            var feet = ToScreen(w.Map.HeroPost) + new Vector2(0, 2);
            Gfx.Ellipse(feet, 9, 3, Pal.Void0 * 0.6f);
            Gfx.GlowAt(feet + new Vector2(0, -14), 22, Pal.HeroColor(w.HeroDef.Index) * 0.25f);
            if (!w.HeroAlive)
            {
                Gfx.SB.Draw(tex, feet, null, Color.White * 0.25f, 0, new Vector2(tex.Width / 2f, tex.Height), 1, SpriteEffects.None, 0);
                Gfx.TinyC(((int)MathF.Ceiling(w.HeroDownT)).ToString(), (int)feet.X, (int)feet.Y - 40, Pal.Bad);
                return;
            }
            float lift = w.HeroAnimT > 0 ? -1 : 0;
            Gfx.SB.Draw(tex, feet + new Vector2(0, lift), null, Color.White, 0, new Vector2(tex.Width / 2f, tex.Height), 1, w.HeroFaceLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        }

        void DrawFx(Vfx f)
        {
            float k = f.T / f.Dur;
            var a = ToScreen(f.A);
            switch (f.Kind)
            {
                case Fx.Spell:
                {
                    float scale = f.Val / 48f;
                    float active = f.Dur - 0.35f;
                    int frame = f.T >= active ? 6 : 1 + (int)(f.T / active * 6);
                    frame = Math.Clamp(frame, 1, 6);
                    float alpha = f.T >= active ? 1 - (f.T - active) / 0.35f : 1;
                    var tex = Assets.Get($"spells/{f.Key}_f{frame}");
                    Gfx.SB.Draw(tex, a, null, Color.White * alpha, 0, new Vector2(48, 40), scale, SpriteEffects.None, 0);
                    break;
                }
                case Fx.Impact:
                {
                    int frame = Math.Clamp(1 + (int)(k * 3), 1, 3);
                    var tex = Assets.Get($"spells/{f.Key}_f{frame}");
                    float s = MathF.Max(1f, f.Val / 12f);
                    Gfx.SB.Draw(tex, a, null, Color.White, 0, new Vector2(12, 12), s, SpriteEffects.None, 0);
                    break;
                }
                case Fx.Slash:
                    if (f.I == 99)
                    {
                        Gfx.Line(a, ToScreen(f.B), Pal.Bad * (1 - k), 6 * (1 - k) + 1);
                        break;
                    }
                    {
                        var tex = Assets.Get($"spells/{f.Key}_projectile");
                        Gfx.SB.Draw(tex, a, null, Color.White * (1 - k * 0.7f), 0, new Vector2(20, 16), 1, f.Val < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
                    }
                    break;
                case Fx.Tracer:
                    Gfx.Line(a, ToScreen(f.B), (f.I >= 7 ? Pal.DmText : Pal.HeroText(3)) * (1 - k), f.I >= 6 ? 2 : 1);
                    Gfx.Line(a, ToScreen(f.B), Pal.Bone2 * (1 - k) * 0.6f);
                    break;
                case Fx.Chain:
                {
                    var b = ToScreen(f.B);
                    var prev = a;
                    var rnd = new Random((int)(f.A.X * 31 + f.B.Y * 17 + (int)(f.T * 30)));
                    for (int i = 1; i <= 5; i++)
                    {
                        var p = Vector2.Lerp(a, b, i / 5f) + (i < 5 ? new Vector2(rnd.Next(-4, 5), rnd.Next(-4, 5)) : Vector2.Zero);
                        Gfx.Line(prev, p, f.Col * (1 - k * 0.5f));
                        Gfx.Line(prev + new Vector2(0, 1), p + new Vector2(0, 1), Pal.Bone2 * (1 - k) * 0.5f);
                        prev = p;
                    }
                    break;
                }
                case Fx.Pulse:
                    Gfx.SolidRing(a, f.Val * (0.3f + 0.7f * k), f.Col * (1 - k));
                    Gfx.DottedRing(a, f.Val * (0.2f + 0.8f * k) - 2, f.Col * (1 - k) * 0.6f);
                    break;
                case Fx.Mark:
                    for (int i = 0; i < 6; i++)
                    {
                        float ang = i * 1.05f + 0.3f;
                        var p = a + new Vector2(MathF.Cos(ang), MathF.Sin(ang) * 0.6f) * f.Val * 0.6f;
                        Gfx.Rect((int)p.X - 3, (int)p.Y, 7, 1, f.Col * (1 - k));
                        Gfx.Rect((int)p.X, (int)p.Y - 3, 1, 7, f.Col * (1 - k));
                    }
                    break;
                case Fx.Death:
                {
                    if (f.Key == null) break;
                    var tex = Assets.Get("enemies/" + f.Key + "_hurt");
                    Gfx.SB.Draw(tex, a + new Vector2(0, 5), null, Color.White * (1 - k) * 0.8f, 0, new Vector2(tex.Width / 2f, tex.Height), new Vector2(1 + k * 0.4f, 1 - k * 0.6f), SpriteEffects.None, 0);
                    break;
                }
            }
        }
    }
}
