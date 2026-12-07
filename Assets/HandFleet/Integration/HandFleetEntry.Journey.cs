using UnityEngine;

namespace HandFleet.Integration
{
    // The flight's journey (2026-12 playtest: "environments are monotonous"). The run moves through sectors
    // (HandFleetRun.Sector): station approach over Earth, high orbit, the lunar belt and the rift. On each warp the sky
    // dips while streaks rush past, the panorama swaps to the sector's (FleetArtAssets.Sectors, rendered in Blender), the
    // sun turns to its new direction and colour, and the sector's props (asteroids, satellites, wreckage) drift past at
    // 8 to 25 m. Parked in the station everything returns to sector 0.
    public sealed partial class HandFleetEntry
    {
        const float JourneyWarpSeconds=HandFleetRun.SectorWarpSeconds;
        const int StreakCount=40;
        Light journeySun; Texture journeyBaseSky; Quaternion journeyBaseSunRotation; Color journeyBaseSunColor;
        int journeyShown, journeyTarget; float journeyStart=-10; bool journeySwapped=true, journeyReady;
        Quaternion journeyFromRotation,journeyToRotation; Color journeyFromColor,journeyToColor; float journeyFromScale=1,journeyToScale=1;
        Transform journeyRoot; Transform[][] journeyProps; Vector3[][] journeySpin; LineRenderer[] streaks; Vector3[] streakAt;
        float JourneyExposure { get; set; }=1;

        void BuildJourney(Light sun)
        {
            journeySun=sun; JourneyExposure=1;
            if(!Run.ArcadeRules||Art==null||Art.Sectors==null||Art.Sectors.Length==0) return;
            journeyBaseSky=stationSky&&stationSky.HasProperty("_Tex")?stationSky.GetTexture("_Tex"):null;
            if(sun){journeyBaseSunRotation=sun.transform.rotation;journeyBaseSunColor=sun.color;}
            journeyRoot=FleetGeometry.Root(Arena,"Journey props");
            journeyProps=new Transform[Art.Sectors.Length][]; journeySpin=new Vector3[Art.Sectors.Length][];
            var random=new System.Random(1206);
            for(int s=0;s<Art.Sectors.Length;s++)
            {
                var props=Art.Sectors[s].Props; int count=props==null||props.Length==0?0:s==2?16:9;
                journeyProps[s]=new Transform[count]; journeySpin[s]=new Vector3[count];
                for(int i=0;i<count;i++)
                {
                    var source=props[i%props.Length]; if(!source) continue;
                    var prop=Instantiate(source,journeyRoot,false).transform; prop.name=$"Sector {s} prop {i}";
                    foreach(var r in prop.GetComponentsInChildren<Renderer>()){r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;}
                    // Placed around the play window but never straight ahead, where the enemies fly.
                    float az,el;
                    do{az=Mathf.Lerp(-120,120,(float)random.NextDouble());el=Mathf.Lerp(-35,40,(float)random.NextDouble());}while(Mathf.Abs(az)<25&&Mathf.Abs(el)<18);
                    float distance=Mathf.Lerp(8,25,(float)random.NextDouble());
                    prop.localPosition=Quaternion.Euler(-el,az,0)*Vector3.forward*distance;
                    prop.localRotation=Quaternion.Euler((float)random.NextDouble()*360,(float)random.NextDouble()*360,(float)random.NextDouble()*360);
                    float size=Bounds(prop); bool rock=source.name.StartsWith("A0");
                    float want=rock?Mathf.Lerp(1.2f,4.5f,(float)random.NextDouble()):Mathf.Lerp(2.5f,4f,(float)random.NextDouble());
                    if(size>1e-3f) prop.localScale*=want/size;
                    journeySpin[s][i]=new Vector3((float)random.NextDouble()-.5f,(float)random.NextDouble()-.5f,(float)random.NextDouble()-.5f)*(rock?14:5);
                    prop.gameObject.SetActive(false);
                    journeyProps[s][i]=prop;
                }
            }
            streaks=new LineRenderer[StreakCount]; streakAt=new Vector3[StreakCount];
            var streakRoot=FleetGeometry.Root(Arena,"Warp streaks");
            for(int i=0;i<StreakCount;i++)
            {
                var line=streaks[i]=FleetGeometry.Line(streakRoot,"Streak "+i,Cyan,.012f,2); line.useWorldSpace=false;
                line.startColor=new Color(.75f,.95f,1,1); line.endColor=new Color(.3f,.6f,1,0);
                float a=(float)random.NextDouble()*Mathf.PI*2, radius=Mathf.Lerp(.7f,3.5f,(float)random.NextDouble());
                streakAt[i]=new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius*.8f,Mathf.Lerp(0,14,(float)random.NextDouble()));
                line.gameObject.SetActive(false);
            }
            journeyReady=true;
        }
        static float Bounds(Transform t)
        {
            var renderers=t.GetComponentsInChildren<Renderer>(); if(renderers.Length==0) return 0;
            var b=renderers[0].bounds; foreach(var r in renderers) b.Encapsulate(r.bounds);
            return Mathf.Max(b.size.x,Mathf.Max(b.size.y,b.size.z));
        }

