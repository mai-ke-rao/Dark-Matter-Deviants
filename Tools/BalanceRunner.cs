using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using DMD.Data;
using DMD.Sim;

namespace DMD.Tools
{
    /// <summary>
    /// Headless balance runner (dev plan C18): a scripted bot plays full runs without rendering.
    /// Usage: DarkMatterDeviants.exe --sim [hero 0-3|all] [maxWaves] [runs] [difficulty]
    /// </summary>
    public static class BalanceRunner
    {
        public static int Run(string[] args)
        {
            if (args.Length > 1 && args[1] == "savetest")
            {
                var w = new World(99, 1, 1);
                var bot = new Bot(w);
                while (w.WavesCleared < 6 && !w.GameOver) { bot.Think(); w.Tick(); w.Events.Clear(); }
                while (w.Phase != Phase.Prep) { w.Tick(); w.Events.Clear(); }
                var opt = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
                string json = System.Text.Json.JsonSerializer.Serialize(w.ToSave(), opt);
                var back = World.FromSave(System.Text.Json.JsonSerializer.Deserialize<World.SaveData>(json, opt));
                string A(World x) => $"wave {x.Wave} stage {x.Stage} dm {x.Dm} scrap {x.Scrap} plasma {x.Plasma} relic {x.Relic} gate {x.GateHp:0} score {x.Score} units {x.Units.Count} ups {x.Up.Count} lvl {x.HeroLevel}";
                Console.WriteLine("before: " + A(w));
                Console.WriteLine("after:  " + A(back));
                Console.WriteLine(A(w) == A(back) ? "SAVE ROUND-TRIP OK" : "SAVE MISMATCH");
                // keep playing the loaded run to make sure it is live
                var bot2 = new Bot(back);
                for (int i = 0; i < 60 * 120 && !back.GameOver; i++) { bot2.Think(); back.Tick(); back.Events.Clear(); }
                Console.WriteLine("continued to wave " + back.Wave);
                return 0;
            }
            if (args.Length > 1 && args[1] == "maps")
            {
                var o = new StringBuilder();
                for (int s = 0; s < 6; s++)
                {
                    var m = MapGen.Generate(500 + s * 13);
                    o.AppendLine($"seed {m.Seed} attempts {MapGen.LastAttempts} blocks {m.Blocks.Count} lanes {m.Lanes.Count}");
                    o.AppendLine(MapGen.Ascii(m));
                }
                File.WriteAllText("maps.txt", o.ToString());
                Console.WriteLine(o);
                return 0;
            }
            string heroArg = args.Length > 1 ? args[1] : "all";
            int maxWaves = args.Length > 2 ? int.Parse(args[2]) : 40;
            int runs = args.Length > 3 ? int.Parse(args[3]) : 3;
            int diff = args.Length > 4 ? int.Parse(args[4]) : 1;
            var sb = new StringBuilder("hero,seed,wave_reached,stage,score,kills,units,dm,scrap,plasma,relic,gate_hp,seconds\n");
            var heroes = heroArg == "all" ? new[] { 0, 1, 2, 3 } : new[] { int.Parse(heroArg) };
            foreach (int h in heroes)
                for (int r = 0; r < runs; r++)
                {
                    int seed = 1000 + r * 37;
                    var w = new World(seed, h, diff) { Settings_DamageNumbers = false };
                    var bot = new Bot(w);
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var trace = new StringBuilder();
                    float lastHp = w.GateHp;
                    while (!w.GameOver && w.WavesCleared < maxWaves)
                    {
                        bot.Think();
                        w.Tick();
                        foreach (var ev in w.Events)
                            if (ev.Kind == Fx.Leak) trace.Append($"w{w.Wave}:-{ev.Value:0} ");
                        w.Events.Clear();
                    }
                    if (args.Length > 5) Console.WriteLine($"  leaks: {trace}  boss={(w.ActiveBoss != null ? w.ActiveBoss.Def.Id + " hp " + (int)w.ActiveBoss.Hp : "-")}");
                    sb.AppendLine($"{GameData.Heroes[h].Id},{seed},{w.Wave},{w.Stage},{w.Score},{w.Kills},{w.Units.Count},{w.Dm},{w.Scrap},{w.Plasma},{w.Relic},{w.GateHp:0},{sw.Elapsed.TotalSeconds:0.0}");
                    Console.WriteLine(sb.ToString().Split('\n')[^2]);
                }
            File.WriteAllText("sim_results.csv", sb.ToString());
            return 0;
        }

