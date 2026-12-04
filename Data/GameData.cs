using System;

namespace DMD.Data
{
    public enum EnemyTier { Minion, Large, Boss }
    public enum DmgType { Physical, Magic }
    public enum AttackKind { Melee, Projectile, Hitscan, Pulse, Lob, Chain }
    public enum TargetMode { First, Strong, Close, Last }

    public struct Cost
    {
        public int Dm, Scrap, Plasma, Relic;
        public Cost(int dm, int scrap = 0, int plasma = 0, int relic = 0) { Dm = dm; Scrap = scrap; Plasma = plasma; Relic = relic; }
        public static Cost operator *(Cost c, float k) => new((int)MathF.Round(c.Dm * k), (int)MathF.Round(c.Scrap * k), (int)MathF.Round(c.Plasma * k), (int)MathF.Round(c.Relic * k));
        public bool IsZero => Dm == 0 && Scrap == 0 && Plasma == 0 && Relic == 0;
    }

    public sealed class EnemyDef
    {
        public string Id, Name, Tex, Desc;
        public EnemyTier Tier;
        public float Hp, Speed, Armor, Atk;
        public int Leak, Budget, Dm, ScrapMin, ScrapMax, Debut;
        public bool Flying;
        public int Index;
    }

    public sealed class UnitDef
    {
        public int Hero, Tier;
        public string Name, Tex, Desc;
        public int Footprint;
        public Cost Cost;
        public AttackKind Kind;
        public DmgType Type;
        public float Dmg, Rate, Range, Splash, Hp;
        public int Blocker, Pierce, Chain;
        public bool HitsAir = true;
        public float SlowAmt, SlowDur, StunDur, ShredAmt, ShredDur, AuraDmg, AuraSlow, Execute, Crit, ArmorPierce, Lifesteal, Pull;
        public int StunEvery;
        public int ScrapPerWave, BountyDm;
        public TargetMode Target = TargetMode.First;
        public int FxTier; // which hero attack-tier sprite this unit fires
    }

    public sealed class SpellDef
    {
        public string Id, Name, Desc, Fx, Sfx;
        public int Mana;
        public float Cd, Radius, Dmg;
        public int Hits;
        public float Stun, Freeze, Shred, Duration;
        public bool Crescent, Pull;
    }

    public sealed class HeroDef
    {
        public int Index;
        public string Id, Name, Role, Desc, Passive, AttackName;
        public float Hp, AtkDmg, AtkRate, AtkRange, AtkSplash;
        public AttackKind AtkKind;
        public DmgType AtkType;
        public SpellDef Q, E;
    }

    public sealed class StageDef
    {
        public int Stage;
        public string Name, Desc;
        public int NeedCleared;
        public Cost Cost;
        public int MaxUnitTier;
        public string Unlocks;
    }

    public enum UpTab { Core, Units, Spells, Hero }

    public sealed class UpgradeDef
    {
        public string Id, Name, Icon, Desc;
        public UpTab Tab;
        public int UnlockStage;
        public Cost BaseCost;
        public float CostGrowth = 1.6f;
        public Func<int, string> Effect;
        public Cost CostAt(int level) => BaseCost * MathF.Pow(CostGrowth, level);
    }

    /// <summary>
    /// All tuning numbers. Values follow the design PDFs; where the PDFs contradict themselves the fix is noted inline.
    /// Distances are in tiles (16 px), speeds in tiles per second.
    /// </summary>
    public static class GameData
    {
        public const int Tile = 16;

