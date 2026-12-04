using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DMD.Core;
using DMD.Data;

namespace DMD.Sim
{
    public sealed partial class World
    {
        static readonly string[] HeroIds = { "warden", "witch", "tinker", "revenant" };

        // ------------------------------------------------------------------ placement (dev plan C9)
        public int MaxUnitTier => GameData.Stages[Stage].MaxUnitTier;

        public string CellReason(Block b, Unit ignore = null)
        {
            if (b == null) return "NOT A BLOCK";
            if (!BlockOpen(b)) return $"LOCKED - TOWN HALL {GameData.Roman[b.UnlockStage]}";
            if (b.Unit >= 0 && (ignore == null || b.Unit != ignore.Id)) return "OCCUPIED";
            return null;
        }

        /// <summary>
        /// Finds the footprint (1, 1x2/2x1 or 2x2 blocks) under the cursor. The ghost snaps to the nearest valid shape;
        /// if none fits, the closest shape is returned with the reason it does not fit.
        /// </summary>
        public List<Block> FootprintAt(int fp, Vector2 mapPx, out string reason, Unit ignore = null)
        {
            int cx = (int)MathF.Floor(mapPx.X / 16f), cy = (int)MathF.Floor(mapPx.Y / 16f);
            var shapes = new List<(int x, int y, int w, int h)>();
            if (fp == 1) shapes.Add((cx, cy, 1, 1));
            else if (fp == 2)
            {
                shapes.Add((cx, cy, 2, 1)); shapes.Add((cx - 1, cy, 2, 1));
                shapes.Add((cx, cy, 1, 2)); shapes.Add((cx, cy - 1, 1, 2));
            }
            else
            {
                shapes.Add((cx, cy, 2, 2)); shapes.Add((cx - 1, cy, 2, 2));
                shapes.Add((cx, cy - 1, 2, 2)); shapes.Add((cx - 1, cy - 1, 2, 2));
            }
            List<Block> best = null, fallback = null; float bd = float.MaxValue;
            string fallbackReason = "NOT A BLOCK";
            foreach (var (x, y, w, h) in shapes)
            {
                var cells = new List<Block>();
                string why = null;
                for (int dx = 0; dx < w && why == null; dx++)
                    for (int dy = 0; dy < h && why == null; dy++)
                    {
                        var b = Map.BlockOf(x + dx, y + dy);
                        why = CellReason(b, ignore);
                        if (b != null) cells.Add(b);
                    }
                var centre = new Vector2((x + w / 2f) * 16, (y + h / 2f) * 16);
                float d = Vector2.DistanceSquared(centre, mapPx);
                if (why == null && d < bd) { bd = d; best = cells; }
                if (fallback == null) { fallback = cells; fallbackReason = why ?? "NOT ENOUGH ROOM"; }
            }
            if (best != null) { reason = null; return best; }
            reason = fp > 1 && fallbackReason == "NOT A BLOCK" ? "NO ROOM" : fallbackReason;
            if (fp > 1 && (fallback == null || fallback.Count < fp)) reason = "NO ROOM";
            return fallback ?? new List<Block>();
        }

        public string CanPlace(UnitDef def, List<Block> cells)
        {
            if (def.Tier > MaxUnitTier) return $"NEEDS TOWN HALL {GameData.Roman[TierStage(def.Tier)]}";
            if (cells == null || cells.Count != def.Footprint) return "NO ROOM";
            foreach (var b in cells) { var r = CellReason(b); if (r != null) return r; }
            if (!CanAfford(UnitCost(def))) return "NOT ENOUGH RESOURCES";
            return null;
        }

        public static int TierStage(int tier) => tier switch { <= 2 => 1, 3 => 2, 4 => 4, _ => 6 };

        public Unit Place(UnitDef def, List<Block> cells)
        {
            if (CanPlace(def, cells) != null) return null;
            var cost = UnitCost(def);
            Spend(cost);
            var u = new Unit { Id = NewId(), Def = def, Mode = def.Target, Paid = cost, PlaceT = 0.35f };
            u.MaxHp = u.Hp = def.Hp * UnitHpMult;
            Occupy(u, cells);
            Units.Add(u);
            ThreatDirty = true;
            Emit(Fx.Pulse, u.Pos, 18, null, Pal.Bronze3);
            Sound("place", 1f, u.Pos);
            return u;
        }

