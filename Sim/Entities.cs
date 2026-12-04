using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DMD.Data;

namespace DMD.Sim
{
    public sealed class Enemy
    {
        public int Id;
        public EnemyDef Def;
        public float Hp, MaxHp, AtkDps;
        public Lane Lane;
        public float Dist, Offset;
        public Vector2 Pos, Dir = Vector2.UnitX;
        public float SlowT, SlowAmt, StunT, FreezeT, ShredT, ShredAmt, AuraSlow;
        public int HeldBy = -1;
        public float HurtT, CoverMul = 1f, SprintT;
        public bool Shown, Dead, Leaked;
        public int Group = -1;
        public int Corruption;
        public float Anim;
        // wisp dive
        public float DiveT, DiveCd = 2f, DiveW;
        // boss
        public bool IsBoss => Def.Tier == EnemyTier.Boss;
        public int Phase = 1, Cycle = 1, BossKind;
        public float PauseT, AbilityCd = 5f, TelegraphT, BurrowT, TrailHp, TrailT, DrainT = 6f;
        public bool Burrowed, Enraged;
        public float HoldT;                                // bosses: how long the current brace still holds
        public readonly HashSet<int> BracedBy = new();     // blockers that already braced against this boss
        public Vector2 TeleA, TeleB;

        public bool Targetable => !Dead && !Burrowed && Dist > -4f;
        public float Remaining => Lane.Length - Dist;
        public float Armor => Def.Armor * (ShredT > 0 ? 1f - ShredAmt : 1f);
    }

    public sealed class Unit
    {
        public int Id;
        public UnitDef Def;
        public List<Block> Cells = new();
        public Vector2 Pos;      // centre of footprint (map px)
        public Vector2 Feet;     // where the sprite stands
        public float Hp, MaxHp, Cd;
        public TargetMode Mode;
        public bool Downed;
        public int Held, HitCount, Kills;
        public float AnimT, PlaceT, Damage, DownT;
        public bool FaceLeft;
        public Cost Paid;
        public float BannerMul = 1f;
    }

    public sealed class Projectile
    {
        public Vector2 Pos, Start, TargetPos, Dir;
        public int TargetId = -1;
        public float Speed, Dmg, Splash, ArmorPierce, Life;
        public DmgType Type;
        public bool HitsAir = true, Lob, Pierce, FromHero, Crit;
        public float LobT, LobDur;
        public int PierceLeft;
        public HashSet<int> HitIds;
        public Unit Src;
        public string Tex;       // projectile sprite
        public string Impact;    // impact sprite prefix ("warden_attack_t3_impact")
        public float ShredAmt, ShredDur, SlowAmt, SlowDur, Pull;
        public bool Dead;
    }

    public enum Fx
    {
        Impact, Slash, Tracer, Chain, Spell, Damage, Text, Death, Leak, Shake, Sound, Banner, Telegraph,
        Burrow, Spawn, UnitDown, Evolve, Depth, Pulse, Acid, Mark, Coin, LevelUp, GateHit,
    }

    /// <summary>One-way event from the sim to the view (VFX, sounds, popups). The sim never reads these back.</summary>
    public struct FxEvent
    {
        public Fx Kind;
        public Vector2 A, B;
        public float Value;
        public Color Color;
        public string Text;
        public int I;
    }
}
