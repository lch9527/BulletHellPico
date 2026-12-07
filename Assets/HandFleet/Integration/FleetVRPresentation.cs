using System;
using System.Linq;
using HandFleet.XR;
using UnityEngine;
namespace HandFleet.Integration
{
    // A scene-scoped lease: never modify the shared player prefab or other modes' settings.
    public sealed class FleetVRPresentation : IDisposable
    {
        readonly Camera[] cameras;readonly Color[] colors;readonly CameraClearFlags[] flags;readonly float[] fovs;
        readonly OVRPassthroughLayer[] layers;readonly bool[] enabled;
        readonly OVRManager manager;readonly bool passthrough;bool disposed;
        readonly PicoPassthrough pico;readonly bool picoWanted;
        // With a sky material the cameras draw it as their own skybox (a Skybox component this lease adds and removes).
        Camera[] skyCameras=Array.Empty<Camera>();CameraClearFlags[] skyFlags;Skybox[] skyboxes;Material[] skyMaterials;bool[] skyAdded;
        public FleetVRPresentation(GameObject player,Material sky=null)
        {
            cameras=player.GetComponentsInChildren<Camera>(true);colors=cameras.Select(c=>c.backgroundColor).ToArray();flags=cameras.Select(c=>c.clearFlags).ToArray();fovs=cameras.Select(c=>c.fieldOfView).ToArray();
            layers=player.GetComponentsInChildren<OVRPassthroughLayer>(true);enabled=layers.Select(l=>l.enabled).ToArray();
            manager=player.GetComponentInChildren<OVRManager>(true);if(manager){passthrough=manager.isInsightPassthroughEnabled;manager.isInsightPassthroughEnabled=false;}
            foreach(var l in layers)l.enabled=false;
            // PICO's portable player runs see-through behind the opaque chamber; pause it for the lease.
            pico=player.GetComponentInChildren<PicoPassthrough>(true);if(pico){picoWanted=pico.Wanted;pico.Wanted=false;}
            foreach(var c in cameras){c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.012f,.021f,.045f,1);}
            if(sky)UseSky(sky);
        }
        // Draws the sky material behind everything instead of the solid colour, until Dispose: on the player's cameras
        // and on any other camera given (the desktop preview camera does not sit under the player rig).
        public void UseSky(Material sky,params Camera[] more)
        {
            if(!sky||disposed||skyCameras.Length>0)return;
            skyCameras=cameras.Concat(more).Where(c=>c).Distinct().ToArray();int n=skyCameras.Length;
            skyFlags=new CameraClearFlags[n];skyboxes=new Skybox[n];skyMaterials=new Material[n];skyAdded=new bool[n];
            for(int i=0;i<n;i++)
            {
                var c=skyCameras[i];skyFlags[i]=c.clearFlags;
                var s=c.GetComponent<Skybox>();skyAdded[i]=!s;if(!s)s=c.gameObject.AddComponent<Skybox>();
                skyboxes[i]=s;skyMaterials[i]=s.material;s.material=sky;c.clearFlags=CameraClearFlags.Skybox;
            }
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            for(int i=0;i<cameras.Length;i++)if(cameras[i]){cameras[i].backgroundColor=colors[i];cameras[i].clearFlags=flags[i];cameras[i].fieldOfView=fovs[i];}
            if(manager)manager.isInsightPassthroughEnabled=passthrough;
            for(int i=0;i<layers.Length;i++)if(layers[i])layers[i].enabled=enabled[i];
            if(pico)pico.Wanted=picoWanted;
            for(int i=0;i<skyCameras.Length;i++)
            {
                if(skyCameras[i]&&Array.IndexOf(cameras,skyCameras[i])<0)skyCameras[i].clearFlags=skyFlags[i];
                if(!skyboxes[i])continue;
                if(!skyAdded[i]){skyboxes[i].material=skyMaterials[i];continue;}
                if(Application.isPlaying)UnityEngine.Object.Destroy(skyboxes[i]);else UnityEngine.Object.DestroyImmediate(skyboxes[i]);
            }
        }
    }
}
