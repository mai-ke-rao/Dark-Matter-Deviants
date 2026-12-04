using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DMD.Core;
using DMD.Data;

namespace DMD.Sim
{
    public sealed class ActiveSpell
    {
        public SpellDef Def;
        public Vector2 Pos;
        public float T, Radius, Dmg, NextHit;
        public int Hits;
        public bool Done;
    }

    public sealed partial class World
    {
        public float HeroHp, HeroMaxHp, HeroMana, HeroEnergy, HeroDownT, HeroAtkCd, HeroAnimT;
        public float[] SpellCd = new float[2];
        public int HeroLevel = 1, HeroXp;
        public bool HeroFaceLeft;
        public readonly List<ActiveSpell> Spells = new();

        public bool HeroAlive => HeroDownT <= 0;
        public float HeroMaxMana => GameData.BaseMana + 20 * Lvl("mana_font") + 3 * (HeroLevel - 1);
        public float HeroManaRegen => GameData.BaseManaRegen + Lvl("mana_regen") + 0.5f * Lvl("mana_font") + (HeroDef.Index == 1 ? 1 : 0);
        public float HeroMaxEnergy => GameData.BaseEnergy + 20 * Lvl("energy_surge");
        public int XpNeed => 12 + 8 * HeroLevel + HeroLevel * HeroLevel;
        public float HeroBaseHp() => HeroDef.Hp * (1f + 0.25f * Lvl("max_health")) * (1f + 0.05f * (HeroLevel - 1));
        public float HeroDamage => HeroDef.AtkDmg * (1f + 0.3f * (Stage - 1)) * (1f + 0.25f * Lvl("hero_might")) * (1f + 0.04f * (HeroLevel - 1));
        public float HeroRange => HeroDef.AtkRange * 16f;

        void InitHero()
        {
            HeroMaxHp = HeroHp = HeroBaseHp();
            HeroMana = HeroMaxMana;
            HeroEnergy = 30;
        }

        public SpellDef SpellOf(int slot) => slot == 0 ? HeroDef.Q : HeroDef.E;
        public int SpellMana(int slot) => (int)MathF.Round(SpellOf(slot).Mana * SpellCostMult);
        public float SpellRadius(int slot) => SpellOf(slot).Radius * 16f * SpellRadiusMult;
        public bool SpellUnlocked(int slot) => slot == 0 || Stage >= 3;

        void GainXp(int xp)
        {
            HeroXp += xp;
            while (HeroXp >= XpNeed)
            {
                HeroXp -= XpNeed;
                HeroLevel++;
                float r = HeroHp / HeroMaxHp;
                HeroMaxHp = HeroBaseHp();
                HeroHp = HeroMaxHp * r;
                Emit(Fx.LevelUp, Map.HeroPost + new Vector2(0, -24), HeroLevel, $"LEVEL {HeroLevel}", Pal.DmText);
                Sound("levelup", 0.8f);
            }
        }

        public void DamageHero(float dmg)
        {
            if (!HeroAlive) return;
            HeroHp -= dmg;
            if (HeroHp <= 0)
            {
                HeroHp = 0;
                HeroDownT = GameData.HeroRespawn;
                Banner($"{HeroDef.Name} IS DOWN", Pal.Bad, 2f);
                Sound("unit_down", 1f);
            }
        }