        void Occupy(Unit u, List<Block> cells)
        {
            foreach (var b in u.Cells) b.Unit = -1;
            u.Cells = new List<Block>(cells);
            var sum = Vector2.Zero; float maxY = 0;
            foreach (var b in cells)
            {
                b.Unit = u.Id;
                sum += new Vector2(b.X * 16 + 8, b.Y * 16 + 8);
                maxY = MathF.Max(maxY, b.Y * 16 + 16);
            }
            u.Pos = sum / cells.Count;
            u.Feet = new Vector2(u.Pos.X, maxY - 2);
        }

        public Cost SellValue(Unit u) => new((int)(u.Paid.Dm * SellRefund), (int)(u.Paid.Scrap * SellRefund), 0, 0);

        public void Sell(Unit u)
        {
            if (!Units.Contains(u)) return;
            Earn(SellValue(u));
            foreach (var b in u.Cells) b.Unit = -1;
            foreach (var e in Enemies) if (e.HeldBy == u.Id) e.HeldBy = -1;
            Units.Remove(u);
            ThreatDirty = true;
            Emit(Fx.Pulse, u.Pos, 14, null, Pal.Bone1);
            Sound("sell", 1f, u.Pos);
        }

        public string CanMove(Unit u, List<Block> cells)
        {
            if (cells == null || cells.Count != u.Def.Footprint) return "NO ROOM";
            foreach (var b in cells) { var r = CellReason(b, u); if (r != null) return r; }
            if (Phase == Phase.Wave && HeroEnergy < MoveCost) return $"NEEDS {(int)MoveCost} ENERGY";
            return null;
        }

        public bool Move(Unit u, List<Block> cells)
        {
            if (CanMove(u, cells) != null) return false;
            if (Phase == Phase.Wave) HeroEnergy -= MoveCost;
            foreach (var e in Enemies) if (e.HeldBy == u.Id) e.HeldBy = -1;
            u.Held = 0;
            Occupy(u, cells);
            u.PlaceT = 0.35f;
            ThreatDirty = true;
            Sound("place", 0.8f, u.Pos);
            return true;
        }

        public Unit UnitAtCell(int x, int y)
        {
            var b = Map.BlockOf(x, y);
            return b == null || b.Unit < 0 ? null : UnitById(b.Unit);
        }

        // ------------------------------------------------------------------ combat (dev plan C10)
        void UpdateUnits(float dt)
        {
            foreach (var u in Units) u.BannerMul = 1f;
            foreach (var a in Units)
            {
                if (a.Downed) continue;
                if (a.Def.AuraDmg > 0)
                    foreach (var u in Units)
                        if (Vector2.DistanceSquared(u.Pos, a.Pos) <= 48 * 48) u.BannerMul = MathF.Max(u.BannerMul, 1f + a.Def.AuraDmg);
                if (a.Def.AuraSlow > 0)
                    foreach (var e in Enemies)
                        if (!e.IsBoss && Vector2.DistanceSquared(e.Pos, a.Pos) <= 40 * 40) e.AuraSlow = MathF.Max(e.AuraSlow, a.Def.AuraSlow);
            }

            float vigor = 0.02f * Lvl("vigor");
            foreach (var u in Units)
            {
                if (u.AnimT > 0) u.AnimT -= dt;
                if (u.PlaceT > 0) u.PlaceT -= dt;
                if (u.Downed)
                {
                    // downed units pick themselves back up after a few seconds at half health
                    u.DownT -= dt;
                    if (u.DownT > 0) continue;
                    u.Downed = false;
                    u.Hp = u.MaxHp * 0.5f;
                    u.PlaceT = 0.35f;
                    ThreatDirty = true;
                    Emit(Fx.Pulse, u.Pos, 14, null, Pal.Good);
                }
                if (vigor > 0) u.Hp = MathF.Min(u.MaxHp, u.Hp + u.MaxHp * vigor * dt);
                u.Cd -= dt;
                if (u.Cd > 0) continue;
                float range = u.Def.Range * 16f * UnitRangeMult;
                var t = PickTarget(u.Pos, range, u.Mode, u.Def.HitsAir, u.Def.Kind == AttackKind.Lob ? 16f : 0f);
                if (t == null) continue;
                u.Cd = 1f / (u.Def.Rate * UnitRateMult);
                u.AnimT = 0.25f;
                u.FaceLeft = t.Pos.X < u.Pos.X;
                Attack(u, t, range);
            }
        }

