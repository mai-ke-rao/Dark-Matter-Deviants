using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using DMD.Audio;
using DMD.Core;
using DMD.Data;
using DMD.Sim;
using DMD.UI;

namespace DMD.Scenes
{
    // ====================================================================== MAIN MENU
    public sealed class MainMenuScene : Scene
    {
        public static Backdrop Hall;
        int _sel;
        float _t;
        bool _hasSave;
        static readonly string[] Items = { "NEW GAME", "CONTINUE", "OPTIONS", "CODEX", "QUIT" };

        public override void Enter()
        {
            Hall ??= new Backdrop();
            _hasSave = Storage.Exists("run.json");
            _sel = 0;
            AudioManager.PlayMusic(Synth.Track.Menu);
        }

        bool Enabled(int i) => i != 1 || _hasSave;

        public override void Update(float dt)
        {
            _t += dt;
            Hall.Update(dt);
            if (G.Transitioning) return;
            if (Input.Up) { do _sel = (_sel + Items.Length - 1) % Items.Length; while (!Enabled(_sel)); AudioManager.Play("hover"); }
            if (Input.DownKey) { do _sel = (_sel + 1) % Items.Length; while (!Enabled(_sel)); AudioManager.Play("hover"); }
            if (Input.Pressed(Keys.Enter)) Activate(_sel);
        }

        void Activate(int i)
        {
            AudioManager.Play("click");
            switch (i)
            {
                case 0: G.Goto(new HeroSelectScene()); break;
                case 1:
                    var s = Storage.Load<World.SaveData>("run.json");
                    if (s == null || s.Seed == 0 && s.Wave == 0) { _hasSave = false; return; }
                    G.Goto(new LoadingScene(() => World.FromSave(s), s.Hero));
                    break;
                case 2: G.Goto(new OptionsScene(() => new MainMenuScene())); break;
                case 3: G.Goto(new CodexScene()); break;
                case 4: G.Exit(); break;
            }
        }

        public override void Draw(SpriteBatch sb)
        {
            sb.Begin(samplerState: SamplerState.PointClamp);
            Hall.Draw(0.5f);
            var logo = Assets.Get("chars/20_logo_full");
            float bob = MathF.Sin(_t * 0.8f) * 2;
            sb.Draw(logo, new Vector2(320 - logo.Width, 28 + bob), null, Color.White, 0, Vector2.Zero, 2, SpriteEffects.None, 0);
            Gfx.Rect(160, 166, 320, 1, Pal.Bronze2 * 0.7f);
            Ui.Diamond(320, 166, Pal.Bronze4);

            var panel = new Rectangle(240, 178, 160, 138);
            Ui.Panel(panel);
            for (int i = 0; i < Items.Length; i++)
            {
                var r = new Rectangle(255, 190 + i * 24, 130, 19);
                if (Input.Hover(r) && Enabled(i)) _sel = i;
                if (Ui.Button(r, Items[i], Enabled(i), _sel == i) && !G.Transitioning) Activate(i);
            }
            // the four deviants watch from the corner
            string[] hs = { "01_warden", "02_witch", "03_tinker", "04_revenant" };
            for (int i = 0; i < 4; i++)
            {
                var t = Assets.Get($"chars/{hs[i]}_sprite_24x32");
                float hb = MathF.Sin(_t * 1.6f + i) > 0.95f ? -1 : 0;
                sb.Draw(t, new Vector2(470 + i * 34, 300 + hb), null, Color.White, 0, Vector2.Zero, 1, SpriteEffects.None, 0);
            }
            Gfx.Tiny("V1.0  DARK MATTER DEVIANTS", 8, 350, Pal.Iron2);
            Gfx.TinyR("ARROWS / MOUSE   ENTER SELECT   F11 FULLSCREEN", 632, 350, Pal.Iron2);
            if (G.Profile.RunsPlayed > 0)
            {
                long best = 0; foreach (var v in G.Profile.BestScore.Values) best = Math.Max(best, v);
                Gfx.TinyC($"BEST SCORE {best:000000}   RUNS {G.Profile.RunsPlayed}", 320, 322, Pal.Bone0);
            }
            sb.End();
        }
    }

