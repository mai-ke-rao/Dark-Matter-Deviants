using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DMD.Core;
using DMD.Data;

namespace DMD.Sim
{
    public sealed class WavePlan
    {
        public int Wave;
        public bool Boss;
        public EnemyDef BossDef;
        public int BossFront = -1;
        public int Surge = -1;
        public bool[] Open = new bool[3];
        public readonly Dictionary<EnemyDef, int> Counts = new();
        public readonly List<SpawnEntry> Entries = new();
        public int Total;
    }

    public struct SpawnEntry
    {
        public float Time;
        public int Front, Group;
        public EnemyDef Def;
        public int Wave;
    }

    public sealed partial class World
    {
        public WavePlan NextPlan;
        readonly List<SpawnEntry> _queue = new();
        float _waveClock;
        int _activeFrom = 1;
        int _groupId;
        public int PendingSpawns => _queue.Count;
        public float[] LaneThreat = new float[4];
        public bool ThreatDirty = true;

        static readonly string[] FrontNames = { "LEFT", "RIGHT", "BOTTOM" };

        // ------------------------------------------------------------------ planning (design: game loop p.10-11, dev plan C8)
        void PlanNextWave() => NextPlan = BuildPlan(Wave);

        /// <summary>Test hook: jump to a wave with a matching Town Hall stage (used by the scripted tour).</summary>
        public void DebugJump(int wave, int stage)
        {
            Wave = wave; WavesCleared = wave - 1; Stage = stage; Depth = (wave - 1) / 10 + 1;
            GateMaxHp += stage * GameData.GateHpPerStage; GateHp = GateMaxHp;
            PlanNextWave();
            ThreatDirty = true;
        }

        WavePlan BuildPlan(int w)
        {
            var p = new WavePlan { Wave = w, Boss = w % 10 == 0 };
            var rng = new Rng(Map.Seed * 31 + w * 977);
            p.Open[2] = true;
            if (w >= 4) p.Open[0] = true;
            if (w >= 7) p.Open[1] = true;
            var fronts = new List<int>();
            for (int f = 0; f < 3; f++) if (p.Open[f]) fronts.Add(f);

            float mobsF = (4f + 1.6f * w + 0.06f * w * w) * CountMult;
            int mobs = (int)MathF.Round(mobsF);
            float share = w < 6 ? 0f : MathF.Min(0.3f, (w - 5) * 0.02f);
            int large = (int)MathF.Round(mobs * share);

            if (p.Boss)
            {
                int bi = (w / 10 - 1) % 3;
                p.BossDef = GameData.Enemies[6 + bi];
                p.BossFront = fronts[rng.Range(0, fronts.Count - 1)];
                // light escort on the other fronts
                mobs = (int)MathF.Round(mobs * 0.4f);
                large = (int)MathF.Round(large * 0.4f);
            }
            else if (w >= 15)
            {
                p.Surge = fronts[rng.Range(0, fronts.Count - 1)];
            }

            // weighted buy from the unlocked pools; the newest type is favoured for two waves after its debut
            List<EnemyDef> Pool(EnemyTier tier)
            {
                var l = new List<EnemyDef>();
                foreach (var e in GameData.Enemies) if (e.Tier == tier && e.Debut <= w) l.Add(e);
                return l;
            }
            EnemyDef Buy(List<EnemyDef> pool)
            {
                float tot = 0;
                foreach (var e in pool) tot += Weight(e);
                float r = rng.NextFloat() * tot;
                foreach (var e in pool) { r -= Weight(e); if (r <= 0) return e; }
                return pool[^1];
            }
            float Weight(EnemyDef e) => (w - e.Debut < 2 ? 3f : 1f) * (e.Id == "void_wisp" ? 0.8f : 1f);

            var buys = new List<EnemyDef>();
            var mp = Pool(EnemyTier.Minion);
            var lp = Pool(EnemyTier.Large);
            for (int i = 0; i < mobs - large; i++) buys.Add(Buy(mp));
            if (lp.Count > 0) for (int i = 0; i < large; i++) buys.Add(Buy(lp));
            else for (int i = 0; i < large; i++) buys.Add(Buy(mp));

            // surge: +40% of a front's share
            if (p.Surge >= 0)
            {
                int extra = (int)MathF.Round(buys.Count / (float)fronts.Count * 0.4f);
                for (int i = 0; i < extra; i++) buys.Add(i % 5 == 4 && lp.Count > 0 ? Buy(lp) : Buy(mp));
            }

            // assign to fronts with a random weight so one lane is always a little heavier
            var frontW = new float[3];
            foreach (int f in fronts) frontW[f] = rng.Range(0.8f, 1.25f) * (f == p.Surge ? 1.4f : 1f) * (p.Boss && f == p.BossFront ? 0.4f : 1f);
            var perFront = new List<EnemyDef>[3];
            for (int f = 0; f < 3; f++) perFront[f] = new List<EnemyDef>();
            float totW = 0;
            foreach (int f in fronts) totW += frontW[f];
            foreach (var e in buys)
            {
                float r = rng.NextFloat() * totW;
                int pick = fronts[^1];
                foreach (int f in fronts) { r -= frontW[f]; if (r <= 0) { pick = f; break; } }
                perFront[pick].Add(e);
            }

            // packs of 3-6 every 2-3 s per front, slowest first so tanks lead their pack
            foreach (int f in fronts)
            {
                var list = perFront[f];
                rng.Shuffle(list);
                float t = rng.Range(0f, 1.6f) + (p.Boss ? 3f : 0f);
                int i = 0;
                while (i < list.Count)
                {
                    int size = Math.Min(list.Count - i, rng.Range(3, 6));
                    var grp = list.GetRange(i, size);
                    grp.Sort((a, b) => a.Speed.CompareTo(b.Speed));
                    int gid = ++_groupId;
                    for (int k = 0; k < grp.Count; k++)
                        p.Entries.Add(new SpawnEntry { Time = t + k * 0.32f, Front = f, Group = gid, Def = grp[k], Wave = w });
                    i += size;
                    t += rng.Range(2f, 3f) * (w > 20 ? 0.85f : 1f);
                }
            }
            if (p.Boss) p.Entries.Add(new SpawnEntry { Time = 1.5f, Front = p.BossFront, Group = -1, Def = p.BossDef, Wave = w });
            p.Entries.Sort((a, b) => a.Time.CompareTo(b.Time));
            foreach (var e in p.Entries) { p.Counts.TryGetValue(e.Def, out int c); p.Counts[e.Def] = c + 1; }
            p.Total = p.Entries.Count;
            return p;
        }