        // ---------------------------------------------------------------- enemies (sheet 5 + game loop p.11)
        public static readonly EnemyDef[] Enemies =
        {
            new() { Id = "husk_crawler", Name = "HUSK CRAWLER", Tex = "minion_1_husk_crawler", Tier = EnemyTier.Minion, Hp = 20, Speed = 1.55f, Atk = 3, Leak = 1, Budget = 1, Dm = 4, Debut = 1, Desc = "Swarmer. Low HP, comes in packs." },
            new() { Id = "scrap_ghoul", Name = "SCRAP GHOUL", Tex = "minion_3_scrap_ghoul", Tier = EnemyTier.Minion, Hp = 45, Speed = 1.15f, Atk = 6, Leak = 1, Budget = 1, Dm = 5, ScrapMin = 1, ScrapMax = 1, Debut = 3, Desc = "Grunt. Gnaws on blockers, drops scrap." },
            new() { Id = "void_wisp", Name = "VOID WISP", Tex = "minion_2_void_wisp", Tier = EnemyTier.Minion, Hp = 30, Speed = 1.25f, Atk = 5, Leak = 1, Budget = 1, Dm = 5, Flying = true, Debut = 5, Desc = "Flyer. Ignores blockers and dives at the hero." },
            new() { Id = "carapace_brute", Name = "CARAPACE BRUTE", Tex = "large_1_carapace_brute", Tier = EnemyTier.Large, Hp = 260, Speed = 0.75f, Armor = 0.45f, Atk = 8, Leak = 3, Budget = 5, Dm = 25, ScrapMin = 5, ScrapMax = 10, Debut = 7, Desc = "Tank. Its shell shields the pack behind it." },
            new() { Id = "bone_strider", Name = "BONE STRIDER", Tex = "large_2_bone_strider", Tier = EnemyTier.Large, Hp = 140, Speed = 2.1f, Armor = 0.1f, Atk = 6, Leak = 3, Budget = 5, Dm = 25, ScrapMin = 5, ScrapMax = 8, Debut = 12, Desc = "Runner. Sprints when hurt. Punishes thin lanes." },
            new() { Id = "rift_hulk", Name = "RIFT HULK", Tex = "large_3_rift_hulk", Tier = EnemyTier.Large, Hp = 380, Speed = 0.8f, Armor = 0.2f, Atk = 22, Leak = 3, Budget = 5, Dm = 30, ScrapMin = 6, ScrapMax = 10, Debut = 16, Desc = "Bruiser. Smashes blockers for triple damage." },
            new() { Id = "hollow_leviathan", Name = "HOLLOW LEVIATHAN", Tex = "boss_1_hollow_leviathan", Tier = EnemyTier.Boss, Hp = 2400, Speed = 0.45f, Armor = 0.15f, Atk = 40, Leak = 999, Budget = 0, Dm = 300, ScrapMin = 30, ScrapMax = 30, Debut = 10, Desc = "Burrows at 66% and 33% and resurfaces on another front." },
            new() { Id = "bone_colossus", Name = "BONE COLOSSUS", Tex = "boss_2_bone_colossus", Tier = EnemyTier.Boss, Hp = 5200, Speed = 0.42f, Armor = 0.35f, Atk = 60, Leak = 999, Budget = 0, Dm = 450, ScrapMin = 45, ScrapMax = 45, Debut = 20, Desc = "Scythe sweep wipes units in a line. Armour shred wins." },
            new() { Id = "deviant_prime", Name = "DEVIANT PRIME", Tex = "boss_3_deviant_prime", Tier = EnemyTier.Boss, Hp = 7500, Speed = 0.48f, Armor = 0.1f, Atk = 30, Leak = 999, Budget = 0, Dm = 600, ScrapMin = 60, ScrapMax = 60, Flying = true, Debut = 30, Desc = "Flies, splits off wisps and drains the gate when enraged." },
        };
        public static EnemyDef Enemy(string id) => Array.Find(Enemies, e => e.Id == id);

        static GameData()
        {
            for (int i = 0; i < Enemies.Length; i++) Enemies[i].Index = i;
        }

