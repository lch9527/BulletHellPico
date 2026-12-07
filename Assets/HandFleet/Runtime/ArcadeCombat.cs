using UnityEngine;

namespace HandFleet
{
    // Arcade rules: the ship is grabbed from its cradle, carried in the closed hand, and takes off from the open, upturned
    // palm; then it hovers over the palm and turns with the hand. While enemies are on the field it fires along its nose,
    // with only a small aim assist (AimConeAngle). The core dies to one hit; shield layers (up to MaxShields) take hits
    // first. Each wave cleared adds a layer and repair cells restore one. Weapons never upgrade during a flight: wrecks drop
    // shards, and the hangar (FleetHangar) spends them between flights on the Vulcan, the laser, homing missiles and the
    // shard magnet the next flight starts with (Loadout). Waves are authored (Settings.ArcadeWaveTable): each is a list of small
    // formations that warp in, after a visible warning, at one point of a comfortable band in front of the player and fly to
    // their slots. A wave caps how many enemies are alive and how many shoot at once; every wave opens with a short break
    // and a WAVE banner. The boss follows the last wave; after it (EndlessAfterBoss) the late waves loop, harder each lap.
    // Everything spawns and moves inside a fixed play window (ViewHorizontalFov x ViewVerticalFov from the launch head pose).
    public sealed partial class HandFleetRun
    {
        public bool ArcadeRules => Mission.Arcade;
        public const int MaxWeaponLevel=3;
        // Vulcan level (gun count) of this flight.
        public int WeaponLevel { get; private set; }
        public FleetPrimary Primary { get; private set; }
        public int LaserLevel { get; private set; }
        // The laser primary: on while there are enemies to burn, BeamRadius metres either side of the nose line.
        public bool BeamOn { get; private set; }
        public float BeamRadius { get; private set; }
        // In-flight power-ups collected this flight (each capped at MaxBoosts); they scale every weapon.
        public int DamageBoosts { get; private set; }
        public int RateBoosts { get; private set; }
        public float RateScale => 1+Settings.RateBoost*RateBoosts;
        // The wave whose opening break also granted a shield layer (for the banner); 0 when none.
        public int ShieldWave { get; private set; }
        // Arcade: the parked ship is in a hand, waiting for the palm to turn up and open (see Carry).
        public bool Carried { get; private set; }
        public bool Launching => ArcadeRules && State==RunState.Running && Clock-liftFrom<Settings.LaunchSeconds;
        // Set before Start. A supply dock (ArcadeDock) may raise its levels during the flight; the hangar is not changed.
        public FleetLoadout Loadout;
        // Shards collected on this flight (boss bonus included). The owner banks them as they come in.
        public int ShardsCollected { get; private set; }
        public int Wave { get; private set; }
        public int Kills { get; private set; }
        // Authored waves played before the boss (the first ArcadeWaves rows of the table).
        public int WaveCount => Mathf.Clamp(Settings.ArcadeWaves, 1, Table.Length);
        public bool BossWave => ArcadeRules && Wave==WaveCount+1;
        public bool Endless => ArcadeRules && Wave>WaveCount+1;
        // A formation is announced at WarpPoint and appears once WarpProgress reaches 1.
        public bool WarpPending { get; private set; }
        public Vector3 WarpPoint { get; private set; }
        public float WarpProgress => WarpPending ? Mathf.Clamp01(1-(warpAt-Clock)/Mathf.Max(.01f,Settings.WarpWarning)) : 0;
        // What the pending formation is, so the arrival warning can outline each ship where it will stand.
        public EnemyFamily PendingFamily => pendingGroup.Family;
        public int PendingCount => Mathf.Max(1,pendingGroup.Count);
        public Vector3 PendingSlot(int n) => FormationSlot(pendingGroup,WarpPoint,n);
        // The pause (with its WAVE banner) that opens every wave.
        public bool InWaveBreak => ArcadeRules && State==RunState.Running && Clock<breakUntil;
        ArcadeWave[] Table => Settings.ArcadeWaveTable!=null&&Settings.ArcadeWaveTable.Length>0 ? Settings.ArcadeWaveTable : defaultTable ??= HandFleetSettings.DefaultArcadeWaves();
        static ArcadeWave[] defaultTable;
        int groupCursor,missiles; float nextGroupAt,breakUntil,warpAt,reinforceAt,fireRate=1,pullRange,beamDps,nextSalvo,salvoInterval,beamCueAt; ArcadeGroup pendingGroup; Vector3 lastWarp; uint arcadeSeed;

