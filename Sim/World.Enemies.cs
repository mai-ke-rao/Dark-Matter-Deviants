using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DMD.Core;
using DMD.Data;

namespace DMD.Sim
{
    public sealed partial class World
    {
        public Enemy ActiveBoss;
        readonly Dictionary<int, (float dist, float speed, bool held)> _leaders = new();

        // ------------------------------------------------------------------ movement & behaviour
        void UpdateEnemies(float dt)
        {
            // pack formation: the slowest member leads, faster members stay behind it unless it is held
            _leaders.Clear();
            foreach (var e in Enemies)
            {
                if (e.Group < 0 || e.Def.Flying || e.Def.Id == "bone_strider") continue;
                if (!_leaders.TryGetValue(e.Group, out var l) || e.Def.Speed < l.speed - 0.01f ||
                    (MathF.Abs(e.Def.Speed - l.speed) < 0.01f && e.Dist > l.dist))
                    _leaders[e.Group] = (e.Dist, e.Def.Speed, e.HeldBy >= 0);
            }

            // brute cover: projectiles aimed at mobs right behind a Carapace Brute are partly absorbed by its shell
            foreach (var e in Enemies) e.CoverMul = 1f;
            foreach (var b in Enemies)
            {
                if (b.Def.Id != "carapace_brute" || b.Dead) continue;
                foreach (var e in Enemies)
                    if (e != b && e.Lane == b.Lane && !e.Def.Flying && e.Dist < b.Dist - 4 && e.Dist > b.Dist - 30)
                        e.CoverMul = 0.65f;
            }

            ActiveBoss = null;
            // index loop: bosses may spawn new enemies while we iterate
            for (int ei = 0; ei < Enemies.Count; ei++)
            {
                var e = Enemies[ei];
                if (e.Dead) continue;
                e.Anim += dt;
                if (e.HurtT > 0) e.HurtT -= dt;
                if (e.SlowT > 0) e.SlowT -= dt;
                if (e.StunT > 0) e.StunT -= dt;
                if (e.FreezeT > 0) e.FreezeT -= dt;
                if (e.ShredT > 0) e.ShredT -= dt;
                if (e.SprintT > 0) e.SprintT -= dt;
                if (e.TrailT > 0) e.TrailT -= dt; else e.TrailHp = MathHelper.Lerp(e.TrailHp, e.Hp, MathF.Min(1, dt * 4));

                if (e.IsBoss) { ActiveBoss = e; UpdateBoss(e, dt); }

                float slow = 0;
                if (e.SlowT > 0) slow = e.SlowAmt;
                slow = MathF.Max(slow, e.AuraSlow);
                e.AuraSlow = 0;
                float speed = e.Def.Speed * 16f * (1 - slow) * (1f + 0.04f * e.Corruption);
                if (e.SprintT > 0) speed *= 1.5f;
                if (e.StunT > 0 || e.FreezeT > 0 || e.PauseT > 0 || e.Burrowed || e.TelegraphT > 0) speed = 0;

                // held by a blocker: stand and fight
                if (e.HeldBy >= 0)
                {
                    var u = UnitById(e.HeldBy);
                    if (e.IsBoss && (e.HoldT -= dt) <= 0) u = null; // a brace only holds a boss briefly
                    if (u == null || u.Downed || e.Def.Flying) e.HeldBy = -1;
                    else
                    {
                        speed = 0;
                        if (e.StunT <= 0 && e.FreezeT <= 0)
                        {
                            float mult = e.Def.Id == "rift_hulk" ? 3f : 1f;
                            DamageUnit(u, e.AtkDps * mult * dt);
                        }
                    }
                }

                if (e.Group >= 0 && speed > 0 && _leaders.TryGetValue(e.Group, out var lead) && !lead.held &&
                    e.Def.Speed > lead.speed + 0.01f && e.Dist > lead.dist - 10f)
                    speed = MathF.Min(speed, lead.speed * 16f * 0.95f);

                // Void Wisp: dives at the hero when it floats close, then drifts back to its line
                if (e.Def.Id == "void_wisp")
                {
                    e.DiveCd -= dt;
                    var lp = e.Lane.At(e.Dist, true, out _);
                    if (e.DiveT <= 0 && e.DiveCd <= 0 && HeroAlive && Vector2.Distance(lp, Map.HeroPost) < 48f)
                    { e.DiveT = 1.4f; e.DiveCd = 5f; }
                    if (e.DiveT > 0)
                    {
                        e.DiveT -= dt;
                        e.DiveW = MathF.Min(1, e.DiveW + dt * 3);
                        speed *= 0.3f;
                        if (HeroAlive && Vector2.Distance(e.Pos, Map.HeroPost) < 14f) DamageHero(e.AtkDps * dt);
                    }
                    else e.DiveW = MathF.Max(0, e.DiveW - dt * 2);
                }

                e.Dist += speed * dt;
                var p = e.Lane.At(e.Dist, e.Def.Flying, out var dir);
                if (dir != Vector2.Zero) e.Dir = dir;
                var perp = new Vector2(-e.Dir.Y, e.Dir.X);
                e.Pos = p + perp * e.Offset;
                if (e.DiveW > 0) e.Pos = Vector2.Lerp(e.Pos, Map.HeroPost + new Vector2(0, -8), e.DiveW * 0.85f);

                // bosses shove through blockers and hurt them as they pass
                if (e.IsBoss && !e.Burrowed && e.HeldBy < 0)
                    foreach (var u in Units)
                        if (!u.Downed && u.Def.Blocker > 0 && Vector2.DistanceSquared(u.Pos, e.Pos) < 30 * 30)
                            DamageUnit(u, e.AtkDps * 0.5f * dt);

                if (e.Dist >= e.Lane.Length) Leak(e);
            }

            EngageBlockers();
        }