        // ---------------------------------------------------------------- heroes & spells (sheet 6)
        public static readonly HeroDef[] Heroes =
        {
            new()
            {
                Index = 0, Id = "warden", Name = "VOID WARDEN", Role = "TANK / FRONTLINE",
                Desc = "Horned shadow-knight. Blockers that hold the line and a hero who cleaves.",
                Passive = "OATHBOUND: GATE +10 HP, X2 DAMAGE TO BOSSES", AttackName = "BLOOD STEEL",
                Hp = 320, AtkDmg = 20, AtkRate = 1.1f, AtkRange = 2.0f, AtkSplash = 1.0f, AtkKind = AttackKind.Melee, AtkType = DmgType.Physical,
                Q = new() { Id = "crimson_bastion", Name = "CRIMSON BASTION", Desc = "Shield-slam shockwave. Stuns and shreds everything in range.", Fx = "warden_Q_crimson_bastion", Sfx = "spell_shock", Mana = 90, Cd = 4, Radius = 3, Dmg = 400, Stun = 2, Shred = 0.25f, Duration = 3 },
                E = new() { Id = "blood_oath_cleave", Name = "BLOOD OATH CLEAVE", Desc = "One giant crescent of blood cuts the whole lane.", Fx = "warden_E_blood_oath_cleave", Sfx = "spell_cleave", Mana = 100, Cd = 5, Radius = 3, Dmg = 650, Crescent = true },
            },
            new()
            {
                Index = 1, Id = "witch", Name = "RIFT WITCH", Role = "CASTER / AREA CONTROL",
                Desc = "Hooded deviant. Magic ignores armour; spells drag whole waves together.",
                Passive = "RIFTBORN: +1 MANA REGEN", AttackName = "SHARD BOLT",
                Hp = 220, AtkDmg = 15, AtkRate = 1.2f, AtkRange = 4.5f, AtkKind = AttackKind.Projectile, AtkType = DmgType.Magic,
                Q = new() { Id = "rift_collapse", Name = "RIFT COLLAPSE", Desc = "Opens a black hole, drags the wave in, then implodes.", Fx = "witch_Q_rift_collapse", Sfx = "spell_rift", Mana = 110, Cd = 6, Radius = 3.5f, Dmg = 700, Pull = true, Duration = 1.1f },
                E = new() { Id = "shard_storm", Name = "SHARD STORM", Desc = "Dark-matter shards rain on a wide circle and keep falling.", Fx = "witch_E_shard_storm", Sfx = "spell_shards", Mana = 120, Cd = 6, Radius = 3, Dmg = 90, Hits = 10, Duration = 2.5f },
            },
            new()
            {
                Index = 2, Id = "tinker", Name = "SCRAP TINKER", Role = "BUILDER / SUPPORT",
                Desc = "Hunched engineer. Cheap turrets, splash, armour shred and tesla chains.",
                Passive = "SALVAGER: UNITS COST 10% LESS DM", AttackName = "RIVET > SLUDGE > ARC",
                Hp = 260, AtkDmg = 12, AtkRate = 1.3f, AtkRange = 4.0f, AtkSplash = 0.6f, AtkKind = AttackKind.Projectile, AtkType = DmgType.Physical,
                Q = new() { Id = "overload_grid", Name = "OVERLOAD GRID", Desc = "Tesla nodes snap into a web of lightning across the area.", Fx = "tinker_Q_overload_grid", Sfx = "spell_grid", Mana = 85, Cd = 4, Radius = 3, Dmg = 120, Hits = 4, Stun = 0.3f, Duration = 1.2f },
                E = new() { Id = "acid_barrage", Name = "ACID BARRAGE", Desc = "Mortar volley of sludge. Pools melt armour for 4 s.", Fx = "tinker_E_acid_barrage", Sfx = "spell_acid", Mana = 100, Cd = 5, Radius = 3, Dmg = 350, Shred = 0.5f, Duration = 4 },
            },
            new()
            {
                Index = 3, Id = "revenant", Name = "HOLLOW REVENANT", Role = "RANGED / SINGLE TARGET",
                Desc = "Wide-brimmed drifter. Long rifles, executes and frost to hold the line.",
                Passive = "DEAD EYE: HERO CRITS 20% FOR X2", AttackName = "GRAVE ROUND",
                Hp = 240, AtkDmg = 24, AtkRate = 0.8f, AtkRange = 6.0f, AtkKind = AttackKind.Hitscan, AtkType = DmgType.Physical,
                Q = new() { Id = "frost_lantern", Name = "FROST LANTERN", Desc = "The lantern bursts. A frost nova freezes the field solid.", Fx = "revenant_Q_frost_lantern", Sfx = "spell_frost", Mana = 95, Cd = 5, Radius = 3.5f, Dmg = 300, Freeze = 3 },
                E = new() { Id = "dead_mans_volley", Name = "DEAD MAN'S VOLLEY", Desc = "Marks the area, then spectral bullets fall from the dark.", Fx = "revenant_E_dead_mans_volley", Sfx = "spell_volley", Mana = 115, Cd = 6, Radius = 3, Dmg = 80, Hits = 12, Duration = 2.0f },
            },
        };

