using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DMD.Core;
using DMD.Data;

namespace DMD.Sim
{
    public enum Phase { Prep, Wave, Over }

    /// <summary>
    /// The whole run: map, wallet, gate, hero, units, enemies and the wave director. Pure game logic; the view reads it
    /// and drains <see cref="Events"/> for effects. Advanced in fixed 1/60 s steps.
    /// </summary>
    public sealed partial class World
    {
        public const float Step = 1f / 60f;

        public Map Map;
        public Rng Rng;
        public HeroDef HeroDef;
        public int Difficulty;
        public Phase Phase = Phase.Prep;
        public float PrepTimer, PrepTotal, Time;
        public int Wave;            // the wave that is running, or the next wave during prep
        public int WavesCleared;
        public int Stage = 1;
        public int Depth = 1;
        public int Dm = 150, Scrap = 40, Plasma, Relic;
        public float GateHp, GateMaxHp;
        public long Score;
        public int CleanStreak, BossesSlain, Kills, LeaksThisWave;
        public bool GameOver;
        public readonly Dictionary<string, int> Up = new();

        public readonly List<Enemy> Enemies = new();
        public readonly List<Unit> Units = new();
        public readonly List<Projectile> Projectiles = new();
        public readonly List<FxEvent> Events = new();
        int _nextId = 1;

        public World(int seed, int hero, int difficulty)
        {
            Rng = new Rng(seed);
            Map = MapGen.Generate(seed);
            HeroDef = GameData.Heroes[hero];
            Difficulty = difficulty;
            Wave = 1;
            GateMaxHp = GameData.GateBaseHp + (hero == 0 ? 10 : 0);
            GateHp = GateMaxHp;
            InitHero();
            BeginPrep(first: true);
        }

        public int NewId() => _nextId++;
        public int Lvl(string id) => Up.TryGetValue(id, out var v) ? v : 0;

        // ------------------------------------------------------------------ derived stats (one place for all modifiers)
        public float DmMult => 1f + 0.15f * Lvl("dm_yield");
        public float ScrapMult => 1f + 0.25f * Lvl("salvage");
        public float UnitDmgMult => 1f + 0.15f * Lvl("sharp_edge");
        public float UnitRateMult => 1f + 0.10f * Lvl("rapid_fire");
        public float UnitRangeMult => 1f + 0.08f * Lvl("far_sight");
        public float UnitHpMult => 1f + 0.25f * Lvl("iron_skin");
        public float SpellDmgMult => (1f + 0.20f * Lvl("spell_power")) * (1f + 0.03f * (HeroLevel - 1));
        public float SpellRadiusMult => 1f + 0.12f * Lvl("wide_rift");
        public float SpellCdMult => 1f - 0.10f * Lvl("quick_cast");
        public float SpellCostMult => 1f - 0.06f * Lvl("quick_cast");
        public float SellRefund => 0.75f + 0.04f * Lvl("swift_step");
        public float MoveCost => GameData.MoveEnergy - 4 * Lvl("swift_step");
        public float StreakMult => MathF.Min(3f, 1f + 0.1f * CleanStreak);
        public float ScoreMult => StreakMult * (Stage >= 9 ? 2f : 1f);
        public int UpgradeCap => GameData.UpgradeCap(Stage);
        public int TilesetIndex => (Depth - 1) % 6;
        public int Corruption => Math.Min(3, Depth - 1);

        public float HpScale(int w)
        {
            float k = 1f + 0.08f * (w - 1) + 0.004f * (w - 1) * (w - 1);
            return k * (Difficulty == 0 ? 0.8f : Difficulty == 2 ? 1.25f : 1f);
        }

        public float CountMult => Difficulty == 0 ? 1.2f : Difficulty == 2 ? 1.75f : 1.5f;

        public Cost UnitCost(UnitDef d)
        {
            var c = d.Cost;
            if (HeroDef.Index == 2) c.Dm = (int)MathF.Round(c.Dm * 0.9f);
            return c;
        }

