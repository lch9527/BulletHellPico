using System.Collections.Generic;
using UnityEngine;

namespace HandFleet
{
    // The moving picture on a supply-dock card (2026-12-07 playtest: "now it is just text"). Each card loops a tiny demo
    // of what it does: DemoSeconds showing the ship now, then DemoSeconds with the card (VULCAN: 2 bullet streams, then 3;
    // BEAM LASER: a thin beam that stops at the first enemy, then a wide one through both; and so on). The approved
    // concept was drawn on a 280 x 170 canvas, so the drawing calls take canvas pixels (y down) and map them onto a
    // DemoWidth x DemoHeight window on the card. Everything is drawn with pooled line renderers, redrawn each frame.
    public sealed class ArcadeCardDemo
    {
        public const float DemoSeconds=3f, DemoWidth=.084f, DemoHeight=.044f, DemoTop=.05f;
        const float Canvas=280, CanvasHeight=170, Depth=-.0065f, Px=DemoWidth/Canvas;
        const float Thin=.0009f, Stroke=.0014f, Bold=.0022f;
        readonly Transform root; readonly List<LineRenderer> pool=new(); int used;
        readonly Material cyan,gold,threat,lime,ivory,dim;

        public ArcadeCardDemo(Transform card,Material cyan,Material gold,Material threat,Material lime,Material ivory,Material dim)
        {
            root=FleetGeometry.Root(card,"Demo"); this.cyan=cyan; this.gold=gold; this.threat=threat; this.lime=lime; this.ivory=ivory; this.dim=dim;
        }
        public int Lines=>used;

        // Card-local point for a canvas pixel.
        static Vector3 P(float x,float y)=>new Vector3((x/Canvas-.5f)*DemoWidth,DemoTop-y/CanvasHeight*DemoHeight,Depth);
        LineRenderer Next(Material material,float width,int count,bool loop=false)
        {
            if(used==pool.Count)
            {
                var made=FleetGeometry.Line(root,"Stroke",material,width,count,loop); made.useWorldSpace=false; made.numCapVertices=2;
                made.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; made.receiveShadows=false; pool.Add(made);
            }
            var line=pool[used++]; if(!line.gameObject.activeSelf) line.gameObject.SetActive(true);
            line.sharedMaterial=material; line.startWidth=line.endWidth=width; line.positionCount=count; line.loop=loop;
            return line;
        }
        void Seg(float x0,float y0,float x1,float y1,Material m,float width) { var l=Next(m,width,2); l.SetPosition(0,P(x0,y0)); l.SetPosition(1,P(x1,y1)); }
        void Dot(float x,float y,float radius,Material m)=>Seg(x-radius*.3f,y,x+radius*.3f,y,m,radius*2*Px);
        void Bar(float x,float y,float w,float h,Material m) { if(w>.5f) Seg(x,y+h*.5f,x+w,y+h*.5f,m,h*Px); }
        void Ship(float x,float y,float s,Material m=null)
        {
            var l=Next(m??cyan,Stroke,4,true);
            l.SetPosition(0,P(x,y-14*s)); l.SetPosition(1,P(x+11*s,y+9*s)); l.SetPosition(2,P(x,y+4*s)); l.SetPosition(3,P(x-11*s,y+9*s));
        }
        void Enemy(float x,float y,float r,Material m)
        {
            var l=Next(m,Stroke,4,true);
            l.SetPosition(0,P(x,y-r)); l.SetPosition(1,P(x+r,y)); l.SetPosition(2,P(x,y+r)); l.SetPosition(3,P(x-r,y));
        }
        void Circle(float x,float y,float r,Material m,float width,float squash=1)
        {
            const int n=28; var l=Next(m,width,n,true);
            for(int i=0;i<n;i++) { float a=i*Mathf.PI*2/n; l.SetPosition(i,P(x+Mathf.Cos(a)*r,y+Mathf.Sin(a)*r*squash)); }
        }