        public Enemy PickTarget(Vector2 from, float range, TargetMode mode, bool air, float minRange = 0)
        {
            Enemy best = null;
            float bestKey = float.MaxValue;
            float r2 = range * range, m2 = minRange * minRange;
            foreach (var e in Enemies)
            {
                if (!e.Targetable || (e.Def.Flying && !air)) continue;
                float d2 = Vector2.DistanceSquared(e.Pos, from);
                if (d2 > r2 || d2 < m2) continue;
                float key = mode switch
                {
                    TargetMode.First => e.Remaining,
                    TargetMode.Last => -e.Remaining,
                    TargetMode.Strong => -e.Hp,
                    _ => d2,
                };
                if (e.IsBoss && mode == TargetMode.Strong) key -= 1e7f;
                if (key < bestKey) { bestKey = key; best = e; }
            }
            return best;
        }

        void Attack(Unit u, Enemy t, float range)
        {
            var d = u.Def;
            string hid = HeroIds[d.Hero];
            int fxTier = Math.Min(9, d.FxTier + (Stage >= 7 ? 1 : 0));
            bool crit = d.Crit > 0 && Rng.Chance(d.Crit);
            float dmg = d.Dmg * UnitDmgMult * u.BannerMul * (crit ? 2f : 1f);
            if (d.Chain > 0 && t.Def.Flying && d.Hero == 1) dmg *= 1.5f;
            var pan = t.Pos;

            switch (d.Kind)
            {
                case AttackKind.Melee:
                {
                    u.HitCount++;
                    bool stun = d.StunDur > 0 && d.StunEvery > 0 && u.HitCount % d.StunEvery == 0;
                    void Hit(Enemy e)
                    {
                        float before = e.Hp;
                        Damage(e, dmg, d.Type, d.ArmorPierce, false, u, crit);
                        if (stun) e.StunT = MathF.Max(e.StunT, e.IsBoss ? d.StunDur * 0.25f : d.StunDur);
                        if (d.Lifesteal > 0) u.Hp = MathF.Min(u.MaxHp, u.Hp + (before - MathF.Max(0, e.Hp)) * d.Lifesteal);
                    }
                    if (d.Splash >= d.Range)
                    {
                        foreach (var e in Enemies)
                            if (e.Targetable && (d.HitsAir || !e.Def.Flying) && Vector2.DistanceSquared(e.Pos, u.Pos) <= range * range) Hit(e);
                        Emit(Fx.Pulse, u.Pos, range, null, Pal.HeroColor(d.Hero));
                    }
                    else
                    {
                        Hit(t);
                        if (d.Splash > 0)
                            foreach (var e in Enemies)
                                if (e != t && e.Targetable && (d.HitsAir || !e.Def.Flying) && Vector2.DistanceSquared(e.Pos, t.Pos) <= d.Splash * d.Splash * 256) Hit(e);
                    }
                    Emit(Fx.Slash, t.Pos + new Vector2(0, -6), u.FaceLeft ? -1 : 1, $"{hid}_attack_t{fxTier}", i: fxTier);
                    Sound(d.Hero == 2 ? "melee" : "melee", 0.7f, pan);
                    break;
                }
                case AttackKind.Projectile:
                {
                    var p = NewProj(u.Pos + new Vector2(0, -10), t, dmg, d, hid, fxTier, crit, u);
                    if (d.Pierce > 0)
                    {
                        p.Pierce = true;
                        p.PierceLeft = d.Pierce;
                        p.Dir = Vector2.Normalize(t.Pos + new Vector2(0, -6) - p.Pos);
                        p.Life = (range + 16) / p.Speed;
                        p.HitIds = new HashSet<int>();
                    }
                    Projectiles.Add(p);
                    Sound(d.Hero == 2 ? "rivet" : d.Type == DmgType.Magic ? "magic" : "shoot", 0.6f, pan);
                    break;
                }
                case AttackKind.Lob:
                {
                    var p = NewProj(u.Pos + new Vector2(0, -12), t, dmg, d, hid, fxTier, crit, u);
                    p.Lob = true;
                    p.LobDur = 0.8f;
                    var lead = t.Lane.At(t.Dist + t.Def.Speed * 16f * 0.8f * (t.StunT > 0 || t.HeldBy >= 0 ? 0 : 1), t.Def.Flying, out _);
                    p.TargetPos = lead;
                    p.TargetId = -1;
                    Projectiles.Add(p);
                    Sound("shoot", 0.5f, pan);
                    break;
                }
                case AttackKind.Hitscan:
                {
                    float hd = dmg;
                    Damage(t, hd, d.Type, d.ArmorPierce, true, u, crit);
                    if (d.Execute > 0 && !t.Dead && !t.IsBoss && t.Hp <= t.MaxHp * d.Execute)
                    {
                        Emit(Fx.Text, t.Pos + new Vector2(0, -20), 0, "EXECUTE", Pal.Bad);
                        Damage(t, t.Hp + 1, DmgType.Magic, 0, false, u);
                    }
                    Emit(Fx.Tracer, u.Pos + new Vector2(0, -10), 0, $"{hid}_attack_t{fxTier}", Pal.Mana3, t.Pos + new Vector2(0, -6), fxTier);
                    Sound(d.Dmg > 50 ? "rifle" : "shoot", 0.6f, pan);
                    break;
                }
                case AttackKind.Pulse:
                {
                    foreach (var e in Enemies)
                    {
                        if (!e.Targetable || (e.Def.Flying && !d.HitsAir) || Vector2.DistanceSquared(e.Pos, u.Pos) > range * range) continue;
                        Damage(e, dmg, d.Type, 0, false, u);
                        if (d.SlowAmt > 0) { e.SlowAmt = MathF.Max(e.SlowT > 0 ? e.SlowAmt : 0, d.SlowAmt); e.SlowT = d.SlowDur; }
                    }
                    Emit(Fx.Pulse, u.Pos, range, null, Pal.Dm3);
                    Sound("magic", 0.5f, pan);
                    break;
                }
                case AttackKind.Chain:
                {
                    var hit = new HashSet<int>();
                    var cur = t;
                    var from = u.Pos + new Vector2(0, -12);
                    float cd = dmg;
                    for (int j = 0; j <= d.Chain && cur != null; j++)
                    {
                        hit.Add(cur.Id);
                        Damage(cur, cd, d.Type, 0, false, u);
                        if (d.StunDur > 0) cur.StunT = MathF.Max(cur.StunT, cur.IsBoss ? 0.05f : d.StunDur);
                        Emit(Fx.Chain, from, 0, null, d.Hero == 2 ? Pal.En3 : Pal.Dm3, cur.Pos + new Vector2(0, -6));
                        from = cur.Pos + new Vector2(0, -6);
                        cd *= 0.85f;
                        Enemy next = null; float nd = 36f * 36f;
                        foreach (var e in Enemies)
                        {
                            if (!e.Targetable || hit.Contains(e.Id) || (e.Def.Flying && !d.HitsAir)) continue;
                            float dd = Vector2.DistanceSquared(e.Pos, cur.Pos);
                            if (dd < nd) { nd = dd; next = e; }
                        }
                        cur = next;
                    }
                    Sound("zap", 0.6f, pan);
                    break;
                }
            }
        }