        Unit UnitById(int id)
        {
            foreach (var u in Units) if (u.Id == id) return u;
            return null;
        }

        /// <summary>Blockers grab the nearest ground enemies inside their reach, up to their hold count.</summary>
        void EngageBlockers()
        {
            foreach (var u in Units)
            {
                if (u.Def.Blocker <= 0 || u.Downed) continue;
                int held = 0;
                foreach (var e in Enemies) if (e.HeldBy == u.Id && !e.Dead) held++;
                u.Held = held;
                if (held >= u.Def.Blocker) continue;
                float reach = MathF.Min(u.Def.Range, 1.9f) * 16f;
                while (u.Held < u.Def.Blocker)
                {
                    Enemy best = null; float bd = reach * reach;
                    foreach (var e in Enemies)
                    {
                        if (e.Dead || e.HeldBy >= 0 || e.Def.Flying || e.Burrowed || e.Dist < 0) continue;
                        if (e.IsBoss && (e.BracedBy.Contains(u.Id) || e.PauseT > 0)) continue;
                        float d = Vector2.DistanceSquared(e.Pos, u.Pos);
                        if (d < bd) { bd = d; best = e; }
                    }
                    if (best == null) break;
                    best.HeldBy = u.Id;
                    u.Held++;
                    if (best.IsBoss)
                    {
                        // each blocker can brace once against a passing boss; bigger blockers hold longer
                        best.BracedBy.Add(u.Id);
                        best.HoldT = 1.0f + 0.5f * u.Def.Blocker;
                        Emit(Fx.Text, u.Pos + new Vector2(0, -22), 0, "BRACED!", Pal.Bronze4);
                        Sound("melee", 1f, u.Pos);
                    }
                }
            }
        }

        void Leak(Enemy e)
        {
            e.Leaked = true;
            LeaksThisWave++;
            CleanStreak = 0;
            float dmg = e.IsBoss ? GateHp : e.Def.Leak;
            GateHp -= dmg;
            Emit(Fx.Leak, Map.GateTarget, dmg);
            Emit(Fx.Shake, Map.GateTarget, e.IsBoss ? 10 : 2 + e.Def.Leak);
            Sound(e.IsBoss ? "boom" : "leak", e.IsBoss ? 1f : 0.7f);
            if (e.IsBoss) Banner($"{e.Def.Name} BREACHED THE GATE", Pal.Bad, 4f);
        }

        // ------------------------------------------------------------------ damage
        public void Damage(Enemy e, float dmg, DmgType type, float armorPierce = 0, bool ranged = false, Unit src = null, bool crit = false)
        {
            if (e.Dead || e.Burrowed || e.Leaked) return;
            if (type == DmgType.Physical) dmg *= 1f - e.Armor * (1f - armorPierce);
            if (ranged) dmg *= e.CoverMul;
            if (dmg <= 0) return;
            e.Hp -= dmg;
            e.HurtT = 0.12f;
            e.Shown = true;
            e.TrailT = 0.5f;
            if (src != null) src.Damage += dmg;
            if (e.Def.Id == "bone_strider" && e.SprintT <= 0) e.SprintT = 1.0f;
            if (Settings_DamageNumbers) Emit(Fx.Damage, e.Pos + new Vector2(0, -12), dmg, null, crit ? Pal.Bronze4 : type == DmgType.Magic ? Pal.DmText : Pal.Bone2, i: crit ? 1 : 0);
            if (e.IsBoss) CheckBossPhase(e);
            if (e.Hp <= 0) Kill(e, src);
        }