        // ------------------------------------------------------------------ wallet
        public bool CanAfford(Cost c) => Dm >= c.Dm && Scrap >= c.Scrap && Plasma >= c.Plasma && Relic >= c.Relic;
        public void Spend(Cost c) { Dm -= c.Dm; Scrap -= c.Scrap; Plasma -= c.Plasma; Relic -= c.Relic; }
        public void Earn(Cost c) { Dm += c.Dm; Scrap += c.Scrap; Plasma += c.Plasma; Relic += c.Relic; }

        public void AddScore(float pts) => Score += (long)MathF.Round(pts * ScoreMult);

        public void Emit(Fx kind, Vector2 a, float value = 0, string text = null, Color? color = null, Vector2? b = null, int i = 0)
            => Events.Add(new FxEvent { Kind = kind, A = a, B = b ?? a, Value = value, Text = text, Color = color ?? Color.White, I = i });

        public void Banner(string text, Color color, float dur = 2.5f) => Emit(Fx.Banner, Vector2.Zero, dur, text, color);
        public void Sound(string name, float vol = 1f, Vector2? at = null) => Emit(Fx.Sound, at ?? new Vector2(256, 144), vol, name);

        // ------------------------------------------------------------------ tick
        public void Tick()
        {
            if (GameOver) return;
            float dt = Step;
            Time += dt;

            if (Phase == Phase.Prep)
            {
                PrepTimer -= dt;
                if (PrepTimer <= 0) StartWave(false);
            }

            UpdateDirector(dt);
            UpdateHero(dt);
            UpdateSpells(dt);
            UpdateUnits(dt);
            UpdateEnemies(dt);
            UpdateProjectiles(dt);

            Enemies.RemoveAll(e => e.Dead || e.Leaked);
            Projectiles.RemoveAll(p => p.Dead);

            // the gate falling is checked first so a boss leak never counts as a cleared wave
            if (GateHp <= 0 && !GameOver)
            {
                GateHp = 0;
                GameOver = true;
                Phase = Phase.Over;
                Sound("gameover");
                Emit(Fx.Shake, Map.GateTarget, 8);
                return;
            }

            if (Phase == Phase.Wave && PendingSpawns == 0 && Enemies.Count == 0) WaveCleared();
        }

        // ------------------------------------------------------------------ phases
        void BeginPrep(bool first = false)
        {
            Phase = Phase.Prep;
            bool boss = Wave % 10 == 0;
            PrepTotal = first ? 60f : boss ? 30f : Wave > 20 ? 15f : 20f;
            PrepTimer = PrepTotal;
            PlanNextWave();
            // units mend and stand back up between waves
            foreach (var u in Units)
            {
                u.MaxHp = u.Def.Hp * UnitHpMult;
                u.Hp = u.MaxHp;
                u.Downed = false;
                u.Held = 0;
            }
            ThreatDirty = true;
        }

        void WaveCleared()
        {
            int clearedWave = Wave;
            WavesCleared = Math.Max(WavesCleared, clearedWave);
            bool clean = LeaksThisWave == 0;
            int dm = 0, scrap = 0, plasma = 0;
            // waves called early stack; every wave in the block pays out
            for (int w = Math.Min(_activeFrom, clearedWave); w <= clearedWave; w++)
            {
                dm += 50 + 10 * w;
                scrap += 5;
                foreach (var u in Units) scrap += u.Def.ScrapPerWave;
                if (clean)
                {
                    CleanStreak++;
                    // Fix: design paid +1 plasma per clean wave, far too little for 20-70 plasma upgrades.
                    plasma += 5 + w / 2 + 2 * Lvl("condenser");
                    if (CleanStreak % 5 == 0) plasma += 10;
                }
                AddScore(100 * w);
            }
            if (!clean) CleanStreak = 0;
            scrap = (int)MathF.Round(scrap * ScrapMult);
            Earn(new Cost(dm, scrap, plasma));
            Emit(Fx.Text, Map.GateTarget + new Vector2(0, -40), 0, $"+{dm} DM", Pal.DmText);
            if (plasma > 0) Emit(Fx.Text, Map.GateTarget + new Vector2(0, -30), 0, $"CLEAN +{plasma} PLASMA", Pal.PlText);
            Banner(clean ? $"WAVE {clearedWave} CLEARED - CLEAN" : $"WAVE {clearedWave} CLEARED", clean ? Pal.Good : Pal.Bone2, 2f);
            Sound("coin");

            LeaksThisWave = 0;
            Wave = clearedWave + 1;
            int newDepth = (Wave - 1) / 10 + 1;
            if (newDepth != Depth)
            {
                Depth = newDepth;
                Emit(Fx.Depth, Vector2.Zero, Depth, Assets.DepthNames[TilesetIndex]);
                Sound("depth");
            }
            BeginPrep();
            Saved = false;
        }