        void ResetArcade(Vector3 head)
        {
            // A new flight starts from the hangar loadout: the last flight's dock cards are gone.
            dockBonus=default; dockPrimarySet=false;
            ApplyLoadout(); BeamOn=false; beamCueAt=0; nextSalvo=0; ShardsCollected=0;
            Shields=Mathf.Clamp(Settings.StartShields,0,ShieldCap); ShieldWave=0; DamageBoosts=RateBoosts=0;
            Wave=0; Kills=0; groupCursor=0; nextGroupAt=breakUntil=warpAt=reinforceAt=0; WarpPending=false;
            arcadeSeed=0x9E3779B9u; ViewEye=head; lastWarp=head; ResetExtras();
        }
        // Turns Loadout into what the weapons do: at launch, and again when a supply dock raises a level.
        void ApplyLoadout()
        {
            var flight=FlightLoadout;
            WeaponLevel=Mathf.Clamp(flight.Vulcan,0,MaxWeaponLevel); fireRate=FleetHangar.VulcanRate(WeaponLevel);
            int laser=LaserLevel=Mathf.Clamp(flight.Laser,0,MaxWeaponLevel);
            Primary=flight.Primary==FleetPrimary.Laser&&laser>0?FleetPrimary.Laser:FleetPrimary.Vulcan;
            BeamRadius=FleetHangar.BeamRadius(laser); beamDps=FleetHangar.BeamDps(laser);
            missiles=FleetHangar.Missiles(flight.Homing); salvoInterval=FleetHangar.SalvoInterval(flight.Homing);
            pullRange=FleetHangar.PullRange(flight.Magnet);
        }
        // Apex of the play window in arena space; the window looks along the arena's forward (+z), which faces where the player looked when the arena was placed.
        public Vector3 ViewEye { get; private set; }
        float TanHalf(float fov)=>Mathf.Tan(Mathf.Clamp(fov,1,170)*.5f*Mathf.Deg2Rad);
        // True when p (shrunk by margin metres on every side) lies inside the play window.
        public bool InView(Vector3 p,float margin=0)
        {
            var d=p-ViewEye; if(d.z<Settings.ViewMinDepth) return false;
            return Mathf.Abs(d.x)<=d.z*TanHalf(Settings.ViewHorizontalFov)-margin && Mathf.Abs(d.y)<=d.z*TanHalf(Settings.ViewVerticalFov)-margin;
        }
        // The nearest point of the play window, keeping a body of radius margin fully inside it.
        public Vector3 KeepInView(Vector3 p,float margin)
        {
            var d=p-ViewEye; float z=Mathf.Max(d.z,Settings.ViewMinDepth);
            float x=Mathf.Max(0,z*TanHalf(Settings.ViewHorizontalFov)-margin), y=Mathf.Max(0,z*TanHalf(Settings.ViewVerticalFov)-margin);
            return ViewEye+new Vector3(Mathf.Clamp(d.x,-x,x),Mathf.Clamp(d.y,-y,y),z);
        }
        // Deterministic so a run replays identically from the same inputs.
        float Random01() { arcadeSeed=arcadeSeed*1664525u+1013904223u; return (arcadeSeed>>8)/16777216f; }