        public bool Settings_DamageNumbers = true;

        void Kill(Enemy e, Unit src)
        {
            if (e.Dead) return;
            e.Dead = true;
            Kills++;
            if (src != null) src.Kills++;
            var def = e.Def;
            int dm = (int)MathF.Round(def.Dm * DmMult) + (src?.Def.BountyDm ?? 0);
            int scrap = def.ScrapMax > 0 ? (int)MathF.Round(Rng.Range(def.ScrapMin, def.ScrapMax) * ScrapMult) : 0;
            int relic = 0;
            if (def.Tier == EnemyTier.Large && Rng.Chance(0.03f + 0.02f * Lvl("relic_seeker"))) relic = 1;
            int plasma = 0;
            if (e.IsBoss)
            {
                // Fix: design said "4-6 relics" but also "exactly enough for the next relic-gated evolution";
                // relics are deterministic so stages IV / VI(+VII) / VIII are always reachable after their boss.
                int[] baseRelics = { 4, 8, 12 };
                relic = baseRelics[e.BossKind] + 2 * (e.Cycle - 1) + Lvl("relic_seeker");
                plasma = 10;
                BossesSlain++;
                AddScore(2500 * Depth);
                Banner($"{def.Name} SLAIN  +{relic} RELICS", Pal.RelicText, 4f);
                Emit(Fx.Shake, e.Pos, 9);
                Sound("death_big", 1f, e.Pos);
                Sound("boom", 1f, e.Pos);
            }
            else AddScore(def.Tier == EnemyTier.Large ? 60 : 10);
            Earn(new Cost(dm, scrap, plasma, relic));
            GainXp(def.Tier == EnemyTier.Boss ? 60 : def.Tier == EnemyTier.Large ? 5 : 1);
            HeroEnergy = MathF.Min(HeroMaxEnergy, HeroEnergy + GameData.EnergyPerKill + Lvl("energy_surge"));

            Emit(Fx.Death, e.Pos, def.Tier == EnemyTier.Minion ? 0 : def.Tier == EnemyTier.Large ? 1 : 2, def.Tex, i: e.Corruption);
            Emit(Fx.Coin, e.Pos + new Vector2(0, -16), dm, $"+{dm}", Pal.DmText);
            if (scrap > 0) Emit(Fx.Coin, e.Pos + new Vector2(0, -24), scrap, $"+{scrap} SCRAP", Pal.ScrapText);
            if (relic > 0 && !e.IsBoss) Emit(Fx.Text, e.Pos + new Vector2(0, -32), 0, "+1 RELIC", Pal.RelicText);
            Sound(def.Tier == EnemyTier.Minion ? "death" : "death_big", def.Tier == EnemyTier.Minion ? 0.6f : 0.8f, e.Pos);

            // Scrap Ghouls feed on the fallen nearby
            foreach (var g in Enemies)
                if (!g.Dead && g.Def.Id == "scrap_ghoul" && Vector2.DistanceSquared(g.Pos, e.Pos) < 24 * 24)
                    g.Hp = MathF.Min(g.MaxHp, g.Hp + g.MaxHp * 0.15f);

            // release from blocker
            if (e.HeldBy >= 0) { var u = UnitById(e.HeldBy); if (u != null) u.Held = Math.Max(0, u.Held - 1); e.HeldBy = -1; }
        }

        public void DamageUnit(Unit u, float dmg)
        {
            if (u.Downed) return;
            u.Hp -= dmg;
            if (u.Hp <= 0)
            {
                u.Hp = 0;
                u.Downed = true;
                u.DownT = 8f;
                foreach (var e in Enemies) if (e.HeldBy == u.Id) e.HeldBy = -1;
                u.Held = 0;
                Emit(Fx.UnitDown, u.Feet, 0, "DOWNED", Pal.Bad);
                Sound("unit_down", 0.8f, u.Pos);
                ThreatDirty = true;
            }
        }

        // ------------------------------------------------------------------ bosses (game loop p.12, dev plan C15)
        void CheckBossPhase(Enemy e)
        {
            float f = e.Hp / e.MaxHp;
            int phase = f > 0.66f ? 1 : f > 0.33f ? 2 : 3;
            if (phase <= e.Phase || e.Hp <= 0) return;
            e.Phase = phase;
            e.PauseT = 1.0f; // the window for Q / E
            e.Enraged = phase == 3;
            Emit(Fx.Telegraph, e.Pos, 1.0f, null, phase == 3 ? Pal.Dm3 : Pal.Bad);
            Sound("telegraph", 0.8f, e.Pos);
            if (e.Def.Id == "hollow_leviathan") { e.BurrowT = 1.0f + 2.2f; }
            if (phase == 3) Banner($"{e.Def.Name} IS ENRAGED", Pal.DmText, 2.5f);
        }