        sealed class Bot
        {
            readonly World _w;
            int _lastPrepWave = -1;
            float _think;
            public Bot(World w) { _w = w; }

            public void Think()
            {
                _think -= World.Step;
                if (_w.Phase == Phase.Prep && _lastPrepWave != _w.Wave)
                {
                    _lastPrepWave = _w.Wave;
                    _w.Evolve();
                    Build();
                    BuyUpgrades();
                    Build();
                }
                if (_think > 0) return;
                _think = 0.5f;
                if (_w.Phase == Phase.Wave) Build();
                for (int slot = 0; slot < 2; slot++)
                {
                    if (_w.CanCast(slot) != null) continue;
                    float r = _w.SpellRadius(slot);
                    Enemy best = null; int bc = 4;
                    foreach (var e in _w.Enemies)
                    {
                        if (!e.Targetable) continue;
                        int c = 0;
                        foreach (var o in _w.Enemies) if (o.Targetable && Vector2.DistanceSquared(o.Pos, e.Pos) < r * r) c += o.IsBoss ? 10 : 1;
                        if (c > bc) { bc = c; best = e; }
                    }
                    if (best != null) _w.Cast(slot, best.Pos);
                }
            }

            void BuyUpgrades()
            {
                bool bought = true;
                while (bought)
                {
                    bought = false;
                    foreach (var u in GameData.Upgrades)
                    {
                        if (u.Tab == UpTab.Core && u.Id != "core_shield" && u.Id != "dm_yield") continue;
                        var c = u.CostAt(_w.Lvl(u.Id));
                        if (c.Dm > 0 && _w.Dm - c.Dm < 120) continue; // keep money for units
                        if (c.Scrap > 0 && _w.Stage < 9 && _w.Scrap - c.Scrap < GameData.Stages[_w.Stage + 1].Cost.Scrap) continue;
                        if (_w.Buy(u)) bought = true;
                    }
                }
            }

            void Build()
            {
                for (int guard = 0; guard < 20; guard++)
                {
                    UnitDef pick = null;
                    for (int t = _w.MaxUnitTier; t >= 1; t--)
                    {
                        var d = GameData.Unit(_w.HeroDef.Index, t);
                        if (_w.CanAfford(_w.UnitCost(d))) { pick = d; break; }
                    }
                    if (pick == null) return;
                    // save up for the next Town Hall stage once it is (nearly) available
                    if (_w.Stage < 9)
                    {
                        var st = GameData.Stages[_w.Stage + 1];
                        if (_w.WavesCleared + 1 >= st.NeedCleared && _w.Relic >= st.Cost.Relic && _w.Scrap >= st.Cost.Scrap)
                        {
                            var c = _w.UnitCost(pick);
                            if (_w.Dm - c.Dm < st.Cost.Dm || _w.Scrap - c.Scrap < st.Cost.Scrap) return;
                        }
                    }
                    List<Block> bestCells = null; float bestScore = 0;
                    foreach (var b in _w.Map.Blocks)
                    {
                        if (!_w.BlockOpen(b) || b.Unit >= 0) continue;
                        var cells = _w.FootprintAt(pick.Footprint, new Vector2(b.X * 16 + 8, b.Y * 16 + 8), out var why);
                        if (why != null) continue;
                        var c = Vector2.Zero;
                        foreach (var cb in cells) c += new Vector2(cb.X * 16 + 8, cb.Y * 16 + 8);
                        c /= cells.Count;
                        float score = 0, r = pick.Range * 16f;
                        foreach (var lane in _w.Map.Lanes)
                            for (float dd = 0; dd < lane.Length; dd += 16)
                                if (Vector2.DistanceSquared(lane.At(dd, false, out _), c) < r * r) score += lane.Front == 2 ? 1.2f : 1f;
                        if (score > bestScore) { bestScore = score; bestCells = cells; }
                    }
                    if (bestCells == null)
                    {
                        // out of room: replace the weakest unit with a higher tier if possible
                        if (pick.Tier <= 2) return;
                        Unit weakest = null;
                        foreach (var u in _w.Units) if (u.Def.Tier < pick.Tier - 1 && (weakest == null || u.Def.Tier < weakest.Def.Tier)) weakest = u;
                        if (weakest == null) return;
                        _w.Sell(weakest);
                        continue;
                    }
                    if (_w.Place(pick, bestCells) == null) return;
                }
            }
        }
    }
}