        Quaternion SectorSunRotation(int sector)
        {
            if(sector<=0||!Arena) return journeyBaseSunRotation;
            var toward=Arena.TransformDirection(Art.Sectors[sector].SunDirection.normalized);
            return Quaternion.LookRotation(-toward,Vector3.up);
        }
        Color SectorSunColor(int sector)=>sector<=0?journeyBaseSunColor:Art.Sectors[sector].Light;
        float SectorSunScale(int sector)=>sector<=0?1:Mathf.Max(.05f,Art.Sectors[sector].Intensity);

        void PresentJourney(bool inSpace)
        {
            if(!journeyReady) return;
            int want=inSpace&&Run.ArcadeRules?Mathf.Clamp(Run.Sector,0,Art.Sectors.Length-1):0;
            float now=Time.unscaledTime;
            if(want!=journeyTarget)
            {
                journeyTarget=want; journeyStart=now; journeySwapped=false;
                if(journeySun){journeyFromRotation=journeySun.transform.rotation;journeyFromColor=journeySun.color;}
                journeyFromScale=station?station.SunScale:1;
                journeyToRotation=SectorSunRotation(want); journeyToColor=SectorSunColor(want); journeyToScale=SectorSunScale(want);
            }
            float t=Mathf.Clamp01((now-journeyStart)/JourneyWarpSeconds);
            // Parked or crashed back into the station: no warp show, just a quiet swap behind the closed roof.
            bool show=inSpace&&t<1;
            JourneyExposure=show?1-.9f*Mathf.Pow(Mathf.Sin(t*Mathf.PI),2):1;
            if(!journeySwapped&&(t>=.5f||!inSpace))
            {
                journeySwapped=true; journeyShown=journeyTarget;
                var sky=journeyShown>0?Art.Sectors[journeyShown].Sky:journeyBaseSky;
                if(stationSky&&sky&&stationSky.HasProperty("_Tex")) stationSky.SetTexture("_Tex",sky);
                for(int s=0;s<journeyProps.Length;s++) foreach(var p in journeyProps[s]) if(p) p.gameObject.SetActive(s==journeyShown);
            }
            if(journeySun&&t<=1)
            {
                float k=Mathf.SmoothStep(0,1,t);
                journeySun.transform.rotation=Quaternion.Slerp(journeyFromRotation,journeyToRotation,k);
                journeySun.color=Color.Lerp(journeyFromColor,journeyToColor,k);
                if(station) station.ScaleSun(Mathf.Lerp(journeyFromScale,journeyToScale,k));
            }
            // Props drift toward and past the player: the fleet is flying on.
            float dt=Run.State==RunState.Running?Time.deltaTime:0;
            if(journeyShown>0&&dt>0)
            {
                var props=journeyProps[journeyShown]; var spin=journeySpin[journeyShown];
                for(int i=0;i<props.Length;i++)
                {
                    var p=props[i]; if(!p) continue;
                    var at=p.localPosition+Vector3.back*(.45f*dt);
                    if(at.z<-12) at.z+=36;
                    p.localPosition=at; p.Rotate(spin[i]*dt,Space.Self);
                }
            }
            bool streaking=show&&!reduced;
            for(int i=0;i<streaks.Length;i++)
            {
                var line=streaks[i]; if(line.gameObject.activeSelf!=streaking) line.gameObject.SetActive(streaking);
                if(!streaking) continue;
                var eye=Arena.InverseTransformPoint(Player.ViewCamera.transform.position);
                float speed=Mathf.Sin(t*Mathf.PI), z=Mathf.Repeat(streakAt[i].z-(now-journeyStart)*22,16)-2;
                var head=eye+new Vector3(streakAt[i].x,streakAt[i].y,z);
                line.SetPosition(0,head); line.SetPosition(1,head+Vector3.forward*(.3f+3.5f*speed));
                line.widthMultiplier=.4f+.8f*speed;
            }
        }
    }
}
