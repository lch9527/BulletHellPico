using UnityEngine;

namespace HandFleet
{
    // Arcade additions from the 2026-12 playtest pass:
    // - Combo: kills chained within ComboWindow raise the score multiplier (x1..x8); a hit resets it.
    // - Squads: every formation is a squad; destroying all of it (3+ ships) pays a SQUAD DOWN bonus.
    // - Energy: kills, squad wipes and grazes (enemy shots passing close) fill it. It pays for two abilities:
    //   NOVA (pinch with the free hand): clears every hostile shot and damages everything in the play window;
    //   BARREL ROLL (a quick roll of the flying hand): brief invulnerability, and drones lose their lock.
    // - Hit-stop: heavy kills, squad wipes and boss parts freeze enemies and their shots for a few frames.
    // - Sectors: every two waves the flight warps to the next leg of the journey (orbit, lunar belt, rift).
    // - Boss: the Gatekeeper is the core of the Warden warship. Its guns (two weapon pods, two turrets), then three shield
    //   nodes, then four armour petals must be destroyed before the core can be hurt (see the boss section).
    public sealed partial class HandFleetRun
    {
        public const float ComboWindow=2.5f, FollowerFuse=.09f, SectorWarpSeconds=1.6f;
        public const float NovaCost=60, RollCost=20, EnergyPerArcadeKill=6, EnergyPerHeavyKill=15, EnergyPerGraze=2, EnergyPerSquad=10;
        public const float NovaDamage=30, RollSeconds=.6f, RollAngle=70, RollCooldown=.9f;
        public const float PodHealth=60, TurretHealth=40, NodeHealth=30, PetalHealth=35, CoreHealth=150, PodSpan=.78f;
        public const int SectorCount=4;

        // ---- combo
        public int Combo { get; private set; }
        public float ComboLeft => Mathf.Max(0,comboUntil-Clock);
        float comboUntil;
        void ComboKill()
        {
            if(Clock>comboUntil) Combo=0;
            Combo++; comboUntil=Clock+ComboWindow; Multiplier=Mathf.Clamp(1+Combo/4,1,8);
        }
        void StepCombo() { if(Combo>0&&Clock>comboUntil) { Combo=0; Multiplier=1; } }

        // ---- energy and abilities
        public float NovaAt { get; private set; }=-10;
        public float RollAt { get; private set; }=-10;
        public int RollSign { get; private set; }=1;
        public bool NovaReady => Energy>=NovaCost;
        float rollAccum, nextRollAt; Quaternion lastShipRotation=Quaternion.identity; bool novaArmed, haveShipRotation;
        void AddEnergy(float amount) => Energy=Mathf.Clamp(Energy+(amount>0?amount*energyGain:amount),0,100);
        void Graze() => AddEnergy(EnergyPerGraze);

        void ResetExtras()
        {
            Combo=0; comboUntil=0; Energy=30; NovaAt=RollAt=-10; rollAccum=0; nextRollAt=0; novaArmed=false; haveShipRotation=false;
            hitStopUntil=0; squadCounter=0; System.Array.Clear(squadIds,0,squadIds.Length);
            Sector=0; SectorChangedAt=0; BossStage=0; deflectCueAt=0; bossId=0; ResetDock();
        }

