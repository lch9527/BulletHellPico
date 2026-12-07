using UnityEngine;

namespace HandFleet
{
    public enum FleetUpgrade { Vulcan, Laser, Homing, Magnet }
    // The primary weapon a flight fires: the Vulcan spread gun or the wide piercing laser.
    public enum FleetPrimary { Vulcan, Laser }
    // What a flight starts with. A flight never changes it: everything here is bought in the hangar between flights.
    public struct FleetLoadout { public FleetPrimary Primary; public int Vulcan, Laser, Homing, Magnet; }

    // Arcade progression between flights. Wrecks drop shards, shards are banked the moment they are collected, and the
    // hangar spends them on four tracks. Vulcan level 0 is the base gun; the laser is locked until its first level is bought
    // and is equipped at once. Pressing an owned weapon that is not equipped equips it; pressing the equipped one buys its
    // next level. The numbers each level stands for live here, so the rules and the text on the hangar keys never disagree.
    // Stored as one "v2|shards|vulcan|laser|homing|magnet|primary" string.
    public sealed class FleetHangar
    {
        public const int Tracks=4, MaxLevel=3, BossShards=10, HeavyShards=3;
        public const float PullSpeed=2f;
        static readonly int[,] costs={{4,10,20},{6,12,20},{5,12,20},{2,5,10}};
        static readonly string[] names={"VULCAN GUN","LASER BEAM","HOMING MISSILES","SHARD MAGNET"};
        readonly int[] levels=new int[Tracks];
        public int Shards { get; private set; }
        public FleetPrimary Primary { get; private set; }
        public int Level(FleetUpgrade upgrade)=>levels[(int)upgrade];
        public FleetLoadout Loadout=>new FleetLoadout{Primary=Primary,Vulcan=levels[0],Laser=levels[1],Homing=levels[2],Magnet=levels[3]};
        public static string Name(FleetUpgrade upgrade)=>names[(int)upgrade];
        public static bool IsWeapon(FleetUpgrade upgrade)=>upgrade==FleetUpgrade.Vulcan||upgrade==FleetUpgrade.Laser;
        public static FleetPrimary WeaponOf(FleetUpgrade upgrade)=>upgrade==FleetUpgrade.Laser?FleetPrimary.Laser:FleetPrimary.Vulcan;
        public bool Owned(FleetUpgrade upgrade)=>upgrade!=FleetUpgrade.Laser||levels[1]>0;
        public bool Equipped(FleetUpgrade upgrade)=>IsWeapon(upgrade)&&Primary==WeaponOf(upgrade);
        // Shards needed to go from level to level+1; 0 when there is no next level.
        public static int Cost(FleetUpgrade upgrade,int level)=>level>=0&&level<MaxLevel?costs[(int)upgrade,level]:0;
        public int NextCost(FleetUpgrade upgrade)=>Cost(upgrade,Level(upgrade));
        public bool Maxed(FleetUpgrade upgrade)=>Level(upgrade)>=MaxLevel;
        public bool CanBuy(FleetUpgrade upgrade)=>!Maxed(upgrade)&&Shards>=NextCost(upgrade);
        // A press on an owned weapon that is not equipped equips it instead of buying.
        public bool PressEquips(FleetUpgrade upgrade)=>IsWeapon(upgrade)&&Owned(upgrade)&&!Equipped(upgrade);
        public bool Buy(FleetUpgrade upgrade)
        {
            if(!CanBuy(upgrade)) return false;
            Shards-=NextCost(upgrade); levels[(int)upgrade]++;
            if(upgrade==FleetUpgrade.Laser&&levels[1]==1) Primary=FleetPrimary.Laser;
            return true;
        }
        public bool Equip(FleetPrimary primary)
        {
            if(primary==FleetPrimary.Laser&&levels[1]==0) return false;
            Primary=primary; return true;
        }
        // One press of a hangar key: equip a weapon that is owned but not in use, otherwise buy the next level.
        public bool Press(FleetUpgrade upgrade)=>PressEquips(upgrade)?Equip(WeaponOf(upgrade)):Buy(upgrade);
        public void Add(int shards) { if(shards>0) Shards+=shards; }