        void StepArcade(float dt)
        {
            // Weapons hold during the take-off and while the field is empty; otherwise they fire along the nose.
            bool engaged=!Launching&&!Docked&&!DockReturning&&ActiveEnemies>0;
            bool beam=engaged&&Primary==FleetPrimary.Laser;
            if(beam&&!BeamOn) Cue(FleetCue.Laser,Motor.Position);
            BeamOn=beam;
            if(BeamOn) StepBeam(dt);
            else if(engaged&&Primary==FleetPrimary.Vulcan&&Clock>=nextFire&&FireArcade()) nextFire=Mathf.Max(nextFire+Settings.ArcadeFireInterval/(fireRate*RateScale),Clock);
            if(engaged&&missiles>0&&Clock>=nextSalvo&&FireMissiles()) nextSalvo=Clock+salvoInterval/RateScale;
            StepWaves(); StepCombo();
            // Hit-stop: a heavy kill freezes the enemies and their shots for a few frames; the ship and its guns keep going.
            float world=Clock<hitStopUntil?dt*.12f:dt;
            StepEnemies(world); if(State==RunState.Results) return;
            StepBullets(world); if(State==RunState.Results) return;
            StepPickups(dt);
        }
        bool FireArcade()
        {
            int count=FleetHangar.GunCount(WeaponLevel);
            var forward=Motor.Rotation*Vector3.forward; var up=Motor.Rotation*Vector3.up; var right=Motor.Rotation*Vector3.right;
            var muzzle=Motor.Position+forward*GunMuzzle;
            if(FreeSlots(false)<count) return false;
            // Straight along the nose, unless an enemy is within the small assist cone: then the pattern bends onto it.
            AimAt(Settings.ArenaRadius,out int locked,out var aim);
            if(locked>=0){var bend=Quaternion.FromToRotation(forward,aim);forward=aim;up=bend*up;right=bend*right;}
            Cue(FleetCue.PlayerShot,Motor.Position);
            for(int i=0;i<count;i++)
            {
                float centred=i-(count-1)*.5f;
                // Twin guns fire parallel; three and five guns fan out.
                float angle=count==2?0:centred*(count==5?7f:9f);
                var lateral=count==2?right*(centred*.03f):Vector3.zero;
                var direction=Quaternion.AngleAxis(angle,up)*forward;
                Emit(false,-1,muzzle+lateral,direction*Settings.BoltSpeed,.008f,Settings.BoltDamage*DamageScale);
            }
            return true;
        }
        // The laser burns every enemy whose body comes within BeamRadius of the nose line, through to the arena edge.
        void StepBeam(float dt)
        {
            var forward=Motor.Rotation*Vector3.forward; var muzzle=Motor.Position+forward*GunMuzzle; var end=muzzle+forward*Settings.ArenaRadius;
            // The laser has no rate, so FIRE RATE power-ups add beam damage too.
            float damage=beamDps*DamageScale*RateScale*dt; int burned=-1;
            for(int i=0;i<Enemies.Length;i++)
            {
                if(!Enemies[i].Active) continue;
                float reach=BeamRadius+EnemyRadius(Enemies[i]);
                if(FleetSegments.DistanceSquared(muzzle,end,Enemies[i].Previous,Enemies[i].Position)>reach*reach) continue;
                burned=i; var at=Enemies[i].Position;
                DamageEnemy(i,damage,false,true);
                if(State!=RunState.Running) return;
                if(Clock>=beamCueAt){beamCueAt=Clock+.12f;Cue(FleetCue.EnemyHit,at,0,.5f);}
            }
        }
        // A salvo of homing missiles leaves the ship's flanks angled outward and turns onto the enemy nearest the nose
        // (within MissileSeekAngle of it); a salvo with nothing to chase is not fired.
        bool FireMissiles()
        {
            if(FreeSlots(false)<missiles) return false;
            var forward=Motor.Rotation*Vector3.forward; var up=Motor.Rotation*Vector3.up; var right=Motor.Rotation*Vector3.right;
            int target=SeekTarget(Motor.Position,forward); if(target<0) return false;
            for(int i=0;i<missiles;i++)
            {
                float side=missiles==1?(Vector3.Dot(Enemies[target].Position-Motor.Position,right)<0?-1:1):i==0?-1:1;
                var direction=Quaternion.AngleAxis(side*35,up)*Quaternion.AngleAxis(-12,right)*forward;
                Emit(false,-1,Motor.Position+right*(side*.035f),direction*Settings.MissileSpeed,.012f,Settings.MissileDamage*DamageScale,false,FleetShot.Pulse,true,Enemies[target].Id);
            }
            Cue(FleetCue.Missile,Motor.Position);
            return true;
        }
        // A missile keeps its target until it dies, then takes the nearest enemy within MissileSeekAngle of its heading.
        void SteerMissile(ref FleetBullet b,float dt)
        {
            int target=-1;
            if(b.Target>0) for(int i=0;i<Enemies.Length;i++) if(Enemies[i].Active&&Enemies[i].Id==b.Target){target=i;break;}
            if(target<0) { target=SeekTarget(b.Position,b.Velocity); b.Target=target>=0?Enemies[target].Id:-1; }
            if(target<0) return;
            float speed=b.Velocity.magnitude; var want=Enemies[target].Position-b.Position;
            if(speed<1e-4f||want.sqrMagnitude<1e-8f) return;
            b.Velocity=Vector3.RotateTowards(b.Velocity/speed,want.normalized,Settings.MissileTurnRate*Mathf.Deg2Rad*dt,0)*speed;
        }
        // The nearest active enemy within MissileSeekAngle of heading, or -1.
        int SeekTarget(Vector3 from,Vector3 heading)
        {
            int target=-1; float best=float.PositiveInfinity, cone=Mathf.Cos(Settings.MissileSeekAngle*Mathf.Deg2Rad);
            if(heading.sqrMagnitude<1e-8f) return -1; heading.Normalize();
            for(int i=0;i<Enemies.Length;i++)
            {
                if(!Enemies[i].Active) continue;
                var offset=Enemies[i].Position-from; float distance=offset.magnitude;
                if(distance<1e-4f||Vector3.Dot(heading,offset/distance)<cone||distance>=best) continue;
                best=distance; target=i;
            }
            return target;
        }
        // Take-off: the ship rises from resting on the palm to its hover height, overshooting a little before it settles.
        float LiftDepth()
        {
            if(Settings.LaunchSeconds<=0) return Settings.GripPalmDepth;
            float t=Mathf.Clamp01((Clock-liftFrom)/Settings.LaunchSeconds);
            if(t>=1) return Settings.GripPalmDepth;
            const float c1=1.70158f,c3=c1+1; float k=t-1, ease=1+c3*k*k*k+c1*k*k;
            return Mathf.LerpUnclamped(Settings.LaunchRest,Settings.GripPalmDepth,ease);
        }
        // Before launch: the ship sits in the closed hand that grabbed it, lined up with it.
        public void Carry(FleetInput input,int hand)
        {
            if(State!=RunState.Calibration&&State!=RunState.Results) return;
            var held=input.Hand(hand); if(!held.Valid) return;
            Motor.Release();
            Motor.Position=Motor.Previous=Motor.Target=held.Palm.position+held.Normal*Settings.CarryDepth+held.Forward*Settings.CarryForward;
            Motor.Rotation=FleetMotor.SeatRotation(held); Motor.Velocity=Vector3.zero; Carried=true;
        }
        void Boost(FleetBoost boost)
        {
            int cap=Mathf.Max(0,Settings.MaxBoosts);
            if(boost==FleetBoost.Damage&&DamageBoosts<cap) DamageBoosts++;
            else if(boost==FleetBoost.Rate&&RateBoosts<cap) RateBoosts++;
            else { Score+=250; Cue(FleetCue.Pickup,Motor.Position); return; }
            Cue(FleetCue.LaserReady,Motor.Position,(int)boost);
        }
        // The power-up a drop carries: whichever stack is lower, alternating on a tie; None when both are full.
        FleetBoost NextBoost()
        {
            int cap=Mathf.Max(0,Settings.MaxBoosts);
            if(DamageBoosts>=cap&&RateBoosts>=cap) return FleetBoost.None;
            if(DamageBoosts>=cap) return FleetBoost.Rate;
            if(RateBoosts>=cap||DamageBoosts<RateBoosts) return FleetBoost.Damage;
            return DamageBoosts>RateBoosts?FleetBoost.Rate:Kills%2==0?FleetBoost.Damage:FleetBoost.Rate;
        }
        void Repair()
        {
            if(Shields<ShieldCap) { Shields++; Cue(FleetCue.Absorb,Motor.Position,1); }
            else { Score+=250; Cue(FleetCue.Pickup,Motor.Position); }
        }
        // The rules of the wave being played: authored rows, then the boss, then endless laps over the last four rows
        // with one more enemy alive per lap and one more shooter every second lap.
        public ArcadeWave CurrentWave => WaveSpec(Mathf.Max(1,Wave));
        ArcadeWave WaveSpec(int wave)
        {
            var table=Table; int count=WaveCount; var last=table[count-1];
            if(wave<=count) return table[wave-1];
            if(wave==count+1) return new ArcadeWave(7,last.MaxShooters);
            int lap=wave-count-2, loop=Mathf.Min(4,count); var row=table[count-loop+lap%loop];
            return new ArcadeWave(Mathf.Min(row.MaxAlive+1+lap/loop,Enemies.Length-4),Mathf.Min(row.MaxShooters+1+lap/(2*loop),8),row.Groups);
        }
        void StepWaves()
        {
            if(WarpPending)
            {
                if(Clock>=warpAt) { WarpPending=false; SpawnGroup(pendingGroup,WarpPoint); nextGroupAt=Clock+Settings.GroupSpacing; }
                return;
            }
            if(Clock<breakUntil) return;
            if(BossWave) { Reinforce(); return; }
            var spec=CurrentWave; var groups=spec.Groups??System.Array.Empty<ArcadeGroup>();
            if(Wave==0 || (groupCursor>=groups.Length && ActiveEnemies==0)) { StartWave(); return; }
            if(groupCursor>=groups.Length || Clock<nextGroupAt) return;
            var group=groups[groupCursor];
            // A formation waits for room under the wave's alive cap (but never waits on an empty field).
            if(ActiveEnemies>0 && ActiveEnemies+Mathf.Max(1,group.Count)>spec.MaxAlive) return;
            QueueWarp(group); groupCursor++;
        }
        void StartWave()
        {
            // Clearing a wave (or the boss) adds a shield layer, announced with the next wave's banner.
            if(Wave>0&&Shields<ShieldCap) { Shields++; ShieldWave=Wave+1; Cue(FleetCue.Absorb,Motor.Position,1); }
            Wave++; groupCursor=0; Cue(FleetCue.Wave);
            breakUntil=Clock+(Wave==1?1:Settings.WaveBreak); nextGroupAt=breakUntil;
            // Every two waves the flight warps on to the next sector of the journey (a longer break covers the jump).
            int sector=SectorFor(Wave);
            bool warp=sector!=Sector;
            if(warp) { Sector=sector; SectorChangedAt=Clock; Cue(FleetCue.SectorWarp,ViewEye+Vector3.forward*2,sector); breakUntil+=SectorWarpSeconds; nextGroupAt=breakUntil; }
            // A supply dock opens after every warp and before the boss, who then waits for it to close.
            if(Settings.DockSeconds>0&&Wave>1&&(warp||BossWave)) OfferDock(warp?SectorWarpSeconds:0);
            else if(BossWave) SpawnBossWave();
        }
        void SpawnBossWave() { SpawnBoss(ViewEye+Vector3.forward*Mathf.Max(Settings.SpawnDepthMax,Settings.ViewMinDepth)); reinforceAt=Mathf.Max(breakUntil,Clock)+8; }
        void Reinforce()
        {
            if(Clock<reinforceAt) return; reinforceAt=Clock+5;
            int followers=0; foreach(var e in Enemies) if(e.Active&&e.Family==EnemyFamily.Follower) followers++;
            if(followers<6) QueueWarp(new ArcadeGroup(EnemyFamily.Follower,3));
        }
        void QueueWarp(ArcadeGroup group)
        {
            pendingGroup=group; WarpPoint=WarpPointInBand(); WarpPending=true; warpAt=Clock+Mathf.Max(0,Settings.WarpWarning);
            Cue(FleetCue.Charge,WarpPoint);
        }
        // A point in the spawn band, preferring (best of three) one far from the previous warp so formations come from varied places.
        Vector3 WarpPointInBand()
        {
            float widen=1+.05f*Mathf.Clamp(Wave-1,0,8); var best=ViewEye+Vector3.forward*Settings.SpawnDepthMax; float bestScore=-1;
            for(int n=0;n<3;n++)
            {
                float yaw=(Random01()*2-1)*Settings.SpawnBandYaw*widen, pitch=Settings.SpawnBandCentrePitch+(Random01()*2-1)*Settings.SpawnBandPitch*widen;
                float depth=Mathf.Max(Settings.ViewMinDepth,Mathf.Lerp(Settings.SpawnDepthMin,Settings.SpawnDepthMax,Random01()));
                var p=KeepInView(ViewEye+Quaternion.Euler(-pitch,yaw,0)*Vector3.forward*depth,.2f);
                float score=(p-lastWarp).sqrMagnitude; if(score>bestScore) { bestScore=score; best=p; }
            }
            lastWarp=best; return best;
        }
        // The formation flies out of the warp point into a shallow, staggered line facing the player; drones bunch up tighter.
        void SpawnGroup(ArcadeGroup group,Vector3 warp)
        {
            if(ActiveEnemies>=Enemies.Length) return;
            Cue(FleetCue.WarpArrival,warp,family:group.Family);
            int count=Mathf.Max(1,group.Count); bool swarm=group.Family==EnemyFamily.Follower;
            int squad=OpenSquad(count);
            // Endless laps give unmarked formations a random shot variant (drones never get one).
            var variant=group.Variant;
            if(Endless&&!swarm&&variant==EnemyVariant.Standard) variant=(EnemyVariant)Mathf.Min(4,(int)(Random01()*5));
            for(int n=0;n<count&&ActiveEnemies<Enemies.Length;n++)
            {
                var slot=FormationSlot(group,warp,n);
                var spawn=new FleetSpawn{Family=group.Family,Position=slot,EntryOffset=warp-slot,Variant=variant};
                if(!swarm)
                {
                    var axis=new Vector3(Random01()*2-1,(Random01()*2-1)*.5f,Random01()*2-1);
                    spawn.PathAxis=axis.sqrMagnitude>.01f?axis:Vector3.right; spawn.PathAmplitude=.06f+Random01()*.08f; spawn.PathSpeed=.6f+Random01()*.6f;
                }
                Spawn(spawn); TagSquad(squad);
            }
        }
        // Slot n of a shallow, staggered line through the warp point, facing the player; drones bunch up tighter.
        Vector3 FormationSlot(ArcadeGroup group,Vector3 warp,int n)
        {
            int count=Mathf.Max(1,group.Count); bool swarm=group.Family==EnemyFamily.Follower;
            var facing=warp-ViewEye; facing.y=0; if(facing.sqrMagnitude<1e-4f) facing=Vector3.forward;
            var right=Vector3.Cross(Vector3.up,facing.normalized);
            float spacing=swarm?.11f:EnemyRadius(new FleetEnemy{Family=group.Family})*2+.12f;
            float centred=n-(count-1)*.5f;
            // Five or more fly as a V with its point toward the player; smaller groups keep the staggered line.
            if(count>=5) return warp+right*(centred*spacing*.85f)+Vector3.up*(Mathf.Abs(centred)*spacing*.32f)+facing.normalized*(Mathf.Abs(centred)*spacing*.45f);
            return warp+right*(centred*spacing)+Vector3.up*(count>1?((n%2)*2-1)*spacing*.2f:0);
        }
        // Arcade enemies take turns: at most the wave's MaxShooters may be telegraphing or have fired within ShooterWindow.
        bool ShooterSlotFree(int id)
        {
            int busy=0;
            foreach(var e in Enemies)
                if(e.Active&&e.Id!=id&&e.Family!=EnemyFamily.Follower&&!IsBossPart(e.Family)&&(e.State==EnemyState.Telegraph||e.State==EnemyState.Attacking||(e.FiredAt>0&&Clock-e.FiredAt<Settings.ShooterWindow))) busy++;
            return busy<Mathf.Max(1,CurrentWave.MaxShooters);
        }
        void ArcadeKill(FleetEnemy e)
        {
            Kills++;
            if(e.Family==EnemyFamily.Gatekeeper)
            {
                Won=true; Cue(FleetCue.Victory);
                ShardsCollected+=FleetHangar.BossShards; Cue(FleetCue.Pickup,e.Position,FleetHangar.BossShards);
                if(Settings.EndlessAfterBoss) { StartWave(); return; }
                State=RunState.Results; ClearCombat(); return;
            }
            bool big=e.Family==EnemyFamily.Frigate||e.Family==EnemyFamily.Carrier||e.Family==EnemyFamily.Battleship||e.Family==EnemyFamily.BossPod;
            // Heavy ships always leave a large shard; every ShardKills-th ordinary kill leaves a small one. Every
            // RepairKills-th kill also leaves a repair cell beside it.
            if(big || Kills%Mathf.Max(1,Settings.ShardKills)==0) Drop(new FleetPickup{Active=true,Position=e.Position,Life=10,Shards=big?FleetHangar.HeavyShards:1});
            if(Settings.RepairKills>0&&Kills%Settings.RepairKills==0) Drop(new FleetPickup{Active=true,Repair=true,Position=e.Position+Vector3.up*.08f,Life=12});
            // Power-ups: every BoostKills-th kill and every heavy ship.
            if(big||(Settings.BoostKills>0&&Kills%Settings.BoostKills==0))
            { var boost=NextBoost(); if(boost!=FleetBoost.None) Drop(new FleetPickup{Active=true,Boost=boost,Position=e.Position+Vector3.down*.08f,Life=12}); }
        }
        void Drop(FleetPickup pickup)
        {
            for(int i=0;i<Pickups.Length;i++) if(!Pickups[i].Active) { Pickups[i]=pickup; break; }
        }
        public const float GunMuzzle=.1f;
        // Where the aim first meets an enemy, measured from the muzzle; max when it hits nothing. target is the enemy index or -1.
        public float AimRange(float max,out int target)=>AimAt(max,out target,out _);
        // Aim cone: an enemy counts as aimed at when any part of its body lies within AimConeAngle of the line of fire.
        // The nearest such enemy wins; direction points from the muzzle at its centre (the ship's forward when nothing is locked).
        public float AimAt(float max,out int target,out Vector3 direction)
        {
            target=-1; var forward=Motor.Rotation*Vector3.forward; var muzzle=Motor.Position+forward*GunMuzzle; float best=max; direction=forward;
            float cone=Mathf.Max(0,Settings.AimConeAngle);
            for(int i=0;i<Enemies.Length;i++)
            {
                var e=Enemies[i]; if(!e.Active) continue;
                var offset=e.Position-muzzle; float distance=offset.magnitude; if(distance<1e-4f||Vector3.Dot(offset,forward)<=0) continue;
                float radius=EnemyRadius(e);
                float body=distance>radius?Mathf.Asin(radius/distance)*Mathf.Rad2Deg:90;
                if(Vector3.Angle(forward,offset)>cone+body) continue;
                float hit=Mathf.Max(0,distance-radius);
                if(hit<best) { best=hit; target=i; direction=offset/distance; }
            }
            return best;
        }
    }
}