        void StepAbilities(FleetInput input,float dt)
        {
            if(State!=RunState.Running||Launching||Docked||DockReturning) { haveShipRotation=false; novaArmed=false; return; }
            // Nova: a pinch of the free hand (or the desktop laser key). Armed again once the pinch opens.
            var free=input.Hand(1-Calibration.Dominant);
            bool pinch=(free.Valid&&free.Pinching)||input.LaserPressed;
            if(!pinch) novaArmed=true;
            else if(novaArmed) { novaArmed=false; TryNova(); }
            // Barrel roll: the ship turns quickly about its own nose (the flying hand rolls).
            var rotation=Motor.Rotation;
            if(haveShipRotation&&dt>0)
            {
                var delta=Quaternion.Inverse(lastShipRotation)*rotation; delta.ToAngleAxis(out float angle,out var axis);
                if(angle>180) angle-=360;
                float roll=float.IsFinite(angle)?angle*axis.z:0;
                rollAccum=rollAccum*Mathf.Exp(-dt/.18f)+roll;
                if(Mathf.Abs(rollAccum)>=RollAngle&&Clock>=nextRollAt) TryRoll(rollAccum>0?1:-1);
            }
            lastShipRotation=rotation; haveShipRotation=true;
        }
        public bool TryNova()
        {
            if(!ArcadeRules||State!=RunState.Running||Launching||Energy<NovaCost) return false;
            AddEnergy(-NovaCost); NovaAt=Clock; InvulnerableUntil=Mathf.Max(InvulnerableUntil,Clock+.4f);
            int cleared=0;
            for(int i=0;i<Bullets.Length;i++) if(Bullets[i].Active&&Bullets[i].Hostile) { Bullets[i].Active=false; cleared++; }
            Score+=cleared*10*Multiplier;
            Cue(FleetCue.Nova,Motor.Position,cleared);
            for(int i=0;i<Enemies.Length&&State==RunState.Running;i++)
                if(Enemies[i].Active&&Enemies[i].State!=EnemyState.Arriving) DamageEnemy(i,NovaDamage*DamageScale,true,true);
            HitStop(.1f);
            return true;
        }
        public bool TryRoll(int sign)
        {
            if(!ArcadeRules||State!=RunState.Running||Launching||Energy<RollCost||Clock<nextRollAt) return false;
            AddEnergy(-RollCost); RollAt=Clock; RollSign=sign; nextRollAt=Clock+RollCooldown; rollAccum=0;
            InvulnerableUntil=Mathf.Max(InvulnerableUntil,Clock+RollSeconds);
            for(int i=0;i<Enemies.Length;i++) if(Enemies[i].Active&&Enemies[i].Family==EnemyFamily.Follower) { var e=Enemies[i]; e.Timer=Settings.FollowerLockLoss; Enemies[i]=e; }
            Cue(FleetCue.Roll,Motor.Position,sign);
            return true;
        }

        // ---- hit-stop
        float hitStopUntil;
        public bool HitStopped => Clock<hitStopUntil;
        void HitStop(float seconds) => hitStopUntil=Mathf.Max(hitStopUntil,Clock+seconds);

        // ---- squads
        int squadCounter; readonly int[] squadIds=new int[32], squadSizes=new int[32], squadKills=new int[32];
        int OpenSquad(int size)
        {
            int squad=++squadCounter, slot=squad&31;
            squadIds[slot]=squad; squadSizes[slot]=size; squadKills[slot]=0; return squad;
        }
        // Marks the most recently spawned enemy as a member of the squad.
        void TagSquad(int squad)
        {
            for(int i=0;i<Enemies.Length;i++) if(Enemies[i].Active&&Enemies[i].Id==enemyId) { var e=Enemies[i]; e.Squad=squad; Enemies[i]=e; return; }
        }
        // Called for every enemy the player destroys in arcade (before drops are handed out).
        void KillExtras(FleetEnemy e)
        {
            bool heavy=e.Family==EnemyFamily.Frigate||e.Family==EnemyFamily.Battleship||e.Family==EnemyFamily.Carrier;
            AddEnergy(heavy||e.Family==EnemyFamily.BossPod?EnergyPerHeavyKill:EnergyPerArcadeKill);
            if(heavy) HitStop(.06f);
            if(IsBossPart(e.Family)) { HitStop(.08f); Cue(FleetCue.PartDown,e.Position,e.Id,e.Family==EnemyFamily.BossPod?1:.6f,e.Family); AdvanceBoss(); }
            if(e.Squad<=0) return;
            int slot=e.Squad&31; if(squadIds[slot]!=e.Squad) return;
            if(++squadKills[slot]<squadSizes[slot]||squadSizes[slot]<3) return;
            int bonus=150*squadSizes[slot]*Multiplier; Score+=bonus; squadIds[slot]=0;
            AddEnergy(EnergyPerSquad); HitStop(.07f);
            Cue(FleetCue.SquadDown,e.Position,bonus,squadSizes[slot]);
        }

        // ---- sectors of the journey
        public int Sector { get; private set; }
        public float SectorChangedAt { get; private set; }
        public float SectorAge => Clock-SectorChangedAt;
        // Waves 1-2 launch over Earth, 3-4 low orbit, 5-6 lunar belt, 7-8 and the boss in the rift; endless laps cycle on.
        public int SectorFor(int wave)
        {
            int count=WaveCount;
            if(wave<=count+1) return Mathf.Clamp((Mathf.Max(1,wave)-1)*SectorCount/Mathf.Max(1,count),0,SectorCount-1);
            return ((wave-count-2)/2+1)%SectorCount;
        }

