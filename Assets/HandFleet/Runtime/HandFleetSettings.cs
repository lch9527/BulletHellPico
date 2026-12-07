using System;
using UnityEngine;

namespace HandFleet
{
    // How an enemy's shots differ from its family's: Fast (quick thin needles), Slow (big slow beads), Homing (darts that
    // bend toward the ship for a while) or Lead (aimed where the ship is heading). Each variant wears its own badge.
    public enum EnemyVariant { Standard, Fast, Slow, Homing, Lead }
    // One formation: Count enemies of one family (and shot variant) that warp in together at a single point.
    [Serializable] public struct ArcadeGroup
    {
        public EnemyFamily Family; [Min(1)] public int Count; public EnemyVariant Variant;
        public ArcadeGroup(EnemyFamily family,int count,EnemyVariant variant=EnemyVariant.Standard){Family=family;Count=count;Variant=variant;}
    }
    // One authored arcade wave: its formations in order, how many enemies may be alive at once, and how many may be shooting at once.
    [Serializable] public struct ArcadeWave
    {
        public ArcadeGroup[] Groups; [Min(1)] public int MaxAlive; [Min(1)] public int MaxShooters;
        public ArcadeWave(int maxAlive,int maxShooters,params ArcadeGroup[] groups){Groups=groups;MaxAlive=maxAlive;MaxShooters=maxShooters;}
    }
    [CreateAssetMenu(menuName="HandFleet/Ship settings")]
    public sealed class HandFleetSettings : ScriptableObject
    {
        public bool GestureCampaign;
        [Header("Gesture combat")]
        public float AcquireAngle=8, RetainAngle=12, TargetRange=6;
        public float EnergyPerKill=10, EnergyPerAbsorb=1, AbsorbPerSecond=10;
        public float UltimateThreshold=80, UltimateDrain=25, UltimateBossDps=160;
        public float ShieldDuration=3, ShieldCooling=2, ShieldLockout=4, ShieldRadius=.12f;
        public float SpawnSpacing=.6f, NextGroupFraction=.25f;
        [Header("Core and follower (metres / seconds)")]
        public float CoreRadius=.02f, SoloResponse=.06f, FusedResponse=.18f;
        public float SoloError=.06f, FusedError=.12f, SoloAcceleration=35, FusedAcceleration=8, MaxSpeed=4;
        public float SoloTurnRate=900, FusedTurnRate=220, DiscontinuityDistance=.35f;
        [Header("Fusion")]
        public float JoinDwell=.45f, JoinDuration=.4f, EntryTolerance=.025f, ExitExtra=.06f, ExitDwell=.2f;
        public float FacingDot=.70f, AlignedDot=.80f, FusedDamage=1.5f;
        [Header("Recovery")]
        public float PromptDelay=.2f, StableTime=.5f, Countdown=3, Invulnerability=1;
        [Header("Combat")]
        public float FireInterval=.14f, BoltSpeed=3.5f, BoltDamage=1;
        public int BulletCapacity=256, EnemyCapacity=6, PickupCapacity=12, MaxAttackers=2;
        [Header("Classic laser and arena")]
        public float LaserDuration=2, LaserDpsMultiplier=8, LaserRadius=.035f, LaserRange=8, ArenaRadius=6;
        public int LaserKills=10;
        public float EnemyBeamDuration=.8f, EnemyBeamRadius=.012f, BossHealth=600;
        [Header("Arcade")]
        public int ArcadeWaves=8;
        [Tooltip("Shield layers the ship launches with and can hold. With none left the next hit on the core ends the flight. Every wave cleared adds one.")]
        public int StartShields=0, MaxShields=3;
        [Tooltip("Every ShardKills-th ordinary kill drops a shard (heavy ships always drop a bigger one); every RepairKills-th kill drops a repair cell that restores one shield layer.")]
        public int ShardKills=4, RepairKills=15;
        public float ArcadeFireInterval=.1f, ResumeGrace=.75f;
        [Tooltip("A tracking dropout shorter than this (seconds) does not freeze the flight: the ship holds its last pose, untouchable, and carries on when the hand is back. 0 = freeze at once.")]
        public float TrackingGrace=.3f;
        [Tooltip("Where the flying ship hovers over the palm (metres out of the palm, metres toward the fingers), and where it rests on the palm at the start of the take-off.")]
        public float GripPalmDepth=.055f, GripForward=.02f, LaunchRest=.022f;
        [Tooltip("Where the carried ship sits in the closed hand before launch: metres out of the palm, metres toward the fingers.")]
        public float CarryDepth=.03f, CarryForward=.03f;
        [Tooltip("Launch: the carrying hand must face up (palm normal dot up at least PalmUpDot) and be open (mean finger curl at most OpenCurl) for LaunchDwell seconds. The take-off then lasts LaunchSeconds, untouchable and holding fire.")]
        public float PalmUpDot=.5f, OpenCurl=.35f, LaunchDwell=.12f, LaunchSeconds=.8f;
        [Tooltip("Hide the tracked hand meshes while flying. Off: the ship is seen hovering over your palm; the pointer rays are hidden either way.")]
        public bool HideHandsInFlight;
        [Tooltip("Aim assist half-angle (degrees): a shot bends onto an enemy whose body is within this of the ship's nose. Small on purpose; the guns fire straight along the nose otherwise.")]
        public float AimConeAngle=1.5f;
        [Tooltip("Homing missiles: speed (m/s), turn rate (deg/s), damage, and the cone (degrees) in which they pick a target.")]
        public float MissileSpeed=3.5f, MissileTurnRate=300, MissileDamage=3, MissileSeekAngle=60;
        [Header("In-flight power-ups")]
        [Tooltip("Every BoostKills-th kill (and every heavy ship) drops a power-up: DAMAGE adds DamageBoost to all damage, FIRE RATE adds RateBoost to the gun and missile rate (laser: beam damage). Each stacks up to MaxBoosts times and lasts the flight.")]
        public int BoostKills=8, MaxBoosts=4;
        public float DamageBoost=.25f, RateBoost=.2f;
        [Header("Enemy shot variants")]
        [Tooltip("Shot speed and size multipliers for Fast and Slow variants.")]
        public float FastShotSpeed=1.9f, FastShotSize=.75f, SlowShotSpeed=.5f, SlowShotSize=1.8f;
        [Tooltip("Homing variant: shot speed multiplier, how long its shots steer (s) and how fast they turn (deg/s). Slow turning on purpose: a sidestep beats them.")]
        public float HomingShotSpeed=.85f, HomingShotSeconds=1.8f, HomingShotTurnRate=70;
        [Tooltip("Lead variant: aims where the ship will be, from its current velocity, looking ahead at most LeadSeconds and LeadDistance metres.")]
        public float LeadSeconds=.9f, LeadDistance=.45f;
        [Header("Play window (arcade)")]
        [Tooltip("Full horizontal and vertical angles (degrees) of the window in front of the player, fixed at launch from the head pose. Enemies spawn and move only inside it.")]
        public float ViewHorizontalFov=70, ViewVerticalFov=66;
        [Tooltip("Spawn distance range from the head (metres), and the closest any enemy may come along the view direction.")]
        public float SpawnDepthMin=2f, SpawnDepthMax=2.6f, ViewMinDepth=.7f;
        [Header("Arcade waves")]
        [Tooltip("Authored waves, played in order (the first ArcadeWaves of them), then the boss. Each formation warps in at one point once the wave's MaxAlive leaves room for it.")]
        public ArcadeWave[] ArcadeWaveTable=DefaultArcadeWaves();
        [Tooltip("Half-angles (degrees) of the band in front of the player where formations warp in, and the band's centre pitch (negative = below eye level). The band widens 5% per wave.")]
        public float SpawnBandYaw=25, SpawnBandPitch=15, SpawnBandCentrePitch=-5;
        [Tooltip("Seconds of warp flash before a formation appears; minimum seconds between formations; pause (with the WAVE banner) before each wave.")]
        public float WarpWarning=.6f, GroupSpacing=.9f, WaveBreak=2f;
        [Tooltip("Seconds the supply pad stays up after a sector warp (and before the boss) waiting for the ship to dock. 0 = no docks.")]
        public float DockSeconds=15f;
        [Tooltip("Seconds an enemy holds fire after settling into its slot. An enemy counts as shooting while it telegraphs and for ShooterWindow seconds after it fires.")]
        public float ArrivalGrace=1f, ShooterWindow=1f;
        [Tooltip("After the boss, keep going: the last four waves loop with rising MaxAlive and MaxShooters until the ship is lost.")]
        public bool EndlessAfterBoss=true;
        public static ArcadeWave[] DefaultArcadeWaves()
        {
            ArcadeGroup G(EnemyFamily f,int n,EnemyVariant v=EnemyVariant.Standard)=>new ArcadeGroup(f,n,v);
            const EnemyFamily S=EnemyFamily.Sentry,D=EnemyFamily.Follower,N=EnemyFamily.Sniper,R=EnemyFamily.Grenadier,F=EnemyFamily.Frigate,B=EnemyFamily.Battleship,C=EnemyFamily.Carrier;
            const EnemyVariant Fast=EnemyVariant.Fast,Slow=EnemyVariant.Slow,Homing=EnemyVariant.Homing,Lead=EnemyVariant.Lead;
            // Shot variants arrive one at a time: fast from wave 3, lead-aimed from 4, slow from 5, homing from 6.
            // 2026-12 playtest: "too few enemies". Waves are about twice as crowded (fodder sentries fly in V formations of
            // five to seven, which pay a squad bonus when wiped out), while the shooter caps stay close to the old ones.
            return new[]
            {
                new ArcadeWave(7,2,G(S,5),G(S,5)),
                new ArcadeWave(9,2,G(S,6),G(EnemyFamily.Tumbler,3),G(D,4),G(S,5)),
                new ArcadeWave(11,3,G(S,6,Fast),G(D,5),G(EnemyFamily.Skipper,3),G(S,5)),
                new ArcadeWave(12,3,G(S,7),G(N,2,Lead),G(D,5),G(EnemyFamily.Needle,3),G(S,6)),
                new ArcadeWave(13,4,G(R,3,Slow),G(S,6,Fast),G(D,5),G(R,2),G(EnemyFamily.Shutter,3),G(S,5)),
                new ArcadeWave(14,4,G(F,2,Homing),G(S,7),G(D,6),G(EnemyFamily.Spindle,2),G(EnemyFamily.Comet,3),G(S,5)),
                new ArcadeWave(15,5,G(B,1,Slow),G(S,6,Lead),G(C,1),G(D,6),G(EnemyFamily.Lancer,2),G(S,7)),
                new ArcadeWave(16,5,G(F,2,Homing),G(N,3,Lead),G(B,1),G(D,6),G(C,1),G(R,3,Fast),G(EnemyFamily.Bell,3),G(S,7)),
            };
        }
        [Header("Suicide drones (followers)")]
        [Tooltip("Cruise speed (m/s), acceleration (m/s^2) and turn rate (deg/s). The limited turn rate means a late sidestep makes them overshoot.")]
        public float FollowerSpeed=1.3f, FollowerAcceleration=2.5f, FollowerTurnRate=140;
        [Tooltip("Ship speed (m/s) that counts as a maneuver; while the ship moves this fast, drones lose lock and coast straight for FollowerLockLoss seconds.")]
        public float ManeuverSpeed=1f, FollowerLockLoss=.7f;
        [Tooltip("A drone has missed once the ship is this many degrees or more off its heading (it would have to turn back). It never turns around: it self-destructs at once.")]
        public float FollowerMissAngle=90;
        [Tooltip("Seconds for the held ship to close ~63% of the gap to the hand. 0 = rigid.")]
        public float HoldPositionLag=0, HoldRotationLag=0;
        [Tooltip("The smoothed ship never trails the hand by more than this (metres). 0 = no limit.")]
        public float HoldMaxLag=0;
        [Header("Cosmetics")]
        public float MaxBank=15, MaxPitch=8, FinOpening=12;
    }
}