        // Fix: spells cost up to 120 mana but the design gives "100+" max mana; base max mana is 130 so every spell is castable.
        public const float BaseMana = 130f, BaseManaRegen = 4f, BaseEnergy = 100f;
        public const float EnergyPerKill = 2f, MoveEnergy = 25f, CallWaveEnergy = 50f;
        public const float HeroRespawn = 10f;

        // ---------------------------------------------------------------- units (game loop p.8)
        static readonly Cost[] TierCost = { new(50), new(80), new(140, 20), new(200, 40), new(400, 80, 0, 1) };
        static readonly int[] TierFoot = { 1, 1, 2, 2, 4 };

        public static readonly UnitDef[] Units = BuildUnits();
        public static UnitDef Unit(int hero, int tier) => Units[hero * 5 + tier - 1];

        static UnitDef U(int hero, int tier, string name, AttackKind k, DmgType ty, float dmg, float rate, float range, float hp, string desc)
        {
            string[] ids = { "warden", "witch", "tinker", "revenant" };
            return new UnitDef
            {
                Hero = hero, Tier = tier, Name = name, Tex = $"units/{ids[hero]}_t{tier}", Desc = desc,
                Footprint = TierFoot[tier - 1], Cost = TierCost[tier - 1], Kind = k, Type = ty,
                Dmg = dmg, Rate = rate, Range = range, Hp = hp, FxTier = tier * 2 - 1,
            };
        }