        Projectile NewProj(Vector2 from, Enemy t, float dmg, UnitDef d, string hid, int fxTier, bool crit, Unit src) => new()
        {
            Pos = from, Start = from, TargetId = t.Id, TargetPos = t.Pos + new Vector2(0, -6),
            Speed = 240f, Dmg = dmg, Type = d.Type, Splash = d.Splash * 16f, ArmorPierce = d.ArmorPierce,
            HitsAir = d.HitsAir, Src = src, Crit = crit,
            Tex = $"spells/{hid}_attack_t{fxTier}_projectile", Impact = $"{hid}_attack_t{fxTier}_impact",
            ShredAmt = d.ShredAmt, ShredDur = d.ShredDur, SlowAmt = d.SlowAmt, SlowDur = d.SlowDur, Pull = d.Pull,
        };

        Enemy EnemyById(int id)
        {
            if (id < 0) return null;
            foreach (var e in Enemies) if (e.Id == id) return e;
            return null;
        }

        void UpdateProjectiles(float dt)
        {
            foreach (var p in Projectiles)
            {
                if (p.Dead) continue;
                if (p.Lob)
                {
                    p.LobT += dt;
                    float k = MathF.Min(1, p.LobT / p.LobDur);
                    p.Pos = Vector2.Lerp(p.Start, p.TargetPos, k) - new Vector2(0, MathF.Sin(MathF.PI * k) * 36f);
                    if (k >= 1) { Explode(p, p.TargetPos, null); p.Dead = true; }
                    continue;
                }
                if (p.Pierce)
                {
                    p.Pos += p.Dir * p.Speed * dt;
                    p.Life -= dt;
                    foreach (var e in Enemies)
                    {
                        if (!e.Targetable || p.HitIds.Contains(e.Id) || (e.Def.Flying && !p.HitsAir)) continue;
                        if (Vector2.DistanceSquared(e.Pos + new Vector2(0, -6), p.Pos) < 10 * 10)
                        {
                            p.HitIds.Add(e.Id);
                            Damage(e, p.Dmg, p.Type, p.ArmorPierce, true, p.Src, p.Crit);
                            Emit(Fx.Impact, e.Pos + new Vector2(0, -6), 0, p.Impact);
                            if (--p.PierceLeft <= 0) { p.Dead = true; break; }
                        }
                    }
                    if (p.Life <= 0) p.Dead = true;
                    continue;
                }
                var t = EnemyById(p.TargetId);
                if (t != null && t.Targetable) p.TargetPos = t.Pos + new Vector2(0, -6);
                else t = null;
                var to = p.TargetPos - p.Pos;
                float dist = to.Length();
                float stepLen = p.Speed * dt;
                if (dist <= stepLen + 3f)
                {
                    Explode(p, p.TargetPos, t);
                    p.Dead = true;
                }
                else
                {
                    p.Dir = to / dist;
                    p.Pos += p.Dir * stepLen;
                }
            }
        }

        void Explode(Projectile p, Vector2 at, Enemy direct)
        {
            if (direct != null) Hit(direct);
            if (p.Splash > 0)
            {
                foreach (var e in Enemies)
                    if (e != direct && e.Targetable && (p.HitsAir || !e.Def.Flying) && Vector2.DistanceSquared(e.Pos + new Vector2(0, -6), at) <= p.Splash * p.Splash)
                        Hit(e);
                if (p.Lob) Sound("boom", 0.35f, at);
            }
            Emit(Fx.Impact, at, p.Splash, p.Impact);

            void Hit(Enemy e)
            {
                Damage(e, p.Dmg, p.Type, p.ArmorPierce, !p.Lob, p.Src, p.Crit);
                if (p.ShredAmt > 0) { e.ShredAmt = MathF.Max(e.ShredT > 0 ? e.ShredAmt : 0, p.ShredAmt); e.ShredT = p.ShredDur; }
                if (p.SlowAmt > 0) { e.SlowAmt = p.SlowAmt; e.SlowT = p.SlowDur; }
                if (p.Pull > 0 && !e.IsBoss && !e.Dead) e.Dist = MathF.Max(0, e.Dist - p.Pull * 16f);
            }
        }
    }
}
