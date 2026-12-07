using System.Collections.Generic;
using UnityEngine;

namespace HandFleet
{
    // 2026-12 playtest passes: one HUD language for the arcade flight.
    // Colours: cyan = friendly/your ship, gold = reward/score, red-orange = threat/boss, ivory = neutral text.
    // At the ship: an energy bar (ticks at the ROLL and NOVA costs) and the combo counter. In the play window: gold
    // "+points" at each kill, call-outs (SQUAD DOWN, boss parts), and the radio: story lines from HAVEN (the station) and
    // the WARDEN (the boss), shown as subtitles and spoken when a recording exists (FleetVoiceLines). Lines queue instead
    // of cutting each other off; short barks are dropped when the radio is busy.
    public sealed partial class ArcadePresentation
    {
        public static readonly Color HudCyan=new Color(.36f,.92f,1f), HudGold=new Color(1f,.8f,.32f),
            HudThreat=new Color(1f,.38f,.22f), HudIvory=new Color(.95f,.93f,.88f);
        static readonly string[] SectorNames={"STATION APPROACH","HIGH ORBIT","LUNAR BELT","THE RIFT"};
        static readonly string[] SectorLines={"haven_launch","haven_sector2","haven_sector3","haven_sector4"};
        const int PopupCount=10; const float PopupSeconds=.85f, BarWidth=.09f, BarHeight=.1f, BarkGap=7f;

        TextMesh combo,radio,callout; readonly TextMesh[] popups=new TextMesh[PopupCount]; readonly float[] popupAt=new float[PopupCount];
        readonly Vector3[] popupFrom=new Vector3[PopupCount]; int nextPopup;
        LineRenderer barBack,barFill; LineRenderer[] barTicks; Material backMaterial,fillMaterial,readyMaterial,tickMaterial;
        Transform barRoot; float radioAt=-10,radioSeconds=4,calloutAt=-10,barkAt=-100; int radioWave=-1,radioSector=-1;
        bool radioEnded,radioOpen,bossSaid,comboSaid,crashed,dockPicked; int dockOffers,dockPicks,squads;
        readonly List<string> radioQueue=new(); readonly HashSet<string> said=new();
        FleetArtAssets library; FleetEffects sfx; AudioSource voice;

        string SectorTitle=>run.Wave>0?"\n"+SectorNames[Mathf.Clamp(run.SectorFor(run.Wave),0,SectorNames.Length-1)]:"";
        string BossLine
        {
            get
            {
                if(run.BossStage>=3) return "TARGET: CORE";
                string what=run.BossStage==0?"GUNS":run.BossStage==1?"SHIELD NODES":"ARMOUR";
                return $"TARGET: {what} {run.BossPartsTotal-run.BossPartsLeft}/{run.BossPartsTotal}";
            }
        }
        // The art library (radio beeps) and the sound player (volume, ducking). Optional: without them the radio is text only.
        public void SetLibrary(FleetArtAssets art,FleetEffects effects) { library=art; sfx=effects; BuildDockHud(); }