        static UnitDef[] BuildUnits()
        {
            var u = new UnitDef[20];
            // VOID WARDEN - blockers
            u[0] = U(0, 1, "VOID THRALL", AttackKind.Melee, DmgType.Physical, 20, 1.2f, 2.0f, 150, "Shield thrall. Holds 2 enemies in melee.");
            u[0].Blocker = 2;
            u[1] = U(0, 2, "HALBERDIER", AttackKind.Melee, DmgType.Physical, 34, 0.9f, 2.4f, 120, "Long reach, cleaves and can hit flyers.");
            u[1].Blocker = 1; u[1].Splash = 0.7f;
            u[2] = U(0, 3, "BANNER KNIGHT", AttackKind.Melee, DmgType.Physical, 48, 0.9f, 2.0f, 280, "Holds 2. Banner: units within 3 tiles deal +20% damage.");
            u[2].Blocker = 2; u[2].AuraDmg = 0.2f;
            u[3] = U(0, 4, "BULWARK", AttackKind.Melee, DmgType.Physical, 60, 0.8f, 2.0f, 650, "Tower shield. Holds 4, every 3rd hit stuns.");
            u[3].Blocker = 4; u[3].StunDur = 0.6f; u[3].StunEvery = 3;
            u[4] = U(0, 5, "CRIMSON LORD", AttackKind.Melee, DmgType.Physical, 130, 0.8f, 2.3f, 1100, "Sweeps everything in reach. Holds 3, drinks 15% of damage.");
            u[4].Blocker = 3; u[4].Splash = 2.3f; u[4].Lifesteal = 0.15f;
            // blood steel: every warden blade bites through 35% of armour
            for (int i = 0; i < 5; i++) u[i].ArmorPierce = 0.35f;
            // RIFT WITCH - magic & control
            u[5] = U(1, 1, "ACOLYTE", AttackKind.Projectile, DmgType.Magic, 10, 1.1f, 3.6f, 80, "Shard bolts. Magic ignores armour.");
            u[6] = U(1, 2, "SHARDCASTER", AttackKind.Projectile, DmgType.Magic, 20, 0.9f, 4.0f, 90, "Shards pierce through 3 enemies.");
            u[6].Pierce = 3;
            u[7] = U(1, 3, "VOID OBELISK", AttackKind.Pulse, DmgType.Magic, 12, 0.8f, 2.4f, 300, "Pulses dark matter around it, slowing 30%.");
            u[7].SlowAmt = 0.3f; u[7].SlowDur = 1.5f;
            u[8] = U(1, 4, "HEX WEAVER", AttackKind.Chain, DmgType.Magic, 22, 0.9f, 4.0f, 120, "Chain hex jumps to 3 more. +50% vs flyers.");
            u[8].Chain = 3;
            u[9] = U(1, 5, "RIFT MATRON", AttackKind.Lob, DmgType.Magic, 85, 0.6f, 5.0f, 200, "Rift bombs with a wide blast that drags enemies back.");
            u[9].Splash = 1.6f; u[9].Pull = 0.6f;
            // SCRAP TINKER - turrets
            u[10] = U(2, 1, "RIVET TURRET", AttackKind.Projectile, DmgType.Physical, 5, 2.6f, 3.6f, 100, "Rapid rivets. Cheap and reliable.");
            u[11] = U(2, 2, "SCRAP CANNON", AttackKind.Projectile, DmgType.Physical, 20, 0.75f, 4.0f, 120, "Splash shells. Ground only.");
            u[11].Splash = 1.0f; u[11].HitsAir = false;
            u[12] = U(2, 3, "SLUDGE MORTAR", AttackKind.Lob, DmgType.Physical, 30, 0.5f, 5.5f, 160, "Lobbed sludge melts 30% armour for 3 s. Ground only.");
            u[12].Splash = 1.5f; u[12].ShredAmt = 0.3f; u[12].ShredDur = 3; u[12].HitsAir = false;
            u[13] = U(2, 4, "TESLA COIL", AttackKind.Chain, DmgType.Magic, 20, 1.0f, 3.6f, 160, "Lightning chains to 3 more and jolts them.");
            u[13].Chain = 3; u[13].StunDur = 0.15f; u[13].StunEvery = 1;
            u[14] = U(2, 5, "JUNK GOLEM", AttackKind.Melee, DmgType.Physical, 70, 0.7f, 1.9f, 1300, "Stomps all in reach, holds 3. Salvages +4 scrap per wave.");
            u[14].Blocker = 3; u[14].Splash = 1.9f; u[14].HitsAir = false; u[14].ScrapPerWave = 4;
            // HOLLOW REVENANT - snipers
            u[15] = U(3, 1, "DRIFTER", AttackKind.Hitscan, DmgType.Physical, 16, 0.75f, 5.0f, 90, "Long-barrel tracer rounds.");
            u[16] = U(3, 2, "LONG RIFLE", AttackKind.Hitscan, DmgType.Physical, 55, 0.4f, 7.0f, 90, "Targets the strongest. Ignores 50% armour.");
            u[16].Target = TargetMode.Strong; u[16].ArmorPierce = 0.5f;
            u[17] = U(3, 3, "LANTERN BEARER", AttackKind.Hitscan, DmgType.Magic, 12, 1.0f, 3.5f, 200, "Frost lantern slows enemies within 2.5 tiles by 25%.");
            u[17].AuraSlow = 0.25f;
            u[18] = U(3, 4, "GRAVE HOUND", AttackKind.Melee, DmgType.Physical, 38, 1.6f, 2.4f, 320, "Lunging hound. Holds 1, 25% crits.");
            u[18].Blocker = 1; u[18].Crit = 0.25f;
            u[19] = U(3, 5, "BOUNTY REAPER", AttackKind.Hitscan, DmgType.Physical, 180, 0.35f, 9.0f, 150, "Executes non-bosses under 15%. Kills pay +3 DM.");
            u[19].Execute = 0.15f; u[19].Crit = 0.2f; u[19].ArmorPierce = 0.5f; u[19].BountyDm = 3; u[19].Target = TargetMode.Strong;
            return u;
        }