        // t: seconds into the current half (0..DemoSeconds); upgraded: the "with card" half.
        // level: the track's level now (weapon cards), so the Vulcan draws the right number of streams.
        public void Draw(FleetDockCard card,float t,bool upgraded,int level=1)
        {
            used=0;
            switch(card)
            {
                case FleetDockCard.Vulcan: Vulcan(t,HandFleetRun.VulcanStreams(upgraded?level+1:level)); break;
                case FleetDockCard.Laser: Beam(t,upgraded); break;
                case FleetDockCard.Homing: Homing(t,upgraded); break;
                case FleetDockCard.Magnet: Magnet(t,upgraded); break;
                case FleetDockCard.Overcharge: Overcharge(t,upgraded); break;
                case FleetDockCard.ShieldCell: Shield(t,upgraded); break;
                default: Nova(t,upgraded); break;
            }
            for(int i=used;i<pool.Count;i++) if(pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        }
        public void Hide() { used=0; foreach(var l in pool) if(l.gameObject.activeSelf) l.gameObject.SetActive(false); }

        // One more bullet stream (2 then 3 at the usual level).
        void Vulcan(float t,int n)
        {
            Ship(140,140,1.1f); float spread=n>=4?16:n==3?22:30;
            for(int k=0;k<n;k++)
            {
                float x=140+(k-(n-1)*.5f)*spread;
                for(int j=0;j<6;j++) { float y=120-((t*260+j*30)%120); Seg(x,y,x,y+9,gold,Bold); }
            }
        }
        // A thin beam stops at the first enemy; the wide one goes through both.
        void Beam(float t,bool up)
        {
            Ship(140,140,1.1f);
            if(up) Seg(140,126,140,10,gold,14*Px*1.4f); else Seg(140,126,140,97,cyan,5*Px*1.4f);
            bool flash=(t%.4f)<.2f;
            Enemy(140,40,12,up&&flash?ivory:threat); Enemy(140,85,12,flash?ivory:threat);
        }
        // Straight shots miss the enemies off to the side; missiles curve onto them.
        void Homing(float t,bool up)
        {
            Ship(140,140,1.1f);
            Enemy(60,40,11,threat); Enemy(220,55,11,threat);
            if(!up) { for(int j=0;j<5;j++) { float y=120-((t*260+j*24)%120); Seg(140,y,140,y+9,gold,Bold); } return; }
            for(int k=0;k<2;k++)
            {
                float p=(t*.8f+k*.5f)%1, tx=k==0?60:220, ty=k==0?40:55, cx=140+(k==0?-90:90), cy=110;
                const int n=8; var trail=Next(gold,Thin,n); Vector2 head=default;
                for(int i=0;i<n;i++)
                {
                    float s=p*i/(n-1), u=1-s;
                    head=new Vector2(u*u*140+2*u*s*cx+s*s*tx,u*u*130+2*u*s*cy+s*s*ty); trail.SetPosition(i,P(head.x,head.y));
                }
                Dot(head.x,head.y,4,gold);
            }
        }
        // The pull ring doubles; the shards inside it fly to the ship.
        void Magnet(float t,bool up)
        {
            float reach=up?70:35; Circle(140,95,reach,dim,Thin,.7f); Ship(140,100,1);
            for(int k=0;k<8;k++)
            {
                float a=k*.785f+t*.4f, d0=78, p=d0*.7f<=reach?(t*.9f+k*.13f)%1:0, d=d0*(1-p);
                Dot(140+Mathf.Cos(a)*d,95+Mathf.Sin(a)*d*.7f,4,lime);
            }
        }
        // Heavier shots: the enemy's bar empties sooner.
        void Overcharge(float t,bool up)
        {
            Ship(140,140,1.1f);
            float p=(t%1.2f)/1.2f, hp=Mathf.Max(0,1-p*(up?1.6f:1));
            Enemy(140,45,16,hp>0?threat:dim); Bar(100,14,80,6,dim); Bar(100,14,80*hp,6,threat);
            for(int j=0;j<5;j++) { float y=120-((t*260+j*24)%70)+10; Seg(140,y,140,y+(up?11:9),up?gold:ivory,up?Bold*1.4f:Stroke); }
        }
        // One shield pip, then all four refill and the ring brightens.
        void Shield(float t,bool up)
        {
            int lit=up?Mathf.Min(4,1+Mathf.FloorToInt((t%2)*3)):1;
            for(int i=0;i<4;i++) Bar(108+i*16,14,12,6,i<lit?cyan:dim);
            Ship(140,105,1.2f);
            Circle(140,100,34+(up?Mathf.Sin(t*6)*2:0),up?cyan:dim,up?Bold:Thin);
        }
        // The NOVA meter fills half again as fast, then the blast.
        void Nova(float t,bool up)
        {
            float q=(t*.45f*(up?1.5f:1))%1.25f, p=Mathf.Min(1,q);
            Bar(40,150,200,8,dim); Bar(40,150,200*p,8,p>=1?gold:cyan);
            Ship(140,100,1);
            if(q>=1) Circle(140,95,Mathf.Min((q-1)*400,120),gold,Bold);
        }
    }
}