        public static int GunCount(int level)=>level switch { <=0=>1, 1=>2, 2=>3, _=>5 };
        // Vulcan shots per second relative to the standard rate: the top level also fires faster.
        public static float VulcanRate(int level)=>level>=MaxLevel?1.3f:1;
        // Laser beam half-width in metres and damage per second: wide on purpose, so a near miss still burns.
        public static float BeamRadius(int level)=>level switch { <=0=>0, 1=>.05f, 2=>.08f, _=>.12f };
        public static float BeamDps(int level)=>level switch { <=0=>0, 1=>14, 2=>18, _=>24 };
        // Homing missiles per salvo and seconds between salvos.
        public static int Missiles(int level)=>level switch { <=0=>0, 1=>1, _=>2 };
        public static float SalvoInterval(int level)=>level>=MaxLevel?.6f:1f;
        // Metres inside which a shard flies to the ship at PullSpeed; 0 = it only drifts.
        public static float PullRange(int level)=>level switch { <=0=>0, 1=>.3f, 2=>.6f, _=>1f };
        // What one level of a track gives, in the words shown on its hangar key.
        public static string Effect(FleetUpgrade upgrade,int level)=>upgrade switch
        {
            FleetUpgrade.Vulcan=>level switch { <=0=>"1 GUN", 1=>"TWIN GUNS", 2=>"3-WAY SPREAD", _=>"5-WAY SPREAD, FASTER" },
            FleetUpgrade.Laser=>level<=0?"LOCKED":$"BEAM {Mathf.RoundToInt(BeamRadius(level)*200)} CM WIDE",
            FleetUpgrade.Homing=>level switch { <=0=>"NONE", 1=>"1 MISSILE / S", 2=>"2 MISSILES / S", _=>"2 MISSILES / 0.6 S" },
            _=>level<=0?"NONE":$"PULL FROM {Mathf.RoundToInt(PullRange(level)*100)} CM",
        };
        // "now  >  next", "UNLOCK: first level" on a locked weapon, or just "now" on a finished track.
        public string Describe(FleetUpgrade upgrade)
        {
            int level=Level(upgrade);
            if(!Owned(upgrade)) return "UNLOCK: PIERCING "+Effect(upgrade,1);
            return Maxed(upgrade)?Effect(upgrade,level):Effect(upgrade,level)+"  >  "+Effect(upgrade,level+1);
        }

        public string Serialize()=>$"v2|{Shards}|{levels[0]}|{levels[1]}|{levels[2]}|{levels[3]}|{(int)Primary}";
        public static FleetHangar Parse(string stored)
        {
            var hangar=new FleetHangar();
            if(string.IsNullOrEmpty(stored)) return hangar;
            var parts=stored.Split('|');
            int Number(int i)=>i<parts.Length&&int.TryParse(parts[i],out int n)?n:0;
            if(parts[0]=="v2")
            {
                hangar.Shards=Mathf.Max(0,Number(1));
                for(int n=0;n<Tracks;n++) hangar.levels[n]=Mathf.Clamp(Number(n+2),0,MaxLevel);
                hangar.Equip(Number(6)==1?FleetPrimary.Laser:FleetPrimary.Vulcan);
                return hangar;
            }
            // First format: shards|guns|hull|rate|magnet. Guns and magnet carry over; hull and fire rate no longer exist,
            // so what was spent on them comes back as shards.
            int[] oldCosts={3,8,16};
            int Refund(int level){int sum=0;for(int l=0;l<Mathf.Clamp(level,0,MaxLevel);l++)sum+=oldCosts[l];return sum;}
            hangar.Shards=Mathf.Max(0,Number(0))+Refund(Number(2))+Refund(Number(3));
            hangar.levels[0]=Mathf.Clamp(Number(1),0,MaxLevel);
            hangar.levels[3]=Mathf.Clamp(Number(4),0,MaxLevel);
            return hangar;
        }
    }
}