        // ---------------------------------------------------------------- town hall (game loop p.7)
        // NeedCleared = waves that must be cleared. "wave 3" means wave 3 is the next wave (2 cleared); "wave 10 boss" means the boss is dead.
        public static readonly StageDef[] Stages =
        {
            null,
            new() { Stage = 1, Name = "BURIED ARCH", Desc = "Half a ring juts from the rubble.", NeedCleared = 0, Cost = new(0), MaxUnitTier = 2, Unlocks = "TIER 1-2 UNITS, Q SPELL" },
            new() { Stage = 2, Name = "RING RESTORED", Desc = "The ring is whole again.", NeedCleared = 2, Cost = new(300), MaxUnitTier = 3, Unlocks = "TIER 3 UNIT, +4 BLOCKS, UNITS TAB" },
            new() { Stage = 3, Name = "STEPPED DAIS", Desc = "A stone dais lifts the ring.", NeedCleared = 5, Cost = new(450, 40), MaxUnitTier = 3, Unlocks = "E SPELL, +4 BLOCKS" },
            new() { Stage = 4, Name = "TWIN PYLONS", Desc = "Two iron pylons anchor the field.", NeedCleared = 10, Cost = new(600, 0, 0, 4), MaxUnitTier = 4, Unlocks = "TIER 4 UNIT, CORE ECONOMY" },
            new() { Stage = 5, Name = "HULL FINS", Desc = "Hull plates fold out like wings.", NeedCleared = 13, Cost = new(800, 80), MaxUnitTier = 4, Unlocks = "SPELLS TAB, +4 BLOCKS" },
            new() { Stage = 6, Name = "RUNE RING", Desc = "Runes glow around the ring.", NeedCleared = 20, Cost = new(1100, 0, 0, 6), MaxUnitTier = 5, Unlocks = "TIER 5 ELITE UNIT" },
            new() { Stage = 7, Name = "CROWN SPIRE", Desc = "The core turns into an eye.", NeedCleared = 23, Cost = new(1500, 120, 0, 2), MaxUnitTier = 5, Unlocks = "HERO TAB, VIOLET-CORE ATTACKS" },
            new() { Stage = 8, Name = "SECOND ORBIT", Desc = "An outer ring locks into orbit.", NeedCleared = 30, Cost = new(2000, 0, 0, 10), MaxUnitTier = 5, Unlocks = "+4 BLOCKS, UPGRADE CAPS +1" },
            new() { Stage = 9, Name = "ASCENDED GATE", Desc = "Halo, sky beam, open eye.", NeedCleared = 33, Cost = new(3000, 200, 0, 6), MaxUnitTier = 5, Unlocks = "ASCENDED: ALL SCORE X2" },
        };
        public static readonly string[] StageTex =
        {
            null, "townhall/townhall_stage_1_buried_arch", "townhall/townhall_stage_2_ring_restored", "townhall/townhall_stage_3_stepped_dais",
            "townhall/townhall_stage_4_twin_pylons", "townhall/townhall_stage_5_hull_fins", "townhall/townhall_stage_6_rune_ring",
            "townhall/townhall_stage_7_crown_spire", "townhall/townhall_stage_8_second_orbit", "townhall/townhall_stage_9_ascended_gate",
        };
        public static readonly string[] Roman = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX" };

