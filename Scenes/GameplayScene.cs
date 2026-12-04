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
    public sealed partial class GameplayScene : Scene
    {
        enum Mode { None, Place, Move, Cast }

        readonly World _w;
        Mode _mode;
        int _slot = -1;         // unit tier index 0..4 while placing
        int _castSlot;
        Unit _sel;
        int _speed = 1, _speedBeforePause = 1;
        float _acc;
        bool _upgrades, _paused, _confirmAbandon, _debug;
        float _overT, _t;
        string _toast; float _toastT;
        object _upSel = "evolve";
        UpTab _upTab = UpTab.Core;

        static readonly Rectangle MapRect = new(0, WorldView.OY, 512, 288);
        static readonly string[] HeroIds = { "warden", "witch", "tinker", "revenant" };
        static readonly string[] Portraits = { "chars/01_warden_portrait_framed", "chars/02_witch_portrait_framed", "chars/03_tinker_portrait_framed", "chars/04_revenant_portrait_framed" };

        public GameplayScene(World w)
        {
            _w = w;
            _w.Settings_DamageNumbers = true;
        }

        // created on first Enter (needs G); the scene object survives a trip to the options screen
        WorldView View { get; set; }

        public override void Enter()
        {
            if (View == null)
            {
                View = new WorldView(G);
                View.Banners.Add(($"{Assets.DepthNames[_w.TilesetIndex]} - DEPTH {_w.Depth}", Pal.Bone2, 0, 3f));
            }
            UpdateMusic();
            AudioManager.Duck = 1f;
        }

        void UpdateMusic() => AudioManager.PlayMusic(_w.ActiveBoss != null || (_w.Phase == Phase.Prep && _w.NextPlan.Boss && _w.PrepTimer < 8) ? Synth.Track.Boss : Synth.Track.Game);

        void Toast(string s) { _toast = s; _toastT = 2f; AudioManager.Play("error"); }

        Vector2 MouseMap => WorldView.ToMap(Input.Mouse);
        bool MouseOnMap => MapRect.Contains(Input.Mouse) && !_upgrades && !_paused;

        // ------------------------------------------------------------------ update
        public override void Update(float dt)
        {
            _t += dt;
            if (_toastT > 0) _toastT -= dt;
            var V = View;

            if (_w.GameOver)
            {
                _overT += dt;
                if (_overT < 2.5f) { Step(dt * 0.25f); V.Update(dt); }
                else if (!G.Transitioning) FinishRun();
                return;
            }

            HandleKeys();
            if (!_paused && !_upgrades) HandleMapMouse();

            if (_w.Phase == Phase.Prep && G.Settings.AutoCallWaves && _w.Wave > 1 && _w.PrepTotal - _w.PrepTimer >= 5f) _w.StartWave(false);

            float sp = _paused ? 0 : _upgrades ? 0 : _speed;
            Step(dt * sp);
            V.Update(dt);
            UpdateMusic();

            if (_w.Phase == Phase.Prep && !_w.Saved)
            {
                Storage.Save("run.json", _w.ToSave());
                _w.Saved = true;
            }
            if (_sel != null && !_w.Units.Contains(_sel)) _sel = null;
        }

        void Step(float simDt)
        {
            _acc += simDt;
            int guard = 0;
            while (_acc >= World.Step && guard++ < 12)
            {
                _w.Tick();
                _acc -= World.Step;
            }
            if (guard >= 12) _acc = 0;
            View.Consume(_w);
        }

        void FinishRun()
        {
            var p = G.Profile;
            p.RunsPlayed++;
            p.TotalKills += _w.Kills;
            string id = _w.HeroDef.Id;
            p.BestScore.TryGetValue(id, out long best);
            bool nb = _w.Score > best;
            if (nb) p.BestScore[id] = _w.Score;
            p.BestWave.TryGetValue(id, out int bw);
            if (_w.WavesCleared > bw) p.BestWave[id] = _w.WavesCleared;
            Storage.Save("profile.json", p);
            Storage.Delete("run.json");
            G.Goto(new GameOverScene(_w, Math.Max(best, _w.Score), nb), 1.0f);
        }

        void HandleKeys()
        {
            if (Input.Pressed(Keys.F1)) _debug = !_debug;
#if DEBUG
            if (Input.Pressed(Keys.F5)) { _w.Dm += 1000; _w.Scrap += 200; _w.Plasma += 100; _w.Relic += 10; }
            if (Input.Pressed(Keys.F6)) _w.WavesCleared += 5;
#endif
            if (Input.Back)
            {
                if (_confirmAbandon) _confirmAbandon = false;
                else if (_mode != Mode.None) CancelMode();
                else if (_upgrades) _upgrades = false;
                else if (_sel != null) _sel = null;
                else { _paused = !_paused; AudioManager.Duck = _paused ? 0.4f : 1f; }
                return;
            }
            if (_paused) return;
            if (Input.Pressed(Keys.U)) { _upgrades = !_upgrades; CancelMode(); AudioManager.Play("click"); }
            if (_upgrades) return;
            for (int i = 0; i < 5; i++)
                if (Input.Pressed(Keys.D1 + i) || Input.Pressed(Keys.NumPad1 + i)) SelectSlot(i);
            if (Input.Pressed(Keys.Q)) BeginCast(0);
            if (Input.Pressed(Keys.E)) BeginCast(1);
            if (Input.Pressed(Keys.Space)) CallWave();
            if (Input.Pressed(Keys.Tab)) { _speed = _speed >= 3 ? 1 : _speed + 1; AudioManager.Play("click"); }
            if (Input.Pressed(Keys.P)) TogglePauseTime();
            if (_sel != null)
            {
                if (Input.Pressed(Keys.Delete) || Input.Pressed(Keys.S)) SellSelected();
                if (Input.Pressed(Keys.M)) BeginMove();
                if (Input.Pressed(Keys.T)) CycleTarget();
            }
        }

        void TogglePauseTime()
        {
            if (_speed == 0) _speed = Math.Max(1, _speedBeforePause);
            else { _speedBeforePause = _speed; _speed = 0; }
            AudioManager.Play("click");
        }

        void CancelMode() { _mode = Mode.None; _slot = -1; }

        void SelectSlot(int i)
        {
            var def = GameData.Unit(_w.HeroDef.Index, i + 1);
            if (def.Tier > _w.MaxUnitTier) { Toast($"{def.Name} NEEDS TOWN HALL {GameData.Roman[World.TierStage(def.Tier)]}"); return; }
            if (_mode == Mode.Place && _slot == i) { CancelMode(); return; }
            _mode = Mode.Place; _slot = i; _sel = null;
            AudioManager.Play("click");
        }

        void BeginCast(int slot)
        {
            var r = _w.CanCast(slot);
            if (r != null) { Toast(r); return; }
            _mode = Mode.Cast; _castSlot = slot;
            AudioManager.Play("click");
        }

        void BeginMove()
        {
            if (_sel == null) return;
            if (_w.Phase == Phase.Wave && _w.HeroEnergy < _w.MoveCost) { Toast($"MOVING MID-WAVE NEEDS {(int)_w.MoveCost} ENERGY"); return; }
            _mode = Mode.Move;
        }

        void SellSelected()
        {
            if (_sel == null) return;
            _w.Sell(_sel);
            _sel = null;
        }

        void CycleTarget()
        {
            if (_sel == null) return;
            _sel.Mode = (TargetMode)(((int)_sel.Mode + 1) % 4);
            AudioManager.Play("click");
        }

        void CallWave()
        {
            if (_w.Phase == Phase.Prep) { _w.StartWave(true); return; }
            if (_w.Phase == Phase.Wave)
            {
                if (_w.HeroEnergy < GameData.CallWaveEnergy) Toast($"CALLING A WAVE MID-FIGHT NEEDS {(int)GameData.CallWaveEnergy} ENERGY");
                else _w.StartWave(true);
            }
        }

        void HandleMapMouse()
        {
            if (Input.RightPressed) { if (_mode != Mode.None) CancelMode(); else _sel = null; }
            if (!MouseOnMap) return;
            if (!Input.Click) return;
            var mp = MouseMap;
            switch (_mode)
            {
                case Mode.Place:
                {
                    var def = GameData.Unit(_w.HeroDef.Index, _slot + 1);
                    var cells = _w.FootprintAt(def.Footprint, mp, out var why);
                    var r = why ?? _w.CanPlace(def, cells);
                    if (r != null) { Toast(r); break; }
                    _w.Place(def, cells);
                    bool keep = Input.Down(Keys.LeftShift) || Input.Down(Keys.RightShift) || _w.CanAfford(_w.UnitCost(def));
                    if (!keep) CancelMode();
                    break;
                }
                case Mode.Move:
                {
                    var cells = _w.FootprintAt(_sel.Def.Footprint, mp, out var why, _sel);
                    var r = why ?? _w.CanMove(_sel, cells);
                    if (r != null) { Toast(r); break; }
                    _w.Move(_sel, cells);
                    CancelMode();
                    break;
                }
                case Mode.Cast:
                    if (_w.Cast(_castSlot, mp)) CancelMode();
                    else { Toast(_w.CanCast(_castSlot) ?? "CANNOT CAST"); CancelMode(); }
                    break;
                default:
                {
                    var u = _w.UnitAtCell((int)MathF.Floor(mp.X / 16), (int)MathF.Floor(mp.Y / 16));
                    _sel = u;
                    if (u != null) AudioManager.Play("click");
                    break;
                }
            }
            Input.Consume();
        }

        // ------------------------------------------------------------------ scripted tour hooks
        public void DebugAutoBuild()
        {
            _w.Dm += 1500; _w.Scrap += 300;
            foreach (var b in _w.Map.Blocks)
            {
                if (!_w.BlockOpen(b) || b.Unit >= 0) continue;
                for (int t = _w.MaxUnitTier; t >= 1; t--)
                {
                    var def = GameData.Unit(_w.HeroDef.Index, t);
                    var cells = _w.FootprintAt(def.Footprint, new Vector2(b.X * 16 + 8, b.Y * 16 + 8), out var why);
                    if (why == null && _w.Place(def, cells) != null) break;
                }
            }
        }
        public void DebugStart(int speed) { _w.StartWave(true); _speed = speed; }
        public void DebugUpgrades() { _upgrades = !_upgrades; _upTab = UpTab.Core; _upSel = "evolve"; }
        public void DebugCast()
        {
            _w.HeroMana = _w.HeroMaxMana;
            Enemy best = null;
            foreach (var e in _w.Enemies) if (best == null || e.Dist > best.Dist) best = e;
            _w.Cast(0, best?.Pos ?? _w.Map.HeroPost);
        }

        // ------------------------------------------------------------------ draw
        public override void Draw(SpriteBatch sb)
        {
            var V = View;
            var shake = G.ShakeOffset;
            sb.Begin(samplerState: SamplerState.PointClamp, transformMatrix: Matrix.CreateTranslation(shake.X, shake.Y, 0));
            Gfx.Rect(0, 0, 640, 360, Pal.Void0);
            V.DrawMap(_w);
            DrawRanges();
            V.DrawEntities(_w, _sel);
            DrawGhost();
            if (V.LeakFlash > 0) Gfx.Rect(MapRect, Pal.Blood2 * (V.LeakFlash * 0.5f));
            DrawMapVignette();
            sb.End();

            sb.Begin(samplerState: SamplerState.PointClamp);
            DrawBossBar();
            DrawBanners();
            DrawTopBar();
            DrawSidebar();
            DrawBottomBar();
            if (_toastT > 0) Gfx.TextC(_toast, 256, 280, Pal.Bad * MathF.Min(1, _toastT * 2));
            if (_upgrades) DrawUpgrades();
            if (_paused) DrawPause();
            if (_debug) DrawDebug();
            if (_w.GameOver)
            {
                float k = MathF.Min(1, _overT / 2.5f);
                Gfx.Rect(0, 0, 640, 360, Pal.Blood0 * (k * 0.6f));
                Gfx.TextC("THE GATE HAS FALLEN", 256, 140, Pal.Bad * k, 2);
            }
            sb.End();
        }

        void DrawMapVignette()
        {
            for (int i = 0; i < 4; i++)
            {
                float a = 0.22f * (1 - i / 4f);
                Gfx.Rect(0, WorldView.OY + 288 - (i + 1) * 3, 512, 3, Pal.Void0 * a);
                Gfx.Rect(i * 3, WorldView.OY, 3, 288, Pal.Void0 * a);
                Gfx.Rect(512 - (i + 1) * 3, WorldView.OY, 3, 288, Pal.Void0 * a);
            }
        }

        void DrawRanges()
        {
            if (G.Settings.AlwaysShowRanges)
                foreach (var u in _w.Units)
                    if (!u.Downed) Gfx.DottedRing(WorldView.ToScreen(u.Pos), u.Def.Range * 16 * _w.UnitRangeMult, Pal.Iron1 * 0.5f, 0, 6);
            if (_sel != null)
                Gfx.DottedRing(WorldView.ToScreen(_sel.Pos), _sel.Def.Range * 16 * _w.UnitRangeMult, Pal.Bronze4, _t * 0.4f);
            else if (_mode == Mode.None && MouseOnMap)
            {
                var mp = MouseMap;
                var u = _w.UnitAtCell((int)MathF.Floor(mp.X / 16), (int)MathF.Floor(mp.Y / 16));
                if (u != null) Gfx.DottedRing(WorldView.ToScreen(u.Pos), u.Def.Range * 16 * _w.UnitRangeMult, Pal.Bronze3 * 0.7f, _t * 0.4f);
                else if (Vector2.Distance(mp, _w.Map.HeroPost + new Vector2(0, -10)) < 14) Gfx.DottedRing(WorldView.ToScreen(_w.Map.HeroPost), _w.HeroRange, Pal.HeroText(_w.HeroDef.Index) * 0.7f, _t * 0.4f);
            }
        }

        void DrawGhost()
        {
            if (!MouseOnMap) return;
            var mp = MouseMap;
            if (_mode == Mode.Place || _mode == Mode.Move)
            {
                var def = _mode == Mode.Place ? GameData.Unit(_w.HeroDef.Index, _slot + 1) : _sel.Def;
                var cells = _w.FootprintAt(def.Footprint, mp, out var why, _mode == Mode.Move ? _sel : null);
                string r = why ?? (_mode == Mode.Place ? _w.CanPlace(def, cells) : _w.CanMove(_sel, cells));
                bool ok = r == null;
                var col = ok ? Pal.Bronze4 : Pal.Bad;
                Vector2 c = Vector2.Zero; float maxY = 0;
                if (cells.Count > 0)
                {
                    int minX = int.MaxValue, minY = int.MaxValue, maxX = 0, maxYc = 0;
                    foreach (var b in cells) { minX = Math.Min(minX, b.X); minY = Math.Min(minY, b.Y); maxX = Math.Max(maxX, b.X); maxYc = Math.Max(maxYc, b.Y); }
                    var rect = new Rectangle(minX * 16, minY * 16 + WorldView.OY, (maxX - minX + 1) * 16, (maxYc - minY + 1) * 16);
                    if (cells.Count < def.Footprint) rect = new Rectangle((int)MathF.Floor(mp.X / 16) * 16, (int)MathF.Floor(mp.Y / 16) * 16 + WorldView.OY, def.Footprint >= 2 ? 32 : 16, def.Footprint == 4 ? 32 : 16);
                    Gfx.Rect(rect, col * 0.18f);
                    Gfx.RectOutline(rect, col);
                    c = new Vector2(rect.Center.X, rect.Center.Y);
                    maxY = rect.Bottom - 2;
                }
                else
                {
                    var rect = new Rectangle((int)MathF.Floor(mp.X / 16) * 16, (int)MathF.Floor(mp.Y / 16) * 16 + WorldView.OY, 16, 16);
                    Gfx.RectOutline(rect, col);
                    c = new Vector2(rect.Center.X, rect.Center.Y); maxY = rect.Bottom - 2;
                }
                var tex = Assets.Get(def.Tex);
                Gfx.SB.Draw(tex, new Vector2(c.X, maxY), null, Color.White * 0.65f, 0, new Vector2(tex.Width / 2f, tex.Height), 1, SpriteEffects.None, 0);
                Gfx.DottedRing(c, def.Range * 16 * _w.UnitRangeMult, col * 0.9f, _t * 0.5f);
                if (!ok) Gfx.TinyC(r, (int)c.X, (int)maxY + 4, Pal.Bad);
            }
            else if (_mode == Mode.Cast)
            {
                var sp = WorldView.ToScreen(mp);
                float r = _w.SpellRadius(_castSlot);
                var def = _w.SpellOf(_castSlot);
                var col = Pal.HeroText(_w.HeroDef.Index);
                if (def.Crescent)
                {
                    for (int i = 0; i < 48; i++)
                    {
                        float a = i * MathF.PI * 2 / 48 + _t * 0.5f;
                        Gfx.Rect((int)(sp.X + MathF.Cos(a) * r), (int)(sp.Y + MathF.Sin(a) * r * 0.6f), 1, 1, col);
                    }
                }
                else
                {
                    Gfx.Circle(sp, r, col * 0.12f);
                    Gfx.DottedRing(sp, r, col, _t * 0.6f, 3);
                }
                Gfx.Rect((int)sp.X - 3, (int)sp.Y, 7, 1, col);
                Gfx.Rect((int)sp.X, (int)sp.Y - 3, 1, 7, col);
            }
        }

        void DrawBanners()
        {
            var V = View;
            int y = 40;
            foreach (var b in V.Banners)
            {
                float a = MathF.Min(1, MathF.Min(b.t * 4, (b.dur - b.t) * 2));
                int w = Gfx.Measure(b.text) + 30;
                Gfx.Rect(256 - w / 2, y - 4, w, 15, Pal.Void0 * 0.7f * a);
                Gfx.Rect(256 - w / 2, y - 4, w, 1, Pal.Bronze2 * a);
                Gfx.Rect(256 - w / 2, y + 10, w, 1, Pal.Bronze2 * a);
                Gfx.TextC(b.text, 256, y, b.c * a);
                y += 18;
            }
            if (V.DepthCard.HasValue)
            {
                var d = V.DepthCard.Value;
                float a = MathF.Min(1, MathF.Min(d.t * 2, (4 - d.t)));
                Gfx.Rect(0, 120, 512, 44, Pal.Void0 * 0.75f * a);
                Gfx.TinyC("THE RUN DESCENDS", 256, 128, Pal.Bone0 * a);
                Gfx.TextC(d.name, 256, 140, Pal.DmText * a, 2);
            }
            // tutorial tips for the first waves
            if (G.Settings.ShowTips && _w.Wave <= 4 && !_upgrades && !_paused)
            {
                string tip = null;
                if (_w.Phase == Phase.Prep && _w.Wave == 1)
                    tip = _w.Units.Count == 0 ? "PICK A UNIT WITH 1-5, THEN CLICK A BRONZE BUILD BLOCK" : "PRESS SPACE TO CALL THE WAVE EARLY FOR BONUS SCORE";
                else if (_w.Wave == 1) tip = "YOUR HERO FIGHTS BELOW THE GATE. PRESS Q AND CLICK TO CAST";
                else if (_w.Wave == 2 && _w.Phase == Phase.Prep) tip = "BIG UNITS NEED 2 OR 4 BLOCKS. LOCKED BLOCKS OPEN WITH THE TOWN HALL";
                else if (_w.Wave == 3 && _w.Phase == Phase.Prep) tip = "PRESS U TO EVOLVE THE TOWN HALL AND UNLOCK NEW UNITS";
                else if (_w.Wave == 4 && _w.Phase == Phase.Prep) tip = "THE LEFT FRONT OPENS THIS WAVE - DEFEND TWO LANES";
                if (tip != null)
                {
                    int w = Gfx.MeasureTiny(tip) + 16;
                    Gfx.Rect(256 - w / 2, 290, w, 11, Pal.Void0 * 0.75f);
                    Gfx.TinyC(tip, 256, 293, Pal.Bronze4 * (0.75f + 0.25f * MathF.Sin(_t * 3)));
                }
            }
        }

        void DrawBossBar()
        {
            var b = _w.ActiveBoss;
            if (b == null) return;
            var frame = Assets.Get("enemies/boss_bar_empty_frame");
            int x = 256 - 120, y = 268;
            var fill = new Rectangle(x + 34, y + 10, 200, 12);
            Gfx.Rect(fill, Pal.Void0);
            float f = MathHelper.Clamp(b.Hp / b.MaxHp, 0, 1), tr = MathHelper.Clamp(b.TrailHp / b.MaxHp, 0, 1);
            var c1 = b.Enraged ? Pal.Dm3 : Pal.Blood3;
            var c0 = b.Enraged ? Pal.Dm2 : Pal.Blood2;
            Gfx.Rect(fill.X, fill.Y, (int)(fill.Width * tr), fill.Height, (b.Enraged ? Pal.Dm1 : Pal.Blood1));
            for (int yy = fill.Y; yy < fill.Bottom; yy += 2) Gfx.Rect(fill.X + (int)(fill.Width * f), yy, (int)(fill.Width * (tr - f)), 1, Pal.Void0 * 0.5f);
            int fw = (int)(fill.Width * f);
            Gfx.Rect(fill.X, fill.Y, fw, fill.Height, c0);
            for (int i = 0; i < fw; i += 8) Gfx.Rect(fill.X + i, fill.Y + 1, 4, fill.Height / 2, c1);
            Gfx.SB.Draw(frame, new Vector2(x, y), Color.White);
            Gfx.Rect(fill.X + (int)(fill.Width * 0.66f), fill.Y - 2, 1, fill.Height + 4, Pal.Bronze4);
            Gfx.Rect(fill.X + (int)(fill.Width * 0.33f), fill.Y - 2, 1, fill.Height + 4, Pal.Bronze4);
            string name = b.Def.Name;
            int nw = Gfx.Measure(name) + 12;
            Gfx.Rect(256 - nw / 2, y - 10, nw, 11, Pal.Void0);
            Gfx.RectOutline(new Rectangle(256 - nw / 2, y - 10, nw, 11), b.Enraged ? Pal.Dm3 : Pal.Iron2);
            Gfx.TextC(name, 256, y - 8, b.Enraged ? Pal.DmText : Pal.Bone2);
            if (b.Enraged) { Gfx.Rect(x + 11, y + 13, 3, 2, Pal.Dm3); Gfx.Rect(x + 19, y + 13, 3, 2, Pal.Dm3); }
        }
    }
}