        // ------------------------------------------------------------------ running
        /// <summary>Starts the planned wave. During prep this is the countdown ending or an early call (bonus score);
        /// during a wave it stacks the next wave on top for 50 energy.</summary>
        public bool StartWave(bool called)
        {
            if (GameOver) return false;
            if (Phase == Phase.Prep)
            {
                if (called)
                {
                    int secs = (int)MathF.Ceiling(PrepTimer);
                    if (secs > 0)
                    {
                        AddScore(5 * secs * Wave);
                        Emit(Fx.Text, Map.GateTarget + new Vector2(0, -36), 0, $"EARLY +{5 * secs * Wave}", Pal.Bronze4);
                    }
                }
                Phase = Phase.Wave;
                _activeFrom = Wave;
                _waveClock = 0;
                LeaksThisWave = 0;
                Enqueue(NextPlan);
                Announce(NextPlan);
                return true;
            }
            if (Phase == Phase.Wave && called)
            {
                if (HeroEnergy < GameData.CallWaveEnergy) return false;
                HeroEnergy -= GameData.CallWaveEnergy;
                Wave++;
                AddScore(5 * 20 * Wave);
                int newDepth = (Wave - 1) / 10 + 1;
                if (newDepth != Depth) { Depth = newDepth; Emit(Fx.Depth, Vector2.Zero, Depth, Assets.DepthNames[TilesetIndex]); }
                PlanNextWave();
                Enqueue(NextPlan);
                Announce(NextPlan);
                return true;
            }
            return false;
        }

        void Enqueue(WavePlan p)
        {
            foreach (var e in p.Entries)
            {
                var c = e;
                c.Time += _waveClock;
                _queue.Add(c);
            }
            _queue.Sort((a, b) => a.Time.CompareTo(b.Time));
        }

        void Announce(WavePlan p)
        {
            Sound(p.Boss ? "boss" : "wave");
            if (p.Boss) Banner($"BOSS - {p.BossDef.Name}", Pal.Bad, 3.5f);
            else if (p.Wave == 4) Banner("THE LEFT FRONT OPENS", Pal.Bronze4, 3f);
            else if (p.Wave == 7) Banner("THE RIGHT FRONT OPENS", Pal.Bronze4, 3f);
            else if (p.Surge >= 0) Banner($"WAVE {p.Wave} - {FrontNames[p.Surge]} FRONT SURGES", Pal.DmText, 2.5f);
            else Banner($"WAVE {p.Wave}", Pal.Bone2, 2f);
            foreach (var def in p.Counts.Keys)
                if (def.Debut == p.Wave && def.Tier != EnemyTier.Boss)
                    Emit(Fx.Text, new Vector2(256, 60), 0, $"NEW: {def.Name}", Pal.Bad);
        }