        void UpdateHero(float dt)
        {
            HeroMana = MathF.Min(HeroMaxMana, HeroMana + HeroManaRegen * dt);
            HeroMaxHp = HeroBaseHp();
            for (int i = 0; i < 2; i++) if (SpellCd[i] > 0) SpellCd[i] -= dt;
            if (HeroAnimT > 0) HeroAnimT -= dt;
            if (!HeroAlive)
            {
                HeroDownT -= dt;
                if (HeroDownT <= 0) { HeroHp = HeroMaxHp; Emit(Fx.Pulse, Map.HeroPost, 24, null, Pal.HeroColor(HeroDef.Index)); }
                return;
            }
            if (Phase == Phase.Prep) HeroHp = MathF.Min(HeroMaxHp, HeroHp + HeroMaxHp * 0.1f * dt);

            HeroAtkCd -= dt;
            if (HeroAtkCd > 0) return;
            // basic attack: automatic, closest enemy in range
            var t = PickTarget(Map.HeroPost, HeroRange, TargetMode.Close, true);
            if (t == null) return;
            HeroAtkCd = 1f / (HeroDef.AtkRate * (1f + 0.03f * (Stage - 1)));
            HeroAnimT = 0.25f;
            HeroFaceLeft = t.Pos.X < Map.HeroPost.X;
            bool crit = HeroDef.Index == 3 && Rng.Chance(0.2f);
            float dmg = HeroDamage * (crit ? 2f : 1f);
            string hid = HeroIds[HeroDef.Index];
            int tier = Stage;
            var from = Map.HeroPost + new Vector2(0, -16);
            switch (HeroDef.AtkKind)
            {
                case AttackKind.Melee:
                    // the Void Warden is the frontline: double damage against bosses
                    foreach (var e in Enemies)
                        if (e.Targetable && Vector2.DistanceSquared(e.Pos, t.Pos) <= HeroDef.AtkSplash * HeroDef.AtkSplash * 256)
                            Damage(e, e.IsBoss ? dmg * 2f : dmg, HeroDef.AtkType, 0, false, null, crit);
                    if (Stage >= 5) // second arc
                        foreach (var e in Enemies)
                            if (e.Targetable && e != t && Vector2.DistanceSquared(e.Pos, Map.HeroPost) <= HeroRange * HeroRange)
                                Damage(e, dmg * 0.5f, HeroDef.AtkType, 0, false);
                    Emit(Fx.Slash, t.Pos + new Vector2(0, -6), HeroFaceLeft ? -1 : 1, $"{hid}_attack_t{tier}", i: tier);
                    Sound("melee", 0.8f, t.Pos);
                    break;
                case AttackKind.Projectile:
                    Projectiles.Add(new Projectile
                    {
                        Pos = from, Start = from, TargetId = t.Id, TargetPos = t.Pos, Speed = 260f, Dmg = dmg, Type = HeroDef.AtkType,
                        Splash = HeroDef.AtkSplash * 16f * (Stage >= 4 ? 1.3f : 1f), FromHero = true, Crit = crit,
                        Tex = $"spells/{hid}_attack_t{tier}_projectile", Impact = $"{hid}_attack_t{tier}_impact",
                    });
                    Sound(HeroDef.Index == 2 ? "rivet" : "magic", 0.7f, t.Pos);
                    break;
                default:
                    Damage(t, dmg, HeroDef.AtkType, Stage >= 7 ? 0.3f : 0, true, null, crit);
                    Emit(Fx.Tracer, from, 1, $"{hid}_attack_t{tier}", Pal.Mana3, t.Pos + new Vector2(0, -6), tier);
                    Sound("rifle", 0.7f, t.Pos);
                    break;
            }
        }

        // ------------------------------------------------------------------ spells (sheet 6)
        public string CanCast(int slot)
        {
            if (!SpellUnlocked(slot)) return "E UNLOCKS AT TOWN HALL III";
            if (!HeroAlive) return "THE HERO IS DOWN";
            if (SpellCd[slot] > 0) return "ON COOLDOWN";
            if (HeroMana < SpellMana(slot)) return "NOT ENOUGH MANA";
            return null;
        }

        public bool Cast(int slot, Vector2 at)
        {
            if (CanCast(slot) != null) return false;
            var def = SpellOf(slot);
            at.X = MathHelper.Clamp(at.X, 0, Map.W * 16);
            at.Y = MathHelper.Clamp(at.Y, 32, Map.H * 16);
            HeroMana -= SpellMana(slot);
            SpellCd[slot] = def.Cd * SpellCdMult;
            HeroAnimT = 0.4f;
            var s = new ActiveSpell { Def = def, Pos = at, Radius = def.Radius * 16f * SpellRadiusMult, Dmg = def.Dmg * SpellDmgMult };
            Spells.Add(s);
            Emit(Fx.Spell, at, s.Radius, def.Fx, i: slot);
            Sound(def.Sfx, 1f, at);
            Emit(Fx.Shake, at, 3);
            if (def.Id == "dead_mans_volley") Emit(Fx.Mark, at, s.Radius);

            // instant effects
            switch (def.Id)
            {
                case "crimson_bastion":
                    foreach (var e in InRadius(at, s.Radius))
                    {
                        Damage(e, s.Dmg, DmgType.Physical);
                        e.StunT = MathF.Max(e.StunT, e.IsBoss ? def.Stun * 0.5f : def.Stun);
                        e.ShredAmt = def.Shred; e.ShredT = def.Duration;
                    }
                    s.Done = true;
                    break;
                case "blood_oath_cleave":
                    float rx = s.Radius, ry = s.Radius * 0.6f;
                    foreach (var e in Enemies)
                    {
                        if (!e.Targetable) continue;
                        float dx = (e.Pos.X - at.X) / rx, dy = (e.Pos.Y - at.Y) / ry;
                        if (dx * dx + dy * dy <= 1f) Damage(e, s.Dmg, DmgType.Physical);
                    }
                    s.Done = true;
                    break;
                case "acid_barrage":
                    foreach (var e in InRadius(at, s.Radius))
                    {
                        Damage(e, s.Dmg, DmgType.Physical);
                        e.ShredAmt = def.Shred; e.ShredT = def.Duration;
                    }
                    Emit(Fx.Acid, at, s.Radius, null, Pal.En3, null, (int)(def.Duration * 10));
                    break;
                case "frost_lantern":
                    foreach (var e in InRadius(at, s.Radius))
                    {
                        Damage(e, s.Dmg, DmgType.Magic);
                        e.FreezeT = MathF.Max(e.FreezeT, e.IsBoss ? 1f : def.Freeze);
                    }
                    s.Done = true;
                    break;
            }
            return true;
        }

