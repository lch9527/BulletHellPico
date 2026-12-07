using UnityEngine;

namespace HandFleet
{
    // The supply dock as the player sees it (rules in ArcadeDock): a ring on the pad that closes as the ship settles, a
    // prompt with the seconds left, and three hologram cards. A card grows and fills its bar while a hand is on it.
    public sealed partial class ArcadePresentation
    {
        const float CardWidth=.1f, CardHeight=.13f, CardScale=1.3f;
        Transform dockRoot; LineRenderer padRing,padFill; TextMesh dockPrompt; Material padMaterial,padFillMaterial,cardBarMaterial;
        readonly Transform[] cards=new Transform[3]; readonly TextMesh[] cardNames=new TextMesh[3], cardEffects=new TextMesh[3];
        readonly LineRenderer[] cardBars=new LineRenderer[3]; readonly FleetDockCard[] cardShown=new FleetDockCard[3];
        // 2026-12-07: each card also shows a looping demo of its effect, "NOW" then "WITH CARD" (ArcadeCardDemo).
        readonly TextMesh[] cardLevels=new TextMesh[3], tagsNow=new TextMesh[3], tagsWith=new TextMesh[3];
        readonly ArcadeCardDemo[] demos=new ArcadeCardDemo[3]; readonly int[] demoLevels=new int[3];
        Material demoThreat,demoLime,demoIvory,demoDim; float demoFrom;
        static readonly Color TagIdle=new Color(.45f,.6f,.7f), DemoDim=new Color(.16f,.28f,.38f), DemoLime=new Color(.72f,.94f,.42f);
        int cardsFor=-1, hovered=-1;

        void BuildDockHud()
        {
            if(dockRoot||run==null) return;
            dockRoot=FleetGeometry.Root(transform,"Supply dock");
            padMaterial=HudMaterial("Dock pad ring",HudCyan); padFillMaterial=HudMaterial("Dock pad fill",HudGold); cardBarMaterial=HudMaterial("Dock card bar",HudGold);
            demoThreat=HudMaterial("Card demo threat",HudThreat); demoLime=HudMaterial("Card demo shard",DemoLime); demoIvory=HudMaterial("Card demo ivory",HudIvory); demoDim=HudMaterial("Card demo dim",DemoDim);
            var pad=FleetGeometry.Root(dockRoot,"Pad"); pad.localPosition=HandFleetRun.DockPoint; pad.localRotation=Quaternion.Euler(90,0,0);
            padRing=FleetGeometry.Line(pad,"Pad ring",padMaterial,.003f,40,true); FleetGeometry.Ring(padRing,HandFleetRun.DockRadius);
            padFill=FleetGeometry.Line(pad,"Pad closing ring",padFillMaterial,.004f,40,true); FleetGeometry.Ring(padFill,HandFleetRun.DockRadius);
            dockPrompt=FleetGeometry.Text(dockRoot,"Dock prompt",.0042f,48,TextAnchor.MiddleCenter,HudGold);
            dockPrompt.transform.localPosition=new Vector3(0,.3f,.1f);
            for(int i=0;i<3;i++)
            {
                cards[i]=FleetGeometry.Root(dockRoot,"Upgrade card "+i); cards[i].localPosition=HandFleetRun.CardPosition(i);
                // Everything on the card sits under one scaled root, so the card can grow under a hand on its own.
                var card=FleetGeometry.Root(cards[i],"Face"); card.localScale=Vector3.one*CardScale;
                if(library&&library.UpgradeCard)
                {
                    // The card model's face is its +Z side; the root's +Z points away from the viewer.
                    var frame=Instantiate(library.UpgradeCard,card,false).transform; frame.name="Frame"; frame.localRotation=Quaternion.Euler(0,180,0);
                    foreach(var r in frame.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows=false; }
                }
                else
                {
                    var outline=FleetGeometry.Line(card,"Frame",padMaterial,.0025f,4,true); outline.useWorldSpace=false;
                    float w=CardWidth*.5f,h=CardHeight*.5f;
                    outline.SetPosition(0,new Vector3(-w,-h,0)); outline.SetPosition(1,new Vector3(w,-h,0)); outline.SetPosition(2,new Vector3(w,h,0)); outline.SetPosition(3,new Vector3(-w,h,0));
                }
                // Top to bottom: NOW / WITH CARD tags, the demo window, name, level step, one-line effect, hold bar.
                tagsNow[i]=FleetGeometry.Text(card,"Tag now",.0012f,48,TextAnchor.MiddleLeft,TagIdle); tagsNow[i].transform.localPosition=new Vector3(-.042f,.057f,-.006f); tagsNow[i].text="NOW";
                tagsWith[i]=FleetGeometry.Text(card,"Tag with card",.0012f,48,TextAnchor.MiddleRight,TagIdle); tagsWith[i].transform.localPosition=new Vector3(.042f,.057f,-.006f); tagsWith[i].text="WITH CARD";
                demos[i]=new ArcadeCardDemo(card,padMaterial,padFillMaterial,demoThreat,demoLime,demoIvory,demoDim);
                cardNames[i]=FleetGeometry.Text(card,"Name",.0016f,48,TextAnchor.MiddleCenter,HudGold); cardNames[i].transform.localPosition=new Vector3(0,-.003f,-.006f);
                cardLevels[i]=FleetGeometry.Text(card,"Level",.0015f,48,TextAnchor.MiddleCenter,HudCyan); cardLevels[i].transform.localPosition=new Vector3(0,-.019f,-.006f);
                cardEffects[i]=FleetGeometry.Text(card,"Effect",.0012f,48,TextAnchor.MiddleCenter,HudIvory); cardEffects[i].transform.localPosition=new Vector3(0,-.036f,-.006f);
                var bar=cardBars[i]=FleetGeometry.Line(card,"Hold bar",cardBarMaterial,.005f,2); bar.useWorldSpace=false;
            }
            dockRoot.gameObject.SetActive(false);
        }
        void OnDestroyDockHud() { foreach(var m in new[]{padMaterial,padFillMaterial,cardBarMaterial,demoThreat,demoLime,demoIvory,demoDim}) if(m) Destroy(m); }