    // ====================================================================== OPTIONS
    public sealed class OptionsScene : Scene
    {
        readonly Func<Scene> _back;
        readonly Scene _overlayOf;
        Settings _s;
        int _tab;
        static readonly string[] Tabs = { "GENERAL", "GAMEPLAY", "CONTROLS" };

        public OptionsScene(Func<Scene> back, Scene overlayOf = null) { _back = back; _overlayOf = overlayOf; }

        public override void Enter() { _s = G.Settings.Clone(); }

        public override void Update(float dt)
        {
            MainMenuScene.Hall ??= new Backdrop();
            MainMenuScene.Hall.Update(dt);
            if (!G.Transitioning && Input.Back) Leave(false);
        }

        void Leave(bool apply)
        {
            if (apply)
            {
                bool video = _s.Fullscreen != G.Settings.Fullscreen || _s.ResolutionIndex != G.Settings.ResolutionIndex || _s.PixelPerfect != G.Settings.PixelPerfect || _s.VSync != G.Settings.VSync;
                G.Settings = _s;
                Storage.Save("settings.json", _s);
                if (video) G.ApplyVideo();
            }
            G.ApplyAudio();
            G.Goto(_back(), 0.25f);
        }

        void Row(int i, string label, int y)
        {
            Gfx.Rect(170, y - 4, 300, 17, i % 2 == 0 ? Pal.Void2 : Pal.Void1);
            Gfx.Text(label, 180, y, Pal.Bone1);
        }

