using NUnit.Framework;
using UnityEngine;
namespace HandFleet.Tests
{
    public class ArcadeTests
    {
        HandFleetSettings settings;HandFleetMission mission;HandFleetPattern pattern;HandFleetRun run;FleetInput input;
        [SetUp]public void Setup()
        {
            settings=ScriptableObject.CreateInstance<HandFleetSettings>();settings.EnemyCapacity=32;settings.BulletCapacity=683;settings.PickupCapacity=64;settings.Countdown=0;settings.StableTime=.15f;settings.BoltSpeed=5;
            // The older tests below describe the bare rules: ship exactly on the tracked hand point, no take-off, no
            // shield, a 3 degree assist, no dropout grace. Those have their own tests at the end.
            settings.GripPalmDepth=settings.GripForward=settings.LaunchRest=settings.LaunchSeconds=0;settings.StartShields=0;settings.TrackingGrace=0;settings.AimConeAngle=3;settings.RepairKills=0;settings.BoostKills=0;
            // ...and no supply docks between sectors (they hold the wave for DockSeconds); the dock tests turn them on.
            settings.DockSeconds=0;
            mission=ScriptableObject.CreateInstance<HandFleetMission>();mission.Arcade=true;
            pattern=ScriptableObject.CreateInstance<HandFleetPattern>();pattern.Family=EnemyFamily.Sentry;pattern.Health=10;
            mission.Patterns=new[]{pattern};mission.Stages=new[]{new FleetStage{Kind=StageKind.Combat,Completion=EncounterEnd.ClearEnemies}};
            var hand=new FleetHand{Valid=true,Palm=new Pose(Vector3.down*.05f,Quaternion.identity),Forward=Vector3.forward,Normal=Vector3.right};
            input=new FleetInput{Focused=true,HeadPosition=Vector3.back,Left=hand,Right=hand};run=new HandFleetRun(settings,mission);run.Start(input);
        }
        [TearDown]public void Cleanup(){Object.DestroyImmediate(settings);Object.DestroyImmediate(mission);Object.DestroyImmediate(pattern);}
        void Tick(int count){for(int n=0;n<count;n++){input.Timestamp+=.01;run.Tick(input,.01f);}}
        int PlayerBullets(){int n=0;foreach(var b in run.Bullets)if(b.Active&&!b.Hostile)n++;return n;}

