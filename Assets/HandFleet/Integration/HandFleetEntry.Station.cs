using UnityEngine;

namespace HandFleet.Integration
{
    // The orbital test station (FleetArtAssets.Station): the player waits in the closed chamber between flights and
    // rises out of its roof into open space when a flight starts (FleetStation does the moving).
    public sealed partial class HandFleetEntry
    {
        FleetStation station;
        public FleetStation Station => station;
        // Flying, and also paused or waiting for the hand: out in space. Parked with the hangar open: inside the station.
        // After a crash the roof stays open until the wreck has burned out and the ship is back on its cradle.
        bool InSpace => Run.State==RunState.Running||Run.State==RunState.Recovering||Run.State==RunState.Paused||
                        Run.State==RunState.TrackingHold||(Run.State==RunState.Results&&!parked);

        // A copy of the sky material, turned so the panorama's front lies along the arena's forward. Null without a station.
        Material StationSky()
        {
            if(!Art||!Art.Station||!Art.Sky)return null;
            var sky=Own(Art.Sky);
            if(sky.HasProperty("_Rotation"))sky.SetFloat("_Rotation",Mathf.Repeat(Art.SkyYaw-Arena.eulerAngles.y,360));
            stationSky=sky;skyExposure=sky.HasProperty("_Exposure")?sky.GetFloat("_Exposure"):1;skyDim=0;
            return sky;
        }

        // Dense barrages (album W5): the sky and planet dim by up to 20% so the bullets own the contrast. Ramps from 20 to 60
        // hostile shots in the air and eases over about half a second either way.
        Material stationSky; float skyExposure=1,skyDim;
        public const int BarrageFrom=20,BarrageFull=60;
        public float SkyDim => skyDim;
        void DimSky(float dt)
        {
            if(!stationSky||!stationSky.HasProperty("_Exposure"))return;
            int hostile=0;
            if(Run.State==RunState.Running)foreach(var b in Run.Bullets)if(b.Active&&b.Hostile)hostile++;
            float target=.2f*Mathf.InverseLerp(BarrageFrom,BarrageFull,hostile);
            skyDim=Mathf.MoveTowards(skyDim,target,Mathf.Max(0,dt)*.4f);
            stationSky.SetFloat("_Exposure",skyExposure*(1-skyDim)*JourneyExposure);
        }

        bool BuildStation()
        {
            if(!Art||!Art.Station)return false;
            float floor=FloorDepth();
            var root=Instantiate(Art.Station,Arena,false);root.name="Orbital test station";
            root.transform.SetLocalPositionAndRotation(Vector3.down*floor,Quaternion.identity);
            station=root.GetComponent<FleetStation>();
            if(Art.Deck)
            {
                var deck=Instantiate(Art.Deck,Arena,false).transform;deck.name="Launch cradle";
                deck.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);FitPedestal(deck,floor);BindCradle(deck,floor);
            }
            FleetStation.Batch(root.transform.Find("Lift/Static"));
            FleetStation.Batch(root.transform.Find("Sinking/Static"));
            var sun=AimSun();station.SetSun(sun);BuildJourney(sun);
            station.Snap(false);
            return true;
        }

        // How far the floor lies below the arena origin (the parked ship), within what the pedestal can reach.
        float FloorDepth()
        {
            float h=Arena.position.y-Player.FloorHeight;
            return float.IsFinite(h)?Mathf.Clamp(h,.6f,1.6f):PedestalDesign;
        }

        // The pedestal is modelled for a dock 1.05 m above the floor: stretch its column so the foot stands on this floor.
        const float PedestalDesign=1.05f;
        static void FitPedestal(Transform deck,float floor)
        {
            Transform column=null,foot=null;
            foreach(var t in deck.GetComponentsInChildren<Transform>(true))
            {
                if(t.name=="Pedestal_Column")column=t;
                else if(t.name=="Pedestal_Base")foot=t;
            }
            if(!column||!foot)return;
            float top=-column.localPosition.y,length=PedestalDesign-top;
            if(length<=.01f)return;
            column.localScale=new Vector3(1,Mathf.Max(.05f,(floor-top)/length),1);
            var p=foot.localPosition;foot.localPosition=new Vector3(p.x,p.y+PedestalDesign-floor,p.z);
        }

        // The scene's directional light becomes the sun of the sky texture: it shines from Art.SunDirection.
        Light AimSun()
        {
            foreach(var go in gameObject.scene.GetRootGameObjects())
                foreach(var light in go.GetComponentsInChildren<Light>(true))
                {
                    if(light.type!=LightType.Directional)continue;
                    var toward=Arena.TransformDirection(Art.SunDirection.normalized);
                    light.transform.rotation=Quaternion.LookRotation(-toward,Vector3.up);
                    return light;
                }
            return null;
        }
    }
}