        public override void Draw(SpriteBatch sb)
        {
            sb.Begin(samplerState: SamplerState.PointClamp);
            MainMenuScene.Hall.Draw(0.75f);
            var panel = new Rectangle(160, 40, 320, 280);
            Ui.Panel(panel);
            Ui.TitlePlate(320, 33, "OPTIONS");
            for (int i = 0; i < Tabs.Length; i++)
                if (Ui.Tab(new Rectangle(172 + i * 70, 56, 66, 14), Tabs[i], _tab == i)) _tab = i;
            Gfx.Rect(168, 70, 304, 1, Pal.Iron1);

            int y = 82;
            if (_tab == 0)
            {
                float v;
                Row(0, "MASTER VOLUME", y); v = _s.MasterVolume; if (Ui.Slider(new Rectangle(350, y, 110, 7), ref v, "mv")) { _s.MasterVolume = v; AudioManager.MasterVolume = v; } y += 19;
                Row(1, "MUSIC", y); v = _s.MusicVolume; if (Ui.Slider(new Rectangle(350, y, 110, 7), ref v, "mu")) { _s.MusicVolume = v; AudioManager.MusicVolume = v; } y += 19;
                Row(2, "EFFECTS", y); v = _s.SfxVolume; if (Ui.Slider(new Rectangle(350, y, 110, 7), ref v, "fx")) { _s.SfxVolume = v; AudioManager.SfxVolume = v; AudioManager.Play("hit"); } y += 19;
                bool b;
                Row(3, "FULLSCREEN", y); b = _s.Fullscreen; if (Ui.Toggle(new Rectangle(438, y - 2, 22, 11), ref b)) _s.Fullscreen = b; y += 19;
                Row(4, "RESOLUTION", y);
                var (rw, rh) = Settings.Resolutions[_s.ResolutionIndex];
                int d = Ui.Selector(new Rectangle(380, y - 3, 80, 12), $"{rw}X{rh}");
                if (d != 0) _s.ResolutionIndex = (_s.ResolutionIndex + d + Settings.Resolutions.Length) % Settings.Resolutions.Length;
                y += 19;
                Row(5, "PIXEL SCALE", y);
                d = Ui.Selector(new Rectangle(380, y - 3, 80, 12), _s.PixelPerfect ? "INTEGER" : "FIT");
                if (d != 0) _s.PixelPerfect = !_s.PixelPerfect;
                y += 19;
                Row(6, "VSYNC", y); b = _s.VSync; if (Ui.Checkbox(new Rectangle(449, y - 2, 11, 11), ref b)) _s.VSync = b; y += 19;
                Row(7, "SCREEN SHAKE", y); b = _s.ScreenShake; if (Ui.Checkbox(new Rectangle(449, y - 2, 11, 11), ref b)) _s.ScreenShake = b; y += 19;
            }
            else if (_tab == 1)
            {
                bool b;
                Row(0, "DIFFICULTY", y);
                int d = Ui.Selector(new Rectangle(370, y - 3, 90, 12), Settings.DifficultyNames[_s.Difficulty]);
                if (d != 0) _s.Difficulty = (_s.Difficulty + d + 3) % 3;
                y += 19;
                Row(1, "DAMAGE NUMBERS", y); b = _s.DamageNumbers; if (Ui.Checkbox(new Rectangle(449, y - 2, 11, 11), ref b)) _s.DamageNumbers = b; y += 19;
                Row(2, "TUTORIAL TIPS", y); b = _s.ShowTips; if (Ui.Checkbox(new Rectangle(449, y - 2, 11, 11), ref b)) _s.ShowTips = b; y += 19;
                Row(3, "ALWAYS SHOW RANGES", y); b = _s.AlwaysShowRanges; if (Ui.Checkbox(new Rectangle(449, y - 2, 11, 11), ref b)) _s.AlwaysShowRanges = b; y += 19;
                Row(4, "AUTO-CALL WAVES", y); b = _s.AutoCallWaves; if (Ui.Checkbox(new Rectangle(449, y - 2, 11, 11), ref b)) _s.AutoCallWaves = b; y += 19;
                Gfx.Wrapped("DIFFICULTY SETS ENEMY COUNT AND HEALTH FOR NEW RUNS. AUTO-CALL STARTS THE NEXT WAVE AS SOON AS YOU ARE READY TO SKIP THE COUNTDOWN (NO EARLY BONUS).", 180, y + 6, 280, Pal.Bone0, true);
            }
            else
            {
                string[,] keys =
                {
                    { "1 - 5", "PICK A UNIT" }, { "Q / E", "AIM A SPELL" }, { "LEFT CLICK", "PLACE / SELECT / CAST" }, { "RIGHT CLICK", "CANCEL" },
                    { "SPACE", "CALL NEXT WAVE" }, { "U", "UPGRADES / EVOLVE" }, { "TAB", "GAME SPEED" }, { "P", "PAUSE TIME" },
                    { "S / DEL", "SELL SELECTED UNIT" }, { "M", "MOVE SELECTED UNIT" }, { "T", "TARGET MODE" }, { "ESC", "MENU" }, { "F1", "DEBUG OVERLAY" },
                };
                for (int i = 0; i < keys.GetLength(0); i++)
                {
                    Gfx.Rect(170, y - 3, 300, 14, i % 2 == 0 ? Pal.Void2 : Pal.Void1);
                    Gfx.Tiny(keys[i, 0], 180, y, Pal.Bronze4);
                    Gfx.Tiny(keys[i, 1], 290, y, Pal.Bone1);
                    y += 15;
                }
            }

            if (Ui.Button(new Rectangle(176, 292, 80, 17), "BACK")) Leave(false);
            if (Ui.Button(new Rectangle(384, 292, 80, 17), "APPLY", true, true)) Leave(true);
            sb.End();
        }
    }

    // ====================================================================== HERO SELECT
    public sealed class HeroSelectScene : Scene
    {
        int _sel;
        float _t;
        int _diff;

        public override void Enter() { _diff = G.Settings.Difficulty; _sel = 0; }