        // Arcade drones leave only well outside the window or behind the player's head; the near plane does not apply.
        bool DroneOutOfBounds(Vector3 p)
        {
            var d=p-ViewEye; if(d.z<-.25f) return true;
            float z=Mathf.Max(d.z,.3f);
            return Mathf.Abs(d.x)>z*TanHalf(Settings.ViewHorizontalFov)+.3f||Mathf.Abs(d.y)>z*TanHalf(Settings.ViewVerticalFov)+.3f;
        }

        // ---- boss: the Warden warship around the Gatekeeper core
        // Twelve parts in four stages, so no one target takes long: 0 = guns (2 weapon pods, 2 turrets), 1 = shields
        // (3 nodes in the hull's sockets), 2 = armour (4 petals over the core), 3 = core exposed. Every part shows damage
        // in stages (PartDamaged at 66% and 33% health) and reacts to each: its charge is interrupted and it attacks faster.
        public int BossStage { get; private set; }
        public bool BossShielded => bossId!=0&&BossStage<3;
        // Parts of the current stage still standing, and how many the stage started with (for the HUD).
        public int BossPartsLeft => BossStage==0?LiveParts(EnemyFamily.BossPod)+LiveParts(EnemyFamily.BossTurret):BossStage==1?LiveParts(EnemyFamily.BossNode):BossStage==2?LiveParts(EnemyFamily.BossPetal):0;
        public int BossPartsTotal => BossStage==0?4:BossStage==1?3:BossStage==2?4:0;
        public static bool IsBossPart(EnemyFamily f)=>f==EnemyFamily.BossPod||f==EnemyFamily.BossNode||f==EnemyFamily.BossTurret||f==EnemyFamily.BossPetal;
        public static float PartHealth(EnemyFamily f)=>f==EnemyFamily.BossPod?PodHealth:f==EnemyFamily.BossTurret?TurretHealth:f==EnemyFamily.BossNode?NodeHealth:PetalHealth;
        public static int PartPoints(EnemyFamily f)=>f==EnemyFamily.BossPod?300:f==EnemyFamily.BossTurret?200:150;
        // Mounts in arena space relative to the core (+x right, +y up, -z toward the player). They match the empties of
        // the hull model (Pod_L/R, Turret_L/R, Node 1..3, Petal 1..4); the hull does not turn, so parts stay seated.
        // The armour plates stand just in front of the core model, whose nose reaches 0.22 toward the player.
        public const float PetalDepth=.24f;
        public static Vector3 PodOffset(int k)=>new Vector3(k==0?-PodSpan:PodSpan,-.02f,.04f);
        public static Vector3 TurretOffset(int k)=>new Vector3(k==0?-.42f:.42f,.21f,-.11f);
        public static Vector3 NodeOffset(int k) { float a=(90+k*120)*Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a)*.3025f,Mathf.Sin(a)*.3025f,-.092f); }
        public static Vector3 PetalOffset(int k) { float a=(45+k*90)*Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a)*.13f,Mathf.Sin(a)*.13f,-PetalDepth); }
        int bossId; float deflectCueAt;
        void SpawnBoss(Vector3 at)
        {
            BossStage=0;
            Spawn(new FleetSpawn{Family=EnemyFamily.Gatekeeper,Position=at,PathAxis=Vector3.right,PathAmplitude=.32f,PathSpeed=.35f});
            bossId=enemyId;
            for(int k=0;k<2;k++) SpawnPart(EnemyFamily.BossPod,PodOffset(k),k,false);
            for(int k=0;k<2;k++) SpawnPart(EnemyFamily.BossTurret,TurretOffset(k),k,false);
        }
        // emerge: the part slides out of the core to its mount (nodes, petals); otherwise it rides in with the hull.
        void SpawnPart(EnemyFamily family,Vector3 offset,int index,bool emerge)
        {
            int boss=BossIndex(); if(boss<0) return;
            Spawn(new FleetSpawn{Family=family,Position=Enemies[boss].Position+offset});
            for(int i=0;i<Enemies.Length;i++) if(Enemies[i].Active&&Enemies[i].Id==enemyId)
            {
                var e=Enemies[i]; e.ParentId=bossId; e.PathAxis=offset; e.Group=index; e.Phase=0;
                e.Entry=emerge?-offset:Vector3.zero; e.Timer=emerge?.7f+index*.25f:1; e.PathSpeed=e.Timer;
                e.Position=e.Previous=Enemies[boss].Position+offset+e.Entry; Enemies[i]=e; break;
            }
        }
        int BossIndex() { for(int i=0;i<Enemies.Length;i++) if(Enemies[i].Active&&Enemies[i].Id==bossId) return i; return -1; }
        int LiveParts(EnemyFamily family) { int n=0; foreach(var e in Enemies) if(e.Active&&e.Family==family&&e.ParentId==bossId) n++; return n; }
        // BossPhase codes: 1 guns down (shield nodes come up), 2 shields down (armour petals close over the core),
        // 3 armour off (core exposed), 4 and 5 the core's own pattern changes at 65% and 30% health.
        void AdvanceBoss()
        {
            int boss=BossIndex(); if(boss<0||bossId==0) return;
            if(BossStage==0&&LiveParts(EnemyFamily.BossPod)+LiveParts(EnemyFamily.BossTurret)==0)
            {
                BossStage=1; Cue(FleetCue.BossPhase,Enemies[boss].Position,bossId,1);
                for(int k=0;k<3;k++) SpawnPart(EnemyFamily.BossNode,NodeOffset(k),k,true);
            }
            else if(BossStage==1&&LiveParts(EnemyFamily.BossNode)==0)
            {
                BossStage=2; Cue(FleetCue.BossPhase,Enemies[boss].Position,bossId,2);
                for(int k=0;k<4;k++) SpawnPart(EnemyFamily.BossPetal,PetalOffset(k),k,true);
            }
            else if(BossStage==2&&LiveParts(EnemyFamily.BossPetal)==0) { BossStage=3; Cue(FleetCue.BossPhase,Enemies[boss].Position,bossId,3); }
        }
        // Extra darts in the armoured core's burst: one more for every petal shot off.
        int CoreBurstBonus => bossId!=0&&BossStage==2?4-LiveParts(EnemyFamily.BossPetal):0;
        // A part crossing a damage stage: its charge breaks off (a beam already firing finishes) and it comes back sooner.
        void PartDamaged(ref FleetEnemy e,int stage)
        {
            e.Phase=stage;
            if(e.State==EnemyState.Telegraph) { e.State=EnemyState.Recovering; e.Timer=.6f; }
            Cue(FleetCue.PartDamaged,e.Position,e.Id,stage,e.Family);
        }

        // Parts ride the hull. Pod 0 sweeps a laser across the ship after a 1 s warning; pod 1 fires aimed fans; turrets
        // fire aimed dart bursts; shield nodes take turns pulsing a ring around the ship; petals only shield the core.
        void StepBossPart(int index,ref FleetEnemy e,float dt)
        {
            int boss=BossIndex(); if(boss<0) { e.Active=false; return; }
            var mount=Enemies[boss].Position+e.PathAxis;
            if(e.State==EnemyState.Arriving)
            {
                float k=e.PathSpeed>0?Mathf.SmoothStep(0,1,1-Mathf.Clamp01(e.Timer/e.PathSpeed)):1;
                e.Position=mount+e.Entry*(1-k);
                if(e.Timer<=0)
                {
                    e.State=EnemyState.Recovering; e.Entry=Vector3.zero;
                    e.Timer=e.Family==EnemyFamily.BossPod?1.2f+e.Group*1.4f:e.Family==EnemyFamily.BossTurret?2f+e.Group*1.1f:1.2f+e.Group*1.8f;
                }
                return;
            }
            e.Position=mount;
            if(e.Family==EnemyFamily.BossPetal) return;
            float haste=1-.2f*e.Phase;
            if(e.Family==EnemyFamily.BossNode)
            {
                if(e.State==EnemyState.Recovering&&e.Timer<=0) { e.State=EnemyState.Telegraph; e.Timer=.6f; Cue(FleetCue.Charge,e.Position,e.Id,family:EnemyFamily.Spindle); }
                else if(e.State==EnemyState.Telegraph&&e.Timer<=0)
                {
                    if(FireRing(e,6)) { e.State=EnemyState.Recovering; e.Timer=1.8f*Mathf.Max(1,LiveParts(EnemyFamily.BossNode))*haste; e.FiredAt=Clock; } else e.Timer=.05f;
                }
                return;
            }
            if(e.Family==EnemyFamily.BossTurret)
            {
                if(e.State==EnemyState.Recovering&&e.Timer<=0) { e.State=EnemyState.Telegraph; e.Timer=.5f; e.Shots=0; Cue(FleetCue.Charge,e.Position,e.Id,family:EnemyFamily.BossTurret); }
                else if(e.State==EnemyState.Telegraph&&e.Timer<=0) { e.State=EnemyState.Attacking; e.Timer=0; }
                if(e.State==EnemyState.Attacking&&e.Timer<=0)
                {
                    var aim=Motor.Position; float speed=1.1f;
                    if(Emit(true,e.Id,e.Position,(aim-e.Position).normalized*speed,.012f,1,false,FleetShot.Dart))
                    {
                        e.Shots++; e.FiredAt=Clock; Cue(FleetCue.EnemyShot,e.Position,e.Id,family:EnemyFamily.BossTurret);
                        if(e.Shots>=(e.Phase>0?5:3)) { e.State=EnemyState.Recovering; e.Timer=2.4f*haste; } else e.Timer=.16f;
                    }
                    else e.Timer=.05f;
                }
                return;
            }
            if(e.State==EnemyState.Recovering&&e.Timer<=0)
            {
                e.State=EnemyState.Telegraph; e.Timer=e.Group==0?1f:.7f; e.Shots=0; e.Beam=false;
                // The sweep runs across the ship from one side to the other; the warning line shows where it starts.
                float side=Random01()<.5f?-1:1; e.Entry=new Vector3(side,0,0);
                e.Aim=Motor.Position+Vector3.right*(.55f*side);
                // The boss's own sounds (2026-12-07): its weapons used to borrow the lancer's and sentry's.
                Cue(FleetCue.Charge,e.Position,e.Id,family:EnemyFamily.BossPod);
            }
            else if(e.State==EnemyState.Telegraph&&e.Timer<=0)
            {
                if(e.Group==0) { e.State=EnemyState.Attacking; e.Timer=1.4f; e.Beam=true; e.FiredAt=Clock; e.Home=Motor.Position; Cue(FleetCue.EnemyShot,e.Position,e.Id,family:EnemyFamily.BossPod); }
                else
                {
                    if(FireFan(e,5)) { e.State=EnemyState.Recovering; e.Timer=2.2f*haste; e.FiredAt=Clock; } else e.Timer=.05f;
                }
            }
            if(e.State==EnemyState.Attacking&&e.Beam)
            {
                float t=1-Mathf.Clamp01(e.Timer/1.4f), side=e.Entry.x;
                e.Aim=e.Home+Vector3.right*(.55f*side*(1-2*t));
                var end=e.Position+(e.Aim-e.Position).normalized*Settings.ArenaRadius*2;
                if(FleetSegments.DistanceSquared(e.Position,end,Motor.Previous,Motor.Position)<=Mathf.Pow(.02f+Settings.CoreRadius,2)) Hit(Motor.Position,end-e.Position);
                if(e.Timer<=0) { e.Beam=false; e.Entry=Vector3.zero; e.State=EnemyState.Recovering; e.Timer=2.6f*haste; }
            }
        }
        bool FireFan(FleetEnemy e,int count)
        {
            if(FreeSlots(true)<count) return false;
            var aim=Motor.Position; var forward=(aim-e.Position).normalized;
            var right=Vector3.Cross(forward,Vector3.up).normalized; if(right.sqrMagnitude<.1f) right=Vector3.right;
            float speed=Vector3.Distance(e.Position,aim)/2.2f;
            for(int n=0;n<count;n++)
            {
                var target=aim+right*((n-(count-1)*.5f)*.15f);
                Emit(true,e.Id,e.Position,(target-e.Position).normalized*speed,.022f,1,false,FleetShot.Bead);
            }
            Cue(FleetCue.EnemyShot,e.Position,e.Id,family:EnemyFamily.Grenadier);
            return true;
        }
        // A ring of beads that closes on where the ship is now: holding still inside it is safe, flying out through it is not.
        bool FireRing(FleetEnemy e,int count)
        {
            if(FreeSlots(true)<count) return false;
            var aim=Motor.Position; var forward=(aim-e.Position).normalized;
            var right=Vector3.Cross(Vector3.up,forward).normalized; if(right.sqrMagnitude<.1f) right=Vector3.right;
            var up=Vector3.Cross(forward,right).normalized;
            float speed=Vector3.Distance(e.Position,aim)/2.6f;
            for(int n=0;n<count;n++)
            {
                float a=n*Mathf.PI*2/count+e.Group*.5f;
                var target=aim+(right*Mathf.Cos(a)+up*Mathf.Sin(a))*.17f;
                Emit(true,e.Id,e.Position,(target-e.Position).normalized*speed,.02f,1,false,FleetShot.Bead);
            }
            Cue(FleetCue.EnemyShot,e.Position,e.Id,family:EnemyFamily.Spindle);
            return true;
        }
    }
}