        /// <summary>Upgrade max level = 1 + stage / 2; stage VIII adds +1. Capped at the 5 pips the card can show.</summary>
        public static int UpgradeCap(int stage) => Math.Min(5, 1 + stage / 2 + (stage >= 8 ? 1 : 0));

        public const int GateBaseHp = 20, GateHpPerStage = 5;

        // ---------------------------------------------------------------- upgrades (sheet 4)
        // Fix: the design prices spells/hero in plasma but only paid +1 plasma per clean wave, which made a 50-plasma
        // upgrade take 50 waves. Plasma income is raised (see economy) and costs here are tuned to it.
        public static readonly UpgradeDef[] Upgrades =
        {
            new() { Id = "core_shield", Name = "CORE SHIELD", Icon = "core_shield", Tab = UpTab.Core, UnlockStage = 1, BaseCost = new(150, 20), Desc = "THE GATE GROWS HARDER", Effect = l => $"+{8 * l} GATE HP" },
            new() { Id = "dm_yield", Name = "DM YIELD", Icon = "dm_yield", Tab = UpTab.Core, UnlockStage = 4, BaseCost = new(200), Desc = "KILLS PAY MORE DARK MATTER", Effect = l => $"+{15 * l}% DARK MATTER" },
            new() { Id = "salvage", Name = "SALVAGE", Icon = "scrap_salvage", Tab = UpTab.Core, UnlockStage = 4, BaseCost = new(180), Desc = "MORE SCRAP FROM THE BIG ONES", Effect = l => $"+{25 * l}% SCRAP" },
            new() { Id = "condenser", Name = "CONDENSER", Icon = "plasma", Tab = UpTab.Core, UnlockStage = 4, BaseCost = new(220), Desc = "CLEAN WAVES CONDENSE PLASMA", Effect = l => $"+{2 * l} PLASMA PER CLEAN WAVE" },
            new() { Id = "relic_seeker", Name = "RELIC SEEKER", Icon = "relic_seeker", Tab = UpTab.Core, UnlockStage = 6, BaseCost = new(300, 40), Desc = "LARGE MINIONS DROP RELICS", Effect = l => $"+{2 * l}% RELIC DROPS" },

            new() { Id = "sharp_edge", Name = "SHARP EDGE", Icon = "sharpened_edge", Tab = UpTab.Units, UnlockStage = 2, BaseCost = new(80, 30), Desc = "ALL UNITS HIT HARDER", Effect = l => $"+{15 * l}% DAMAGE" },
            new() { Id = "rapid_fire", Name = "RAPID FIRE", Icon = "rapid_fire", Tab = UpTab.Units, UnlockStage = 2, BaseCost = new(100, 30), Desc = "ALL UNITS ATTACK FASTER", Effect = l => $"+{10 * l}% ATTACK SPEED" },
            new() { Id = "far_sight", Name = "FAR SIGHT", Icon = "far_sight", Tab = UpTab.Units, UnlockStage = 2, BaseCost = new(60, 25), Desc = "ALL UNITS SEE FURTHER", Effect = l => $"+{8 * l}% RANGE" },
            new() { Id = "iron_skin", Name = "IRON SKIN", Icon = "iron_skin", Tab = UpTab.Units, UnlockStage = 2, BaseCost = new(60, 20), Desc = "BLOCKERS LAST LONGER", Effect = l => $"+{25 * l}% UNIT HP" },
            new() { Id = "vigor", Name = "VIGOR", Icon = "vigor", Tab = UpTab.Units, UnlockStage = 3, BaseCost = new(70, 25), Desc = "UNITS MEND IN BATTLE", Effect = l => $"REGEN {2 * l}% HP / S" },
            new() { Id = "swift_step", Name = "SWIFT STEP", Icon = "swift_boots", Tab = UpTab.Units, UnlockStage = 3, BaseCost = new(80, 20), Desc = "CHEAPER MOVES, BETTER REFUNDS", Effect = l => $"MOVE -{4 * l} ENERGY, SELL +{4 * l}%" },

            new() { Id = "spell_power", Name = "SPELL POWER", Icon = "spell_power", Tab = UpTab.Spells, UnlockStage = 5, BaseCost = new(0, 0, 20), Desc = "Q AND E HIT HARDER", Effect = l => $"+{20 * l}% SPELL DMG" },
            new() { Id = "quick_cast", Name = "QUICK CAST", Icon = "quick_cast", Tab = UpTab.Spells, UnlockStage = 5, BaseCost = new(0, 0, 25), Desc = "SHORTER COOLDOWNS, CHEAPER CASTS", Effect = l => $"-{10 * l}% CD, -{6 * l}% MANA COST" },
            new() { Id = "wide_rift", Name = "WIDE RIFT", Icon = "wide_rift", Tab = UpTab.Spells, UnlockStage = 5, BaseCost = new(0, 0, 25), Desc = "SPELLS COVER MORE GROUND", Effect = l => $"+{12 * l}% RADIUS" },
            new() { Id = "mana_font", Name = "MANA FONT", Icon = "mana_font", Tab = UpTab.Spells, UnlockStage = 5, BaseCost = new(0, 0, 20), Desc = "A DEEPER WELL OF MANA", Effect = l => $"+{20 * l} MAX MANA" },

            new() { Id = "max_health", Name = "MAX HEALTH", Icon = "max_health", Tab = UpTab.Hero, UnlockStage = 7, BaseCost = new(0, 0, 20), Desc = "THE HERO ENDURES", Effect = l => $"+{25 * l}% HERO HP" },
            new() { Id = "mana_regen", Name = "MANA REGEN", Icon = "mana_regen", Tab = UpTab.Hero, UnlockStage = 7, BaseCost = new(0, 0, 25), Desc = "MANA FLOWS FASTER", Effect = l => $"+{l} MANA / S" },
            new() { Id = "energy_surge", Name = "ENERGY SURGE", Icon = "energy_surge", Tab = UpTab.Hero, UnlockStage = 7, BaseCost = new(0, 0, 25), Desc = "MORE ACTIONS PER WAVE", Effect = l => $"+{20 * l} MAX ENERGY, +{l} PER KILL" },
            new() { Id = "hero_might", Name = "HERO MIGHT", Icon = "hero_might", Tab = UpTab.Hero, UnlockStage = 7, BaseCost = new(0, 0, 30, 1), Desc = "BASIC ATTACKS HIT HARDER", Effect = l => $"+{25 * l}% HERO DAMAGE" },
        };
        public static UpgradeDef Upgrade(string id) => Array.Find(Upgrades, u => u.Id == id);

        public static readonly string[] Tips =
        {
            "TIP: BUILD PADS NEXT TO PATH BENDS HIT ENEMIES TWICE",
            "TIP: A CLEAN WAVE WITH ZERO LEAKS PAYS PLASMA",
            "TIP: BLOCKERS HOLD ENEMIES IN PLACE FOR YOUR SNIPERS",
            "TIP: RIFT HULKS SMASH BLOCKERS - BACK THEM WITH DAMAGE",
            "TIP: CALL THE NEXT WAVE EARLY WITH SPACE FOR BONUS SCORE",
            "TIP: EVERY TENTH WAVE A BOSS RISES FROM THE DEPTHS",
            "TIP: VOID WISPS FLY - MELEE GROUND UNITS CANNOT REACH THEM",
            "TIP: ENEMIES PICK THE LESS DEFENDED BRANCH OF A FORK",
            "TIP: BRUTES SHIELD THE PACK BEHIND THEM - KILL THEM FIRST",
            "TIP: BOSSES PAUSE FOR A SECOND WHEN THEY CHANGE PHASE",
            "TIP: SELLING REFUNDS 75% OF A UNIT'S COST",
            "TIP: MANA IS THE REAL COOLDOWN - SAVE IT FOR BOSSES",
        };
    }
}