        public override void Update(float dt)
        {
            _t += dt;
            MainMenuScene.Hall ??= new Backdrop();
            MainMenuScene.Hall.Update(dt);
            if (G.Transitioning) return;
            if (Input.Left) { _sel = (_sel + 3) % 4; AudioManager.Play("hover"); }
            if (Input.Right) { _sel = (_sel + 1) % 4; AudioManager.Play("hover"); }
            if (Input.Pressed(Keys.Enter)) Begin();
            if (Input.Back) G.Goto(new MainMenuScene());
        }

        void Begin()
        {
            AudioManager.Play("click");
            G.Settings.Difficulty = _diff;
            Storage.Save("settings.json", G.Settings);
            Storage.Delete("run.json");
            int seed = Environment.TickCount & 0x7FFFFFFF;
            int hero = _sel, diff = _diff;
            G.Goto(new LoadingScene(() => new World(seed, hero, diff), hero), 0.4f);
        }

        public override void Draw(SpriteBatch sb)
        {
            sb.Begin(samplerState: SamplerState.PointClamp);
            MainMenuScene.Hall.Draw(0.72f);
            Gfx.TextC("CHOOSE YOUR DEVIANT", 320, 14, Pal.Bone2, 2);
            string[] hs = { "01_warden", "02_witch", "03_tinker", "04_revenant" };
            string[] ids = { "warden", "witch", "tinker", "revenant" };
            for (int i = 0; i < 4; i++)
            {
                var h = GameData.Heroes[i];
                var r = new Rectangle(20 + i * 152, 38, 144, 262);
                bool hover = Input.Hover(r);
                if (hover && Input.Click) { if (_sel == i) Begin(); _sel = i; AudioManager.Play("click"); Input.Consume(); }
                bool sel = _sel == i;
                Ui.Panel(r, true, sel ? Pal.Void2 : Pal.Void1);
                if (sel) Gfx.RectOutline(new Rectangle(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), Pal.Bronze4 * (0.6f + 0.4f * MathF.Sin(_t * 4)));
                var port = Assets.Get($"chars/{hs[i]}_portrait_framed");
                sb.Draw(port, new Vector2(r.Center.X - 27, r.Y + 10), Color.White * (sel || hover ? 1f : 0.7f));
                Gfx.TextC(h.Name, r.Center.X, r.Y + 100, Pal.HeroText(i));
                Gfx.TinyC(h.Role, r.Center.X, r.Y + 110, Pal.Bone0);
                // roster
                for (int t = 1; t <= 5; t++)
                {
                    var ut = Assets.Get($"units/{ids[i]}_t{t}");
                    sb.Draw(ut, new Vector2(r.X + 4 + (t - 1) * 28 + (26 - ut.Width) / 2, r.Y + 146 - ut.Height), Color.White);
                }
                // spells
                var q = Assets.Get($"spells/{h.Q.Fx}_icon");
                var e = Assets.Get($"spells/{h.E.Fx}_icon");
                sb.Draw(q, new Vector2(r.X + 30, r.Y + 150), Color.White);
                sb.Draw(e, new Vector2(r.X + 90, r.Y + 150), Color.White);
                Gfx.TinyC("Q", r.X + 42, r.Y + 176, Pal.Bronze4);
                Gfx.TinyC("E", r.X + 102, r.Y + 176, Pal.Bronze4);
                Gfx.TinyC(h.Q.Name, r.Center.X, r.Y + 184, Pal.HeroText(i));
                Gfx.TinyC(h.E.Name, r.Center.X, r.Y + 191, Pal.HeroText(i));
                Gfx.Wrapped(h.Desc, r.X + 8, r.Y + 202, r.Width - 16, Pal.Bone1, true, 2, true);
                Gfx.Wrapped(h.Passive, r.X + 8, r.Y + 228, r.Width - 16, Pal.Bronze4, true, 2, true);
                G.Profile.BestScore.TryGetValue(h.Id, out long best);
                G.Profile.BestWave.TryGetValue(h.Id, out int bw);
                Gfx.TinyC(best > 0 ? $"BEST {best:000000}  WAVE {bw}" : "NO RUNS YET", r.Center.X, r.Bottom - 14, Pal.Iron3);
            }
            Gfx.Tiny("DIFFICULTY", 24, 322, Pal.Bone0);
            int d = Ui.Selector(new Rectangle(70, 318, 96, 12), Settings.DifficultyNames[_diff]);
            if (d != 0) _diff = (_diff + d + 3) % 3;
            if (Ui.Button(new Rectangle(250, 318, 140, 19), "BEGIN RUN", true, true)) Begin();
            if (Ui.Button(new Rectangle(24, 338, 60, 15), "BACK", true, false, true)) G.Goto(new MainMenuScene());
            Gfx.TinyR("ARROWS PICK   ENTER BEGIN", 616, 344, Pal.Iron2);
            sb.End();
        }
    }

