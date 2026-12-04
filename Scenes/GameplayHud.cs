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
    public sealed partial class GameplayScene
    {
        string _tooltip;

        // ------------------------------------------------------------------ top bar
        void DrawTopBar()
        {
            var r = new Rectangle(0, 0, 512, 18);
            Ui.Plate(r);
            Gfx.NineSlice(Ui.Light, r, 3);

            // hero level / xp
            var lv = new Rectangle(4, 3, 104, 12);
            Gfx.Rect(lv, Pal.Void0);
            Gfx.RectOutline(lv, Pal.Iron1);
            Gfx.Rect(lv.X + 1, lv.Y + 1, 30, 10, Pal.Dm0);
            Gfx.Tiny($"LV {_w.HeroLevel}", lv.X + 4, lv.Y + 4, Pal.DmText);
            Gfx.Rect(lv.X + 31, lv.Y + 1, 1, 10, Pal.Bronze3);
            Gfx.FacetBar(new Rectangle(lv.X + 34, lv.Y + 3, 66, 6), _w.HeroXp / (float)_w.XpNeed, Pal.Dm1, Pal.Dm2, Pal.Dm3, Pal.Void1);
            if (Input.Hover(lv)) _tooltip = $"HERO LEVEL {_w.HeroLevel}: {_w.HeroXp}/{_w.XpNeed} XP. LEVELS RAISE HERO DAMAGE, HP, MANA AND SPELL POWER.";

            // wave counter
            var wr = new Rectangle(112, 3, 120, 12);
            Gfx.Rect(wr, Pal.Void0);
            Gfx.RectOutline(wr, Pal.Iron1);
            Skull(wr.X + 4, wr.Y + 3);
            Gfx.Tiny("WAVE", wr.X + 14, wr.Y + 4, Pal.Bone1);
            Gfx.Tiny(_w.Wave.ToString("00"), wr.X + 36, wr.Y + 4, Pal.Bad);
            Gfx.Tiny($"D{_w.Depth}", wr.X + 50, wr.Y + 4, Pal.DmText);
            // pips: progress to the next boss
            int into = (_w.Wave - 1) % 10;
            for (int i = 0; i < 10; i++) Gfx.Rect(wr.X + 66 + i * 5, wr.Y + 4, 3, 5, i < into ? Pal.Blood3 : i == 9 ? Pal.Dm2 : Pal.Void3);
            if (Input.Hover(wr)) _tooltip = $"WAVE {_w.Wave}, DEPTH {_w.Depth}. A BOSS RISES EVERY 10TH WAVE ({10 - into} TO GO).";

            // time & score
            var ts = new Rectangle(236, 3, 132, 12);
            Gfx.Rect(ts, Pal.Void0);
            Gfx.RectOutline(ts, Pal.Iron1);
            Hourglass(ts.X + 4, ts.Y + 3);
            int sec = (int)_w.Time;
            Gfx.Tiny($"{sec / 60:00}:{sec % 60:00}", ts.X + 12, ts.Y + 4, Pal.Bone1);
            Gfx.Rect(ts.X + 40, ts.Y + 2, 1, 8, Pal.Iron2);
            Star(ts.X + 45, ts.Y + 3);
            Gfx.Tiny(Math.Min(_w.Score, 9999999).ToString("0000000"), ts.X + 54, ts.Y + 4, Pal.Bronze4);
            if (_w.ScoreMult > 1.01f) Gfx.TinyR($"X{_w.ScoreMult:0.0}", ts.Right - 3, ts.Y + 4, Pal.Good);
            if (Input.Hover(ts)) _tooltip = $"CLEAN WAVE STREAK {_w.CleanStreak}: SCORE X{_w.StreakMult:0.0}{(_w.Stage >= 9 ? " (ASCENDED X2)" : "")}";

            // gate hp
            var gr = new Rectangle(372, 3, 136, 12);
            Gfx.Rect(gr, Pal.Void0);
            Gfx.RectOutline(gr, Pal.Iron1);
            Gfx.SB.Draw(Assets.Get("ui/08_health_bar_full"), new Rectangle(gr.X + 1, gr.Y, 12, 12), new Rectangle(0, 0, 12, 12), Color.White);
            Gfx.Tiny("GATE", gr.X + 16, gr.Y + 4, Pal.Bone1);
            Gfx.FacetBar(new Rectangle(gr.X + 36, gr.Y + 3, 60, 6), _w.GateHp / _w.GateMaxHp, Pal.Blood1, Pal.Blood2, Pal.Blood3, Pal.Void1);
            Gfx.TinyR($"{(int)MathF.Ceiling(_w.GateHp)}/{(int)_w.GateMaxHp}", gr.Right - 3, gr.Y + 4, _w.GateHp < _w.GateMaxHp * 0.3f ? Pal.Bad : Pal.Bone2);
            if (Input.Hover(gr)) _tooltip = "GATE HP. A LEAKED MINION COSTS 1, A LARGE ONE 3, A BOSS EVERYTHING.";
        }

        static void Skull(int x, int y)
        {
            Gfx.Rect(x + 1, y, 4, 1, Pal.Bone2); Gfx.Rect(x, y + 1, 6, 3, Pal.Bone2);
            Gfx.Rect(x + 1, y + 2, 1, 1, Pal.Void0); Gfx.Rect(x + 4, y + 2, 1, 1, Pal.Void0);
            Gfx.Rect(x + 1, y + 4, 4, 1, Pal.Bone1);
        }
        static void Hourglass(int x, int y)
        {
            Gfx.Rect(x, y, 5, 1, Pal.Bronze3); Gfx.Rect(x + 1, y + 1, 3, 1, Pal.Bronze3); Gfx.Rect(x + 2, y + 2, 1, 1, Pal.Bronze3);
            Gfx.Rect(x + 1, y + 3, 3, 1, Pal.Bronze3); Gfx.Rect(x, y + 4, 5, 1, Pal.Bronze3);
        }
        static void Star(int x, int y)
        {
            Gfx.Rect(x + 2, y, 1, 5, Pal.Bronze4); Gfx.Rect(x, y + 1, 5, 2, Pal.Bronze4); Gfx.Rect(x + 1, y + 3, 1, 2, Pal.Bronze4); Gfx.Rect(x + 3, y + 3, 1, 2, Pal.Bronze4);
        }

        // ------------------------------------------------------------------ sidebar
        void DrawSidebar()
        {
            var r = new Rectangle(512, 0, 128, 306);
            Ui.Plate(r);
            Gfx.NineSlice(Ui.Heavy, r, 4);
            int hi = _w.HeroDef.Index;

            // portrait
            var port = Assets.Get(Portraits[hi]);
            var pr = new Rectangle(517, 5, 54, 84);
            Gfx.SB.Draw(port, pr, _w.HeroAlive ? Color.White : Color.White * 0.4f);
            if (!_w.HeroAlive) Gfx.TextC(((int)MathF.Ceiling(_w.HeroDownT)).ToString(), pr.Center.X, pr.Center.Y, Pal.Bad, 2);
            if (Input.Hover(pr)) _tooltip = $"{_w.HeroDef.Name} - {_w.HeroDef.AttackName}: {(int)_w.HeroDamage} DMG. {_w.HeroDef.Passive}";

            // bars
            Bar(574, 6, "ui/08_health_bar_full", _w.HeroHp / _w.HeroMaxHp, Pal.Blood1, Pal.Blood2, Pal.Blood3, $"HERO HP {(int)_w.HeroHp}/{(int)_w.HeroMaxHp}. BOSSES AND DIVING WISPS CAN DOWN THE HERO FOR 10 S.");
            Bar(574, 20, "ui/09_mana_bar_full", _w.HeroMana / _w.HeroMaxMana, Pal.Mana1, Pal.Mana2, Pal.Mana3, $"MANA {(int)_w.HeroMana}/{(int)_w.HeroMaxMana} (+{_w.HeroManaRegen:0.#}/S). SPELLS COST 85-120.");
            Bar(574, 34, "ui/10_energy_bar_full", _w.HeroEnergy / _w.HeroMaxEnergy, Pal.En1, Pal.En2, Pal.En3, $"ENERGY {(int)_w.HeroEnergy}/{(int)_w.HeroMaxEnergy}. +2 PER KILL. {(int)_w.MoveCost} MOVES A UNIT MID-WAVE, 50 CALLS THE NEXT WAVE EARLY.");
            Gfx.Tiny(_w.HeroDef.Name, 574, 50, Pal.HeroText(hi));
            Gfx.Tiny($"LV {_w.HeroLevel}", 574, 58, Pal.DmText);
            var badge = Assets.Get($"townhall/townhall_badge_{_w.Stage}");
            Gfx.SB.Draw(badge, new Vector2(598, 57), Color.White);
            Gfx.Tiny("STREAK", 574, 68, Pal.Bone0);
            Gfx.TinyR($"{_w.CleanStreak}", 634, 68, _w.CleanStreak > 0 ? Pal.Good : Pal.Bone0);
            Gfx.Tiny("UNITS", 574, 76, Pal.Bone0);
            Gfx.TinyR($"{_w.Units.Count}", 634, 76, Pal.Bone1);

            // resources
            string[] names = { "DARK MATTER", "SCRAP", "PLASMA", "RELICS" };
            int[] vals = { _w.Dm, _w.Scrap, _w.Plasma, _w.Relic };
            string[] tips =
            {
                "DARK MATTER: EVERY KILL AND WAVE CLEAR. SPENT ON UNITS, EVOLVING AND CORE UPGRADES.",
                "SCRAP: LARGE MINIONS, SCRAP GHOULS AND WAVE CLEARS. SPENT ON TIER 3+ UNITS AND UNIT UPGRADES.",
                "PLASMA: WAVES WITH ZERO LEAKS. SPENT ON SPELL AND HERO UPGRADES.",
                "RELICS: BOSSES (AND RARELY LARGE MINIONS). GATE THE BIG EVOLUTIONS AND TIER 5 UNITS.",
            };
            for (int i = 0; i < 4; i++)
            {
                var rr = new Rectangle(517, 94 + i * 19, 118, 17);
                Gfx.Rect(rr, Pal.Void1);
                Gfx.RectOutline(rr, Pal.Iron0);
                Gfx.Rect(rr.X + 1, rr.Y + 1, 15, 15, Pal.Void0);
                Gfx.SB.Draw(Ui.ResIcon(i), new Vector2(rr.X + 4, rr.Y + 4), Color.White);
                Gfx.Tiny(names[i], rr.X + 20, rr.Y + 3, Pal.Bone0);
                Gfx.TinyR(vals[i].ToString("0000"), rr.Right - 3, rr.Y + 10, Ui.ResColor[i]);
                if (Input.Hover(rr)) _tooltip = tips[i];
            }

            DrawWavePanel();
        }

        void Bar(int x, int y, string socket, float frac, Color d, Color m, Color l, string tip)
        {
            Gfx.SB.Draw(Assets.Get(socket), new Rectangle(x, y, 12, 12), new Rectangle(0, 0, 12, 12), Color.White);
            var br = new Rectangle(x + 13, y + 1, 48, 10);
            Gfx.Rect(br, Pal.Void0);
            Gfx.RectOutline(br, Pal.Iron1);
            Gfx.FacetBar(new Rectangle(br.X + 2, br.Y + 2, br.Width - 4, 6), frac, d, m, l, Pal.Void1);
            if (Input.Hover(new Rectangle(x, y, 61, 12))) _tooltip = tip;
        }

        void DrawWavePanel()
        {
            var r = new Rectangle(517, 172, 118, 129);
            Gfx.Rect(r, Pal.Void1);
            Gfx.RectOutline(r, Pal.Iron0);
            var plan = _w.NextPlan;
            int y = r.Y + 4;
            if (_w.Phase == Phase.Prep)
            {
                Gfx.Tiny(plan.Boss ? $"BOSS WAVE {plan.Wave}" : $"NEXT: WAVE {plan.Wave}", r.X + 4, y, plan.Boss ? Pal.Bad : Pal.Bone2);
                y += 8;
                Ui.ProgressBar(new Rectangle(r.X + 4, y, r.Width - 8, 7), _w.PrepTimer / _w.PrepTotal, _t);
                Gfx.TinyR($"{(int)MathF.Ceiling(_w.PrepTimer)}S", r.Right - 4, y + 9, Pal.Bone1);
            }
            else
            {
                int left = _w.Enemies.Count + _w.PendingSpawns;
                Gfx.Tiny($"WAVE {_w.Wave}", r.X + 4, y, Pal.Bad);
                y += 8;
                Gfx.Tiny($"{left} DEVIANTS LEFT", r.X + 4, y, Pal.Bone1);
                y += 1;
            }
            y = r.Y + 30;
            // fronts
            string[] fn = { "L", "R", "B" };
            Gfx.Tiny("FRONTS", r.X + 4, y, Pal.Bone0);
            for (int f = 0; f < 3; f++)
            {
                var fr = new Rectangle(r.X + 40 + f * 14, y - 2, 11, 9);
                bool open = plan.Open[f];
                bool surge = plan.Surge == f;
                Gfx.Rect(fr, surge ? Pal.Dm2 : open ? Pal.Bronze1 : Pal.Void0);
                Gfx.RectOutline(fr, surge ? Pal.Dm3 : open ? Pal.Bronze3 : Pal.Iron0);
                Gfx.TinyC(fn[f], fr.Center.X, fr.Y + 2, open ? Pal.Bone2 : Pal.Iron1);
            }
            if (plan.Surge >= 0) Gfx.Tiny("SURGE", r.X + 86, y, Pal.DmText);
            y += 12;
            // composition preview
            int col = 0;
            foreach (var kv in plan.Counts)
            {
                var tex = Assets.Get("enemies/" + kv.Key.Tex);
                int x = r.X + 4 + col * 58;
                float s = kv.Key.Tier == EnemyTier.Boss ? 0.33f : kv.Key.Tier == EnemyTier.Large ? 0.6f : 0.85f;
                Gfx.SB.Draw(tex, new Vector2(x + 8, y + 16), null, Color.White, 0, new Vector2(tex.Width / 2f, tex.Height), s, SpriteEffects.None, 0);
                Gfx.Tiny($"X{kv.Value}", x + 18, y + 8, kv.Key.Tier == EnemyTier.Boss ? Pal.Bad : Pal.Bone1);
                var hr = new Rectangle(x, y, 56, 18);
                if (Input.Hover(hr)) _tooltip = $"{kv.Key.Name}: {kv.Key.Desc}{(kv.Key.Flying ? " FLYING." : "")}";
                col++;
                if (col == 2) { col = 0; y += 19; }
                if (y > r.Bottom - 46) break;
            }

            // buttons
            int by = r.Bottom - 38;
            string call = _w.Phase == Phase.Prep ? "CALL WAVE" : "CALL NEXT (50 EN)";
            if (Ui.Button(new Rectangle(r.X + 4, by, r.Width - 8, 15), call, _w.Phase == Phase.Prep || _w.HeroEnergy >= GameData.CallWaveEnergy, _w.Phase == Phase.Prep && (int)(_t * 2) % 2 == 0 && _w.PrepTimer < 6, true)) CallWave();
            if (Input.Hover(new Rectangle(r.X + 4, by, r.Width - 8, 15)))
                _tooltip = _w.Phase == Phase.Prep ? $"SPACE: START NOW. EARLY BONUS {5 * (int)MathF.Ceiling(_w.PrepTimer) * _w.Wave} SCORE." : "SPACE: STACK THE NEXT WAVE ON TOP FOR 50 ENERGY AND BONUS SCORE.";
            by += 18;
            string[] sp = { "II", "1X", "2X", "3X" };
            for (int i = 0; i < 4; i++)
                if (Ui.Button(new Rectangle(r.X + 4 + i * 28, by, 26, 15), sp[i], true, _speed == i, true))
                {
                    if (i == 0) TogglePauseTime(); else _speed = i;
                }
            if (Input.Hover(new Rectangle(r.X + 4, by, 110, 15))) _tooltip = "GAME SPEED (TAB). II PAUSES TIME (P) - YOU CAN STILL BUILD AND AIM.";
        }

        // ------------------------------------------------------------------ bottom bar
        void DrawBottomBar()
        {
            var r = new Rectangle(0, 306, 640, 54);
            Ui.Plate(r);
            Gfx.NineSlice(Ui.Heavy, r, 4);
            _tooltip ??= null;

            // upgrade button
            var ur = new Rectangle(8, 309, 64, 40);
            bool uh = Input.Hover(ur);
            var utex = Assets.Get(uh && Input.LeftDown ? "ui/13_upgrade_btn_pressed" : uh ? "ui/13_upgrade_btn_hover" : "ui/13_upgrade_btn_normal");
            Gfx.SB.Draw(utex, ur, Color.White);
            bool evolveReady = _w.CanEvolve(out _);
            if (evolveReady) Gfx.RectOutline(new Rectangle(ur.X - 1, ur.Y - 1, ur.Width + 2, ur.Height + 2), Pal.DmText * (0.5f + 0.5f * MathF.Sin(_t * 5)));
            Gfx.TinyC("U", ur.Center.X, 351, Pal.Iron3);
            if (uh)
            {
                _tooltip = evolveReady ? "UPGRADES (U) - THE TOWN HALL CAN EVOLVE!" : "UPGRADES (U): EVOLVE THE TOWN HALL AND BUY GLOBAL UPGRADES.";
                if (Input.Click) { Input.Consume(); _upgrades = !_upgrades; CancelMode(); AudioManager.Play("click"); }
            }

            // unit slots
            var hoverDef = (UnitDef)null;
            for (int i = 0; i < 5; i++)
            {
                var def = GameData.Unit(_w.HeroDef.Index, i + 1);
                var sr = new Rectangle(84 + i * 48, 309, 40, 40);
                bool locked = def.Tier > _w.MaxUnitTier;
                bool sel = _mode == Mode.Place && _slot == i;
                Gfx.SB.Draw(Assets.Get(locked ? "ui/14_unit_slot_locked" : sel ? "ui/14_unit_slot_selected" : "ui/14_unit_slot_empty"), sr, Color.White);
                if (!locked)
                {
                    var tex = Assets.Get(def.Tex);
                    bool afford = _w.CanAfford(_w.UnitCost(def));
                    Gfx.SB.Draw(tex, new Vector2(sr.Center.X, sr.Bottom - 5), null, afford ? Color.White : Color.White * 0.45f, 0, new Vector2(tex.Width / 2f, tex.Height), 1, SpriteEffects.None, 0);
                }
                // key tab
                Gfx.Rect(sr.X + 3, sr.Bottom - 10, 7, 7, Pal.Iron2);
                Gfx.Tiny((i + 1).ToString(), sr.X + 5, sr.Bottom - 9, Pal.Bone2, false);
                if (def.Footprint > 1) Gfx.TinyR(def.Footprint == 2 ? "2B" : "4B", sr.Right - 3, sr.Y + 3, Pal.Iron3);
                if (locked) Gfx.TinyC("TH " + GameData.Roman[World.TierStage(def.Tier)], sr.Center.X, 351, Pal.Iron2);
                else
                {
                    var c = _w.UnitCost(def);
                    int w = Ui.CostTag(0, -100, c, _w);
                    Ui.CostTag(sr.Center.X - w / 2, 351, c, _w);
                }
                if (Input.Hover(sr))
                {
                    hoverDef = def;
                    if (Input.Click) { Input.Consume(); SelectSlot(i); }
                }
            }

            // spell slots
            for (int s = 0; s < 2; s++)
            {
                var def = _w.SpellOf(s);
                var sr = new Rectangle(334 + s * 46, 309, 40, 40);
                bool unlocked = _w.SpellUnlocked(s);
                bool ready = _w.CanCast(s) == null;
                var tex = Assets.Get($"spells/{def.Fx}_slot_{(ready || !unlocked ? "ready" : "cooldown")}");
                Gfx.SB.Draw(unlocked ? tex : Assets.Get("ui/15_spell_slot_empty"), sr, unlocked ? Color.White : Color.White * 0.6f);
                if (unlocked && !ready)
                {
                    // dithered radial sweep
                    float cdFrac = _w.SpellCd[s] > 0 ? _w.SpellCd[s] / (def.Cd * _w.SpellCdMult) : 0;
                    float manaFrac = 1 - _w.HeroMana / _w.SpellMana(s);
                    float frac = MathHelper.Clamp(MathF.Max(cdFrac, manaFrac), 0, 1);
                    var c = new Vector2(sr.Center.X, sr.Center.Y);
                    for (int yy = -15; yy <= 15; yy += 1)
                        for (int xx = -15; xx <= 15; xx += 1)
                        {
                            if (((xx + yy) & 1) != 0 || xx * xx + yy * yy > 225) continue;
                            float a = (MathF.Atan2(xx, -yy) / (MathF.PI * 2) + 1) % 1;
                            if (a < frac) Gfx.Rect((int)c.X + xx, (int)c.Y + yy, 1, 1, Pal.Dm1 * 0.85f);
                        }
                    if (_w.SpellCd[s] > 0) Gfx.TextC(((int)MathF.Ceiling(_w.SpellCd[s])).ToString(), sr.Center.X, sr.Center.Y - 3, Pal.Bone2);
                }
                if (!unlocked) Ui.Padlock(sr.Center.X - 2, sr.Center.Y - 4, Pal.Iron3);
                if (_mode == Mode.Cast && _castSlot == s) Gfx.RectOutline(new Rectangle(sr.X - 1, sr.Y - 1, 42, 42), Pal.Bronze4);
                Gfx.TinyC(unlocked ? $"{_w.SpellMana(s)} MANA" : "TH III", sr.Center.X, 351, unlocked ? (_w.HeroMana >= _w.SpellMana(s) ? Pal.Mana3 : Pal.Bad) : Pal.Iron2);
                if (Input.Hover(sr))
                {
                    _tooltip = $"{(s == 0 ? "Q" : "E")} {def.Name}: {def.Desc} {_w.SpellMana(s)} MANA, {def.Cd * _w.SpellCdMult:0.#}S CD, RADIUS {def.Radius * _w.SpellRadiusMult:0.#}.";
                    if (Input.Click) { Input.Consume(); BeginCast(s); }
                }
            }

            DrawInfoPanel(hoverDef);
        }

        void DrawInfoPanel(UnitDef hoverDef)
        {
            var r = new Rectangle(428, 309, 206, 46);
            Gfx.Rect(r, Pal.Void1);
            Gfx.NineSlice(Ui.Light, r, 3);
            int x = r.X + 5, y = r.Y + 5;

            if (hoverDef != null)
            {
                var d = hoverDef;
                Gfx.Tiny($"T{d.Tier} {d.Name}", x, y, Pal.HeroText(d.Hero));
                Gfx.TinyR($"{d.Footprint} BLOCK{(d.Footprint > 1 ? "S" : "")}", r.Right - 5, y, Pal.Iron3);
                float dps = d.Dmg * d.Rate * _w.UnitDmgMult * _w.UnitRateMult;
                Gfx.Tiny($"DMG {d.Dmg * _w.UnitDmgMult:0} X{d.Rate * _w.UnitRateMult:0.0}/S  RNG {d.Range * _w.UnitRangeMult:0.0}  HP {d.Hp * _w.UnitHpMult:0}{(d.Blocker > 0 ? $"  HOLD {d.Blocker}" : "")}", x, y + 8, Pal.Bone1);
                Gfx.Wrapped(d.Desc + (d.HitsAir ? "" : " GROUND ONLY."), x, y + 16, r.Width - 10, Pal.Bone0, true, 1);
                return;
            }
            if (_sel != null && _mode != Mode.Move)
            {
                var u = _sel;
                Gfx.Tiny($"T{u.Def.Tier} {u.Def.Name}", x, y, Pal.HeroText(u.Def.Hero));
                Gfx.TinyR(u.Downed ? "DOWNED" : $"HP {(int)u.Hp}/{(int)u.MaxHp}", r.Right - 5, y, u.Downed ? Pal.Bad : Pal.Good);
                Gfx.Tiny($"KILLS {u.Kills}  DMG DEALT {(int)u.Damage}", x, y + 8, Pal.Bone1);
                var sv = _w.SellValue(u);
                if (Ui.Button(new Rectangle(x, y + 19, 62, 15), $"SELL {sv.Dm}", true, false, true)) SellSelected();
                if (Ui.Button(new Rectangle(x + 66, y + 19, 50, 15), "MOVE", true, false, true)) BeginMove();
                if (Ui.Button(new Rectangle(x + 120, y + 19, 76, 15), u.Mode.ToString().ToUpper(), true, false, true)) CycleTarget();
                if (Input.Hover(new Rectangle(x + 120, y + 19, 76, 15))) _tooltip = "TARGET MODE (T): FIRST / STRONG / CLOSE / LAST";
                if (Input.Hover(new Rectangle(x + 66, y + 19, 50, 15))) _tooltip = _w.Phase == Phase.Wave ? $"MOVE (M): COSTS {(int)_w.MoveCost} ENERGY DURING A WAVE" : "MOVE (M): FREE BETWEEN WAVES";
                return;
            }
            if (_tooltip != null)
            {
                Gfx.Wrapped(_tooltip, x, y, r.Width - 10, Pal.Bone1, true, 2);
                _tooltip = null;
                return;
            }
            string hint = _mode switch
            {
                Mode.Place => "CLICK A BRONZE BLOCK TO BUILD. SHIFT KEEPS BUILDING. RIGHT CLICK CANCELS.",
                Mode.Move => "CLICK WHERE THE UNIT SHOULD GO. RIGHT CLICK CANCELS.",
                Mode.Cast => $"{_w.SpellOf(_castSlot).Name}: CLICK TO CAST ANYWHERE. RIGHT CLICK CANCELS.",
                _ => _w.Phase == Phase.Prep ? "PREPARE: BUILD, SELL, MOVE AND EVOLVE. SPACE STARTS THE WAVE." : "DEFEND! CLICK A UNIT TO INSPECT IT. Q / E CAST SPELLS.",
            };
            Gfx.Wrapped(hint, x, y, r.Width - 10, Pal.Bone0, true, 2);
        }

        // ------------------------------------------------------------------ upgrades & evolve overlay
        void DrawUpgrades()
        {
            Gfx.Rect(0, 0, 640, 360, Pal.Void0 * 0.65f);
            var p = new Rectangle(100, 52, 440, 248);
            Ui.Panel(p);
            Ui.TitlePlate(320, 45, "UPGRADES");
            var close = new Rectangle(p.Right - 16, p.Y + 6, 10, 10);
            Gfx.RectOutline(close, Input.Hover(close) ? Pal.Bronze4 : Pal.Iron2);
            Gfx.TinyC("X", close.Center.X, close.Y + 3, Pal.Bone1);
            if (Input.Clicked(close)) { _upgrades = false; return; }

            string[] tabs = { "CORE", "UNITS", "SPELLS", "HERO" };
            int[] need = { 1, 2, 5, 7 };
            for (int i = 0; i < 4; i++)
            {
                bool en = _w.Stage >= need[i];
                if (Ui.Tab(new Rectangle(p.X + 10 + i * 66, p.Y + 14, 62, 13), en ? tabs[i] : tabs[i] + " " + GameData.Roman[need[i]], (int)_upTab == i, en) && en)
                {
                    _upTab = (UpTab)i;
                    _upSel = _upTab == UpTab.Core ? "evolve" : null;
                }
            }
            Gfx.Rect(p.X + 8, p.Y + 27, 286, 1, Pal.Iron1);

            int gx = p.X + 10, gy = p.Y + 32;
            if (_upTab == UpTab.Core)
            {
                // evolve preview: current stage > next stage
                var er = new Rectangle(gx, gy, 282, 76);
                Gfx.Rect(er, Pal.Void0);
                Gfx.RectOutline(er, _upSel as string == "evolve" ? Pal.Bronze3 : Pal.Iron0);
                if (Input.Clicked(er)) _upSel = "evolve";
                var cur = Assets.Get(GameData.StageTex[_w.Stage]);
                Gfx.SB.Draw(cur, new Vector2(er.X + 24, er.Y + 2), Color.White);
                Gfx.SB.Draw(Assets.Get($"townhall/townhall_badge_{_w.Stage}"), new Vector2(er.X + 50, er.Y + 66), Color.White);
                if (_w.Stage < 9)
                {
                    var nxt = Assets.Get(GameData.StageTex[_w.Stage + 1]);
                    Gfx.SB.Draw(nxt, new Vector2(er.Right - 90, er.Y + 2), Color.White);
                    Gfx.SB.Draw(Assets.Get($"townhall/townhall_badge_{_w.Stage + 1}"), new Vector2(er.Right - 64, er.Y + 66), Color.White);
                    // arrow
                    for (int i = 0; i < 18; i++) Gfx.Rect(er.Center.X - 14 + i, er.Y + 32, 1, 3, Pal.Bronze3);
                    for (int i = 0; i < 5; i++) Gfx.Rect(er.Center.X + 4 + i, er.Y + 29 + i, 1, 9 - i * 2, Pal.Bronze3);
                    Gfx.TinyC("EVOLVE", er.Center.X, er.Y + 42, Pal.DmText);
                }
                else Gfx.TinyC("ASCENDED", er.Center.X + 40, er.Y + 32, Pal.DmText);
                gy += 80;
            }

            int idx = 0;
            foreach (var u in GameData.Upgrades)
            {
                if (u.Tab != _upTab) continue;
                var cr = new Rectangle(gx + (idx % 2) * 143, gy + (idx / 2) * 30, 139, 27);
                Card(u, cr);
                idx++;
            }
            if (_upTab == UpTab.Units)
            {
                int ay = gy + ((idx + 1) / 2) * 30 + 4;
                var ar = new Rectangle(gx, ay, 282, 40);
                Gfx.Rect(ar, Pal.Void0);
                Gfx.RectOutline(ar, Pal.Iron0);
                Gfx.Tiny("APPLIES TO EVERY UNIT", ar.X + 4, ar.Y + 3, Pal.Bone0);
                for (int t = 1; t <= 5; t++)
                {
                    var tex = Assets.Get(GameData.Unit(_w.HeroDef.Index, t).Tex);
                    Gfx.SB.Draw(tex, new Vector2(ar.X + 30 + (t - 1) * 54, ar.Bottom - 2), null, Color.White, 0, new Vector2(tex.Width / 2f, tex.Height), 1, SpriteEffects.None, 0);
                }
            }

            // footer: wallet
            int fy = p.Bottom - 16;
            Gfx.Rect(p.X + 8, fy - 4, 286, 1, Pal.Iron1);
            int[] vals = { _w.Dm, _w.Scrap, _w.Plasma, _w.Relic };
            for (int i = 0; i < 4; i++)
            {
                Gfx.SB.Draw(Ui.ResIcon(i), new Vector2(p.X + 12 + i * 52, fy - 1), Color.White);
                Gfx.Tiny(vals[i].ToString("0000"), p.X + 24 + i * 52, fy + 1, Ui.ResColor[i]);
            }
            Gfx.TinyR("ESC CLOSE", p.X + 292, fy + 1, Pal.Iron2);

            DrawDetail(new Rectangle(p.Right - 142, p.Y + 14, 134, 226));
        }

        void Card(UpgradeDef u, Rectangle cr)
        {
            int lvl = _w.Lvl(u.Id);
            bool locked = _w.Stage < u.UnlockStage;
            bool max = lvl >= 5;
            bool capped = lvl >= _w.UpgradeCap;
            var cost = u.CostAt(lvl);
            bool sel = ReferenceEquals(_upSel, u);
            bool hover = Input.Hover(cr);
            Gfx.Rect(cr, hover ? Pal.Void3 : Pal.Void2);
            Gfx.RectOutline(cr, sel ? Pal.Bronze3 : Pal.Iron1);
            var icon = Assets.Get($"townhall/icon_{u.Icon}{(locked ? "_locked" : "")}");
            Gfx.Rect(cr.X + 3, cr.Y + 3, 21, 21, Pal.Void0);
            Gfx.RectOutline(new Rectangle(cr.X + 3, cr.Y + 3, 21, 21), Pal.Iron1);
            Gfx.SB.Draw(icon, new Vector2(cr.X + 5, cr.Y + 5), Color.White);
            if (locked) Ui.Padlock(cr.X + 17, cr.Y + 16, Pal.Iron3);
            Gfx.Tiny(u.Name, cr.X + 28, cr.Y + 4, locked ? Pal.Iron2 : Pal.Bone2);
            int cap = _w.UpgradeCap;
            for (int i = 0; i < 5; i++)
            {
                var c = i < lvl ? (max ? Pal.Bronze4 : Pal.Dm3) : i < cap ? Pal.Void4 : Pal.Void1;
                Gfx.Rect(cr.X + 28 + i * 5, cr.Y + 13, 3, 3, c);
            }
            if (locked) Gfx.TinyR("TH " + GameData.Roman[u.UnlockStage], cr.Right - 4, cr.Y + 17, Pal.Iron2);
            else if (max) Gfx.TinyR("MAX", cr.Right - 4, cr.Y + 17, Pal.Bronze4);
            else if (capped) Gfx.TinyR("CAP", cr.Right - 4, cr.Y + 17, Pal.Iron3);
            else Ui.CostTag(cr.Right - 4, cr.Y + 18, cost, _w, true);
            if (hover && Input.Click) { Input.Consume(); _upSel = u; AudioManager.Play("click"); }
        }

        void DrawDetail(Rectangle r)
        {
            Gfx.Rect(r, Pal.Void0);
            Gfx.NineSlice(Ui.Heavy, r, 4);
            int cx = r.Center.X, y = r.Y + 10;
            var btn = new Rectangle(r.X + 8, r.Bottom - 26, r.Width - 16, 17);
            if (_upSel is string s && s == "evolve")
            {
                Gfx.Rect(cx - 17, y, 34, 34, Pal.Void1);
                Gfx.RectOutline(new Rectangle(cx - 17, y, 34, 34), Pal.Bronze3);
                Gfx.SB.Draw(Assets.Get("townhall/icon_evolve_gate_x2"), new Vector2(cx - 16, y + 1), Color.White);
                y += 40;
                Gfx.TextC("EVOLVE GATE", cx, y, Pal.Bone2); y += 10;
                if (_w.Stage >= 9) { Gfx.TinyC("FULLY ASCENDED", cx, y, Pal.DmText); return; }
                var st = GameData.Stages[_w.Stage + 1];
                Gfx.TinyC($"STAGE {_w.Stage} > {_w.Stage + 1}", cx, y, Pal.DmText); y += 9;
                for (int i = 0; i < 9; i++) Gfx.Rect(cx - 22 + i * 5, y, 3, 3, i < _w.Stage ? Pal.Dm3 : Pal.Void4);
                y += 8;
                Gfx.Rect(r.X + 8, y, r.Width - 16, 1, Pal.Iron1); y += 5;
                Gfx.TinyC(st.Name, cx, y, Pal.Bronze4); y += 8;
                Gfx.TinyC("UNLOCKS", cx, y, Pal.Bone0); y += 8;
                y += Gfx.Wrapped(st.Unlocks + $", +{GameData.GateHpPerStage} GATE HP", r.X + 8, y, r.Width - 16, Pal.Good, true, 2, true) + 2;
                Gfx.Rect(r.X + 8, y, r.Width - 16, 1, Pal.Iron1); y += 5;
                Gfx.Tiny("COST", r.X + 8, y, Pal.Bone0);
                Ui.CostTag(r.Right - 8, y, st.Cost, _w, true); y += 10;
                bool can = _w.CanEvolve(out var why);
                if (!can) Gfx.Wrapped(why, r.X + 8, y + 2, r.Width - 16, Pal.Bad, true, 2, true);
                if (Ui.Button(btn, "EVOLVE", can, can)) _w.Evolve();
                return;
            }
            if (_upSel is UpgradeDef u)
            {
                int lvl = _w.Lvl(u.Id);
                Gfx.Rect(cx - 17, y, 34, 34, Pal.Void1);
                Gfx.RectOutline(new Rectangle(cx - 17, y, 34, 34), Pal.Bronze3);
                Gfx.SB.Draw(Assets.Get($"townhall/icon_{u.Icon}_x2"), new Vector2(cx - 16, y + 1), Color.White);
                y += 40;
                Gfx.TextC(u.Name, cx, y, Pal.Bone2); y += 10;
                Gfx.TinyC(lvl >= 5 ? $"LV {lvl} (MAX)" : $"LV {lvl} > {lvl + 1}", cx, y, Pal.DmText); y += 9;
                for (int i = 0; i < 5; i++) Gfx.Rect(cx - 12 + i * 5, y, 3, 3, i < lvl ? Pal.Dm3 : Pal.Void4);
                y += 8;
                Gfx.Rect(r.X + 8, y, r.Width - 16, 1, Pal.Iron1); y += 5;
                y += Gfx.Wrapped(u.Desc, r.X + 8, y, r.Width - 16, Pal.Bone1, true, 2, true) + 2;
                Gfx.TinyC(u.Effect(Math.Min(5, lvl + 1)), cx, y, Pal.Good); y += 8;
                if (lvl > 0) { Gfx.TinyC("NOW: " + u.Effect(lvl), cx, y, Pal.Bone0); y += 8; }
                Gfx.Rect(r.X + 8, y, r.Width - 16, 1, Pal.Iron1); y += 5;
                if (lvl < 5)
                {
                    Gfx.Tiny("COST", r.X + 8, y, Pal.Bone0);
                    Ui.CostTag(r.Right - 8, y, u.CostAt(lvl), _w, true); y += 10;
                }
                bool can = _w.CanBuy(u, out var why);
                if (!can && why != null) Gfx.Wrapped(why == "CAP - EVOLVE" ? $"CAP {_w.UpgradeCap} - EVOLVE THE TOWN HALL TO RAISE IT" : why, r.X + 8, y + 2, r.Width - 16, Pal.Bad, true, 2, true);
                if (Ui.Button(btn, "UPGRADE", can, can)) _w.Buy(u);
                return;
            }
            Gfx.Wrapped("SELECT AN UPGRADE. UPGRADES ARE GLOBAL AND THEIR CAP RISES WITH THE TOWN HALL.", r.X + 8, y + 20, r.Width - 16, Pal.Bone0, true, 2, true);
        }

        // ------------------------------------------------------------------ pause
        void DrawPause()
        {
            Gfx.Rect(0, 0, 640, 360, Pal.Void0 * 0.7f);
            var p = new Rectangle(240, 90, 160, 170);
            Ui.Panel(p);
            Ui.TitlePlate(320, 83, "PAUSED");
            if (_confirmAbandon)
            {
                Gfx.Wrapped("ABANDON THIS RUN? THE GATE FALLS AND YOUR SCORE IS FINAL.", p.X + 12, p.Y + 20, p.Width - 24, Pal.Bone1, true, 3, true);
                if (Ui.Button(new Rectangle(p.X + 15, p.Y + 70, 130, 18), "YES, ABANDON")) { _paused = false; _confirmAbandon = false; AudioManager.Duck = 1; _w.GateHp = 0; _w.Tick(); }
                if (Ui.Button(new Rectangle(p.X + 15, p.Y + 94, 130, 18), "NO", true, true)) _confirmAbandon = false;
                return;
            }
            int y = p.Y + 18;
            if (Ui.Button(new Rectangle(p.X + 15, y, 130, 18), "RESUME", true, true)) { _paused = false; AudioManager.Duck = 1; }
            y += 24;
            if (Ui.Button(new Rectangle(p.X + 15, y, 130, 18), "OPTIONS")) { var me = this; G.Goto(new OptionsScene(() => me), 0.2f); }
            y += 24;
            if (Ui.Button(new Rectangle(p.X + 15, y, 130, 18), "SAVE & QUIT", _w.Phase == Phase.Prep))
            {
                Storage.Save("run.json", _w.ToSave());
                AudioManager.Duck = 1;
                G.Goto(new MainMenuScene(), 0.4f);
            }
            if (Input.Hover(new Rectangle(p.X + 15, y, 130, 18)) && _w.Phase != Phase.Prep) Gfx.TinyC("ONLY BETWEEN WAVES", 320, y + 20, Pal.Bad);
            y += 30;
            if (Ui.Button(new Rectangle(p.X + 15, y, 130, 18), "ABANDON RUN")) _confirmAbandon = true;
            y += 26;
            Gfx.TinyC($"SEED {_w.Map.Seed}", 320, y, Pal.Iron2);
        }

        void DrawDebug()
        {
            var r = new Rectangle(4, 22, 150, 70);
            Gfx.Rect(r, Pal.Void0 * 0.85f);
            Gfx.RectOutline(r, Pal.En2);
            _w.RefreshThreat();
            int y = r.Y + 4;
            Gfx.Tiny($"TICK {(int)(_w.Time * 60)}  SPD {_speed}", r.X + 4, y, Pal.En3); y += 8;
            Gfx.Tiny($"ENEMIES {_w.Enemies.Count}  PROJ {_w.Projectiles.Count}", r.X + 4, y, Pal.En3); y += 8;
            Gfx.Tiny($"PENDING {_w.PendingSpawns}  PLAN {_w.NextPlan.Total}", r.X + 4, y, Pal.En3); y += 8;
            for (int i = 0; i < _w.Map.Lanes.Count; i++)
            {
                var l = _w.Map.Lanes[i];
                Gfx.Tiny($"LANE {"LRB"[l.Front]}{l.Branch} THREAT {(int)_w.LaneThreat[i]}", r.X + 4, y, Pal.En3); y += 8;
            }
            Gfx.Tiny($"SEED {_w.Map.Seed}", r.X + 4, y, Pal.En3);
        }
    }
}
