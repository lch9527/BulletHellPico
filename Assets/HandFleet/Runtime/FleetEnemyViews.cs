using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HandFleet
{
    // A hull keeps its imported materials and only breaks into the same armor pieces seen in flight. Damage shows on the
    // hull instead of a health bar: below 60% it trails smoke (thicker as it weakens), below 33% it also burns, throws
    // sparks and shudders, and it bursts into fire when destroyed. A shot variant wears a badge around the hull: a white
    // triangle (fast shots), a lime hexagon (slow), an amber diamond (homing) or a pink star (lead-aimed).
    // With KillVfx (arcade, soap-bubble effects) kills come in three weights (album K1/K2): a light kill flings its plates
    // and pops a small film bubble into droplets (0.45 s); a heavy ship's muzzles or plates pop one after another while big
    // plates drift slowly (1.5 s); the Gatekeeper leaks white light from its seams, hinges its shells open, swells its core
    // bubble and pops it into a shell of droplets (3 s). Damage then shows as white-hot seams and sparks instead of smoke and fire.
    sealed class FleetEnemyViews
    {
        sealed class Hull
        {
            public Transform Root, Model;
            public Renderer[] Plates;
            public Vector3[] Rest, Velocity, Spin;
            public Quaternion[] Rotation;
            public LineRenderer Warning, Crack, Badge;
            public TrailRenderer Wake;
            public EnemyFamily Family;
            public EnemyVariant Variant;
            public int Id, Struck, LastSurface;
            public float FlashUntil, BreakAge, Roll;
            // Kill weight (0 light, 1 heavy, 2 boss), how long the wreck lasts, and the heavy/boss beats.
            public int Weight, PopCursor, CorePlate=-1; public float Life; public bool CorePopped;
            public int[] Pops=Array.Empty<int>(); public Vector3[] Seams=Array.Empty<Vector3>(); public Vector3 CoreAt;
            // Boss parts: Break1/Break2 panels come off and Scar1/Scar2 internals show as the damage stage rises.
            public Renderer[][] Breaks=new Renderer[2][], Scars=new Renderer[2][]; public int Stage;
            // Boss core: the warship hull's break-away armour (Armor_*), blown off as its parts are destroyed.
            public Renderer[] HullArmor=Array.Empty<Renderer>(); public int HullCursor; public float StubDue;
        }
        readonly Transform parent;
        readonly HandFleetRun run;
        readonly FleetArtAssets art;
        readonly Material warning, trail;
        readonly Hull[] slots;
        readonly Stack<Hull>[] pool;
        readonly List<Hull> debris=new();
        readonly MaterialPropertyBlock flash=new(),charred=new();
        readonly Material[] badges;
        readonly ParticleSystem smoke,fire,sparks; readonly ParticleSystem[] systems; readonly Material puff; readonly Texture2D puffTexture;
        readonly float[] smokeDue,fireDue,sparkDue;
        bool reduced; Vector3 head;
        readonly KillVfx kills;
        public const float SmokeBelow=.6f,FireBelow=.33f;
        public const float LightLife=.45f,HeavyLife=1.5f,BossLife=3f,BossOpen=.3f,BossPop=.95f;
        // badgeMaterials is indexed by EnemyVariant; a missing entry draws no badge.
        public FleetEnemyViews(Transform root,HandFleetRun simulation,FleetArtAssets assets,Material signal,Material streak,Material[] badgeMaterials=null,KillVfx killEffects=null)
        {
            parent=root;run=simulation;art=assets;warning=signal;trail=streak;badges=badgeMaterials??Array.Empty<Material>();kills=killEffects;
            smokeDue=new float[run.Enemies.Length];fireDue=new float[run.Enemies.Length];sparkDue=new float[run.Enemies.Length];
            // Additive soft puffs: a copy of the engine-trail material with a round, feathered texture.
            puffTexture=new Texture2D(32,32,TextureFormat.RGBA32,false){name="Damage puff",wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<32;y++)for(int x=0;x<32;x++){float d=new Vector2(x-15.5f,y-15.5f).magnitude/15.5f;float a=Mathf.Clamp01(1-d);puffTexture.SetPixel(x,y,new Color(1,1,1,a*a));}
            puffTexture.Apply(false,true);
            puff=new Material(streak){name="Damage puff (runtime)"};
            if(puff.HasProperty("_BaseMap"))puff.SetTexture("_BaseMap",puffTexture);
            if(puff.HasProperty("_MainTex"))puff.SetTexture("_MainTex",puffTexture);
            if(puff.HasProperty("_BaseColor"))puff.SetColor("_BaseColor",Color.white);
            smoke=Particles("Damage smoke",400,-.02f,Fade(Color.white,Color.white,.15f),new AnimationCurve(new Keyframe(0,.5f),new Keyframe(1,1.9f)));
            fire=Particles("Damage fire",400,0,Fire(),new AnimationCurve(new Keyframe(0,1),new Keyframe(1,.25f)));
            sparks=Particles("Damage sparks",200,.35f,Fade(Color.white,new Color(1,.45f,.1f),0),new AnimationCurve(new Keyframe(0,1),new Keyframe(1,.2f)));
            systems=new[]{smoke,fire,sparks};
            slots=new Hull[run.Enemies.Length];pool=new Stack<Hull>[Enum.GetValues(typeof(EnemyFamily)).Length];
            for(int i=0;i<pool.Length;i++)pool[i]=new Stack<Hull>();
            flash.SetColor("_BaseColor",new Color(1,.92f,.75f));flash.SetColor("_EmissionColor",new Color(2,1.5f,1.15f));
            charred.SetColor("_BaseColor",new Color(.038f,.019f,.028f));charred.SetColor("_EmissionColor",new Color(.035f,.008f,.002f));
            run.Feedback+=OnCue;
        }
        public void Dispose(){run.Feedback-=OnCue;if(puff)Object.Destroy(puff);if(puffTexture)Object.Destroy(puffTexture);kills?.Dispose();}
        ParticleSystem Particles(string name,int max,float gravity,Gradient color,AnimationCurve size)
        {
            var go=new GameObject(name);go.SetActive(false);go.transform.SetParent(parent,false);
            var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.playOnAwake=false;main.loop=true;main.maxParticles=max;main.simulationSpace=ParticleSystemSimulationSpace.Local;
            main.startSpeed=0;main.gravityModifier=gravity;main.scalingMode=ParticleSystemScalingMode.Hierarchy;
            var emission=ps.emission;emission.enabled=false;var shape=ps.shape;shape.enabled=false;
            var tint=ps.colorOverLifetime;tint.enabled=true;tint.color=new ParticleSystem.MinMaxGradient(color);
            var grow=ps.sizeOverLifetime;grow.enabled=true;grow.size=new ParticleSystem.MinMaxCurve(1,size);
            var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=puff;renderer.renderMode=ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
            go.SetActive(true);ps.Play();return ps;
        }
        static Gradient Fade(Color from,Color to,float rise)
        {
            var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(from,0),new GradientColorKey(to,1)},rise>0?new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,rise),new GradientAlphaKey(0,1)}:new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});
            return g;
        }
        static Gradient Fire()
        {
            var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(new Color(1,.95f,.65f),0),new GradientColorKey(new Color(1,.5f,.1f),.35f),new GradientColorKey(new Color(.55f,.08f,.04f),1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.8f,.4f),new GradientAlphaKey(0,1)});
            return g;
        }
        static void Puff(ParticleSystem system,Vector3 position,Vector3 velocity,float size,float life,Color color)
        {
            var p=new ParticleSystem.EmitParams{position=position,velocity=velocity,startSize=size,startLifetime=life,startColor=color,applyShapeToPosition=false};
            system.Emit(p,1);
        }
        // Smoke below SmokeBelow health, fire and sparks below FireBelow; denser as the hull weakens.
        void EmitDamage(int slot,FleetEnemy e,float dt)
        {
            float health=e.Health/Mathf.Max(1e-3f,e.MaxHealth);
            if(health>=SmokeBelow||dt<=0){smokeDue[slot]=fireDue[slot]=sparkDue[slot]=0;return;}
            float k=Mathf.InverseLerp(SmokeBelow,0,health),r=HandFleetRun.EnemyRadius(e),density=reduced?.5f:1;
            // Soap-bubble look: no smoke or flames; the hot seam (Surface/Pose) and sparks below FireBelow carry the damage.
            if(kills!=null)
            {
                if(health>=FireBelow){sparkDue[slot]=0;return;}
                sparkDue[slot]+=dt*Mathf.Lerp(4,10,Mathf.InverseLerp(FireBelow,0,health))*density;
                for(;sparkDue[slot]>=1;sparkDue[slot]--) Spark(e.Position+UnityEngine.Random.insideUnitSphere*r*.4f);
                return;
            }
            smokeDue[slot]+=dt*Mathf.Lerp(5,16,k)*density;
            for(;smokeDue[slot]>=1;smokeDue[slot]--)
                Puff(smoke,e.Position+UnityEngine.Random.insideUnitSphere*r*.5f,new Vector3(0,.1f,0)+UnityEngine.Random.insideUnitSphere*.03f,
                    r*Mathf.Lerp(.9f,1.8f,k),UnityEngine.Random.Range(.9f,1.4f),new Color(.6f,.6f,.65f,Mathf.Lerp(.3f,.6f,k)));
            if(health>=FireBelow){fireDue[slot]=sparkDue[slot]=0;return;}
            // Flames lick up from the hull's surface (from inside they would be hidden by the hull).
            float burn=Mathf.InverseLerp(FireBelow,0,health);
            fireDue[slot]+=dt*Mathf.Lerp(24,40,burn)*density;sparkDue[slot]+=dt*Mathf.Lerp(6,14,burn)*density;
            for(;fireDue[slot]>=1;fireDue[slot]--)
                Puff(fire,e.Position+UnityEngine.Random.onUnitSphere*r*.75f+Vector3.up*r*.25f,new Vector3(0,.13f,0)+UnityEngine.Random.insideUnitSphere*.05f,
                    r*UnityEngine.Random.Range(.8f,1.3f),UnityEngine.Random.Range(.3f,.5f),Color.white);
            for(;sparkDue[slot]>=1;sparkDue[slot]--) Spark(e.Position+UnityEngine.Random.insideUnitSphere*r*.4f);
        }
        void Spark(Vector3 position)=>Puff(sparks,position,UnityEngine.Random.onUnitSphere*UnityEngine.Random.Range(.3f,.7f),.006f,UnityEngine.Random.Range(.25f,.45f),new Color(1,.85f,.5f));
        // Destroyed: a burst of fire and sparks where the hull breaks up.
        void Explode(Vector3 position,float radius)
        {
            int flames=reduced?5:12,bits=reduced?4:10;
            for(int n=0;n<flames;n++)Puff(fire,position+UnityEngine.Random.insideUnitSphere*radius*.6f,UnityEngine.Random.insideUnitSphere*.25f,radius*UnityEngine.Random.Range(.8f,1.4f),UnityEngine.Random.Range(.3f,.5f),Color.white);
            for(int n=0;n<bits;n++)Spark(position);
        }
        void SetBadge(Hull h,EnemyVariant variant)
        {
            h.Variant=variant;
            var material=(int)variant<badges.Length?badges[(int)variant]:null;
            bool shown=variant!=EnemyVariant.Standard&&material;
            h.Badge.gameObject.SetActive(shown);if(!shown)return;
            h.Badge.sharedMaterial=material;
            float radius=HandFleetRun.EnemyRadius(new FleetEnemy{Family=h.Family})*1.45f;
            if(variant==EnemyVariant.Lead)
            {
                // A five-point star drawn in one stroke.
                h.Badge.positionCount=5;
                for(int i=0;i<5;i++){float a=Mathf.PI/2+i*4*Mathf.PI/5;h.Badge.SetPosition(i,new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*radius);}
            }
            else {h.Badge.positionCount=variant==EnemyVariant.Fast?3:variant==EnemyVariant.Slow?6:4;FleetGeometry.Ring(h.Badge,radius);}
        }
        Hull Create(EnemyFamily family)
        {
            var h=new Hull{Family=family,Root=FleetGeometry.Root(parent,family.ToString())};
            var model=art&&art.Enemies!=null&&(int)family<art.Enemies.Length?art.Enemies[(int)family]:null;
            h.Model=model?Object.Instantiate(model,h.Root,false).transform:FleetGeometry.Shape(h.Root,"Hull",PrimitiveType.Sphere,Vector3.zero,Vector3.one,warning);
            h.Plates=h.Model.GetComponentsInChildren<MeshRenderer>();
            float radius=HandFleetRun.EnemyRadius(new FleetEnemy{Family=family});
            if(!model)h.Model.localScale=Vector3.one*(2*radius);
            // The boss core sits in its warship hull (Blender B01): scaled so the hull's pod mounts meet the weapon pods.
            if(family==EnemyFamily.Gatekeeper&&art&&art.BossHull)
            {
                var hull=Object.Instantiate(art.BossHull,h.Root,false).transform;hull.name="Warship hull";
                Transform left=null,right=null;
                foreach(var t in hull.GetComponentsInChildren<Transform>(true)){if(t.name.StartsWith("Pod_L"))left=t;else if(t.name.StartsWith("Pod_R"))right=t;}
                float span=left&&right?Vector3.Distance(left.position,right.position):0;
                if(span>1e-3f)hull.localScale*=2*HandFleetRun.PodSpan/span;
                var armor=new List<Renderer>();
                foreach(var r in hull.GetComponentsInChildren<Renderer>()){r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;if(r.name.StartsWith("Armor_"))armor.Add(r);}
                h.HullArmor=armor.ToArray();
            }
            for(int n=0;n<2;n++){h.Breaks[n]=Named(h.Model,"Break"+(n+1));h.Scars[n]=Named(h.Model,"Scar"+(n+1));}
            int count=h.Plates.Length;h.Rest=new Vector3[count];h.Rotation=new Quaternion[count];h.Velocity=new Vector3[count];h.Spin=new Vector3[count];
            for(int i=0;i<count;i++){var p=h.Plates[i].transform;h.Rest[i]=p.localPosition;h.Rotation[i]=p.localRotation;}
            h.Warning=FleetGeometry.Line(h.Root,"Charge",warning,.002f,32,true);FleetGeometry.Ring(h.Warning,radius*1.12f);
            h.Crack=FleetGeometry.Line(h.Root,"Fractured seam",kills!=null?kills.SeamMaterial:warning,.0018f,4);h.Crack.gameObject.SetActive(false);
            if(kills!=null){h.Crack.alignment=LineAlignment.View;h.Crack.textureMode=LineTextureMode.Stretch;h.Crack.startColor=h.Crack.endColor=new Color(1,.9f,.75f);}
            h.Badge=FleetGeometry.Line(h.Root,"Variant badge",warning,.0025f,4,true);h.Badge.gameObject.SetActive(false);
            if(family==EnemyFamily.Comet||family==EnemyFamily.Follower){
                h.Wake=h.Root.gameObject.AddComponent<TrailRenderer>();h.Wake.sharedMaterial=trail;
                h.Wake.time=family==EnemyFamily.Follower?.22f:.33f;h.Wake.minVertexDistance=.008f;
                h.Wake.startWidth=radius*.52f;h.Wake.endWidth=0;h.Wake.startColor=new Color(1,.11f,.39f,.9f);h.Wake.endColor=new Color(.46f,.12f,.85f,0);
                h.Wake.emitting=false;
            }
            return h;
        }
        static Renderer[] Named(Transform model,string name)
        {
            var found=new List<Renderer>();
            foreach(var r in model.GetComponentsInChildren<Renderer>(true))if(r.name.StartsWith(name))found.Add(r);
            return found.ToArray();
        }
        // Stage 0 intact, 1 and 2 damaged: panels gone and glowing internals showing.
        static void ShowStage(Hull h,int stage)
        {
            h.Stage=stage;
            for(int n=0;n<2;n++){foreach(var r in h.Breaks[n])r.enabled=stage<=n;foreach(var r in h.Scars[n])r.enabled=stage>n;}
        }
        // A burst where something breaks off the boss: bright droplets with the soap-bubble effects, fire and sparks without.
        void Blast(Vector3 at,float radius)
        {
            if(kills!=null){kills.Burst(at,radius*.5f,reduced?4:12,.7f,new Color(1,.78f,.5f));kills.Pop(at,radius*1.2f,reduced?2:5,.5f,reduced,.16f);}
            else Explode(at,radius);
            for(int n=0;n<(reduced?3:8);n++)Spark(at+UnityEngine.Random.insideUnitSphere*radius*.4f);
        }
        // Blows off the hull armour section (name prefix) nearest to a point in arena space.
        void StripArmor(Hull boss,string prefix,Vector3 near)
        {
            Renderer best=null;float nearest=float.PositiveInfinity;
            foreach(var r in boss.HullArmor)
            {
                if(!r.enabled||!r.name.StartsWith(prefix))continue;
                float d=(Centre(r)-near).sqrMagnitude;
                if(d<nearest){nearest=d;best=r;}
            }
            if(!best)return;
            var at=Centre(best);best.enabled=false;Blast(at,.16f);
        }
        // A renderer's middle in arena space (its own bounds, so it also works while the renderer is switched off).
        Vector3 Centre(Renderer r)=>parent.InverseTransformPoint(r.transform.TransformPoint(r.localBounds.center));
        Hull BossHull()
        {
            foreach(var h in slots)if(h!=null&&h.Family==EnemyFamily.Gatekeeper&&h.HullArmor.Length>0)return h;
            return null;
        }
        void Recycle(Hull h)
        {
            if(h.Wake){h.Wake.emitting=false;h.Wake.Clear();}
            h.Root.gameObject.SetActive(false);
            for(int i=0;i<h.Plates.Length;i++){
                h.Plates[i].transform.SetLocalPositionAndRotation(h.Rest[i],h.Rotation[i]);h.Plates[i].SetPropertyBlock(null);h.Plates[i].enabled=true;
            }
            foreach(var r in h.HullArmor)r.enabled=true;h.HullCursor=0;
            pool[(int)h.Family].Push(h);
        }
        Hull Bind(int i,FleetEnemy e)
        {
            var h=slots[i];
            if(h!=null&&h.Id==e.Id&&h.Family==e.Family)return h;
            if(h!=null)Recycle(h);
            var free=pool[(int)e.Family];h=free.Count>0?free.Pop():Create(e.Family);
            h.Id=e.Id;h.Struck=0;h.FlashUntil=-1;h.LastSurface=-1;h.Roll=0;h.Root.localScale=Vector3.one;ShowStage(h,HandFleetRun.IsBossPart(e.Family)?Mathf.Clamp(e.Phase,0,2):0);SeatPetal(h,e);
            h.Crack.gameObject.SetActive(false);SetBadge(h,e.Variant);h.Root.gameObject.SetActive(true);slots[i]=h;smokeDue[i]=fireDue[i]=sparkDue[i]=0;Pose(h,e,0);return h;
        }
        // The warship does not turn: its hull, shield nodes and armour petals face straight back at the player's side
        // (so the parts stay in their sockets); pods and turrets still track the ship.
        static bool FixedFacing(EnemyFamily f,bool arcade)=>arcade&&(f==EnemyFamily.Gatekeeper||f==EnemyFamily.BossNode||f==EnemyFamily.BossPetal);
        // A petal model is built around the core's centre covering the upper-right quadrant: move it back onto the core
        // and turn it to the quadrant its part stands in.
        void SeatPetal(Hull h,FleetEnemy e)
        {
            if(e.Family!=EnemyFamily.BossPetal)return;
            var facing=Quaternion.Inverse(FleetOrdnance.Facing(Vector3.back));
            var local=facing*HandFleetRun.PetalOffset(e.Group);
            // The plate is modelled 0.14 in front of its pivot (the core centre); it is seated at the part's own depth.
            h.Model.localPosition=new Vector3(-local.x,-local.y,-PetalModelDepth);
            h.Model.localRotation=Quaternion.AngleAxis(Mathf.Atan2(local.y,local.x)*Mathf.Rad2Deg-45+PetalTwist,Vector3.forward);
            for(int i=0;i<h.Plates.Length;i++)if(h.Plates[i].transform==h.Model){h.Rest[i]=h.Model.localPosition;h.Rotation[i]=h.Model.localRotation;}
        }
        // Degrees between the petal model's own quadrant and +x,+y in view space (set when the art is checked).
        public const float PetalTwist=0;
        const float PetalModelDepth=.14f;
        void Pose(Hull h,FleetEnemy e,float dt)
        {
            var heading=FixedFacing(e.Family,run.ArcadeRules)?Vector3.back:e.Family==EnemyFamily.Follower&&e.Velocity.sqrMagnitude>.001f?e.Velocity:run.Motor.Position-e.Position;
            if(e.Family==EnemyFamily.Spindle)h.Roll=e.Age*32;
            if(e.Family==EnemyFamily.Tumbler)h.Roll=Mathf.MoveTowards(h.Roll,e.RollDegrees,dt*420);
            // A burning hull shudders, harder the closer it is to breaking.
            var shake=Vector3.zero;float health=e.Health/Mathf.Max(1e-3f,e.MaxHealth);
            if(health<FireBelow&&!reduced){float k=1-health/FireBelow,t=Time.unscaledTime;shake=new Vector3(Mathf.Sin(t*53),Mathf.Sin(t*41+1),Mathf.Sin(t*47+2))*.0035f*k;}
            h.Root.SetLocalPositionAndRotation(e.Position+shake,FleetOrdnance.Facing(heading)*Quaternion.AngleAxis(h.Roll,Vector3.forward));
            h.Warning.gameObject.SetActive(e.State==EnemyState.Telegraph);
            if(h.Badge.gameObject.activeSelf)h.Badge.transform.localRotation=Quaternion.AngleAxis(e.Age*(h.Variant==EnemyVariant.Fast?240:50),Vector3.forward);
            if(h.Wake)h.Wake.emitting=!reduced&&(e.Family==EnemyFamily.Follower||e.State==EnemyState.Attacking);
            // A hot seam flickers like light leaking through a crack.
            if(kills!=null&&h.Crack.gameObject.activeSelf)h.Crack.widthMultiplier=.0028f*(reduced?1:.75f+.5f*Mathf.PerlinNoise(Time.unscaledTime*9,h.Id));
        }
        void Surface(Hull h,FleetEnemy e)
        {
            if(h.Plates.Length==0)return;
            bool critical=e.Health<=e.MaxHealth*.5f;
            int state=h.FlashUntil>run.Clock?2:critical?1:0;
            if(h.LastSurface==state)return;h.LastSurface=state;
            h.Plates[h.Struck].SetPropertyBlock(state==2?flash:critical?charred:null);
            h.Crack.gameObject.SetActive(critical);
            if(critical){
                var r=h.Plates[h.Struck];var b=r.localBounds;
                for(int n=0;n<4;n++){
                    var edge=b.center+Vector3.Scale(b.extents,new Vector3((n-1.5f)*.53f,n%2==0?.13f:-.12f,.94f));
                    h.Crack.SetPosition(n,h.Root.InverseTransformPoint(r.transform.TransformPoint(edge)));
                }
            }
        }
        // Select the authored landmark in hull space so a persistent scar stays on that part as the ship banks.
        static int DamagePlate(Hull h)
        {
            var landmark=h.Family switch {
                EnemyFamily.Tumbler=>new Vector3(.7f,.65f,.65f),
                EnemyFamily.Bell=>new Vector3(.15f,-.65f,.45f),
                EnemyFamily.Needle or EnemyFamily.Comet=>new Vector3(0,.26f,.85f),
                EnemyFamily.Lancer or EnemyFamily.Spindle=>new Vector3(.65f,.25f,.4f),
                EnemyFamily.Grenadier or EnemyFamily.Gatekeeper=>new Vector3(-.65f,.15f,.45f),
                EnemyFamily.Skipper or EnemyFamily.Sniper=>new Vector3(.1f,.6f,.5f),
                EnemyFamily.Shutter=>new Vector3(.2f,-.45f,.55f),
                _=>new Vector3(.15f,.12f,.72f)
            };
            var target=landmark*HandFleetRun.EnemyRadius(new FleetEnemy{Family=h.Family});
            int best=0;float nearest=float.PositiveInfinity;
            for(int i=0;i<h.Plates.Length;i++){
                var center=h.Root.InverseTransformPoint(h.Plates[i].bounds.center);
                float distance=(center-target).sqrMagnitude;
                if(distance<nearest){nearest=distance;best=i;}
            }
            return best;
        }
        void OnCue(FleetCombatEvent cue)
        {
            if(cue.Kind==FleetCue.Start){Clear();smoke.Clear();fire.Clear();sparks.Clear();return;}
            if(cue.Kind==FleetCue.PartDamaged){OnPartDamaged(cue);return;}
            if(cue.Kind==FleetCue.PartDown&&cue.Family.HasValue)
            {
                // The armour around a destroyed gun goes with it.
                var boss=BossHull();Blast(cue.Position,.12f);
                if(boss!=null)StripArmor(boss,cue.Family==EnemyFamily.BossPod?"Armor_Pod":cue.Family==EnemyFamily.BossTurret?"Armor_Turret":"Armor_None",cue.Position);
                return;
            }
            // Shields down: the cowl around the central ring is blown off, baring the core's armour petals.
            if(cue.Kind==FleetCue.BossPhase&&Mathf.Approximately(cue.Intensity,2)){var boss=BossHull();if(boss!=null)StripArmor(boss,"Armor_Ring",cue.Position);return;}
            if(cue.Kind!=FleetCue.Kill&&cue.Kind!=FleetCue.EnemyHit)return;
            for(int i=0;i<slots.Length;i++){
                var e=run.Enemies[i];if(e.Id!=cue.Source||cue.Source==0)continue;
                var h=Bind(i,e);if(h.Plates.Length==0)return;
                if(cue.Kind==FleetCue.EnemyHit){
                    if(e.Health<e.MaxHealth*FireBelow)for(int n=0;n<3;n++)Spark(cue.Position);
                    h.Struck=DamagePlate(h);
                    h.FlashUntil=run.Clock+(reduced?.045f:.09f);h.LastSurface=-1;Surface(h,e);
                }else{
                    slots[i]=null;Pose(h,e,0);h.Warning.gameObject.SetActive(false);h.Crack.gameObject.SetActive(false);h.Badge.gameObject.SetActive(false);
                    if(kills==null)Explode(e.Position,HandFleetRun.EnemyRadius(e));
                    if(h.Wake)h.Wake.emitting=false;
                    if(debris.Count>=slots.Length){Recycle(debris[0]);debris.RemoveAt(0);}
                    h.BreakAge=0;debris.Add(h);
                    h.Weight=kills==null?0:Weight(e.Family);
                    h.Life=reduced?(h.Weight==2?2.2f:h.Weight==1?1f:.32f):(h.Weight==2?BossLife:h.Weight==1?HeavyLife:kills==null?.66f:LightLife);
                    float speed=h.Weight==2?.6f:h.Weight==1?1.4f:2.8f,spin=h.Weight==0?1:.35f;
                    for(int n=0;n<h.Plates.Length;n++){
                        var plate=h.Plates[n];plate.SetPropertyBlock(null);
                        var outward=h.Root.InverseTransformPoint(plate.bounds.center).normalized;
                        var direction=plate.name=="Pulse rotor"?Vector3.down*1.8f:BreakDirection(h.Family,outward,n);
                        // Boss: the iris petals spin away fast, the orange clamps blow off, the shells hinge open slowly.
                        float k=h.Weight==2&&plate.name.StartsWith("Iris")?2.6f:h.Weight==2&&(plate.name=="EmitterRing"||plate.name=="FanPorts")?3.2f:1;
                        var velocity=direction*HandFleetRun.EnemyRadius(e)*speed*k;
                        h.Velocity[n]=h.Root.TransformDirection(velocity);h.Spin[n]=new Vector3(63+n*18,81-n*21,117+n*13)*spin*(k>1?2.5f:1);
                    }
                    if(kills!=null)BeginKill(h,e);
                }
                return;
            }
        }
        void OnPartDamaged(FleetCombatEvent cue)
        {
            for(int i=0;i<slots.Length;i++){
                var e=run.Enemies[i];if(!e.Active||e.Id!=cue.Source||cue.Source==0)continue;
                var h=Bind(i,e);float r=HandFleetRun.EnemyRadius(e);
                if(HandFleetRun.IsBossPart(e.Family))ShowStage(h,Mathf.Clamp(Mathf.RoundToInt(cue.Intensity),0,2));
                Blast(e.Position,r);
                h.FlashUntil=run.Clock+(reduced?.08f:.18f);h.LastSurface=-1;
                return;
            }
        }
        static int Weight(EnemyFamily family)=>family==EnemyFamily.Gatekeeper?2:family==EnemyFamily.Battleship||family==EnemyFamily.Carrier||family==EnemyFamily.Frigate?1:0;
        // The first beat of a kill and the plan for the rest (see the class comment).
        void BeginKill(Hull h,FleetEnemy e)
        {
            float r=HandFleetRun.EnemyRadius(e);h.PopCursor=0;h.CorePopped=false;h.CorePlate=-1;
            if(h.Weight==0)
            {
                // The middle of what is drawn (a prefab's pivot is not always its centre).
                var drawn=new Bounds(h.Root.position,Vector3.zero);foreach(var p in h.Plates)drawn.Encapsulate(p.bounds);
                var centre=parent.InverseTransformPoint(drawn.center);
                if(kills.TakePeak())kills.Bubble(centre,r*.7f,reduced);
                else kills.Burst(centre,r*.4f,reduced?2:6,.4f,new Color(.62f,.93f,1f));
                return;
            }
            if(h.Weight==1)
            {
                // Muzzles pop in order along the gun beam (Battleship); other heavies pop their three biggest plates.
                var order=new List<int>();
                for(int n=0;n<h.Plates.Length;n++)if(h.Plates[n].name.StartsWith("Muzzle"))order.Add(n);
                if(order.Count>0)order.Sort((a,b)=>string.CompareOrdinal(h.Plates[a].name,h.Plates[b].name));
                else{for(int n=0;n<h.Plates.Length;n++)order.Add(n);order.Sort((a,b)=>h.Plates[b].bounds.size.sqrMagnitude.CompareTo(h.Plates[a].bounds.size.sqrMagnitude));if(order.Count>3)order.RemoveRange(3,order.Count-3);}
                h.Pops=order.ToArray();return;
            }
            // Boss: find the core and the four slots between the shells (in hull space, on the disc's face).
            var shells=new List<Vector3>();
            for(int n=0;n<h.Plates.Length;n++)
            {
                var name=h.Plates[n].name;
                if(name=="GlowCore"){h.CorePlate=n;h.CoreAt=h.Plates[n].bounds.center;}
                else if(name.StartsWith("Armor"))shells.Add(h.Root.InverseTransformPoint(h.Plates[n].bounds.center));
            }
            if(h.CorePlate<0)h.CoreAt=h.Root.position;
            var angles=new List<float>();foreach(var c in shells)angles.Add(Mathf.Atan2(c.y,c.x));angles.Sort();
            h.Seams=new Vector3[angles.Count];
            for(int n=0;n<angles.Count;n++)
            {
                float a=angles[n],b=n+1<angles.Count?angles[n+1]:angles[0]+Mathf.PI*2,mid=(a+b)*.5f;
                h.Seams[n]=new Vector3(Mathf.Cos(mid),Mathf.Sin(mid),0);
            }
        }
        // The beats after the first, while the wreck drifts. Returns false while the boss is still closed.
        bool StepKill(Hull h)
        {
            if(kills==null||h.Weight==0)return true;
            float r=HandFleetRun.EnemyRadius(new FleetEnemy{Family=h.Family});
            if(h.Weight==1)
            {
                for(;h.PopCursor<h.Pops.Length&&h.BreakAge>=.06f+h.PopCursor*.09f;h.PopCursor++)
                    kills.Pop(parent.InverseTransformPoint(h.Plates[h.Pops[h.PopCursor]].bounds.center),r*.6f,6,.35f,reduced,.22f);
                return true;
            }
            float t=h.BreakAge;var centre=parent.InverseTransformPoint(h.CoreAt);
            // The rest of the hull's armour blows off piece by piece while the core swells.
            for(;h.HullCursor<h.HullArmor.Length&&t>=.15f+h.HullCursor*.28f;h.HullCursor++)
            {
                var piece=h.HullArmor[h.HullCursor];if(!piece.enabled)continue;
                piece.enabled=false;Blast(Centre(piece),.16f);
            }
            // 0-0.45 s: white-hot light leaks out of the seams, strongest just before the shells open.
            float leak=t<BossOpen?Mathf.SmoothStep(0,1,t/BossOpen):Mathf.Clamp01(1-(t-BossOpen)/.15f);
            for(int n=0;n<h.Seams.Length&&n<4;n++)
            {
                // On the face toward the player (hull +Z), so the shells do not hide the light.
                var face=Vector3.forward*r*.6f;
                var a=parent.InverseTransformPoint(h.Root.TransformPoint(h.Seams[n]*r*.25f+face));var b=parent.InverseTransformPoint(h.Root.TransformPoint(h.Seams[n]*r*1.15f+face));
                kills.Seam(n,a,b,Mathf.Lerp(.005f,.016f,leak),leak*(reduced?.8f:1.8f));
            }
            // 0.3-0.95 s: the core is a film bubble that swells, then pops into a shell of droplets.
            if(h.CorePlate>=0&&t>=BossOpen)h.Plates[h.CorePlate].enabled=false;
            if(t>=BossOpen&&t<BossPop)
            {
                float k=Mathf.InverseLerp(BossOpen,BossPop,t);
                kills.Core(centre,r*Mathf.Lerp(.3f,1.05f,1-(1-k)*(1-k)),Mathf.Lerp(.6f,1.3f,k));
            }
            else kills.Core(centre,0,0);
            if(t>=BossPop&&!h.CorePopped)
            {
                h.CorePopped=true;
                kills.Burst(centre,r*1.05f,reduced?60:220,1.1f,new Color(.75f,.95f,1f));
                kills.Pop(centre,r*2.2f,0,0,reduced);
                kills.Ring(centre,r*1.1f,2f,reduced);
                // The pop takes the chassis with it; only the shells and petals are left to drift.
                foreach(var p in h.Plates)if(p.name=="Chassis"||p.name=="Muzzle"||p.name=="FanPorts")p.enabled=false;
            }
            if(t>=1.3f&&h.PopCursor==0){h.PopCursor=1;kills.ShardStream(centre,FleetHangar.BossShards);}
            return t>=BossOpen;
        }
        void EndKill(Hull h)
        {
            if(kills==null||h.Weight!=2)return;
            for(int n=0;n<4;n++)kills.Seam(n,Vector3.zero,Vector3.zero,0,0);
            kills.Core(Vector3.zero,0,0);
        }
        static Vector3 BreakDirection(EnemyFamily family,Vector3 p,int i)
        {
            switch(family){
                case EnemyFamily.Tumbler:return p.magnitude<.1f?Vector3.down:p+new Vector3(Mathf.Sign(p.x)*.5f,0,0);
                case EnemyFamily.Spindle:case EnemyFamily.Frigate:return p+Vector3.Cross(Vector3.forward,p)*1.4f;
                case EnemyFamily.Bell:case EnemyFamily.Sentry:return p*.65f+Vector3.down*(.5f+.13f*i);
                case EnemyFamily.Carrier:return new Vector3(-p.x,-.6f-Mathf.Abs(p.y),p.z);
                case EnemyFamily.Battleship:case EnemyFamily.Lancer:case EnemyFamily.Gatekeeper:return new Vector3(p.x*2.2f,p.y*.55f,p.z);
                case EnemyFamily.Comet:case EnemyFamily.Follower:return p+Vector3.back;
                case EnemyFamily.Shutter:return new Vector3(p.x*.5f,p.y*2,p.z);
                case EnemyFamily.Needle:case EnemyFamily.Sniper:case EnemyFamily.Skipper:return p+Vector3.forward*p.z;
                default:return p*1.45f;
            }
        }
        void Clear(){
            foreach(var h in debris){EndKill(h);Recycle(h);}debris.Clear();kills?.Clear();
            for(int i=0;i<slots.Length;i++)if(slots[i]!=null){Recycle(slots[i]);slots[i]=null;}
        }
        public void Present(float dt,bool reduce,Vector3 viewer=default)
        {
            reduced=reduce;head=viewer;
            // Smoke and flames hold still while the flight is paused or waiting for the hand.
            bool hold=run.State==RunState.Paused||run.State==RunState.TrackingHold;
            foreach(var system in systems){if(hold&&system.isPlaying)system.Pause();else if(!hold&&system.isPaused)system.Play();}
            if(run.State==RunState.Calibration){Clear();return;}
            for(int i=0;i<slots.Length;i++){
                var e=run.Enemies[i];
                if(!e.Active){if(slots[i]!=null){Recycle(slots[i]);slots[i]=null;}continue;}
                var h=Bind(i,e);Pose(h,e,dt);Surface(h,e);EmitDamage(i,e,dt);
                // Where armour has been shot off, the bared structure keeps spitting sparks.
                if(h.HullArmor.Length>0&&dt>0&&!hold)
                {
                    h.StubDue+=dt*(reduced?2:5);
                    for(;h.StubDue>=1;h.StubDue--)
                    {
                        var piece=h.HullArmor[UnityEngine.Random.Range(0,h.HullArmor.Length)];
                        if(!piece.enabled)Spark(Centre(piece)+UnityEngine.Random.insideUnitSphere*.06f);
                    }
                }
            }
            if(run.State==RunState.Results)dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
            for(int i=debris.Count-1;i>=0;i--){
                var h=debris[i];h.BreakAge+=dt;float life=h.Life>0?h.Life:reduced?.32f:.66f;
                if(h.BreakAge>=life){EndKill(h);Recycle(h);debris.RemoveAt(i);continue;}
                bool moving=StepKill(h);
                if(moving)for(int n=0;n<h.Plates.Length;n++){
                    var p=h.Plates[n].transform;p.position+=h.Velocity[n]*dt;p.Rotate(h.Spin[n]*dt,Space.Self);
                }
                // Light wrecks shrink away from 0.28 s; heavy and boss wrecks drift full size and shrink over their last 40%.
                float shrinkFrom=h.Weight==0?.28f:life*.6f;
                h.Root.localScale=Vector3.one*(1-Mathf.SmoothStep(0,.97f,Mathf.InverseLerp(shrinkFrom,life,h.BreakAge)));
            }
            kills?.Present(dt,head);
        }
    }
}