    // ====================================================================== LOADING
    /// <summary>
    /// Breathing room between scenes: generates the run (map, waves) and shows the area name, a minimap preview of the
    /// freshly generated map, the spinning dark-matter core, a progress bar and a tip.
    /// </summary>
    public sealed class LoadingScene : Scene
    {
        readonly Func<World> _make;
        readonly int _hero;
        World _world;
        float _t;
        bool _done;
        string _tip;
        static readonly string[] Steps = { "CARVING THREE FRONTS", "MIRRORING THE HALLS", "SETTING BUILD BLOCKS", "WAKING THE GATE", "SUMMONING THE DEVIANTS" };
        const float MinTime = 2.8f;

        public LoadingScene(Func<World> make, int hero) { _make = make; _hero = hero; }

        public override void Enter()
        {
            _tip = GameData.Tips[new Random().Next(GameData.Tips.Length)];
            AudioManager.StopMusic();
        }

        public override void Update(float dt)
        {
            _t += dt;
            if (_world == null && _t > 0.3f) _world = _make();
            if (!_done && _world != null && _t >= MinTime)
            {
                _done = true;
                G.Goto(new GameplayScene(_world), 0.5f);
            }
        }

        public override void Draw(SpriteBatch sb)
        {
            sb.Begin(samplerState: SamplerState.PointClamp);
            Gfx.Rect(0, 0, 640, 360, Pal.Void0);
            for (int i = 0; i < 12; i++)
            {
                float k = i / 12f;
                Gfx.Rect(0, 250 + (int)(k * k * 110), 640, 1, Pal.Void3 * (0.3f + k));
            }
            for (int i = -14; i <= 14; i++) Gfx.Line(new Vector2(320 + i * 5, 250), new Vector2(320 + i * 50, 360), Pal.Void3 * 0.7f);
            float p = MathHelper.Clamp(_t / MinTime, 0, 1);
            p = 1 - (1 - p) * (1 - p);
            string area = _world != null ? Assets.DepthNames[_world.TilesetIndex] : "...";
            Gfx.TinyC("ENTERING", 320, 30, Pal.Bone0);
            Gfx.TextC(area, 320, 40, Pal.Bone2, 2);
            var mr = new Rectangle(320 - 132, 64, 264, 152);
            Ui.Panel(new Rectangle(mr.X - 4, mr.Y - 4, mr.Width + 8, mr.Height + 8), true, Pal.Void0);
            if (_world != null) Minimap.Draw(_world, mr, Math.Min(1f, (_t - 0.3f) * 1.2f));
            Ui.Spinner(new Vector2(210, 241), _t);
            Ui.ProgressBar(new Rectangle(228, 235, 200, 12), p, _t);
            Gfx.Tiny(Steps[Math.Min(Steps.Length - 1, (int)(p * Steps.Length))], 228, 252, Pal.Bone0);
            Gfx.TinyR($"{(int)(p * 100)}%", 428, 252, Pal.DmText);
            Gfx.TinyC(_tip, 320, 336, Pal.Bronze3);
            sb.End();
        }
    }