        void UpdateDirector(float dt)
        {
            if (Phase != Phase.Wave) return;
            _waveClock += dt;
            int spawned = 0;
            while (_queue.Count > 0 && _queue[0].Time <= _waveClock && spawned < 6)
            {
                Spawn(_queue[0]);
                _queue.RemoveAt(0);
                spawned++;
            }
        }

        // ------------------------------------------------------------------ spawning + branch choice
        void Spawn(SpawnEntry s)
        {
            var lane = ChooseLane(s.Front, s.Def.Tier == EnemyTier.Boss);
            SpawnOn(s.Def, lane, -10f - Rng.Range(0f, 6f), s.Group, s.Wave);
        }

        public Enemy SpawnOn(EnemyDef def, Lane lane, float dist, int group, int wave)
        {
            var e = new Enemy
            {
                Id = NewId(), Def = def, Lane = lane, Dist = dist, Group = group,
                Offset = def.Tier == EnemyTier.Boss ? 0 : Rng.Range(-9f, 9f) * (def.Flying ? 0.6f : 1f),
                Corruption = Corruption, Anim = Rng.NextFloat() * 10,
            };
            float hpMul = HpScale(wave);
            if (def.Tier == EnemyTier.Boss)
            {
                // Fix: boss HP scales 1.6x per cycle only (not by the per-wave multiplier as well).
                e.Cycle = (wave / 10 - 1) / 3 + 1;
                e.BossKind = (wave / 10 - 1) % 3;
                hpMul = MathF.Pow(1.6f, e.Cycle - 1) * (Difficulty == 0 ? 0.8f : Difficulty == 2 ? 1.25f : 1f);
                e.AbilityCd = 6f;
            }
            // corruption: same enemy, visibly (and actually) worse at deeper depths
            if (def.Tier != EnemyTier.Boss) hpMul *= 1f + 0.1f * e.Corruption;
            e.MaxHp = e.Hp = e.TrailHp = def.Hp * hpMul;
            e.AtkDps = def.Atk * MathF.Sqrt(def.Tier == EnemyTier.Boss ? MathF.Pow(1.6f, e.Cycle - 1) : hpMul);
            e.Pos = lane.At(e.Dist, def.Flying, out e.Dir);
            Enemies.Add(e);
            Emit(Fx.Spawn, lane.Pts[0], def.Tier == EnemyTier.Boss ? 2 : 1);
            return e;
        }

        /// <summary>
        /// Enemy AI: on a forked front, mobs weigh each branch by the defensive DPS covering it and prefer the weaker one
        /// (soft-max, so the player still sees traffic on both). Bosses always take the weakest branch.
        /// </summary>
        public Lane ChooseLane(int front, bool boss)
        {
            Lane a = null, b = null;
            foreach (var l in Map.Lanes)
                if (l.Front == front) { if (a == null) a = l; else b = l; }
            if (b == null) return a;
            RefreshThreat();
            float ta = LaneThreat[Map.Lanes.IndexOf(a)], tb = LaneThreat[Map.Lanes.IndexOf(b)];
            if (boss) return ta <= tb ? a : b;
            float scale = 0.35f * (ta + tb) + 10f;
            float pa = 1f / (1f + MathF.Exp((ta - tb) / scale));
            return Rng.NextFloat() < pa ? a : b;
        }

        public void RefreshThreat(bool force = false)
        {
            if (!ThreatDirty && !force) return;
            ThreatDirty = false;
            for (int li = 0; li < Map.Lanes.Count; li++)
            {
                var lane = Map.Lanes[li];
                float threat = 0;
                foreach (var u in Units)
                {
                    if (u.Downed) continue;
                    float r = u.Def.Range * 16f * UnitRangeMult;
                    int inRange = 0;
                    for (float d = 0; d < lane.Length; d += 8f)
                        if (Vector2.DistanceSquared(lane.At(d, false, out _), u.Pos) <= r * r) inRange++;
                    float dps = u.Def.Dmg * u.Def.Rate * UnitDmgMult * UnitRateMult * (1 + u.Def.Splash * 0.5f) * (1 + u.Def.Chain * 0.4f);
                    threat += dps * inRange * 8f / 16f + u.Def.Blocker * 15f * (inRange > 0 ? 1 : 0);
                }
                LaneThreat[li] = threat;
            }
        }
    }
}