        [Test]public void ShipSnapsOntoThePalmAndHoldsItOneToOne()
        {
            // Grabbed from the cradle with the palm 5 cm below it: the ship jumps onto the palm, no offset kept.
            Assert.That(Vector3.Distance(run.Motor.Position,Vector3.down*.05f),Is.LessThan(1e-4f));
            var rotation=Quaternion.Euler(0,0,90);
            input.Right.Palm=new Pose(new Vector3(.3f,0,0),rotation);Tick(1);
            Assert.That(Vector3.Distance(run.Motor.Position,new Vector3(.3f,0,0)),Is.LessThan(1e-4f),"Exact 1:1 position, no lag.");
            // The ship sits nose along the fingers, top out of the palm (here the palm normal points right).
            Assert.That(Quaternion.Angle(run.Motor.Rotation,rotation*Quaternion.LookRotation(Vector3.forward,Vector3.right)),Is.LessThan(.01f),"Exact 1:1 rotation, no lag.");
        }
        [Test]public void FlightIsNotLimitedToAReachSphere()
        {
            for(int n=1;n<=10;n++){input.Right.Palm.position=new Vector3(n*.12f,0,0);Tick(1);}
            Assert.AreEqual(RunState.Running,run.State);Assert.That(run.Motor.Position.x,Is.GreaterThan(1.1f));
        }
        [Test]public void OneHitEndsTheRunWithoutShields()
        {
            Assert.AreEqual(0,run.Shields);
            run.Emit(true,7,run.Motor.Position+Vector3.forward*.05f,Vector3.back*2,.01f,1);Tick(5);
            Assert.AreEqual(RunState.Results,run.State);Assert.IsFalse(run.Won);
        }
        void PutSentry(int i,Vector3 p){run.Enemies[i]=new FleetEnemy{Active=true,Id=i+1,Family=EnemyFamily.Sentry,State=EnemyState.Recovering,Timer=100,Position=p,Previous=p,Home=p,Health=1000,MaxHealth=1000};}
        [Test]public void GunsFireOnlyWhileEnemiesAreOnTheField()
        {
            Tick(30);Assert.AreEqual(0,PlayerBullets(),"Empty field: no shots.");
            PutSentry(0,run.Motor.Position+Vector3.right*2);Tick(1);
            Assert.AreEqual(1,PlayerBullets(),"Fires as soon as there is an enemy, wherever it is.");
            run.Enemies[0].Active=false;for(int i=0;i<run.Bullets.Length;i++)run.Bullets[i].Active=false;
            Tick(30);Assert.AreEqual(0,PlayerBullets(),"Stops again once the field is clear.");
        }
        [Test]public void GunsStreamForwardAndShardsNeverUpgradeThemInFlight()
        {
            PutSentry(0,run.Motor.Position+Vector3.forward*2);
            Tick(1);Assert.AreEqual(1,PlayerBullets());
            foreach(var b in run.Bullets)if(b.Active&&!b.Hostile)Assert.That(Vector3.Angle(b.Velocity,Vector3.forward),Is.LessThan(.01f));
            int gained=0;run.Feedback+=cue=>{if(cue.Kind==FleetCue.Pickup)gained+=cue.Source;};
            run.Pickups[0]=new FleetPickup{Active=true,Position=run.Motor.Position,Life=8,Shards=3};Tick(1);
            Assert.AreEqual(3,run.ShardsCollected,"A shard is currency for the hangar.");Assert.AreEqual(3,gained,"The pickup cue carries its value.");
            Assert.AreEqual(0,run.WeaponLevel,"Nothing upgrades during a flight.");
            for(int i=0;i<run.Bullets.Length;i++)run.Bullets[i].Active=false;
            Tick(10);Assert.AreEqual(1,PlayerBullets());
            Assert.IsFalse(run.TryLaser());Assert.AreEqual(FusionState.Solo,run.Fusion.State);
        }
        [Test]public void TrackingLossResumesWithoutCountdown()
        {
            input.Right.Valid=false;Tick(5);Assert.AreEqual(RunState.TrackingHold,run.State);
            input.Right.Valid=true;input.Right.Palm.position=new Vector3(.2f,0,.05f);Tick(30);
            Assert.AreEqual(RunState.Running,run.State);Assert.That(run.Motor.Position.x,Is.EqualTo(.2f).Within(1e-4f));
            Assert.Greater(run.InvulnerableUntil,run.Clock);
        }
        // Keeps the ship alive in long simulations: no enemy fire reaches it and drones about to hit are removed.
        void Shelter()
        {
            for(int i=0;i<run.Bullets.Length;i++)if(run.Bullets[i].Hostile)run.Bullets[i].Active=false;
            for(int i=0;i<run.Enemies.Length;i++)
            {
                ref var e=ref run.Enemies[i];
                if(!e.Active)continue;
                if((e.Family==EnemyFamily.Follower||e.Family==EnemyFamily.Comet)&&Vector3.Distance(e.Position,run.Motor.Position)<.3f)e.Active=false;
                if(e.Family==EnemyFamily.Lancer&&e.State==EnemyState.Telegraph)e.Aim=e.Position+Vector3.right;
            }
        }
        // The boss core is armoured until its guns (two pods, two turrets), then its three shield nodes, then its four
        // armour plates are destroyed.
        void BreakBossArmour()
        {
            for(int n=0;n<3000&&run.BossShielded&&run.State==RunState.Running;n++)
            {
                Tick(1);Shelter();
                for(int i=0;i<run.Enemies.Length;i++)if(run.Enemies[i].Active&&run.Enemies[i].Family!=EnemyFamily.Gatekeeper)run.DamageEnemy(i,1000,false);
            }
            Assert.IsFalse(run.BossShielded,"Guns, then nodes, then plates, then the core.");
        }
        int FindBoss(){for(int i=0;i<run.Enemies.Length;i++)if(run.Enemies[i].Active&&run.Enemies[i].Family==EnemyFamily.Gatekeeper)return i;return -1;}
        [Test]public void AuthoredWavesWithBreaksLeadToABossThenEndlessLaps()
        {
            int lastWave=0,breaks=0;
            for(int n=0;n<60000&&!run.BossWave;n++)
            {
                Tick(1);Assert.AreEqual(RunState.Running,run.State);
                if(run.Wave!=lastWave)
                {
                    Assert.AreEqual(lastWave+1,run.Wave,"Waves advance one at a time.");
                    Assert.IsTrue(run.InWaveBreak,"Every wave opens with a break.");breaks++;
                }
                if(run.InWaveBreak&&run.Wave>0)Assert.IsFalse(run.WarpPending,"Nothing warps in during the break.");
                lastWave=run.Wave;
                for(int i=0;i<run.Enemies.Length;i++)if(run.Enemies[i].Active&&run.Enemies[i].Family!=EnemyFamily.Gatekeeper)run.DamageEnemy(i,1000,false);
            }
            Assert.IsTrue(run.BossWave);Assert.AreEqual(settings.ArcadeWaves+1,run.Wave);Assert.AreEqual(settings.ArcadeWaves+1,breaks);
            int boss=FindBoss();Assert.GreaterOrEqual(boss,0);Assert.Greater(run.Score,0);
            Assert.IsTrue(run.BossShielded);run.DamageEnemy(boss,100000,false);Assert.AreEqual(boss,FindBoss(),"Shots bounce off the armoured core.");
            BreakBossArmour();boss=FindBoss();
            run.DamageEnemy(boss,100000,false);
            Assert.AreEqual(RunState.Running,run.State,"Beating the boss starts endless mode.");Assert.IsTrue(run.Won);
            Assert.IsTrue(run.Endless);Assert.IsTrue(run.InWaveBreak);
            var lap=settings.ArcadeWaveTable[settings.ArcadeWaves-4];
            Assert.AreEqual(lap.MaxAlive+1,run.CurrentWave.MaxAlive,"Each endless lap allows one more enemy alive.");
            Assert.AreEqual(lap.MaxShooters+1,run.CurrentWave.MaxShooters);
        }
        [Test]public void WithoutEndlessTheBossEndsTheRun()
        {
            settings.EndlessAfterBoss=false;
            for(int n=0;n<60000&&!run.BossWave;n++){Tick(1);for(int i=0;i<run.Enemies.Length;i++)if(run.Enemies[i].Active&&run.Enemies[i].Family!=EnemyFamily.Gatekeeper)run.DamageEnemy(i,1000,false);}
            Tick(1);BreakBossArmour();run.DamageEnemy(FindBoss(),100000,false);
            Assert.AreEqual(RunState.Results,run.State);Assert.IsTrue(run.Won);
        }
        [Test]public void FirstWaveIsAFormationOfSentriesThatWarpInAfterAWarningInsideTheBand()
        {
            int arrivals=0;
            Vector3 heardAt=Vector3.zero;
            run.Feedback+=cue=>{if(cue.Kind==FleetCue.WarpArrival){arrivals++;heardAt=cue.Position;}};
            int n=0;while(!run.WarpPending&&n++<1000)Tick(1);
            Assert.IsTrue(run.WarpPending);Assert.AreEqual(1,run.Wave);Assert.AreEqual(0,run.ActiveEnemies,"The warning comes first.");
            Assert.AreEqual(0,arrivals);
            var warp=run.WarpPoint;var d=warp-run.ViewEye;
            Assert.LessOrEqual(Mathf.Atan2(Mathf.Abs(d.x),d.z)*Mathf.Rad2Deg,settings.SpawnBandYaw+.5f,"Inside the band horizontally.");
            float pitch=Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
            Assert.That(pitch,Is.InRange(settings.SpawnBandCentrePitch-settings.SpawnBandPitch-.5f,settings.SpawnBandCentrePitch+settings.SpawnBandPitch+.5f),"Inside the band vertically.");
            Assert.That(d.magnitude,Is.InRange(settings.SpawnDepthMin-.01f,settings.SpawnDepthMax+.01f));
            float warned=run.Clock;while(run.WarpPending)Tick(1);
            Assert.That(run.Clock-warned,Is.EqualTo(settings.WarpWarning).Within(.02f));
            Assert.AreEqual(settings.ArcadeWaveTable[0].Groups[0].Count,run.ActiveEnemies);
            Assert.AreEqual(1,arrivals);
            Assert.AreEqual(warp,heardAt);
            foreach(var e in run.Enemies)if(e.Active){Assert.AreEqual(EnemyFamily.Sentry,e.Family);Assert.Less(Vector3.Distance(e.Entry,warp),.01f,"Flies out of the warp point.");Assert.Less(Vector3.Distance(e.Home,warp),.5f,"Into a tight formation.");}
            // One second to settle plus the arrival grace: no shots before then.
            float arrived=run.Clock;
            while(run.Clock<arrived+1+settings.ArrivalGrace-.02f){Tick(1);foreach(var b in run.Bullets)Assert.IsFalse(b.Active&&b.Hostile,"No fire before the arrival grace ends.");}
        }
        [Test]public void TilePulseSoundsOnceAtTheMarkedPositionWhenTheTileArms()
        {
            var position=run.Motor.Position+Vector3.forward;
            run.Bullets[0]=new FleetBullet{Active=true,Hostile=true,Style=FleetShot.Tile,Position=position,Life=1,Owner=42};
            int pulses=0;
            run.Feedback+=cue=>{
                if(cue.Kind!=FleetCue.TilePulse)return;
                pulses++;
                Assert.AreEqual(position,cue.Position);
                Assert.AreEqual(42,cue.Source);
            };
            Tick(71);
            Assert.AreEqual(0,pulses);
            Tick(2);
            Assert.AreEqual(1,pulses);
            Tick(27);
            Assert.AreEqual(1,pulses);
        }
        [Test]public void WavesCapEnemiesAliveAndShootingAtOnce()
        {
            int maxShooting=0;
            for(int n=0;n<40000&&run.Wave<=settings.ArcadeWaves&&!run.BossWave;n++)
            {
                Tick(1);Shelter();Assert.AreEqual(RunState.Running,run.State);
                var spec=run.CurrentWave;int alive=0,shooting=0;
                foreach(var e in run.Enemies)
                {
                    if(!e.Active)continue;
                    if(e.ParentId==0)alive++;
                    if(e.Family!=EnemyFamily.Follower&&(e.State==EnemyState.Telegraph||(e.FiredAt>0&&run.Clock-e.FiredAt<settings.ShooterWindow)))shooting++;
                }
                Assert.LessOrEqual(alive,spec.MaxAlive,"Wave "+run.Wave+" alive cap.");
                Assert.LessOrEqual(shooting,spec.MaxShooters,"Wave "+run.Wave+" shooter cap.");
                maxShooting=Mathf.Max(maxShooting,shooting);
                // A slow player: each enemy dies four seconds after it arrives, so caps are actually reached.
                for(int i=0;i<run.Enemies.Length;i++)if(run.Enemies[i].Active&&run.Enemies[i].Family!=EnemyFamily.Gatekeeper&&run.Enemies[i].Age>4)run.DamageEnemy(i,1000,false);
            }
            Assert.IsTrue(run.BossWave,"Reached the boss.");Assert.GreaterOrEqual(maxShooting,3,"The caps were exercised.");
        }
        [Test]public void AimLineStopsOnTheFirstEnemyInTheLineOfFire()
        {
            run.Motor.Position=Vector3.zero;run.Motor.Rotation=Quaternion.identity;
            Assert.AreEqual(3,run.AimRange(3,out int none));Assert.AreEqual(-1,none);
            void Put(int i,Vector3 p){run.Enemies[i]=new FleetEnemy{Active=true,Id=i+1,Family=EnemyFamily.Sentry,Position=p,Previous=p,Home=p,Health=10,MaxHealth=10};}
            Put(0,new Vector3(0,0,2));Put(1,new Vector3(0,0,1.2f));Put(2,new Vector3(.5f,0,.5f));
            float range=run.AimRange(3,out int target);float r=HandFleetRun.EnemyRadius(run.Enemies[1]);
            Assert.AreEqual(1,target,"Nearest enemy on the line wins; the one off to the side is ignored.");
            Assert.That(range,Is.EqualTo(1.2f-HandFleetRun.GunMuzzle-r).Within(1e-4f));
            Put(3,new Vector3(0,0,-1));run.Enemies[1].Active=false;run.AimRange(3,out target);Assert.AreEqual(0,target,"Enemies behind the ship are ignored.");
        }
        [Test]public void AimConeLocksEnemiesJustOffTheLineOfFire()
        {
            run.Motor.Position=Vector3.zero;run.Motor.Rotation=Quaternion.identity;settings.AimConeAngle=3;
            var muzzle=Vector3.forward*HandFleetRun.GunMuzzle;
            void Put(float degrees){var p=muzzle+Quaternion.Euler(0,degrees,0)*Vector3.forward*2;run.Enemies[0]=new FleetEnemy{Active=true,Id=1,Family=EnemyFamily.Sentry,Position=p,Previous=p,Home=p,Health=10,MaxHealth=10};}
            // A sentry 2 m out subtends ~1.7 degrees, so with a 3 degree cone it locks up to ~4.7 degrees off axis.
            Put(4);run.AimAt(3,out int target,out var direction);
            Assert.AreEqual(0,target,"Inside the cone tolerance.");
            Assert.That(Vector3.Angle(direction,run.Enemies[0].Position-muzzle),Is.LessThan(.01f),"The aim bends onto the locked enemy.");
            Put(6);run.AimAt(3,out target,out direction);
            Assert.AreEqual(-1,target,"Outside the cone.");Assert.That(Vector3.Angle(direction,Vector3.forward),Is.LessThan(.01f));
            settings.AimConeAngle=0;Put(4);run.AimAt(3,out target,out _);Assert.AreEqual(-1,target,"A zero cone is the old exact line.");
        }
        void PutDrone(Vector3 p){run.Enemies[0]=new FleetEnemy{Active=true,Id=99,Family=EnemyFamily.Follower,State=EnemyState.Recovering,Position=p,Previous=p,Home=p,Health=1,MaxHealth=1};}
        [Test]public void SuicideDroneHitsAStillShip()
        {
            Tick(5);PutDrone(run.Motor.Position+Vector3.up*.6f);
            for(int n=0;n<150&&run.State==RunState.Running;n++)Tick(1);
            Assert.AreEqual(RunState.Results,run.State);
        }
        [Test]public void ManeuveringBreaksSuicideDroneLock()
        {
            Tick(5);PutDrone(run.Motor.Position+Vector3.up*.55f);
            Tick(20);var before=run.Enemies[0].Velocity;Assert.Greater(before.magnitude,.1f,"The drone has picked up speed toward the ship.");
            // A fast sideways swerve: the drone loses lock and keeps flying straight past.
            for(int n=0;n<25;n++){input.Left.Palm.position+=Vector3.right*.03f;input.Right.Palm.position+=Vector3.right*.03f;Tick(1);}
            Assert.AreEqual(RunState.Running,run.State,"The swerve dodged the drone.");
            Assert.That(Vector3.Angle(run.Enemies[0].Velocity,before),Is.LessThan(30),"No hard turn while the lock is broken.");
            Assert.Greater(run.Enemies[0].Timer,0,"Lock-loss countdown is running.");
        }
        [Test]public void DroneThatFliesPastTheShipSelfDestructsInsteadOfTurningBack()
        {
            Tick(5);int kills=run.Kills;
            // Just below the ship and still diving away from it: the ship is 180 degrees off its heading, so it has missed.
            PutDrone(run.Motor.Position+Vector3.down*.2f);run.Enemies[0].Phase=1;run.Enemies[0].Velocity=Vector3.down*1.2f;
            Tick(1);
            Assert.IsFalse(run.Enemies[0].Active,"A drone never turns back: it blows itself up at once.");
            Assert.AreEqual(kills,run.Kills,"Self-destruct is not a player kill.");Assert.AreEqual(RunState.Running,run.State);
        }
        [Test]public void DroneStillChasesWhileTheShipIsLessThan90DegreesOffItsHeading()
        {
            Tick(5);
            // Flying straight ahead with the ship 60 degrees off to the side: a turn under 90 degrees, so it keeps hunting.
            var heading=Vector3.forward;var p=run.Motor.Position-Quaternion.Euler(0,60,0)*heading*.5f;
            PutDrone(p);run.Enemies[0].Phase=1;run.Enemies[0].Velocity=heading*1f;
            Tick(1);Assert.IsTrue(run.Enemies[0].Active);
            Assert.Less(Vector3.Angle(run.Enemies[0].Velocity,run.Motor.Position-run.Enemies[0].Position),60,"It turns toward the ship.");
        }
        // 2026-12 playtest: "kamikaze planes explode before they even hit me". A drone coming at the ship from in front
        // of the face (closer than the play window's near plane) still reaches it.
        [Test]public void SuicideDroneReachesAShipCloseToTheFace()
        {
            Tick(5);settings.StartShields=1;run.Start(input);Tick(5);
            var p=run.Motor.Position+Vector3.forward*.5f;PutDrone(p);run.Enemies[0].Health=run.Enemies[0].MaxHealth=1000;run.Enemies[0].Phase=1;run.Enemies[0].Velocity=Vector3.back*1.3f;
            int fizzled=0;run.Feedback+=cue=>{if(cue.Kind==FleetCue.Fizzle)fizzled++;};
            for(int n=0;n<80&&run.Enemies[0].Active;n++)Tick(1);
            Assert.AreEqual(0,fizzled,"It does not blow up short of the ship.");Assert.AreEqual(1,run.Hits,"It hits.");
        }
        [Test]public void ChainedKillsBuildACombo()
        {
            for(int i=0;i<8;i++)PutSentry(i,run.Motor.Position+new Vector3(i*.2f-.7f,0,2));
            for(int i=0;i<8;i++){run.DamageEnemy(i,5000,false);Tick(10);}
            Assert.AreEqual(8,run.Combo);Assert.AreEqual(3,run.Multiplier,"x1 + one step every four kills.");
            // Three seconds with no kills (the guns' shots are removed so the waves cannot feed the combo).
            for(int n=0;n<300;n++){Tick(1);for(int i=0;i<run.Bullets.Length;i++)if(!run.Bullets[i].Hostile)run.Bullets[i].Active=false;}
            Assert.AreEqual(0,run.Combo,"The combo lapses after its window.");Assert.AreEqual(1,run.Multiplier);
        }
        [Test]public void NovaClearsHostileShotsAndCostsEnergy()
        {
            Tick(5);float energy=run.Energy;Assert.Less(energy,HandFleetRun.NovaCost);Assert.IsFalse(run.TryNova(),"Not enough energy at launch.");
            for(int i=0;i<6;i++)PutSentry(i,run.Motor.Position+new Vector3(i*.2f-.5f,0,2));
            for(int i=0;i<6;i++){run.Enemies[i].Health=run.Enemies[i].MaxHealth=1;run.DamageEnemy(i,5,false);}
            Assert.GreaterOrEqual(run.Energy,HandFleetRun.NovaCost);
            for(int k=0;k<5;k++)run.Emit(true,7,run.Motor.Position+new Vector3(k*.1f,.3f,1),Vector3.back,.01f,1);
            Assert.IsTrue(run.TryNova());
            foreach(var b in run.Bullets)Assert.IsFalse(b.Active&&b.Hostile,"Every hostile shot is gone.");
            Assert.Less(run.Energy,HandFleetRun.NovaCost);
        }
        [Test]public void QuickRollOfTheHandBarrelRolls()
        {
            Tick(5);int rolls=0;run.Feedback+=cue=>{if(cue.Kind==FleetCue.Roll)rolls++;};
            var r=input.Right.Palm.rotation;
            for(int n=1;n<=10;n++){input.Right.Palm.rotation=r*Quaternion.AngleAxis(n*10,Vector3.forward);input.Left.Palm.rotation=input.Right.Palm.rotation;Tick(1);}
            Assert.AreEqual(1,rolls);Assert.Greater(run.InvulnerableUntil,run.Clock);
        }
        [Test]public void DroneThatLeavesThePlayWindowSelfDestructs()
        {
            Tick(5);
            // The ship is flown out past the right edge of the window; a drone just inside that edge chases it straight out.
            for(int n=0;n<16;n++){input.Left.Palm.position+=Vector3.right*.1f;input.Right.Palm.position+=Vector3.right*.1f;Tick(1);}
            Assert.AreEqual(RunState.Running,run.State);Assert.IsFalse(run.InView(run.Motor.Position));
            float edge=Mathf.Tan(settings.ViewHorizontalFov*.5f*Mathf.Deg2Rad);float depth=run.Motor.Position.z-run.ViewEye.z;
            var p=run.ViewEye+new Vector3(edge*depth-.005f,run.Motor.Position.y-run.ViewEye.y,depth);
            PutDrone(p);run.Enemies[0].Phase=1;run.Enemies[0].Velocity=(run.Motor.Position-p).normalized*1.3f;
            Tick(1);Assert.IsTrue(run.Enemies[0].Active,"Still inside the window, heading straight at the ship.");
            // A small margin outside the window: a drone never fizzles just short of the ship (2026-12 playtest).
            for(int n=0;n<60&&run.Enemies[0].Active;n++)Tick(1);
            Assert.IsFalse(run.Enemies[0].Active,"Drones stay near the 70 x 66 degree window or fizzle out.");
        }
        [Test]public void EnemiesSpawnAndMoveOnlyInsideThe70By66DegreeWindow()
        {
            float h=settings.ViewHorizontalFov*.5f+.01f,v=settings.ViewVerticalFov*.5f+.01f;int seen=0;
            for(int n=0;n<6000&&run.State==RunState.Running;n++)
            {
                Tick(1);
                // Keep the ship alive: clear enemy fire and drones about to hit, so the run lasts long enough to see every type.
                for(int i=0;i<run.Bullets.Length;i++)if(run.Bullets[i].Hostile)run.Bullets[i].Active=false;
                for(int i=0;i<run.Enemies.Length;i++)if(run.Enemies[i].Active&&run.Enemies[i].Family==EnemyFamily.Follower&&Vector3.Distance(run.Enemies[i].Position,run.Motor.Position)<.3f)run.Enemies[i].Active=false;
                foreach(var e in run.Enemies)
                {
                    if(!e.Active)continue;seen++;var d=e.Position-run.ViewEye;
                    Assert.Greater(d.z,0,"In front of the player.");
                    Assert.LessOrEqual(Mathf.Atan2(Mathf.Abs(d.x),d.z)*Mathf.Rad2Deg,h,e.Family+" left the window horizontally.");
                    Assert.LessOrEqual(Mathf.Atan2(Mathf.Abs(d.y),d.z)*Mathf.Rad2Deg,v,e.Family+" left the window vertically.");
                }
                // Thin the field so later waves (and every enemy type) keep arriving.
                if(n%50==0)for(int i=0;i<run.Enemies.Length;i++)if(run.Enemies[i].Active&&run.Enemies[i].Family!=EnemyFamily.Follower)run.DamageEnemy(i,1000,false);
            }
            Assert.Greater(seen,1000);Assert.Greater(run.Wave,3);
        }
        [Test]public void ShipTakesOffFromThePalmAndHoversOverIt()
        {
            settings.GripPalmDepth=.055f;settings.LaunchRest=.022f;settings.GripForward=.02f;settings.LaunchSeconds=.8f;
            // Palm up, fingers forward.
            input.Right.Palm=new Pose(new Vector3(0,.2f,0),Quaternion.identity);input.Right.Forward=Vector3.forward;input.Right.Normal=Vector3.up;
            run.Start(input);
            var palm=input.Right.Palm.position;
            Assert.That(Vector3.Distance(run.Motor.Position,palm+new Vector3(0,.022f,.02f)),Is.LessThan(1e-4f),"Resting on the palm at launch.");
            Assert.That(Quaternion.Angle(run.Motor.Rotation,Quaternion.identity),Is.LessThan(.01f),"Nose along the fingers, top out of the palm.");
            Assert.IsTrue(run.Launching);
            // The take-off holds fire and cannot be hit, even with an enemy straight ahead.
            PutSentry(0,run.Motor.Position+Vector3.forward*2);
            Tick(40);Assert.AreEqual(0,PlayerBullets(),"No fire during the take-off.");
            run.Hit();Assert.AreEqual(RunState.Running,run.State,"Untouchable during the take-off.");
            Assert.Greater(run.Motor.Position.y-palm.y,.035f,"Rising off the palm.");
            Tick(50);Assert.IsFalse(run.Launching);
            Assert.That(Vector3.Distance(run.Motor.Position,palm+new Vector3(0,.055f,.02f)),Is.LessThan(1e-4f),"Settled at hover height.");
            Assert.Greater(PlayerBullets(),0,"Fires once airborne.");
            // Turning the hand turns the ship with it, whichever way it is held.
            var roll=Quaternion.Euler(0,0,170);
            input.Right.Palm=new Pose(new Vector3(.3f,.2f,0),roll);input.Right.Normal=roll*Vector3.up;Tick(1);
            Assert.That(Vector3.Distance(run.Motor.Position,input.Right.Palm.position+roll*new Vector3(0,.055f,.02f)),Is.LessThan(1e-4f));
            Assert.That(Quaternion.Angle(run.Motor.Rotation,roll),Is.LessThan(.01f));
        }
        [Test]public void CarriedShipFollowsTheClosedHandUntilLaunch()
        {
            run.Abort();Assert.AreEqual(RunState.Calibration,run.State);
            var roll=Quaternion.Euler(0,0,180);
            input.Right.Palm=new Pose(new Vector3(.1f,.3f,.2f),roll);input.Right.Forward=Vector3.forward;input.Right.Normal=Vector3.down;
            run.Carry(input,1);
            Assert.IsTrue(run.Carried);
            Assert.That(Vector3.Distance(run.Motor.Position,input.Right.Palm.position+Vector3.down*settings.CarryDepth+Vector3.forward*settings.CarryForward),Is.LessThan(1e-4f),"In the grip, on the palm side.");
            Assert.That(Vector3.Angle(run.Motor.Rotation*Vector3.up,Vector3.down),Is.LessThan(.01f),"Top out of the palm.");
            run.Start(input);Assert.IsFalse(run.Carried);
            run.Abort();run.Carry(input,1);run.ParkDrone();Assert.IsFalse(run.Carried);Assert.AreEqual(Vector3.zero,run.Motor.Position);
        }
        [Test]public void ShieldLayersTakeHitsAndTheCoreDiesToOne()
        {
            settings.StartShields=2;int breaks=0;run.Feedback+=cue=>{if(cue.Kind==FleetCue.ShieldBreak)breaks++;};
            run.Start(input);Assert.AreEqual(2,run.Shields);Assert.AreEqual(3,run.ShieldCap);
            for(int hit=1;hit<=2;hit++)
            {
                run.Hit();Assert.AreEqual(2-hit,run.Shields);Assert.AreEqual(RunState.Running,run.State);Assert.AreEqual(hit,breaks);
                run.Hit();Assert.AreEqual(2-hit,run.Shields,"Untouchable for a moment after a hit.");
                Tick(Mathf.CeilToInt(settings.Invulnerability/.01f)+2);
            }
            run.Hit();Assert.AreEqual(RunState.Results,run.State,"No shield left: the core is hit.");
        }
        [Test]public void ClearingAWaveAddsAShieldUpToTheCap()
        {
            settings.MaxShields=2;
            Assert.AreEqual(0,run.Shields,"Flights launch with no shield.");
            int lastWave=0,most=0;
            for(int n=0;n<60000&&run.Wave<5;n++)
            {
                Tick(1);Shelter();
                if(run.Wave!=lastWave)
                {
                    if(lastWave>0&&lastWave<=2){Assert.AreEqual(lastWave,run.Shields,"One layer per wave cleared.");Assert.AreEqual(run.Wave,run.ShieldWave,"Announced with the banner.");}
                    lastWave=run.Wave;
                }
                most=Mathf.Max(most,run.Shields);
                for(int i=0;i<run.Enemies.Length;i++)if(run.Enemies[i].Active)run.DamageEnemy(i,1000,false);
            }
            Assert.AreEqual(5,run.Wave);Assert.AreEqual(2,most,"Never above MaxShields.");
        }
        [Test]public void RepairCellsRestoreAShield()
        {
            int restored=0;run.Feedback+=cue=>{if(cue.Kind==FleetCue.Absorb)restored++;};
            run.Pickups[0]=new FleetPickup{Active=true,Repair=true,Position=run.Motor.Position,Life=8};Tick(1);
            Assert.AreEqual(1,run.Shields);Assert.AreEqual(1,restored);Assert.AreEqual(0,run.ShardsCollected,"Not a shard.");
            settings.MaxShields=1;int score=run.Score;
            run.Pickups[0]=new FleetPickup{Active=true,Repair=true,Position=run.Motor.Position,Life=8};Tick(1);
            Assert.AreEqual(1,run.Shields);Assert.AreEqual(score+250,run.Score,"Full shields: points instead.");
        }
        [Test]public void GunsFireStraightWithOnlyASmallAimAssist()
        {
            run.Motor.Rotation=Quaternion.identity;
            // An enemy 10 degrees off the nose: the guns fire, but straight ahead, not at it.
            PutSentry(0,run.Motor.Position+Quaternion.Euler(0,10,0)*Vector3.forward*2);Tick(1);
            Assert.Greater(PlayerBullets(),0);
            foreach(var b in run.Bullets)if(b.Active&&!b.Hostile)Assert.That(Vector3.Angle(b.Velocity,Vector3.forward),Is.LessThan(.01f));
            for(int i=0;i<run.Bullets.Length;i++)run.Bullets[i].Active=false;
            // Just off the nose: the assist bends the shot onto it.
            settings.AimConeAngle=1.5f;PutSentry(0,run.Motor.Position+Vector3.forward*HandFleetRun.GunMuzzle+Quaternion.Euler(0,2.5f,0)*Vector3.forward*2);Tick(11);
            foreach(var b in run.Bullets)if(b.Active&&!b.Hostile)Assert.That(Vector3.Angle(b.Velocity,Vector3.forward),Is.InRange(2f,3f));
        }
        [Test]public void FlightLaunchesWithTheHangarLoadout()
        {
            run.Loadout=new FleetLoadout{Vulcan=2};run.Start(input);
            Assert.AreEqual(2,run.WeaponLevel);Assert.AreEqual(FleetPrimary.Vulcan,run.Primary);
            PutSentry(0,run.Motor.Position+Vector3.forward*2);Tick(1);
            Assert.AreEqual(3,PlayerBullets(),"Three-way spread from the first shot.");
            run.Loadout=new FleetLoadout{Vulcan=3};run.Start(input);
            PutSentry(0,run.Motor.Position+Vector3.forward*2);
            int volleys=0;run.Feedback+=cue=>{if(cue.Kind==FleetCue.PlayerShot)volleys++;};
            Tick(100);
            Assert.That(volleys,Is.InRange(12,14),"Top Vulcan level: +30% rate, 13 volleys a second instead of 10.");
            // A laser primary that was never bought falls back to the Vulcan.
            run.Loadout=new FleetLoadout{Primary=FleetPrimary.Laser};run.Start(input);Assert.AreEqual(FleetPrimary.Vulcan,run.Primary);
        }
        [Test]public void LaserBurnsEverythingInAWideBeamAndPierces()
        {
            run.Loadout=new FleetLoadout{Primary=FleetPrimary.Laser,Laser=3};run.Start(input);run.Motor.Rotation=Quaternion.identity;
            var nose=run.Motor.Position;
            // Two enemies near the nose line (one behind the other, one 10 cm aside) and one well clear of it.
            PutSentry(0,nose+new Vector3(.1f,0,1.5f));PutSentry(1,nose+new Vector3(0,0,2.5f));PutSentry(2,nose+new Vector3(.4f,0,2f));
            int cues=0;run.Feedback+=cue=>{if(cue.Kind==FleetCue.Laser)cues++;};
            Tick(100);
            Assert.IsTrue(run.BeamOn);Assert.AreEqual(1,cues,"One sound as the beam opens.");Assert.AreEqual(0,PlayerBullets(),"The laser replaces the guns.");
            float burned=FleetHangar.BeamDps(3);
            Assert.That(run.Enemies[0].Health,Is.EqualTo(1000-burned).Within(1f),"A near miss still burns.");
            Assert.That(run.Enemies[1].Health,Is.EqualTo(1000-burned).Within(1f),"The beam pierces.");
            Assert.AreEqual(1000,run.Enemies[2].Health);
            for(int i=0;i<3;i++)run.Enemies[i].Active=false;Tick(1);Assert.IsFalse(run.BeamOn,"Off with nothing to burn.");
        }
        [Test]public void HomingMissilesTurnOntoEnemiesOffTheNose()
        {
            run.Loadout=new FleetLoadout{Homing=1};run.Start(input);run.Motor.Rotation=Quaternion.identity;
            // 40 degrees off the nose: the straight guns never reach it, the missiles do.
            PutSentry(0,run.Motor.Position+Quaternion.Euler(0,40,0)*Vector3.forward*1.5f);
            Tick(1);
            int missiles=0;foreach(var b in run.Bullets)if(b.Active&&b.Homing){missiles++;Assert.AreEqual(FleetShot.Dart,b.Style);Assert.AreEqual(run.Enemies[0].Id,b.Target);}
            Assert.AreEqual(1,missiles,"One missile per salvo at the first level.");
            Tick(100);
            Assert.LessOrEqual(run.Enemies[0].Health,1000-settings.MissileDamage);
        }
        [Test]public void WrecksDropShardsRepairCellsAndTheMagnetPullsShardsIn()
        {
            settings.ShardKills=2;settings.RepairKills=3;run.Start(input);
            pattern.KillPoints=10;
            void Kill(int i,EnemyFamily family){run.Enemies[i]=new FleetEnemy{Active=true,Id=i+1,Family=family,Position=Vector3.forward*2,Previous=Vector3.forward*2,Health=1,MaxHealth=1};run.DamageEnemy(i,10,false);}
            int Shards(){int n=0;foreach(var p in run.Pickups)if(p.Active&&!p.Repair)n+=p.Shards;return n;}
            int Repairs(){int n=0;foreach(var p in run.Pickups)if(p.Active&&p.Repair)n++;return n;}
            Kill(0,EnemyFamily.Sentry);Assert.AreEqual(0,Shards(),"Ordinary kills drop a shard every ShardKills.");
            Kill(0,EnemyFamily.Sentry);Assert.AreEqual(1,Shards());Assert.AreEqual(0,Repairs());
            Kill(0,EnemyFamily.Battleship);Assert.AreEqual(1+FleetHangar.HeavyShards,Shards(),"A heavy ship always drops a large shard.");
            Assert.AreEqual(1,Repairs(),"Every RepairKills-th kill drops a repair cell.");
            // Without the magnet a shard only drifts; with it, one inside the pull range flies to the ship.
            for(int i=0;i<run.Pickups.Length;i++)run.Pickups[i].Active=false;
            var away=run.Motor.Position+Vector3.forward*.5f;
            run.Pickups[0]=new FleetPickup{Active=true,Position=away,Life=10,Shards=1};Tick(20);
            Assert.That(Vector3.Distance(run.Pickups[0].Position,away),Is.EqualTo(.32f*.2f).Within(.005f));
            run.Loadout=new FleetLoadout{Magnet=2};run.Start(input);
            run.Pickups[0]=new FleetPickup{Active=true,Position=away,Life=10,Shards=1};Tick(30);
            Assert.IsFalse(run.Pickups[0].Active);Assert.AreEqual(1,run.ShardsCollected);
        }
        // ---- 2026-12 playtest pass 2: a boss in twelve parts, and the supply dock
        void ClearWave(){for(int i=0;i<run.Enemies.Length;i++)if(run.Enemies[i].Active&&run.Enemies[i].Family!=EnemyFamily.Gatekeeper&&!HandFleetRun.IsBossPart(run.Enemies[i].Family))run.DamageEnemy(i,1000,false);}
        void ReachBoss(){for(int n=0;n<120000&&FindBoss()<0;n++){Tick(1);ClearWave();}Assert.GreaterOrEqual(FindBoss(),0,"Reached the boss.");}
        void ReachDock(){settings.DockSeconds=15;for(int n=0;n<60000&&!run.DockOffered;n++){Tick(1);ClearWave();}Assert.IsTrue(run.DockOffered,"The pad comes up.");}
        int Live(EnemyFamily family){int n=0;foreach(var e in run.Enemies)if(e.Active&&e.Family==family)n++;return n;}
        void Destroy(EnemyFamily family){for(int i=0;i<run.Enemies.Length;i++)if(run.Enemies[i].Active&&run.Enemies[i].Family==family)run.DamageEnemy(i,1000,false);}
        [Test]public void TheBossIsTakenApartInFourStages()
        {
            var phases=new System.Collections.Generic.List<int>();run.Feedback+=cue=>{if(cue.Kind==FleetCue.BossPhase)phases.Add(Mathf.RoundToInt(cue.Intensity));};
            ReachBoss();
            Assert.AreEqual(0,run.BossStage);Assert.AreEqual(2,Live(EnemyFamily.BossPod));Assert.AreEqual(2,Live(EnemyFamily.BossTurret));
            Assert.AreEqual(4,run.BossPartsLeft);Assert.AreEqual(4,run.BossPartsTotal);
            Assert.AreEqual(0,Live(EnemyFamily.BossNode)+Live(EnemyFamily.BossPetal),"Later stages are not out yet.");
            Destroy(EnemyFamily.BossPod);Assert.AreEqual(0,run.BossStage,"The turrets still stand.");Assert.AreEqual(2,run.BossPartsLeft);
            Destroy(EnemyFamily.BossTurret);Assert.AreEqual(1,run.BossStage);Assert.AreEqual(3,Live(EnemyFamily.BossNode));Assert.IsTrue(run.BossShielded);
            Destroy(EnemyFamily.BossNode);Assert.AreEqual(2,run.BossStage);Assert.AreEqual(4,Live(EnemyFamily.BossPetal));Assert.IsTrue(run.BossShielded);
            Destroy(EnemyFamily.BossPetal);Assert.AreEqual(3,run.BossStage);Assert.IsFalse(run.BossShielded);Assert.AreEqual(0,run.BossPartsLeft);
            CollectionAssert.AreEqual(new[]{1,2,3},phases,"One stage cue each.");
            // Twelve targets and none of them a grind: no part above 60, and the core a third of the old 450.
            foreach(var family in new[]{EnemyFamily.BossPod,EnemyFamily.BossTurret,EnemyFamily.BossNode,EnemyFamily.BossPetal})Assert.LessOrEqual(HandFleetRun.PartHealth(family),60f);
            Assert.AreEqual(HandFleetRun.CoreHealth,run.Enemies[FindBoss()].MaxHealth);Assert.LessOrEqual(HandFleetRun.CoreHealth,150f);
        }
        [Test]public void BossPartsShowTwoDamageStagesBeforeTheyBreak()
        {
            ReachBoss();
            var stages=new System.Collections.Generic.List<int>();int broken=0;
            run.Feedback+=cue=>{if(cue.Kind==FleetCue.PartDamaged)stages.Add(Mathf.RoundToInt(cue.Intensity));if(cue.Kind==FleetCue.PartDown)broken++;};
            int pod=-1;for(int i=0;i<run.Enemies.Length;i++)if(run.Enemies[i].Active&&run.Enemies[i].Family==EnemyFamily.BossPod){pod=i;break;}
            float third=run.Enemies[pod].MaxHealth/3f;
            run.DamageEnemy(pod,third*.5f,false);Assert.AreEqual(0,stages.Count,"Still above two thirds.");
            run.DamageEnemy(pod,third*.6f,false);CollectionAssert.AreEqual(new[]{1},stages);Assert.AreEqual(1,run.Enemies[pod].Phase);
            run.DamageEnemy(pod,third,false);CollectionAssert.AreEqual(new[]{1,2},stages);Assert.AreEqual(2,run.Enemies[pod].Phase);
            run.DamageEnemy(pod,third,false);Assert.IsFalse(run.Enemies[pod].Active);Assert.AreEqual(2,stages.Count);Assert.AreEqual(1,broken,"Breaking is its own cue.");
        }
        [Test]public void ASupplyDockOpensAfterASectorWarpAndHoldsTheWave()
        {
            int opened=0;run.Feedback+=cue=>{if(cue.Kind==FleetCue.DockOpen)opened++;};
            input.Right.Palm.position=new Vector3(.3f,0,0);ReachDock();
            Assert.AreEqual(1,opened);Assert.AreNotEqual(run.SectorFor(run.Wave-1),run.SectorFor(run.Wave),"Offered where the sector changes.");
            Assert.IsTrue(run.DockPadUp);Assert.That(run.DockLeft,Is.EqualTo(15).Within(.05f));
            Assert.AreNotEqual(run.DockCards[0],run.DockCards[1]);Assert.AreNotEqual(run.DockCards[1],run.DockCards[2]);Assert.AreNotEqual(run.DockCards[0],run.DockCards[2]);
            Assert.LessOrEqual((int)run.DockCards[0],(int)FleetDockCard.Homing,"The first card is always a weapon.");
            Tick(1000);Assert.IsTrue(run.DockOffered);Assert.AreEqual(0,run.ActiveEnemies,"Nothing arrives while the pad is up.");Assert.IsFalse(run.WarpPending);
            // Left alone, the pad goes down again and the wave begins.
            Tick(600);Assert.IsFalse(run.DockActive);Assert.IsFalse(run.DockPadUp);Assert.AreEqual(0,run.DockCount);
            for(int n=0;n<2000&&run.ActiveEnemies==0;n++)Tick(1);
            Assert.Greater(run.ActiveEnemies,0,"The wave goes on without the upgrade.");
        }
        [Test]public void SettingDownOnThePadLocksTheShipAndATouchedCardUpgradesIt()
        {
            int locked=0,picked=0;run.Feedback+=cue=>{if(cue.Kind==FleetCue.DockLock)locked++;if(cue.Kind==FleetCue.DockPick)picked++;};
            input.Right.Palm.position=new Vector3(.3f,0,0);ReachDock();
            var hangar=run.Loadout;int weapons=run.FlightLoadout.Vulcan+run.FlightLoadout.Laser+run.FlightLoadout.Homing;
            input.Right.Palm.position=HandFleetRun.DockPoint;Tick(20);
            Assert.IsFalse(run.Docked,"It takes a moment to settle.");Assert.Greater(run.DockProgress,0f);
            Tick(30);Assert.IsTrue(run.Docked);Assert.AreEqual(1,locked);
            // Docked: the flying hand is free, nothing can hurt the ship, and the pad waits for the choice.
            input.Right.Palm.position=new Vector3(.4f,.1f,0);Tick(1700);
            Assert.IsTrue(run.Docked,"The window does not run out once docked.");Assert.That(Vector3.Distance(run.Motor.Position,HandFleetRun.DockPoint),Is.LessThan(1e-4f));
            Assert.Greater(run.InvulnerableUntil,run.Clock);Assert.AreEqual(0,run.ActiveEnemies);
            // The other hand touches the first card (a weapon) and holds.
            input.Left.Palm.position=HandFleetRun.CardPosition(0)-input.Left.Forward*.06f;Tick(20);
            Assert.AreEqual(0,run.DockHover);Assert.Greater(run.CardProgress,0f);Assert.AreEqual(0,run.DockCount);
            Tick(40);Assert.AreEqual(1,run.DockCount);Assert.AreEqual(1,picked);Assert.IsFalse(run.Docked);
            Assert.AreEqual(weapons+1,run.FlightLoadout.Vulcan+run.FlightLoadout.Laser+run.FlightLoadout.Homing,"One weapon track went up one level.");
            Assert.AreEqual(hangar,run.Loadout,"The hangar loadout itself is not changed.");
            Assert.IsFalse(run.ChooseDock(1),"One card per dock.");
            Tick(60);Assert.IsFalse(run.DockActive);
            Assert.That(Vector3.Distance(run.Motor.Position,input.Right.Palm.position),Is.LessThan(.01f),"The ship is back on the flying hand.");
            for(int n=0;n<2000&&run.ActiveEnemies==0;n++)Tick(1);
            Assert.Greater(run.ActiveEnemies,0,"Then the wave begins.");
            run.Start(input);Assert.AreEqual(weapons,run.FlightLoadout.Vulcan+run.FlightLoadout.Laser+run.FlightLoadout.Homing,"The upgrade ends with the flight.");
        }
        // 2026-12-07 playtest: cards are picked by a fingertip (not only the palm) and by the pinch pointer from afar.
        [Test]public void AFingertipOrAPointerPicksADockCard()
        {
            input.Right.Palm.position=new Vector3(.3f,0,0);ReachDock();
            input.Right.Palm.position=HandFleetRun.DockPoint;Tick(50);Assert.IsTrue(run.Docked);
            input.Right.Palm.position=new Vector3(.4f,.1f,0);
            // The palm is well away from every card; only the index fingertip reaches the right-hand card.
            input.Left.Palm.position=new Vector3(-.4f,-.2f,-.1f);input.Left.HasTip=true;input.Left.Tip=HandFleetRun.CardPosition(2)+new Vector3(.03f,.03f,0);Tick(5);
            Assert.AreEqual(2,run.DockHover,"A fingertip near the card's corner is on it.");
            input.Left.Tip=new Vector3(-.4f,-.1f,0);Tick(5);Assert.AreEqual(-1,run.DockHover);
            // The pointer (set by the integration layer) highlights a card; a pinch takes it.
            run.DockPointed=1;Assert.AreEqual(1,run.DockHover);
            Assert.IsTrue(run.ChooseDock(1));Assert.AreEqual(1,run.DockCount);Assert.AreEqual(-1,run.DockHover);
            run.Start(input);Assert.AreEqual(-1,run.DockPointed,"A new flight forgets the pointer.");
        }
        [Test]public void EveryDockCardChangesTheFlight()
        {
            input.Right.Palm.position=new Vector3(.3f,0,0);ReachDock();
            input.Right.Palm.position=HandFleetRun.DockPoint;Tick(60);Assert.IsTrue(run.Docked);
            var card=run.DockCards[2];var before=run.FlightLoadout;float damage=run.DamageScale;
            StringAssert.AreNotEqualIgnoringCase("",run.CardName(card));StringAssert.AreNotEqualIgnoringCase("",run.CardEffect(card));
            Assert.IsTrue(run.ChooseDock(2));
            switch(card)
            {
                case FleetDockCard.Vulcan:Assert.AreEqual(before.Vulcan+1,run.FlightLoadout.Vulcan);Assert.AreEqual(FleetPrimary.Vulcan,run.FlightLoadout.Primary);break;
                case FleetDockCard.Laser:Assert.AreEqual(before.Laser+1,run.FlightLoadout.Laser);Assert.AreEqual(FleetPrimary.Laser,run.FlightLoadout.Primary);break;
                case FleetDockCard.Homing:Assert.AreEqual(before.Homing+1,run.FlightLoadout.Homing);break;
                case FleetDockCard.Magnet:Assert.AreEqual(before.Magnet+1,run.FlightLoadout.Magnet);break;
                case FleetDockCard.Overcharge:Assert.Greater(run.DamageScale,damage);break;
                case FleetDockCard.ShieldCell:Assert.AreEqual(run.ShieldCap,run.Shields);break;
                default:Assert.AreEqual(100f,run.Energy);break;
            }
        }
        [Test]public void TheBossWaitsForTheLastSupplyDock()
        {
            settings.DockSeconds=15;input.Right.Palm.position=new Vector3(.3f,0,0);
            for(int n=0;n<120000&&!run.BossWave;n++){Tick(1);ClearWave();}
            Assert.IsTrue(run.BossWave);Assert.Less(FindBoss(),0,"Not before the pad has been offered.");
            for(int n=0;n<200&&!run.DockOffered;n++)Tick(1);
            Assert.IsTrue(run.DockOffered);Assert.Less(FindBoss(),0);
            Tick(1510);Assert.IsFalse(run.DockActive);Assert.GreaterOrEqual(FindBoss(),0,"The pad went down unused and the Warden came in.");
        }
        [Test]public void BeatingTheBossPaysAShardBonus()
        {
            run.Enemies[0]=new FleetEnemy{Active=true,Id=1,Family=EnemyFamily.Gatekeeper,Position=Vector3.forward*2,Previous=Vector3.forward*2,Health=1,MaxHealth=1};
            run.DamageEnemy(0,10,false);
            Assert.AreEqual(FleetHangar.BossShards,run.ShardsCollected);
        }
        [Test]public void ShortTrackingDropoutDoesNotFreezeTheFlight()
        {
            settings.TrackingGrace=.3f;run.Start(input);Tick(5);
            float clock=run.Clock;var held=run.Motor.Position;
            // A bullet that would hit the frozen ship during the dropout.
            run.Emit(true,7,held+Vector3.forward*.2f,Vector3.back*2,.01f,1);
            input.Right.Valid=false;Tick(20);
            Assert.AreEqual(RunState.Running,run.State,"0.2 s without the hand: the flight carries on.");
            Assert.That(run.Clock,Is.EqualTo(clock+.2f).Within(.001f),"The world keeps moving.");
            Assert.AreEqual(held,run.Motor.Position,"The ship holds its last pose.");
            Assert.AreEqual(0,run.Hits,"And cannot be hit while the hand is away.");
            input.Right.Valid=true;input.Right.Palm.position=new Vector3(.25f,0,.1f);Tick(1);
            Assert.AreEqual(RunState.Running,run.State);
            Assert.That(Vector3.Distance(run.Motor.Position,new Vector3(.25f,0,.1f)),Is.LessThan(1e-4f),"Back on the hand at once.");
            // A hand that stays away longer still freezes the flight.
            input.Right.Valid=false;Tick(40);
            Assert.AreEqual(RunState.TrackingHold,run.State);
            clock=run.Clock;Tick(50);Assert.AreEqual(clock,run.Clock);
        }
        [Test]public void HangarBuysWeaponsEquipsThemAndSurvivesStorage()
        {
            var hangar=FleetHangar.Parse("");
            Assert.AreEqual(FleetPrimary.Vulcan,hangar.Primary);Assert.IsFalse(hangar.Owned(FleetUpgrade.Laser));
            Assert.IsFalse(hangar.Press(FleetUpgrade.Vulcan),"Nothing to spend yet.");
            hangar.Add(FleetHangar.Cost(FleetUpgrade.Vulcan,0)+FleetHangar.Cost(FleetUpgrade.Laser,0)+1);
            Assert.IsTrue(hangar.Press(FleetUpgrade.Vulcan));Assert.AreEqual(1,hangar.Level(FleetUpgrade.Vulcan));
            // Unlocking the laser equips it; pressing the Vulcan then switches back instead of buying.
            Assert.IsTrue(hangar.Press(FleetUpgrade.Laser));Assert.AreEqual(FleetPrimary.Laser,hangar.Primary);Assert.AreEqual(1,hangar.Shards);
            Assert.IsTrue(hangar.PressEquips(FleetUpgrade.Vulcan));Assert.IsTrue(hangar.Press(FleetUpgrade.Vulcan));
            Assert.AreEqual(FleetPrimary.Vulcan,hangar.Primary);Assert.AreEqual(1,hangar.Level(FleetUpgrade.Vulcan),"Equipping is free.");Assert.AreEqual(1,hangar.Shards);
            var loadout=hangar.Loadout;Assert.AreEqual(1,loadout.Vulcan);Assert.AreEqual(1,loadout.Laser);Assert.AreEqual(FleetPrimary.Vulcan,loadout.Primary);
            // The key text says what the ship has now and what the next level gives.
            StringAssert.Contains("TWIN GUNS",hangar.Describe(FleetUpgrade.Vulcan));StringAssert.Contains("3-WAY SPREAD",hangar.Describe(FleetUpgrade.Vulcan));
            StringAssert.Contains("10 CM WIDE",hangar.Describe(FleetUpgrade.Laser));StringAssert.Contains("16 CM WIDE",hangar.Describe(FleetUpgrade.Laser));
            StringAssert.Contains("1 MISSILE",hangar.Describe(FleetUpgrade.Homing));
            var copy=FleetHangar.Parse(hangar.Serialize());
            Assert.AreEqual(1,copy.Shards);Assert.AreEqual(1,copy.Level(FleetUpgrade.Vulcan));Assert.AreEqual(1,copy.Level(FleetUpgrade.Laser));Assert.AreEqual(FleetPrimary.Vulcan,copy.Primary);
            // A finished track cannot be bought again.
            copy.Add(1000);while(copy.Buy(FleetUpgrade.Magnet)){}
            Assert.AreEqual(FleetHangar.MaxLevel,copy.Level(FleetUpgrade.Magnet));StringAssert.DoesNotContain(">",copy.Describe(FleetUpgrade.Magnet));
            // The first save format (shards|guns|hull|rate|magnet) keeps guns and magnet and refunds hull and fire rate.
            var old=FleetHangar.Parse("7|2|1|2|1");
            Assert.AreEqual(7+3+(3+8),old.Shards);Assert.AreEqual(2,old.Level(FleetUpgrade.Vulcan));Assert.AreEqual(1,old.Level(FleetUpgrade.Magnet));Assert.AreEqual(0,old.Level(FleetUpgrade.Laser));
            // Damaged storage never produces an impossible level or a locked weapon in use.
            var broken=FleetHangar.Parse("v2|-5|99|0|x|2|1");
            Assert.AreEqual(0,broken.Shards);Assert.AreEqual(FleetHangar.MaxLevel,broken.Level(FleetUpgrade.Vulcan));Assert.AreEqual(0,broken.Level(FleetUpgrade.Homing));Assert.AreEqual(FleetPrimary.Vulcan,broken.Primary);
        }
        // One Sentry shot of the given variant from 1.5 m ahead, fired on the first tick; returns the shot.
        FleetBullet FireVariant(EnemyVariant variant)
        {
            run.Start(input);
            var p=run.Motor.Position+Vector3.forward*1.5f;
            run.Enemies[0]=new FleetEnemy{Active=true,Id=1,Family=EnemyFamily.Sentry,Variant=variant,State=EnemyState.Telegraph,Timer=0,Position=p,Previous=p,Home=p,Health=1000,MaxHealth=1000};
            Tick(1);
            foreach(var b in run.Bullets)if(b.Active&&b.Hostile)return b;
            Assert.Fail("No shot fired");return default;
        }
        [Test]public void ShotVariantsChangeSpeedSizeAndShape()
        {
            var standard=FireVariant(EnemyVariant.Standard);var fast=FireVariant(EnemyVariant.Fast);var slow=FireVariant(EnemyVariant.Slow);
            Assert.That(fast.Velocity.magnitude/standard.Velocity.magnitude,Is.EqualTo(settings.FastShotSpeed).Within(.01f));
            Assert.That(slow.Velocity.magnitude/standard.Velocity.magnitude,Is.EqualTo(settings.SlowShotSpeed).Within(.01f));
            Assert.Less(fast.Radius,standard.Radius);Assert.Greater(slow.Radius,standard.Radius);
            Assert.AreEqual(FleetShot.Sliver,fast.Style);Assert.AreEqual(FleetShot.Bead,slow.Style);Assert.AreNotEqual(FleetShot.Sliver,standard.Style);
            Assert.IsFalse(standard.Homing||fast.Homing||slow.Homing);
        }
        [Test]public void HomingShotsBendTowardTheShipForAWhileOnly()
        {
            var shot=FireVariant(EnemyVariant.Homing);Assert.IsTrue(shot.Homing);Assert.AreEqual(FleetShot.Dart,shot.Style);
            int index=-1;for(int i=0;i<run.Bullets.Length;i++)if(run.Bullets[i].Active&&run.Bullets[i].Hostile)index=i;
            // The ship slides 15 cm right: the shot turns after it, slowly.
            for(int n=0;n<15;n++){input.Right.Palm.position+=Vector3.right*.01f;Tick(1);}
            Tick(15);
            var bent=run.Bullets[index];Assert.IsTrue(bent.Active);
            Assert.Greater(bent.Velocity.x,0,"Turned toward the ship.");
            Assert.Less(Vector3.Angle(bent.Velocity,shot.Velocity),70*.3f+1,"No faster than the homing turn rate.");
            // After HomingShotSeconds it flies straight.
            var standard=FireVariant(EnemyVariant.Standard);
            for(int n=0;n<15;n++){input.Right.Palm.position+=Vector3.right*.01f;Tick(1);}
            foreach(var b in run.Bullets)if(b.Active&&b.Hostile)Assert.That(Vector3.Angle(b.Velocity,standard.Velocity),Is.LessThan(.01f),"Standard shots never turn.");
        }
        [Test]public void LeadShotsAimWhereTheShipIsGoing()
        {
            float Offset(EnemyVariant variant)
            {
                run.Start(input);
                // Fly right at 0.5 m/s long enough for the motion estimate to settle.
                for(int n=0;n<30;n++){input.Right.Palm.position+=Vector3.right*.005f;Tick(1);}
                var p=run.Motor.Position+Vector3.forward*1.5f;
                run.Enemies[0]=new FleetEnemy{Active=true,Id=1,Family=EnemyFamily.Sentry,Variant=variant,State=EnemyState.Telegraph,Timer=0,Position=p,Previous=p,Home=p,Health=1000,MaxHealth=1000};
                input.Right.Palm.position+=Vector3.right*.005f;Tick(1);
                // Positive when the shot points to the right of the ship, the way it is flying.
                foreach(var b in run.Bullets)if(b.Active&&b.Hostile)return Vector3.SignedAngle(b.Velocity,run.Motor.Position-p,Vector3.up);
                Assert.Fail("No shot fired");return 0;
            }
            Assert.That(Mathf.Abs(Offset(EnemyVariant.Standard)),Is.LessThan(.5f),"Standard shots aim at the ship.");
            float lead=Offset(EnemyVariant.Lead);
            Assert.Greater(lead,5,"Lead shots aim ahead, toward where the ship is heading.");
            Assert.Less(lead,Mathf.Atan2(settings.LeadDistance,1.5f)*Mathf.Rad2Deg+1,"Never more than LeadDistance ahead.");
            for(int i=0;i<run.Pickups.Length;i++)run.Pickups[i].Active=false;
        }
        [Test]public void PowerUpsStackDamageAndFireRateForTheFlight()
        {
            settings.BoostKills=2;settings.MaxBoosts=1;run.Start(input);
            void Kill(EnemyFamily family){run.Enemies[1]=new FleetEnemy{Active=true,Id=50+run.Kills,Family=family,Position=Vector3.forward*2,Previous=Vector3.forward*2,Health=1,MaxHealth=1};run.DamageEnemy(1,10,false);}
            FleetBoost Dropped(){foreach(var p in run.Pickups)if(p.Active&&p.Boost!=FleetBoost.None)return p.Boost;return FleetBoost.None;}
            void Clear(){for(int i=0;i<run.Pickups.Length;i++)run.Pickups[i].Active=false;}
            int gained=0;run.Feedback+=cue=>{if(cue.Kind==FleetCue.LaserReady)gained++;};
            Kill(EnemyFamily.Sentry);Assert.AreEqual(FleetBoost.None,Dropped());
            Kill(EnemyFamily.Sentry);Assert.AreEqual(FleetBoost.Damage,Dropped(),"Every BoostKills-th kill drops a power-up.");
            Clear();run.Pickups[0]=new FleetPickup{Active=true,Boost=FleetBoost.Damage,Position=run.Motor.Position,Life=8};Tick(1);
            Assert.AreEqual(1,run.DamageBoosts);Assert.AreEqual(1,gained);
            Kill(EnemyFamily.Battleship);Assert.AreEqual(FleetBoost.Rate,Dropped(),"Heavy ships always drop one; the lower stack comes first.");
            Clear();run.Pickups[0]=new FleetPickup{Active=true,Boost=FleetBoost.Rate,Position=run.Motor.Position,Life=8};Tick(1);
            Assert.AreEqual(1,run.RateBoosts);
            // Full stacks: points instead, and no more power-up drops.
            int score=run.Score;run.Pickups[0]=new FleetPickup{Active=true,Boost=FleetBoost.Damage,Position=run.Motor.Position,Life=8};Tick(1);
            Assert.AreEqual(1,run.DamageBoosts);Assert.AreEqual(score+250,run.Score);
            Clear();Kill(EnemyFamily.Battleship);Assert.AreEqual(FleetBoost.None,Dropped());
            // Bolts hit harder and come faster.
            for(int i=0;i<run.Bullets.Length;i++)run.Bullets[i].Active=false;
            PutSentry(0,run.Motor.Position+Vector3.forward*2);
            int volleys=0;run.Feedback+=cue=>{if(cue.Kind==FleetCue.PlayerShot)volleys++;};
            Tick(1);foreach(var b in run.Bullets)if(b.Active&&!b.Hostile)Assert.That(b.Damage,Is.EqualTo(settings.BoltDamage*(1+settings.DamageBoost)).Within(1e-4f));
            Tick(99);Assert.That(volleys,Is.InRange(11,13),"+20% fire rate: 12 volleys a second instead of 10.");
            run.Start(input);Assert.AreEqual(0,run.DamageBoosts+run.RateBoosts,"Power-ups last one flight.");
        }
        [Test]public void LeaderboardKeepsTopTenInOrder()
        {
            var board=ArcadeLeaderboard.Parse("500|a;garbage;1500|b");
            Assert.AreEqual(1500,board.Best);
            Assert.AreEqual(2,board.Insert(900,"c"));
            for(int i=0;i<12;i++)board.Insert(100+i,"d");
            Assert.AreEqual(ArcadeLeaderboard.Size,board.Entries.Count);Assert.AreEqual(0,board.Insert(1,"e"));
            var copy=ArcadeLeaderboard.Parse(board.Serialize());
            Assert.AreEqual(board.Entries.Count,copy.Entries.Count);Assert.AreEqual(900,copy.Entries[1].Score);
            StringAssert.Contains("> ",board.Display(2));
        }
    }
}