    /// <summary>Half-scale map preview (loading screen and depth transitions).</summary>
    public static class Minimap
    {
        public static void Draw(World w, Rectangle r, float reveal)
        {
            var m = w.Map;
            var tex = Assets.Get(Assets.TilesetKeys[w.TilesetIndex]);
            float sx = r.Width / (float)Map.W, sy = r.Height / (float)Map.H;
            int cols = (int)(Map.W * reveal);
            for (int x = 0; x < Map.W; x++)
                for (int y = 0; y < Map.H; y++)
                {
                    if (Math.Abs(x - 15.5f) > cols / 2f + 0.5f) continue;
                    var dst = new Rectangle(r.X + (int)(x * sx), r.Y + (int)(y * sy), (int)MathF.Ceiling(sx), (int)MathF.Ceiling(sy));
                    var c = m.Cells[x, y];
                    if (c == Cell.Void) { Gfx.Rect(dst, Pal.Void0); continue; }
                    Gfx.SB.Draw(tex, dst, Assets.TileRect(m.FloorVar[x, y]), Color.White);
                    if (c == Cell.Path) Gfx.SB.Draw(tex, dst, Assets.TileRect(Assets.TPath(15)), Color.White);
                    var b = m.BlockOf(x, y);
                    if (b != null) Gfx.SB.Draw(tex, dst, Assets.TileRect(Assets.TPad), b.UnlockStage <= w.Stage ? Color.White : Color.Gray * 0.5f);
                }
            if (reveal >= 1)
            {
                var gate = Assets.Get(GameData.StageTex[w.Stage]);
                Gfx.SB.Draw(gate, new Rectangle(r.X + (int)(14 * sx), r.Y + (int)(2 * sy), (int)(4 * sx), (int)(4 * sy)), Color.White);
            }
        }
    }

    // ====================================================================== GAME OVER
    public sealed class GameOverScene : Scene
    {
        readonly World _w;
        readonly long _best;
        readonly bool _newBest;
        float _t;
        int _sel;

        public GameOverScene(World w, long best, bool newBest) { _w = w; _best = best; _newBest = newBest; }

        public override void Enter() { AudioManager.PlayMusic(Synth.Track.Menu); }

        public override void Update(float dt)
        {
            _t += dt;
            MainMenuScene.Hall ??= new Backdrop();
            MainMenuScene.Hall.Update(dt);
            if (G.Transitioning) return;
            if (Input.Left || Input.Right) _sel ^= 1;
            if (Input.Pressed(Keys.Enter)) Pick(_sel);
        }

        void Pick(int i)
        {
            AudioManager.Play("click");
            if (i == 0)
            {
                int seed = Environment.TickCount & 0x7FFFFFFF;
                int hero = _w.HeroDef.Index, diff = _w.Difficulty;
                G.Goto(new LoadingScene(() => new World(seed, hero, diff), hero));
            }
            else G.Goto(new MainMenuScene());
        }

        public override void Draw(SpriteBatch sb)
        {
            sb.Begin(samplerState: SamplerState.PointClamp);
            MainMenuScene.Hall.Draw(0.8f);
            float a = MathF.Min(1, _t);
            Gfx.TextC("THE GATE HAS FALLEN", 320, 50, Pal.Bad * a, 3);
            var r = new Rectangle(200, 100, 240, 170);
            Ui.Panel(r);
            int y = r.Y + 14;
            void Line(string k, string v, Color c, bool hl = false)
            {
                if (hl) Gfx.Rect(r.X + 8, y - 4, r.Width - 16, 15, Pal.Bronze0);
                Gfx.Tiny(k, r.X + 14, y, Pal.Bone0);
                Gfx.TinyR(v, r.Right - 14, y, c);
                y += 17;
            }
            Line("HERO", _w.HeroDef.Name, Pal.HeroText(_w.HeroDef.Index));
            Line("WAVES SURVIVED", (_w.WavesCleared).ToString(), Pal.Bone2);
            Line("BOSSES SLAIN", _w.BossesSlain.ToString(), Pal.Bone2);
            Line("TOWN HALL", "STAGE " + GameData.Roman[_w.Stage], Pal.DmText);
            Line("DEPTH", $"{_w.Depth} - {Assets.DepthNames[_w.TilesetIndex]}", Pal.Bone2);
            Line("KILLS", _w.Kills.ToString(), Pal.Bone2);
            Line("FINAL SCORE", _w.Score.ToString("0000000"), Pal.Bronze4, true);
            Line("BEST", _best.ToString("0000000"), Pal.Bone1);
            if (_newBest && (int)(_t * 3) % 2 == 0) Gfx.TextC("NEW PERSONAL BEST", 320, 280, Pal.RelicText);
            if (Ui.Button(new Rectangle(210, 300, 100, 18), "RETRY", true, _sel == 0)) Pick(0);
            if (Ui.Button(new Rectangle(330, 300, 100, 18), "MENU", true, _sel == 1)) Pick(1);
            sb.End();
        }
    }