        IEnumerable<Enemy> InRadius(Vector2 at, float r)
        {
            var list = new List<Enemy>();
            foreach (var e in Enemies)
                if (e.Targetable && Vector2.DistanceSquared(e.Pos, at) <= r * r) list.Add(e);
            return list;
        }

        void UpdateSpells(float dt)
        {
            foreach (var s in Spells)
            {
                if (s.Done) continue;
                s.T += dt;
                var def = s.Def;
                switch (def.Id)
                {
                    case "rift_collapse":
                        // pull along the lane toward the centre, then implode
                        foreach (var e in Enemies)
                        {
                            if (!e.Targetable || Vector2.DistanceSquared(e.Pos, s.Pos) > s.Radius * s.Radius * 1.4f) continue;
                            float target = e.Lane.Project(s.Pos);
                            float pull = 56f * dt * (e.IsBoss ? 0.3f : 1f);
                            e.Dist += MathHelper.Clamp(target - e.Dist, -pull, pull);
                            e.Offset *= 1f - dt * 2f;
                        }
                        if (s.T >= def.Duration)
                        {
                            foreach (var e in InRadius(s.Pos, s.Radius)) Damage(e, s.Dmg, DmgType.Magic);
                            Emit(Fx.Shake, s.Pos, 6);
                            Emit(Fx.Pulse, s.Pos, s.Radius, null, Pal.Dm3);
                            Sound("boom", 0.8f, s.Pos);
                            s.Done = true;
                        }
                        break;
                    case "shard_storm":
                    case "dead_mans_volley":
                    {
                        float delay = def.Id == "dead_mans_volley" ? 0.5f : 0f;
                        float window = def.Duration - delay;
                        while (s.Hits < def.Hits && s.T >= delay + window * s.Hits / def.Hits)
                        {
                            float a = Rng.NextFloat() * MathF.PI * 2, r = MathF.Sqrt(Rng.NextFloat()) * s.Radius;
                            // bias each hit toward an enemy inside the circle so the rain feels aimed
                            var pos = s.Pos + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
                            Enemy pick = null;
                            foreach (var e in Enemies)
                                if (e.Targetable && Vector2.DistanceSquared(e.Pos, s.Pos) <= s.Radius * s.Radius && Rng.Chance(0.35f)) { pick = e; break; }
                            if (pick != null) pos = pick.Pos;
                            foreach (var e in InRadius(pos, 15f)) Damage(e, s.Dmg, def.Id == "shard_storm" ? DmgType.Magic : DmgType.Physical);
                            Emit(Fx.Impact, pos, 8, def.Id == "shard_storm" ? "witch_attack_t5_impact" : "revenant_attack_t6_impact");
                            s.Hits++;
                        }
                        if (s.Hits >= def.Hits) s.Done = true;
                        break;
                    }
                    case "overload_grid":
                        while (s.Hits < def.Hits && s.T >= def.Duration * s.Hits / (def.Hits - 1))
                        {
                            foreach (var e in InRadius(s.Pos, s.Radius))
                            {
                                Damage(e, s.Dmg, DmgType.Magic);
                                e.StunT = MathF.Max(e.StunT, e.IsBoss ? 0.05f : def.Stun);
                                Emit(Fx.Chain, s.Pos, 0, null, Pal.En3, e.Pos + new Vector2(0, -6));
                            }
                            Sound("zap", 0.7f, s.Pos);
                            s.Hits++;
                        }
                        if (s.Hits >= def.Hits) s.Done = true;
                        break;
                    case "acid_barrage":
                        foreach (var e in InRadius(s.Pos, s.Radius))
                        {
                            e.ShredAmt = MathF.Max(e.ShredT > 0 ? e.ShredAmt : 0, def.Shred);
                            e.ShredT = MathF.Max(e.ShredT, 0.5f);
                        }
                        if (s.T >= def.Duration) s.Done = true;
                        break;
                }
            }
            Spells.RemoveAll(s => s.Done);
        }