        void UpdateBoss(Enemy e, float dt)
        {
            if (e.PauseT > 0) e.PauseT -= dt;
            switch (e.Def.Id)
            {
                case "hollow_leviathan":
                    if (e.BurrowT > 0)
                    {
                        e.BurrowT -= dt;
                        if (!e.Burrowed && e.BurrowT <= 2.2f)
                        {
                            e.Burrowed = true;
                            Emit(Fx.Burrow, e.Pos, 0);
                            Sound("burrow", 1f, e.Pos);
                        }
                        if (e.Burrowed && e.BurrowT <= 0)
                        {
                            // resurface at the same progress on the least defended other front
                            float frac = e.Dist / e.Lane.Length;
                            RefreshThreat(true);
                            Lane best = null; float bt = float.MaxValue;
                            for (int i = 0; i < Map.Lanes.Count; i++)
                            {
                                var l = Map.Lanes[i];
                                if (l.Front == e.Lane.Front) continue;
                                if (LaneThreat[i] < bt) { bt = LaneThreat[i]; best = l; }
                            }
                            if (best != null) { e.Lane = best; e.Dist = frac * best.Length; }
                            e.Burrowed = false;
                            e.Pos = e.Lane.At(e.Dist, false, out e.Dir);
                            Emit(Fx.Burrow, e.Pos, 1);
                            Emit(Fx.Shake, e.Pos, 5);
                            Sound("boom", 0.8f, e.Pos);
                            Banner("THE LEVIATHAN RESURFACES", Pal.Bad, 2f);
                        }
                    }
                    break;

                case "bone_colossus":
                    if (e.TelegraphT > 0)
                    {
                        e.TelegraphT -= dt;
                        if (e.TelegraphT <= 0) ColossusSweep(e);
                    }
                    else if (e.PauseT <= 0)
                    {
                        e.AbilityCd -= dt;
                        if (e.AbilityCd <= 0)
                        {
                            e.AbilityCd = e.Enraged ? 4f : 6f;
                            e.TelegraphT = 1.5f;
                            var perp = new Vector2(-e.Dir.Y, e.Dir.X);
                            e.TeleA = e.Pos - perp * 80f;
                            e.TeleB = e.Pos + perp * 80f;
                            Emit(Fx.Telegraph, e.TeleA, 1.5f, null, Pal.Bad, e.TeleB, 1);
                            Sound("telegraph", 1f, e.Pos);
                        }
                    }
                    break;

                case "deviant_prime":
                    if (e.PauseT <= 0)
                    {
                        e.AbilityCd -= dt;
                        if (e.AbilityCd <= 0)
                        {
                            e.AbilityCd = e.Enraged ? 4f : 6f;
                            var wisp = GameData.Enemy("void_wisp");
                            for (int i = 0; i < 3; i++)
                            {
                                var w = SpawnOn(wisp, e.Lane, MathF.Max(0, e.Dist - 6 - i * 6), -1, Wave);
                                w.Offset = (i - 1) * 7f;
                            }
                            Emit(Fx.Telegraph, e.Pos, 0.6f, null, Pal.Dm3);
                        }
                    }
                    if (e.Enraged)
                    {
                        e.DrainT -= dt;
                        if (e.DrainT <= 0)
                        {
                            e.DrainT = 6f;
                            GateHp -= 1;
                            Emit(Fx.GateHit, Map.GateTarget, 1, null, Pal.Dm3, e.Pos);
                            Sound("gate_hit", 0.7f);
                        }
                    }
                    if (HeroAlive && Vector2.Distance(e.Pos, Map.HeroPost) < 48f) DamageHero(e.AtkDps * dt);
                    break;
            }
        }

        void ColossusSweep(Enemy e)
        {
            float dmg = 450f * MathF.Pow(1.6f, e.Cycle - 1);
            foreach (var u in Units)
            {
                if (u.Downed) continue;
                if (DistToSegment(u.Pos, e.TeleA, e.TeleB) < 16f) DamageUnit(u, dmg);
            }
            if (HeroAlive && DistToSegment(Map.HeroPost, e.TeleA, e.TeleB) < 16f) DamageHero(dmg * 0.3f);
            Emit(Fx.Slash, e.TeleA, 1, null, Pal.Bad, e.TeleB, 99);
            Emit(Fx.Shake, e.Pos, 6);
            Sound("spell_cleave", 1f, e.Pos);
        }

        public static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float l2 = ab.LengthSquared();
            float t = l2 > 0 ? MathHelper.Clamp(Vector2.Dot(p - a, ab) / l2, 0, 1) : 0;
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