    // ====================================================================== CODEX
    public sealed class CodexScene : Scene
    {
        int _tab;
        float _t;
        static readonly string[] Tabs = { "ENEMIES", "UNITS", "TOWN HALL", "HOW TO PLAY" };

        public override void Update(float dt)
        {
            _t += dt;
            MainMenuScene.Hall ??= new Backdrop();
            MainMenuScene.Hall.Update(dt);
            if (!G.Transitioning && Input.Back) G.Goto(new MainMenuScene());
        }

        public override void Draw(SpriteBatch sb)
        {
            sb.Begin(samplerState: SamplerState.PointClamp);
            MainMenuScene.Hall.Draw(0.8f);
            var r = new Rectangle(20, 24, 600, 312);
            Ui.Panel(r);
            Ui.TitlePlate(320, 17, "CODEX");
            for (int i = 0; i < Tabs.Length; i++)
                if (Ui.Tab(new Rectangle(32 + i * 80, 38, 76, 14), Tabs[i], _tab == i)) _tab = i;
            Gfx.Rect(28, 52, 584, 1, Pal.Iron1);
            if (_tab == 0)
            {
                for (int i = 0; i < GameData.Enemies.Length; i++)
                {
                    var e = GameData.Enemies[i];
                    int col = i % 3, row = i / 3;
                    var cr = new Rectangle(32 + col * 194, 60 + row * 88, 188, 82);
                    Gfx.Rect(cr, Pal.Void2);
                    Gfx.RectOutline(cr, Pal.Iron0);
                    var t = Assets.Get("enemies/" + e.Tex);
                    float sc = e.Tier == EnemyTier.Boss ? 1f : 2f;
                    sb.Draw(t, new Vector2(cr.X + 30, cr.Bottom - 8), null, Color.White, 0, new Vector2(t.Width / 2f, t.Height), sc, SpriteEffects.None, 0);
                    Gfx.Text(e.Name, cr.X + 62, cr.Y + 6, e.Tier == EnemyTier.Boss ? Pal.Bad : Pal.Bone2);
                    Gfx.Tiny($"HP {e.Hp}  SPD {e.Speed:0.0}  ARM {(int)(e.Armor * 100)}%", cr.X + 62, cr.Y + 18, Pal.Bone1);
                    Gfx.Tiny(e.Tier == EnemyTier.Boss ? $"WAVE {e.Debut}, {e.Debut + 30}..." : $"FROM WAVE {e.Debut}{(e.Flying ? "  FLYING" : "")}", cr.X + 62, cr.Y + 26, Pal.Bronze3);
                    Gfx.Wrapped(e.Desc, cr.X + 62, cr.Y + 36, 120, Pal.Bone0, true);
                }
            }
            else if (_tab == 1)
            {
                for (int h = 0; h < 4; h++)
                {
                    Gfx.Text(GameData.Heroes[h].Name, 36, 62 + h * 68, Pal.HeroText(h));
                    for (int t = 1; t <= 5; t++)
                    {
                        var u = GameData.Unit(h, t);
                        int x = 36 + (t - 1) * 116, y = 74 + h * 68;
                        var tex = Assets.Get(u.Tex);
                        sb.Draw(tex, new Vector2(x, y + 28 - tex.Height), Color.White);
                        Gfx.Tiny($"T{t} {u.Name}", x + 24, y, Pal.Bone2);
                        Gfx.Tiny($"{u.Footprint} BLOCK  DMG {u.Dmg:0}", x + 24, y + 8, Pal.Bone1);
                        Gfx.Tiny($"RNG {u.Range:0.0} {u.Kind.ToString().ToUpper()}", x + 24, y + 16, Pal.Bone0);
                        Ui.CostTag(x + 24, y + 26, u.Cost, null);
                    }
                }
            }
            else if (_tab == 2)
            {
                for (int s = 1; s <= 9; s++)
                {
                    var st = GameData.Stages[s];
                    int col = (s - 1) % 3, row = (s - 1) / 3;
                    int x = 32 + col * 194, y = 60 + row * 90;
                    var tex = Assets.Get(GameData.StageTex[s]);
                    sb.Draw(tex, new Vector2(x, y), Color.White);
                    Gfx.Text(GameData.Roman[s] + " " + st.Name, x + 66, y + 4, Pal.Bronze4);
                    Gfx.Tiny(s == 1 ? "START" : st.NeedCleared % 10 == 0 ? $"AFTER WAVE {st.NeedCleared} BOSS" : $"FROM WAVE {st.NeedCleared + 1}", x + 66, y + 16, Pal.Bone1);
                    Ui.CostTag(x + 66, y + 26, st.Cost, null);
                    Gfx.Wrapped(st.Unlocks, x + 66, y + 38, 120, Pal.Good, true);
                }
            }
            else
            {
                string text =
                    "HOLD THE ANCIENT GATE. ENEMIES POUR IN FROM THE LEFT, RIGHT AND BOTTOM RIFTS; THE BACK IS SEALED. \n " +
                    "PICK A UNIT WITH 1-5 OR THE SLOT BAR, THEN CLICK A BRONZE BUILD BLOCK. TIERS 3-4 NEED 2 BLOCKS, TIER 5 NEEDS A 2X2 PAD. \n " +
                    "KILLS PAY DARK MATTER. LARGE MINIONS DROP SCRAP. CLEAN WAVES WITH NO LEAKS PAY PLASMA. BOSSES DROP RELICS. \n " +
                    "OPEN UPGRADES (U) TO EVOLVE THE TOWN HALL BETWEEN WAVES. EACH STAGE UNLOCKS UNITS, BLOCKS, SPELLS AND UPGRADE TABS. \n " +
                    "YOUR HERO STANDS BELOW THE GATE. PRESS Q OR E AND CLICK TO CAST HUGE AREA SPELLS. MANA IS THE REAL COOLDOWN. \n " +
                    "BLOCKERS HOLD ENEMIES IN MELEE AND EVEN BRACE AGAINST BOSSES. DOWNED UNITS GET BACK UP AFTER 8 SECONDS. \n " +
                    "ENEMIES ARE NOT MINDLESS: PACKS FOLLOW THEIR TANK, BRUTES SHIELD WHAT WALKS BEHIND THEM, WISPS DIVE AT YOUR HERO, GHOULS FEED ON THE FALLEN AND FORKED LANES ARE TAKEN WHERE YOUR DEFENCE IS THINNEST. \n " +
                    "EVERY TENTH WAVE A BOSS RISES. A BOSS THAT REACHES THE GATE ENDS THE RUN. AFTER EACH BOSS THE RUN DESCENDS ONE DEPTH. THE RUN IS ENDLESS - CHASE THE SCORE.";
                Gfx.Wrapped(text, 40, 64, 560, Pal.Bone1, false, 4);
            }
            if (Ui.Button(new Rectangle(270, 318, 100, 16), "BACK", true, false, true) || false) G.Goto(new MainMenuScene());
            sb.End();
        }
    }
}