        // ------------------------------------------------------------------ save / load (between waves only)
        public sealed class SaveData
        {
            public int Version = 2;
            public int Seed, Hero, Difficulty, Wave, WavesCleared, Stage, Depth, Dm, Scrap, Plasma, Relic;
            public float GateHp, GateMaxHp, Time, HeroMana, HeroEnergy;
            public long Score;
            public int CleanStreak, BossesSlain, Kills, HeroLevel, HeroXp, NextId, GroupId;
            public uint RngState;
            public Dictionary<string, int> Up = new();
            public List<int[]> Units = new(); // [hero, tier, mode, x0, y0, x1, y1, ...]
            public int[][] Paid;
        }

        public SaveData ToSave()
        {
            var s = new SaveData
            {
                Seed = Map.Seed, Hero = HeroDef.Index, Difficulty = Difficulty, Wave = Wave, WavesCleared = WavesCleared,
                Stage = Stage, Depth = Depth, Dm = Dm, Scrap = Scrap, Plasma = Plasma, Relic = Relic,
                GateHp = GateHp, GateMaxHp = GateMaxHp, Time = Time, HeroMana = HeroMana, HeroEnergy = HeroEnergy,
                Score = Score, CleanStreak = CleanStreak, BossesSlain = BossesSlain, Kills = Kills,
                HeroLevel = HeroLevel, HeroXp = HeroXp, NextId = _nextId, GroupId = _groupId, RngState = Rng.State,
                Up = new Dictionary<string, int>(Up),
            };
            var paid = new List<int[]>();
            foreach (var u in Units)
            {
                var arr = new List<int> { u.Def.Hero, u.Def.Tier, (int)u.Mode };
                foreach (var b in u.Cells) { arr.Add(b.X); arr.Add(b.Y); }
                s.Units.Add(arr.ToArray());
                paid.Add(new[] { u.Paid.Dm, u.Paid.Scrap, u.Paid.Plasma, u.Paid.Relic });
            }
            s.Paid = paid.ToArray();
            return s;
        }

        public static World FromSave(SaveData s)
        {
            var w = new World(s.Seed, s.Hero, s.Difficulty);
            w.Wave = s.Wave; w.WavesCleared = s.WavesCleared; w.Stage = s.Stage; w.Depth = s.Depth;
            w.Dm = s.Dm; w.Scrap = s.Scrap; w.Plasma = s.Plasma; w.Relic = s.Relic;
            w.GateHp = s.GateHp; w.GateMaxHp = s.GateMaxHp; w.Time = s.Time;
            w.Score = s.Score; w.CleanStreak = s.CleanStreak; w.BossesSlain = s.BossesSlain; w.Kills = s.Kills;
            w.HeroLevel = s.HeroLevel; w.HeroXp = s.HeroXp; w._nextId = s.NextId; w._groupId = s.GroupId;
            w.Rng.State = s.RngState;
            foreach (var kv in s.Up) w.Up[kv.Key] = kv.Value;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var a = s.Units[i];
                var def = GameData.Unit(a[0], a[1]);
                var cells = new List<Block>();
                for (int k = 3; k + 1 < a.Length; k += 2) { var b = w.Map.BlockOf(a[k], a[k + 1]); if (b != null) cells.Add(b); }
                if (cells.Count != def.Footprint) continue;
                var u = new Unit { Id = w.NewId(), Def = def, Mode = (TargetMode)a[2] };
                u.MaxHp = u.Hp = def.Hp * w.UnitHpMult;
                if (s.Paid != null && i < s.Paid.Length) u.Paid = new Cost(s.Paid[i][0], s.Paid[i][1], s.Paid[i][2], s.Paid[i][3]);
                else u.Paid = def.Cost;
                w.Occupy(u, cells);
                w.Units.Add(u);
            }
            w.HeroMaxHp = w.HeroHp = w.HeroBaseHp();
            w.HeroMana = MathF.Min(w.HeroMaxMana, s.HeroMana);
            w.HeroEnergy = s.HeroEnergy;
            w.BeginPrep(first: false);
            w.Saved = true;
            w.Events.Clear();
            return w;
        }
    }
}
