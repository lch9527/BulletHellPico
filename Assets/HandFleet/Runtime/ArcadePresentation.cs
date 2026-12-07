using UnityEngine;

namespace HandFleet
{
    // Arcade presentation keeps sentences out of the flight: a scoreboard on the far wall, a prompt at the ship only while
    // it is carried, after a crash or when the hand is lost, and at the ship itself (so on the palm) what the player must
    // read without looking away: one ring around the ship per shield layer, the same count as pips above it, a burst when a
    // layer breaks, and a rising "+N" when shards come in or the power-up's symbol (PickupIcon, no words) when a shield
    // layer, damage or fire rate comes in. With no shield there is nothing to show.
    public sealed partial class ArcadePresentation : MonoBehaviour
    {
        HandFleetRun run; Transform view,console; TextMesh prompt,board,table,banner,gain;
        float nextText,gainAt=-10,brokeAt=-10; int bannerWave=-1,gainTotal; bool gainShield;
        Transform pipRow,ringRoot; Renderer[] pips; LineRenderer[] rings; LineRenderer burst;
        Color shardColor,shieldColor; PickupIcon gainIcon; Material shieldMaterial,damageMaterial,rateMaterial;
        public Color DamageColor=new Color(1,.35f,.55f),RateColor=new Color(1,.72f,.3f);
        const float PipSize=.014f,PipStep=.022f,PipHeight=.13f,GainSeconds=.9f,RingRadius=.07f,RingStep=.013f,BurstSeconds=.3f;
        public string Leaderboard="HIGH SCORES";
        public void Build(HandFleetRun simulation,Transform camera,Material shield,Material shard)
        {
            run=simulation; view=camera; console=transform.Find("Flight service console");
            shieldColor=shield?shield.color:Color.cyan; shardColor=shard?shard.color:Color.green;
            int layers=Mathf.Max(1,run.ShieldCap);
            pipRow=FleetGeometry.Root(transform,"Shield pips");
            pips=new Renderer[layers];
            for(int i=0;i<pips.Length;i++) pips[i]=FleetGeometry.Shape(pipRow,"Shield pip "+i,PrimitiveType.Cube,Vector3.zero,new Vector3(PipSize,PipSize,.004f),shield).GetComponent<Renderer>();
            pipRow.gameObject.SetActive(false);
            ringRoot=FleetGeometry.Root(transform,"Shield rings");
            rings=new LineRenderer[layers];
            for(int i=0;i<rings.Length;i++){rings[i]=FleetGeometry.Line(ringRoot,"Shield ring "+i,shield,.0025f,40,true);rings[i].alignment=LineAlignment.View;FleetGeometry.Ring(rings[i],RingRadius+i*RingStep);}
            burst=FleetGeometry.Line(ringRoot,"Shield break burst",shield,.004f,40,true);burst.alignment=LineAlignment.View;burst.gameObject.SetActive(false);
            ringRoot.gameObject.SetActive(false);
            gain=Text("Pickup gain",Vector3.zero,.006f,48,TextAnchor.MiddleCenter,shardColor); gain.gameObject.SetActive(false);
            shieldMaterial=shield;
            if(shield){damageMaterial=new Material(shield){name="Damage symbol (runtime)",color=DamageColor};rateMaterial=new Material(shield){name="Fire rate symbol (runtime)",color=RateColor};}
            gainIcon=new PickupIcon(transform,"Pickup gain symbol",.0025f,shield); gainIcon.Root.gameObject.SetActive(false);
            run.Feedback+=OnFeedback;
            prompt=Text("Ship prompt",Vector3.zero,.005f,48,TextAnchor.MiddleCenter,HudCyan);
            board=Text("Arena scoreboard",new Vector3(0,.95f,2.6f),.012f,64,TextAnchor.MiddleCenter,HudCyan);
            // Above the console's top-right corner: at eye height it sat behind the console once that was raised to eye level.
            table=Text("High score table",new Vector3(.95f,.9f,1.7f),.006f,64,TextAnchor.UpperLeft,HudIvory);
            table.transform.localRotation=Quaternion.Euler(0,25,0);
            // Wave title, shown in the play window during each wave's opening break.
            banner=Text("Wave banner",Vector3.zero,.02f,72,TextAnchor.MiddleCenter,HudGold);banner.gameObject.SetActive(false);
            BuildHud();
        }
        string WaveTitle=>(run.BossWave?"BOSS":run.Endless?$"ENDLESS {run.Wave-run.WaveCount-1}":$"WAVE {run.Wave}")+(run.ShieldWave==run.Wave?"\n+1 SHIELD":"");
        TextMesh Text(string name,Vector3 position,float size,int font,TextAnchor anchor,Color color)
        { var mesh=FleetGeometry.Text(transform,name,size,font,anchor,color); mesh.transform.localPosition=position; return mesh; }
        // Shards picked up in quick succession add into one "+N" at the ship; a shield layer shows "+1 SHIELD".
        void OnFeedback(FleetCombatEvent cue)
        {
            HudCue(cue);
            if(cue.Kind==FleetCue.ShieldBreak) { brokeAt=Time.unscaledTime; return; }
            if(cue.Kind==FleetCue.Absorb&&run.ArcadeRules)
            {
                gainShield=true; gainAt=Time.unscaledTime; gain.text=""; gainIcon.Set(PickupIcon.Shield,shieldMaterial,.04f); return;
            }
            // Power-ups show their symbol; the totals are on the scoreboard.
            if(cue.Kind==FleetCue.LaserReady&&run.ArcadeRules)
            {
                gainShield=true; gainAt=Time.unscaledTime; gain.text="";
                bool damage=cue.Source==(int)FleetBoost.Damage;
                gainIcon.Set(damage?PickupIcon.Damage:PickupIcon.Rate,damage?damageMaterial:rateMaterial,.04f); return;
            }
            if(cue.Kind!=FleetCue.Pickup||cue.Source<=0) return;
            bool adding=!gainShield&&Time.unscaledTime-gainAt<GainSeconds;
            gainTotal=adding?gainTotal+cue.Source:cue.Source; gainAt=Time.unscaledTime; gainShield=false;
            gain.text="+"+gainTotal; gain.color=shardColor; gainIcon.Set(PickupIcon.None,null,.04f);
        }
        static int Percent(float scale)=>Mathf.RoundToInt((scale-1)*100);
        void OnDestroy() { OnDestroyHud(); if(run!=null) run.Feedback-=OnFeedback; if(damageMaterial)Destroy(damageMaterial); if(rateMaterial)Destroy(rateMaterial); }
        void Face(Transform t)=>t.rotation=Quaternion.LookRotation(t.position-view.position,view.up);
        void PresentShields(bool flying)
        {
            int layers=flying?Mathf.Clamp(run.Shields,0,pips.Length):0;
            float since=Time.unscaledTime-brokeAt; bool bursting=flying&&since<BurstSeconds;
            // With soap-film shields (KestrelVfx) the films are the rings; the pips above the ship stay.
            bool rowShown=layers>0, ringsShown=(layers>0||bursting)&&!KestrelVfx.FilmShields;
            if(pipRow.gameObject.activeSelf!=rowShown) pipRow.gameObject.SetActive(rowShown);
            if(ringRoot.gameObject.activeSelf!=ringsShown) ringRoot.gameObject.SetActive(ringsShown);
            if(ringsShown)
            {
                ringRoot.localPosition=run.Motor.Position; Face(ringRoot);
                for(int i=0;i<rings.Length;i++){bool on=i<layers;if(rings[i].gameObject.activeSelf!=on)rings[i].gameObject.SetActive(on);}
                if(burst.gameObject.activeSelf!=bursting) burst.gameObject.SetActive(bursting);
                // The broken layer flies outward and thins away.
                if(bursting){float k=since/BurstSeconds;FleetGeometry.Ring(burst,Mathf.Lerp(RingRadius+layers*RingStep,.2f,k));burst.widthMultiplier=Mathf.Lerp(.006f,.0005f,k)/.004f;}
            }
            if(!rowShown) return;
            pipRow.localPosition=run.Motor.Position; Face(pipRow);
            for(int i=0;i<pips.Length;i++)
            {
                var pip=pips[i]; bool shown=i<layers;
                if(pip.gameObject.activeSelf!=shown) pip.gameObject.SetActive(shown);
                if(shown) pip.transform.localPosition=new Vector3((i-(layers-1)*.5f)*PipStep,PipHeight,0);
            }
        }
        void PresentGain(bool flying)
        {
            float age=Time.unscaledTime-gainAt; bool shown=flying&&age<GainSeconds;
            if(gain.gameObject.activeSelf!=shown) gain.gameObject.SetActive(shown);
            bool symbol=shown&&gainIcon.Kind>PickupIcon.None;
            if(gainIcon.Root.gameObject.activeSelf!=symbol) gainIcon.Root.gameObject.SetActive(symbol);
            if(!shown) return;
            if(symbol)
            {
                var at=run.Motor.Position+transform.InverseTransformDirection(view.up)*(PipHeight+.035f+.04f*age/GainSeconds);
                gainIcon.Face(at,transform.InverseTransformPoint(view.position));
                // Shrinks away over the last half instead of fading (the line materials are opaque).
                gainIcon.Set(gainIcon.Kind,null,.04f*Mathf.Clamp01(2*(1-age/GainSeconds)));
            }
            gain.transform.localPosition=run.Motor.Position; Face(gain.transform);
            gain.transform.position+=view.up*(PipHeight+.035f+.04f*age/GainSeconds);
            var c=gain.color; c.a=Mathf.Clamp01(2*(1-age/GainSeconds)); gain.color=c;
        }
        void LateUpdate()
        {
            if(run==null) return;
            bool idle=run.State==RunState.Calibration||run.State==RunState.Results;
            if(console) console.gameObject.SetActive(idle||run.State==RunState.Paused);
            table.gameObject.SetActive(idle);
            bool held=run.State==RunState.TrackingHold||run.State==RunState.Recovering;
            bool flying=run.State==RunState.Running||held;
            PresentShields(flying); PresentGain(flying); PresentHud(flying);
            prompt.gameObject.SetActive(run.State==RunState.Results||(held&&!run.Docked)||run.Carried);
            prompt.transform.localPosition=run.Motor.Position+Vector3.down*.12f;
            Face(prompt.transform);
            // A supply dock holds the break open; the wave title waits until the dock has closed.
            bool breakTitle=run.InWaveBreak&&run.Wave>0&&!run.DockActive;
            if(banner.gameObject.activeSelf!=breakTitle)banner.gameObject.SetActive(breakTitle);
            if(breakTitle)
            {
                // Set when the wave changes, not on the 0.1 s text throttle, so the previous wave's number never flashes up.
                if(bannerWave!=run.Wave){bannerWave=run.Wave;banner.text=WaveTitle+SectorTitle;banner.color=run.BossWave?HudThreat:HudGold;}
                banner.transform.localPosition=run.ViewEye+new Vector3(0,.2f,2.2f);
                banner.transform.rotation=Quaternion.LookRotation(banner.transform.position-view.position,Vector3.up);
                var c=banner.color;c.a=.6f+.4f*Mathf.Sin(Time.unscaledTime*6);banner.color=c;
            }
            if(Time.unscaledTime<nextText) return;
            nextText=Time.unscaledTime+.1f;
            string end=run.Won?(run.Endless?"BOSS DEFEATED - SHIP DOWN":"FLEET DESTROYED"):"SHIP DOWN";
            prompt.text=run.Carried?"TURN YOUR PALM UP\nAND OPEN YOUR HAND":held?"HAND LOST":run.State==RunState.Results?end+"\nGRAB THE SHIP TO FLY AGAIN":"GRAB THE SHIP";
            board.text=run.State==RunState.Calibration?"":$"{run.Score:000000}"+(run.Wave>0?"\n"+WaveTitle.Replace("\n"," "):"")
                +$"\nSHIELD {new string('|',Mathf.Max(0,run.Shields))}{new string('.',Mathf.Max(0,run.ShieldCap-run.Shields))}   SHARDS +{run.ShardsCollected}"
                +(run.Multiplier>1?$"\nCOMBO {run.Combo}  x{run.Multiplier}":"")+(run.BossWave?"\n"+BossLine:"")
                +(run.DamageBoosts+run.RateBoosts>0?$"\nDAMAGE +{Percent(run.DamageScale)}%   FIRE RATE +{Percent(run.RateScale)}%":"");
            table.text=Leaderboard;
        }
    }
}