        void BuildHud()
        {
            combo=Text("Combo counter",Vector3.zero,.0045f,56,TextAnchor.MiddleLeft,HudGold); combo.gameObject.SetActive(false);
            radio=Text("Radio line",Vector3.zero,.009f,56,TextAnchor.MiddleCenter,HudCyan); radio.gameObject.SetActive(false);
            callout=Text("Call-out",Vector3.zero,.014f,72,TextAnchor.MiddleCenter,HudGold); callout.gameObject.SetActive(false);
            for(int i=0;i<PopupCount;i++){popups[i]=Text("Score popup "+i,Vector3.zero,.0085f,56,TextAnchor.MiddleCenter,HudGold);popups[i].gameObject.SetActive(false);popupAt[i]=-10;}
            barRoot=FleetGeometry.Root(transform,"Energy bar");
            backMaterial=HudMaterial("Energy back",new Color(.08f,.16f,.2f)); fillMaterial=HudMaterial("Energy fill",HudCyan);
            readyMaterial=HudMaterial("Energy ready",HudGold); tickMaterial=HudMaterial("Energy tick",HudIvory);
            barBack=FleetGeometry.Line(barRoot,"Energy back",backMaterial,.007f,2); barBack.alignment=LineAlignment.View;
            barFill=FleetGeometry.Line(barRoot,"Energy fill",fillMaterial,.0045f,2); barFill.alignment=LineAlignment.View;
            barBack.useWorldSpace=barFill.useWorldSpace=false;
            barBack.SetPosition(0,new Vector3(-BarWidth*.5f,BarHeight,0)); barBack.SetPosition(1,new Vector3(BarWidth*.5f,BarHeight,0));
            barTicks=new LineRenderer[2];
            float[] costs={HandFleetRun.RollCost,HandFleetRun.NovaCost};
            for(int i=0;i<2;i++)
            {
                var t=barTicks[i]=FleetGeometry.Line(barRoot,"Energy tick "+i,tickMaterial,.0012f,2); t.useWorldSpace=false; t.alignment=LineAlignment.View;
                float x=-BarWidth*.5f+BarWidth*costs[i]/100f;
                t.SetPosition(0,new Vector3(x,BarHeight-.006f,-.001f)); t.SetPosition(1,new Vector3(x,BarHeight+.006f,-.001f));
            }
            barRoot.gameObject.SetActive(false);
            voice=gameObject.AddComponent<AudioSource>(); voice.playOnAwake=false; voice.spatialBlend=0; voice.priority=0;
        }
        Material HudMaterial(string name,Color color)
        {
            var m=shieldMaterial?new Material(shieldMaterial):new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.name=name+" (runtime)"; m.color=color; if(m.HasProperty("_BaseColor")) m.SetColor("_BaseColor",color);
            if(m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor",color);
            return m;
        }
        void OnDestroyHud()
        {
            foreach(var m in new[]{backMaterial,fillMaterial,readyMaterial,tickMaterial}) if(m) Destroy(m);
            if(sfx) sfx.Duck=1; OnDestroyDockHud();
        }

        // ---- radio
        // priority 0: a bark, dropped when the radio is busy or one played in the last few seconds. 1: queued.
        // 2: cuts in ahead of everything waiting. once: at most one time per flight.
        void Say(string id,int priority=1,bool once=false)
        {
            if(run==null||!run.ArcadeRules||!FleetVoiceLines.Find(id,out _)) return;
            if(once&&!said.Add(id)) return;
            float now=Time.unscaledTime; bool busy=now-radioAt<radioSeconds||radioQueue.Count>0;
            if(priority==0) { if(busy||now-barkAt<BarkGap) return; barkAt=now; }
            if(priority>=2) { radioQueue.Clear(); radioQueue.Add(id); radioAt=-10; return; }
            if(radioQueue.Count<4) radioQueue.Add(id);
        }
        void BeginLine(string id)
        {
            if(!FleetVoiceLines.Find(id,out var line)) return;
            radio.text=line.Subtitle; radio.color=line.Speaker==FleetSpeaker.Warden?HudThreat:HudCyan; radioAt=Time.unscaledTime;
            var clip=FleetVoiceLines.Clip(id);
            radioSeconds=clip?clip.length+.5f:FleetVoiceLines.DraftSeconds(line.Text);
            if(sfx&&library) sfx.PlayUi(library.RadioOpen,.55f,line.Speaker==FleetSpeaker.Warden?.7f:1);
            if(clip&&voice) { voice.Stop(); voice.clip=clip; voice.volume=sfx?Mathf.Clamp01(sfx.Gain*1.6f):.6f; voice.Play(); if(sfx) sfx.Duck=.55f; }
            radioOpen=true;
        }
        void SilenceRadio()
        {
            radioQueue.Clear(); radioAt=-10; radioOpen=false; if(voice) voice.Stop(); if(sfx) sfx.Duck=1;
        }
        void Callout(string line,Color color) { callout.text=line; callout.color=color; calloutAt=Time.unscaledTime; }

        void HudCue(FleetCombatEvent cue)
        {
            if(run==null||!run.ArcadeRules) return;
            switch(cue.Kind)
            {
                case FleetCue.Start:
                    SilenceRadio(); said.Clear(); radioWave=-1; radioSector=-1; radioEnded=bossSaid=comboSaid=dockPicked=false; dockOffers=dockPicks=squads=0;
                    break;
                case FleetCue.Points:
                {
                    int i=nextPopup; nextPopup=(nextPopup+1)%PopupCount;
                    popups[i].text=cue.Intensity>1.5f?$"+{cue.Source} x{Mathf.RoundToInt(cue.Intensity)}":"+"+cue.Source;
                    popupAt[i]=Time.unscaledTime; popupFrom[i]=cue.Position; break;
                }
                case FleetCue.SquadDown:
                    Callout($"SQUAD DOWN\n+{cue.Source}",HudGold); Say(squads++%2==0?"haven_squad1":"haven_squad2",0); break;
                case FleetCue.Nova: Callout("NOVA",HudCyan); break;
                case FleetCue.ShieldBreak when run.Shields==0:
                    Say("haven_shield_low",0); if(sfx&&library) sfx.PlayUi(library.LowShield,.7f); break;
                case FleetCue.PartDown when cue.Family.HasValue:
                    switch(cue.Family.Value)
                    {
                        case EnemyFamily.BossPod: Callout("WEAPON POD DOWN",HudGold); Say("haven_pod_down",0); break;
                        case EnemyFamily.BossTurret: Callout("TURRET DOWN",HudGold); Say("haven_turret_down",0); break;
                        case EnemyFamily.BossNode: Callout("SHIELD NODE DOWN",HudGold); Say("haven_node_down",0); break;
                        case EnemyFamily.BossPetal: Callout("ARMOUR PLATE OFF",HudGold); Say("haven_petal_down",0); break;
                    }
                    break;
                case FleetCue.BossPhase:
                    switch(Mathf.RoundToInt(cue.Intensity))
                    {
                        case 1: Say("warden_guns",2,true); Say("haven_shields_up",1,true); break;
                        case 2: Say("haven_armour",2,true); Say("warden_armour",1,true); break;
                        case 3: Say("haven_core",2,true); Say("warden_core",1,true); break;
                        case 4: Say("warden_core65",1,true); break;
                        case 5: Say("warden_core30",2,true); Say("haven_core30",1,true); break;
                    }
                    break;
                case FleetCue.Victory: Say("warden_death",2,true); Say("haven_victory",1,true); break;
                case FleetCue.DockOpen:
                    dockPicked=false; dockOffers++;
                    Say(run.BossWave?"haven_dock_boss":"haven_dock"+Mathf.Clamp(dockOffers,1,3),1,true); break;
                case FleetCue.DockPick:
                    dockPicked=true; Callout(run.CardName((FleetDockCard)cue.Source),HudGold); Say("haven_pick"+(1+dockPicks++%3)); break;
                case FleetCue.DockClose: if(!dockPicked) Say("haven_dock_missed",0); break;
            }
        }

        void PresentHud(bool flying)
        {
            float now=Time.unscaledTime;
            bool running=run.State==RunState.Running&&run.ArcadeRules;
            // Story: one line per sector, the enemy's first words in the rift, the boss briefing, and the endings.
            if(running&&run.Wave>0&&radioWave!=run.Wave&&!run.DockActive)
            {
                radioWave=run.Wave; radioEnded=false;
                int sector=run.SectorFor(run.Wave);
                if(run.Endless&&run.Wave==run.WaveCount+2) Say("haven_endless",1,true);
                else if(!run.BossWave&&!run.Endless)
                {
                    if(sector!=radioSector) { radioSector=sector; Say(sector==0&&crashed?"haven_relaunch":SectorLines[Mathf.Clamp(sector,0,SectorLines.Length-1)],1,true); }
                    if(run.Wave==run.WaveCount) Say("warden_contact",1,true);
                }
            }
            if(running&&run.BossWave&&!bossSaid&&!run.DockActive&&run.ActiveEnemies>0) { bossSaid=true; Say("haven_boss",2,true); Say("warden_boss",1,true); }
            if(running&&!comboSaid&&run.Combo>=20) { comboSaid=true; Say("haven_combo",0); }
            if(run.State==RunState.Calibration) { if(radioOpen||radioQueue.Count>0) SilenceRadio(); radioWave=-1; radioSector=-1; radioEnded=false; }
            if(run.State==RunState.Results&&!radioEnded&&run.ArcadeRules)
            {
                radioEnded=true; if(!run.Won) crashed=true;
                if(!run.Won) Say("haven_defeat",2);
                else if(run.Endless) Say("haven_endless_end",2);
            }
            // How to use each ability, the first time it can be afforded.
            if(running&&!run.Launching&&!run.DockActive)
            {
                if(run.NovaReady) Say("haven_nova_hint",1,true);
                else if(run.Wave>=2&&run.Energy>=HandFleetRun.RollCost) Say("haven_roll_hint",1,true);
            }

            // The radio: the next waiting line starts when the one on air ends.
            bool paused=run.State==RunState.Paused;
            if(voice) { if(paused&&voice.isPlaying) voice.Pause(); else if(!paused) voice.UnPause(); }
            bool onAir=now-radioAt<radioSeconds;
            if(!onAir&&radioOpen)
            {
                radioOpen=false; if(sfx) sfx.Duck=1;
                if(sfx&&library&&radioQueue.Count==0) sfx.PlayUi(library.RadioClose,.45f);
            }
            if(!onAir&&radioQueue.Count>0&&!paused&&run.State!=RunState.Calibration) { var next=radioQueue[0]; radioQueue.RemoveAt(0); BeginLine(next); onAir=true; }
            bool radioShown=onAir&&run.State!=RunState.Calibration;
            if(radio.gameObject.activeSelf!=radioShown) radio.gameObject.SetActive(radioShown);
            if(radioShown)
            {
                // Below the fight as a rule; above the dock prompt while the upgrade cards are up, so it never covers one.
                radio.transform.localPosition=run.ViewEye+new Vector3(0,run.DockPadUp?.42f:-.34f,1.7f);
                radio.transform.rotation=Quaternion.LookRotation(radio.transform.position-view.position,Vector3.up);
                var c=radio.color; c.a=Mathf.Clamp01((radioSeconds-(now-radioAt))*2); radio.color=c;
            }
            float calloutAge=now-calloutAt; bool calloutShown=flying&&calloutAge<1.1f;
            if(callout.gameObject.activeSelf!=calloutShown) callout.gameObject.SetActive(calloutShown);
            if(calloutShown)
            {
                callout.transform.localPosition=run.ViewEye+new Vector3(0,.55f,2.2f);
                callout.transform.rotation=Quaternion.LookRotation(callout.transform.position-view.position,Vector3.up);
                float s=1+.25f*Mathf.Exp(-calloutAge*10); callout.transform.localScale=Vector3.one*s;
                var c=callout.color; c.a=Mathf.Clamp01((1.1f-calloutAge)*3); callout.color=c;
            }
            for(int i=0;i<PopupCount;i++)
            {
                float age=now-popupAt[i]; bool shown=flying&&age<PopupSeconds;
                var p=popups[i]; if(p.gameObject.activeSelf!=shown) p.gameObject.SetActive(shown);
                if(!shown) continue;
                p.transform.localPosition=popupFrom[i]+Vector3.up*(.05f+.12f*age/PopupSeconds);
                Face(p.transform);
                var c=p.color; c.a=Mathf.Clamp01((PopupSeconds-age)*3); p.color=c;
            }
            // At the ship: energy bar below it and the combo counter to its right.
            bool bar=flying&&run.ArcadeRules&&!run.Docked;
            if(barRoot.gameObject.activeSelf!=bar) barRoot.gameObject.SetActive(bar);
            if(bar)
            {
                barRoot.localPosition=run.Motor.Position; Face(barRoot);
                float e=Mathf.Clamp01(run.Energy/100f);
                barFill.SetPosition(0,new Vector3(-BarWidth*.5f,BarHeight,-.0005f));
                barFill.SetPosition(1,new Vector3(-BarWidth*.5f+BarWidth*Mathf.Max(e,.001f),BarHeight,-.0005f));
                bool ready=run.NovaReady; var want=ready?readyMaterial:fillMaterial;
                if(barFill.sharedMaterial!=want) barFill.sharedMaterial=want;
                barFill.widthMultiplier=ready?1+.25f*Mathf.Sin(now*10):1;
            }
            bool comboShown=flying&&run.Combo>=3;
            if(combo.gameObject.activeSelf!=comboShown) combo.gameObject.SetActive(comboShown);
            if(comboShown)
            {
                combo.text=run.Multiplier>1?$"{run.Combo} COMBO\nx{run.Multiplier}":$"{run.Combo} COMBO";
                combo.transform.localPosition=run.Motor.Position; Face(combo.transform);
                combo.transform.position+=view.right*.06f+view.up*.03f;
                var c=HudGold; c.a=.45f+.55f*Mathf.Clamp01(run.ComboLeft/HandFleetRun.ComboWindow); combo.color=c;
            }
            PresentDockHud(flying);
        }
    }
}