        /// <summary>Set by the scene after it writes the between-wave save.</summary>
        public bool Saved;

        public bool CanEvolve(out string reason)
        {
            reason = null;
            if (Stage >= 9) { reason = "FULLY ASCENDED"; return false; }
            var s = GameData.Stages[Stage + 1];
            if (Phase != Phase.Prep) { reason = "ONLY BETWEEN WAVES"; return false; }
            if (WavesCleared < s.NeedCleared) { reason = s.NeedCleared % 10 == 0 ? $"SLAY THE WAVE {s.NeedCleared} BOSS" : $"REACH WAVE {s.NeedCleared + 1}"; return false; }
            if (!CanAfford(s.Cost)) { reason = "NOT ENOUGH RESOURCES"; return false; }
            return true;
        }

        public bool Evolve()
        {
            if (!CanEvolve(out _)) return false;
            var s = GameData.Stages[Stage + 1];
            Spend(s.Cost);
            Stage++;
            GateMaxHp += GameData.GateHpPerStage;
            GateHp = MathF.Min(GateMaxHp, GateHp + GameData.GateHpPerStage);
            Emit(Fx.Evolve, Map.GateTarget, Stage);
            Banner($"TOWN HALL {GameData.Roman[Stage]} - {s.Name}", Pal.Bronze4, 3f);
            Sound("evolve");
            ThreatDirty = true;
            return true;
        }

        public bool BlockOpen(Block b) => b.UnlockStage <= Stage;

        public int OpenBlocks()
        {
            int n = 0;
            foreach (var b in Map.Blocks) if (BlockOpen(b)) n++;
            return n;
        }

        public bool CanBuy(UpgradeDef u, out string reason)
        {
            reason = null;
            int lvl = Lvl(u.Id);
            if (Stage < u.UnlockStage) { reason = $"TOWN HALL {GameData.Roman[u.UnlockStage]}"; return false; }
            if (lvl >= UpgradeCap) { reason = lvl >= 5 ? "MAX" : "CAP - EVOLVE"; return false; }
            if (!CanAfford(u.CostAt(lvl))) { reason = "TOO POOR"; return false; }
            return true;
        }

        public bool Buy(UpgradeDef u)
        {
            if (!CanBuy(u, out _)) return false;
            Spend(u.CostAt(Lvl(u.Id)));
            Up[u.Id] = Lvl(u.Id) + 1;
            switch (u.Id)
            {
                case "core_shield": GateMaxHp += 8; GateHp += 8; break;
                case "iron_skin":
                    foreach (var un in Units) { float r = un.Hp / un.MaxHp; un.MaxHp = un.Def.Hp * UnitHpMult; un.Hp = un.MaxHp * r; }
                    break;
                case "mana_font": break;
                case "max_health": HeroMaxHp = HeroBaseHp(); HeroHp = MathF.Min(HeroMaxHp, HeroHp + HeroDef.Hp * 0.25f); break;
            }
            ThreatDirty = true;
            Sound("levelup", 0.7f);
            return true;
        }
    }
}