        // Breaks a label into lines of at most width characters at its spaces.
        static string Wrap(string text,int width)
        {
            var result=new System.Text.StringBuilder(); int line=0;
            foreach(var word in text.Split(' '))
            {
                if(line>0&&line+1+word.Length>width) { result.Append('\n'); line=0; }
                else if(line>0) { result.Append(' '); line++; }
                result.Append(word); line+=word.Length;
            }
            return result.ToString();
        }

        void PresentDockHud(bool flying)
        {
            if(!dockRoot) return;
            bool shown=flying&&run.ArcadeRules&&(run.DockOffered||run.Docked);
            if(dockRoot.gameObject.activeSelf!=shown) dockRoot.gameObject.SetActive(shown);
            if(!shown) { cardsFor=-1; hovered=-1; foreach(var d in demos) d?.Hide(); return; }
            float now=Time.unscaledTime; bool docked=run.Docked;
            // The cards are drawn once per dock; their text does not change while it is open.
            if(cardsFor!=run.DockCount*2+(run.BossWave?1:0)||cardShown[0]!=run.DockCards[0]||cardShown[1]!=run.DockCards[1]||cardShown[2]!=run.DockCards[2])
            {
                cardsFor=run.DockCount*2+(run.BossWave?1:0); demoFrom=now;
                var flight=run.FlightLoadout;
                for(int i=0;i<3;i++)
                {
                    var c=cardShown[i]=run.DockCards[i];
                    cardNames[i].text=run.CardName(c); cardLevels[i].text=run.CardLevel(c); cardEffects[i].text=Wrap(run.CardEffect(c),22);
                    demoLevels[i]=c switch { FleetDockCard.Vulcan=>flight.Vulcan, FleetDockCard.Laser=>flight.Laser, FleetDockCard.Homing=>flight.Homing, FleetDockCard.Magnet=>flight.Magnet, _=>0 };
                }
            }
            // Pad: a gold ring closes onto the pad ring as the ship settles; solid gold once it has locked on.
            float settle=run.DockProgress;
            padFill.transform.localScale=Vector3.one*(docked?1:Mathf.Lerp(1.7f,1,settle));
            padFill.gameObject.SetActive(docked||settle>0);
            padRing.widthMultiplier=docked?.003f:.003f*(1+.3f*Mathf.Sin(now*6));
            dockPrompt.text=docked?"TOUCH A CARD":"DOCK TO UPGRADE\n"+Mathf.CeilToInt(run.DockLeft);
            Face(dockPrompt.transform);
            int hover=run.DockHover;
            if(hover!=hovered) { hovered=hover; if(hover>=0&&sfx&&library) sfx.PlayUi(library.CardHover,.5f); }
            for(int i=0;i<3;i++)
            {
                var card=cards[i]; Face(card);
                bool on=docked&&hover==i;
                card.localScale=Vector3.one*Mathf.MoveTowards(card.localScale.x,on?1.15f:1,Time.unscaledDeltaTime*2.5f);
                // Before the ship has docked the cards are a preview: dimmer, and they bob a little.
                float alpha=docked?1:.55f;
                var n=HudGold; n.a=alpha; cardNames[i].color=n; var e=HudIvory; e.a=alpha; cardEffects[i].color=e;
                card.localPosition=HandFleetRun.CardPosition(i)+(docked?Vector3.zero:Vector3.up*(.004f*Mathf.Sin(now*2+i)));
                float clock=now-demoFrom, half=clock%ArcadeCardDemo.DemoSeconds; bool upgraded=Mathf.FloorToInt(clock/ArcadeCardDemo.DemoSeconds)%2==1;
                demos[i].Draw(cardShown[i],half,upgraded,demoLevels[i]);
                tagsNow[i].color=upgraded?TagIdle:HudGold; tagsWith[i].color=upgraded?HudGold:TagIdle;
                var l=HudCyan; l.a=alpha; cardLevels[i].color=l;
                float fill=on?run.CardProgress:0; var bar=cardBars[i];
                if(bar.gameObject.activeSelf!=fill>0) bar.gameObject.SetActive(fill>0);
                if(fill>0)
                {
                    float w=CardWidth*.4f;
                    bar.SetPosition(0,new Vector3(-w,-CardHeight*.5f+.012f,-.006f)); bar.SetPosition(1,new Vector3(-w+2*w*fill,-CardHeight*.5f+.012f,-.006f));
                }
            }
        }
    }
}
