using UnityEngine;
namespace HandFleet
{
    // All effect ages use the simulation clock. Pools are allocated only during setup.
    public sealed class FleetEffects : MonoBehaviour
    {
        struct Particle { public Transform View;public Renderer Renderer;public Vector3 Position,Velocity;public float Age,Life,Size; }
        Particle[] particles=new Particle[72];AudioSource[] voices=new AudioSource[16];int[] priorities=new int[16];
        AudioSource ambience;FleetArtAssets art;Material cyan,amber,lime,ivory;float volume=.35f,lastClock,lastNear=-10;bool paused,reduced;
        AudioSource jetEngine, followerEngine, heavyEngine, finalHullImpact, beamLoop, ui;
        // Recorded cue sounds: when each cue last played and which of its clips is next.
        readonly float[] cueAt=new float[System.Enum.GetValues(typeof(FleetCue)).Length]; readonly int[] cueNext=new int[System.Enum.GetValues(typeof(FleetCue)).Length];
        // Run clock at which the sector warp in progress ends and its arrival sound plays; 0 = none waiting.
        float warpArriveAt;
        // Other sounds drop to this share of their volume while a radio voice line plays.
        public float Duck=1;
        // The player's volume setting, before ducking.
        public float Gain { get; private set; }=.35f;
        float nozzleEffort, engineLoad;
        LineRenderer laser,shield;LineRenderer[] beams;KestrelExhaust exhaust;FleetMotor motor;int cursor;
        public void Build(HandFleetRun run,FleetArtAssets library,Material player,Material threat,Material pickup,Material armor)
        {
            art=library;cyan=player;amber=threat;lime=pickup;ivory=armor;
            for(int i=0;i<particles.Length;i++){var t=FleetGeometry.Shape(transform,"Effect pool "+i,PrimitiveType.Cube,Vector3.zero,Vector3.one*.01f,cyan);particles[i]=new Particle{View=t,Renderer=t.GetComponent<Renderer>()};t.gameObject.SetActive(false);}
            for(int i=0;i<voices.Length;i++) voices[i]=SpatialVoice("Spatial voice "+i);
            if (art && art.JetEngineLoop) jetEngine = EngineVoice("Kestrel engine", art.JetEngineLoop);
            if (art && art.FollowerEngineLoop) followerEngine = EngineVoice("Nearest Follower engine", art.FollowerEngineLoop);
            if (art && art.HeavyEngineLoop) heavyEngine = EngineVoice("Heavy ship engine", art.HeavyEngineLoop);
            if (art && art.BeamLoop) beamLoop = EngineVoice("Beam laser", art.BeamLoop);
            ui=gameObject.AddComponent<AudioSource>();ui.playOnAwake=false;ui.spatialBlend=0;
            for(int i=0;i<cueAt.Length;i++)cueAt[i]=-10;
            ambience=gameObject.AddComponent<AudioSource>();ambience.playOnAwake=false;ambience.loop=true;ambience.spatialBlend=0;if(art&&art.Ambience){ambience.clip=art.Ambience;ambience.Play();}
            laser=FleetGeometry.Line(transform,"Charged laser",cyan,.04f,2);laser.gameObject.SetActive(false);
            shield=FleetGeometry.Line(transform,"Shield protection",cyan,.003f,36,true);FleetGeometry.Ring(shield,.055f);shield.gameObject.SetActive(false);
            beams=new LineRenderer[run.Enemies.Length];for(int i=0;i<beams.Length;i++){beams[i]=FleetGeometry.Line(transform,"Enemy beam and aim warning",amber,.003f,2);beams[i].gameObject.SetActive(false);}
            motor=run.Motor;
            exhaust=new KestrelExhaust(transform,cyan);
            motor.NozzleCommand+=ApplyNozzles;

        }
        AudioSource SpatialVoice(string label)
        {
            var source = FleetGeometry.Root(transform,label).gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1;
            source.minDistance = .8f;
            source.maxDistance = 9;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.dopplerLevel = 0;
            return source;
        }
        AudioSource EngineVoice(string label, AudioClip clip)
        {
            var source = SpatialVoice(label);
            source.clip = clip;
            source.loop = true;
            source.priority = 150;
            return source;
        }
        void ApplyNozzles(Vector3 offset, Vector3 turn)
        {
            exhaust.Apply(offset,turn);
            nozzleEffort = Mathf.Clamp01(Mathf.Max(offset.magnitude / .055f, turn.magnitude / 30f));
        }
        void PresentEngines(HandFleetRun run, float dt, float gain)
        {
            if (run.State != RunState.Running)
            {
                if (jetEngine && jetEngine.isPlaying) jetEngine.Stop();
                if (followerEngine && followerEngine.isPlaying) followerEngine.Stop();
                if (heavyEngine && heavyEngine.isPlaying) heavyEngine.Stop();
                engineLoad = nozzleEffort = 0;
                return;
            }
            if (jetEngine)
            {
                var effort = Mathf.Max(nozzleEffort, Mathf.Clamp01(run.Motor.Velocity.magnitude));
                engineLoad = Mathf.MoveTowards(engineLoad, effort, dt * 6f);
                jetEngine.transform.localPosition = run.Motor.Position;
                jetEngine.volume = gain * Mathf.Lerp(.12f, .48f, engineLoad);
                jetEngine.pitch = Mathf.Lerp(.88f, 1.38f, engineLoad);
                if (!jetEngine.isPlaying) jetEngine.Play();
            }
            if (!followerEngine && !heavyEngine) return;
            int follower = -1, heavy = -1;
            float followerDistance = float.PositiveInfinity, heavyDistance = float.PositiveInfinity;
            for (int i = 0; i < run.Enemies.Length; i++)
            {
                var enemy = run.Enemies[i];
                if (!enemy.Active) continue;
                float distance = (enemy.Position - run.Motor.Position).sqrMagnitude;
                if (enemy.Family == EnemyFamily.Follower && enemy.State != EnemyState.Arriving && distance < followerDistance)
                {
                    follower = i;
                    followerDistance = distance;
                }
                else if (enemy.Family is EnemyFamily.Frigate or EnemyFamily.Battleship or EnemyFamily.Carrier or EnemyFamily.Gatekeeper)
                {
                    if (distance >= heavyDistance) continue;
                    heavy = i;
                    heavyDistance = distance;
                }
            }
            float proximity = 1f - Mathf.Clamp01(Mathf.Sqrt(followerDistance) / 1.5f);
            PlayEnemyEngine(followerEngine, run, follower, gain * Mathf.Lerp(.18f, .6f, proximity), Mathf.Lerp(1.25f, 1.8f, proximity));
            PlayEnemyEngine(heavyEngine, run, heavy, gain * .25f, 1f);
        }
        static void PlayEnemyEngine(AudioSource voice, HandFleetRun run, int index, float gain, float pitch)
        {
            if (!voice) return;
            if (index < 0)
            {
                if (voice.isPlaying) voice.Stop();
                return;
            }
            voice.transform.localPosition = run.Enemies[index].Position;
            voice.volume = gain;
            voice.pitch = pitch;
            if (!voice.isPlaying) voice.Play();
        }
        public void Cue(FleetCombatEvent cue,HandFleetRun run)
        {
            if (cue.Kind == FleetCue.Start && finalHullImpact)
            {
                finalHullImpact.Stop();
                finalHullImpact = null;
            }
            if(cue.Kind==FleetCue.NearMiss){if(run.Clock-lastNear<.3f)return;lastNear=run.Clock;}
            // A new flight restarts the clock; without this the take-off burst would be cleared as a rewind.
            if(cue.Kind==FleetCue.Start){lastClock=0;warpArriveAt=0;}
            if(cue.Kind==FleetCue.SectorWarp&&art&&art.WarpArrive)warpArriveAt=run.Clock+HandFleetRun.SectorWarpSeconds-.15f;
            int priority = cue.Kind switch
            {
                FleetCue.PlayerShot => 0,
                FleetCue.EnemyShot or FleetCue.EnemyHit or FleetCue.WarpArrival or FleetCue.CarrierLaunch => 1,
                _ => 3
            };
            float pitch = 1f, level = -1;
            AudioClip clip = null;
            if (art && art.CueSoundFor(cue.Kind, out var recorded))
            {
                int k = (int)cue.Kind;
                // A new flight restarts the clock; a gap is measured within one flight.
                if (run.Clock < cueAt[k]) cueAt[k] = -10;
                if (run.Clock - cueAt[k] >= recorded.MinGap)
                {
                    cueAt[k] = run.Clock;
                    clip = recorded.Heavy && cue.Intensity >= 1 ? recorded.Heavy : recorded.Clips[cueNext[k]++ % recorded.Clips.Length];
                    pitch = (recorded.Pitch > 0 ? recorded.Pitch : 1f) * (1 + Random.Range(-recorded.PitchJitter, recorded.PitchJitter));
                    level = Mathf.Max(0, recorded.Volume) * (1 + Random.Range(-recorded.VolumeJitter, recorded.VolumeJitter));
                    // A faster gun fires more than it sounds (MinGap), so each report sits a little lower.
                    if (cue.Kind == FleetCue.PlayerShot && run.ArcadeRules) level *= Mathf.Lerp(1f, .78f, Mathf.InverseLerp(1f, 1.8f, run.RateScale));
                }
            }
            else if (art) clip = art.SoundFor(cue, out pitch);
            // The beam has its own loop while it fires.
            if (beamLoop && cue.Kind == FleetCue.Laser && run.ArcadeRules) clip = null;
            if(clip)
            {
                int slot=-1;for(int i=0;i<voices.Length;i++)if(!voices[i].isPlaying){slot=i;break;}
                if(slot<0)for(int i=0;i<voices.Length;i++)if(priorities[i]<priority){slot=i;break;}
                if(slot>=0)
                {
                    var voice = voices[slot];
                    var position = cue.Position;
                    if (run.ArcadeRules && cue.Kind == FleetCue.PlayerShot)
                    {
                        position += cue.Direction * HandFleetRun.GunMuzzle;
                        pitch *= 1f - .06f * run.WeaponLevel;
                    }
                    voice.Stop();
                    voice.transform.localPosition = position;
                    voice.clip = clip;
                    voice.pitch = pitch;
                    voice.volume = volume * (level >= 0 ? level : priority == 0 ? .3f : priority == 1 ? .4f : cue.Kind is FleetCue.Nova or FleetCue.SquadDown or FleetCue.PartDown ? 1f : .8f);
                    voice.priority = priority == 3 ? 32 : priority == 1 ? 100 : 180;
                    priorities[slot] = priority;
                    if (cue.Kind == FleetCue.Hit && run.Shields == 0) finalHullImpact = voice;
                    else if (voice == finalHullImpact) finalHullImpact = null;
                    voice.Play();
                }
            }
            // Start: the take-off burst off the palm (arcade launches from the hand).
            int count=cue.Kind==FleetCue.Start&&run.ArcadeRules?14:cue.Kind==FleetCue.Kill?5:cue.Kind==FleetCue.Hit||cue.Kind==FleetCue.ShieldBreak?8:cue.Kind==FleetCue.Fusion?12:cue.Kind==FleetCue.EnemyHit?3:cue.Kind==FleetCue.Absorb?3:cue.Kind==FleetCue.Pickup?8:cue.Kind==FleetCue.PlayerShot?1:cue.Kind==FleetCue.BossPhase?20:cue.Kind==FleetCue.Nova?28:cue.Kind==FleetCue.SquadDown?18:cue.Kind==FleetCue.PartDown?22:cue.Kind==FleetCue.Fizzle?4:cue.Kind==FleetCue.Roll?10:cue.Kind==FleetCue.Deflect?2:cue.Kind==FleetCue.PartDamaged?12:cue.Kind==FleetCue.DockPick?18:cue.Kind==FleetCue.DockLock?8:0;
            // Arcade shield breaks and the lethal hit have their own droplets and wreck (KestrelVfx).
            if(run.ArcadeRules&&KestrelVfx.FilmShields&&(cue.Kind==FleetCue.ShieldBreak||cue.Kind==FleetCue.Hit))count=0;
            // ...and the muzzle glint, friendly-hit stars and kill bubbles replace the shot, hit and kill cubes (WeaponVfx, KillVfx).
            if(run.ArcadeRules&&WeaponVfx.GlassShots&&(cue.Kind==FleetCue.PlayerShot||cue.Kind==FleetCue.EnemyHit||cue.Kind==FleetCue.Kill))count=0;
            if(reduced)count=(count+2)/3;
            var material=cue.Kind==FleetCue.Pickup||cue.Kind==FleetCue.SquadDown||cue.Kind==FleetCue.DockPick?lime:cue.Kind==FleetCue.EnemyHit||cue.Kind==FleetCue.PartDown||cue.Kind==FleetCue.Deflect||cue.Kind==FleetCue.PartDamaged?amber:cue.Kind==FleetCue.Kill||cue.Kind==FleetCue.Fizzle?ivory:cyan;
            for(int i=0;i<count;i++)
            {
                int slot=cursor++%particles.Length;var p=particles[slot];float a=(i*2.39996f+slot)*1.1f;
                p.Position=cue.Position+(cue.Kind==FleetCue.PlayerShot?cue.Direction*.15f:Vector3.zero);p.Age=0;p.Life=cue.Kind==FleetCue.PlayerShot?.06f:.35f;
                p.Velocity=cue.Kind==FleetCue.PlayerShot?cue.Direction*.5f:new Vector3(Mathf.Cos(a),Mathf.Sin(a),Mathf.Sin(a*1.7f))*(cue.Kind==FleetCue.Nova?1.6f:cue.Kind==FleetCue.PartDown||cue.Kind==FleetCue.SquadDown?.9f:cue.Kind==FleetCue.Fizzle?.12f:.45f);
                p.Size=cue.Kind==FleetCue.PlayerShot?.012f:cue.Kind==FleetCue.Nova?.03f:cue.Kind==FleetCue.PartDown?.03f:cue.Kind==FleetCue.SquadDown?.02f:cue.Kind==FleetCue.Fizzle?.008f:.012f*Mathf.Max(.3f,cue.Intensity);p.Renderer.sharedMaterial=material;p.View.gameObject.SetActive(true);particles[slot]=p;
            }
        }
        public void Present(HandFleetRun run,bool reduce,float gain)
        {
            Gain=gain;gain*=Mathf.Clamp01(Duck);
            if(warpArriveAt>0&&run.Clock>=warpArriveAt){warpArriveAt=0;if(run.State==RunState.Running)PlayUi(art.WarpArrive,.7f*Mathf.Clamp01(Duck));}
            reduced=reduce;volume=gain;float dt=Mathf.Max(0,run.Clock-lastClock);
            bool results = run.State == RunState.Results;
            if(run.Clock<lastClock || results || run.State==RunState.Calibration)
            {
                lastNear=-10;cursor=0;
                for(int i=0;i<particles.Length;i++){particles[i].Life=0;particles[i].View.gameObject.SetActive(false);}
                foreach(var voice in voices)
                    if (!results || voice != finalHullImpact) voice.Stop();
            }
            lastClock=run.Clock;
            bool hold=run.State!=RunState.Running;
            if(hold!=paused)
            {
                foreach(var voice in voices)
                {
                    if (hold && !(results && voice == finalHullImpact)) voice.Pause();
                    else if (!hold) voice.UnPause();
                }
                if(hold)ambience.Pause();else ambience.UnPause();
                paused=hold;
            }
            ambience.volume=gain*.3f;
            PresentEngines(run,dt,gain);
            if(beamLoop)
            {
                bool firing=run.ArcadeRules&&run.State==RunState.Running&&run.BeamOn;
                if(firing){beamLoop.transform.localPosition=run.Motor.Position;beamLoop.volume=gain*.45f;beamLoop.pitch=1+.05f*run.LaserLevel;if(!beamLoop.isPlaying)beamLoop.Play();}
                else if(beamLoop.isPlaying)beamLoop.Stop();
            }
            for(int i=0;i<particles.Length;i++)
            {
                var p=particles[i];if(p.Life<=0)continue;p.Age+=dt;if(p.Age>=p.Life){p.Life=0;p.View.gameObject.SetActive(false);}else{p.Position+=p.Velocity*dt;p.View.localPosition=p.Position;p.View.localScale=Vector3.one*p.Size*(1-p.Age/p.Life);p.View.localRotation*=Quaternion.Euler(dt*120,dt*80,dt*60);}particles[i]=p;
            }
            laser.gameObject.SetActive(run.LaserRemaining>0);laser.startWidth=laser.endWidth=run.Settings.LaserRadius*2;laser.SetPosition(0,run.Motor.Position);laser.SetPosition(1,run.Motor.Position+run.Motor.Rotation*Vector3.forward*run.Settings.LaserRange);
            // Arcade protection is drawn by the flash veil when the soap-film effects are running.
            shield.gameObject.SetActive(run.ShieldActive||(run.Clock<run.InvulnerableUntil&&run.State!=RunState.Results&&!(run.ArcadeRules&&KestrelVfx.FilmShields)));shield.transform.localScale=Vector3.one*(run.ShieldActive? .12f/.055f:1);shield.transform.localPosition=run.Motor.Position;shield.transform.localRotation=run.Motor.Rotation;
            for(int i=0;i<beams.Length;i++)
            {
                var e=run.Enemies[i];var b=beams[i];bool sight=e.Family==EnemyFamily.Sniper&&e.State==EnemyState.Telegraph&&e.Timer<=.12f;bool visible=e.Active&&(sight||(e.Family==EnemyFamily.Lancer||e.Family==EnemyFamily.BossPod&&e.Group==0)&&(e.State==EnemyState.Telegraph||e.Beam));b.gameObject.SetActive(visible);
                if(!visible)continue;b.startWidth=b.endWidth=e.Beam?(e.Family==EnemyFamily.BossPod?.018f:run.Settings.EnemyBeamRadius*2):(e.Family==EnemyFamily.BossPod?.004f*(1+Mathf.Sin(Time.unscaledTime*30)):.002f);
                // The boss sweep ends a little past the ship: drawn to the arena edge it filled the view as it passed the eye.
                if(e.Family==EnemyFamily.BossPod)b.endWidth=b.startWidth*.4f;
                float reach=e.Family==EnemyFamily.BossPod?Vector3.Distance(e.Position,e.Aim)+.5f:run.Settings.ArenaRadius*2;
                b.SetPosition(0,e.Position);b.SetPosition(1,sight?run.Motor.Position:e.Position+(e.Aim-e.Position).normalized*reach);
            }
            exhaust.Reduced=reduce;
            if(hold) exhaust.Apply(Vector3.zero,Vector3.zero);
        }
        // Settings preview: its own voice, because flight voices are stopped every frame while the ship is parked.
        AudioSource preview;
        public void PreviewVolume(float gain)
        {
            if(!art||art.Sounds==null||(int)FleetCue.Pickup>=art.Sounds.Length||!art.Sounds[(int)FleetCue.Pickup])return;
            if(!preview){preview=gameObject.AddComponent<AudioSource>();preview.playOnAwake=false;preview.spatialBlend=0;}
            preview.Stop();preview.clip=art.Sounds[(int)FleetCue.Pickup];preview.volume=gain*.75f;preview.Play();
        }
        // Interface sounds that are not part of the fight (radio beeps, a card lighting up): 2D, never ducked.
        public void PlayUi(AudioClip clip,float level=1,float pitch=1)
        {
            if(!clip||!ui)return;
            ui.pitch=pitch;ui.PlayOneShot(clip,Mathf.Clamp01(Gain*level));
        }
        void OnDestroy()
        {
            if(motor!=null) motor.NozzleCommand-=ApplyNozzles;
        }
    }
}
