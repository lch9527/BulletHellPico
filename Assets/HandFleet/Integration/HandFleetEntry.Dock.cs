using UnityEngine;

namespace HandFleet.Integration
{
    // The launch cradle's pedestal stood in the middle of the view for the whole flight (2026-12 playtest). In arcade
    // it now sinks into the floor once the ship has launched and comes back up only when it is needed: between flights,
    // and as the supply dock after each sector warp and before the boss (HandFleetRun.DockPadUp).
    public sealed partial class HandFleetEntry
    {
        const float CradleSinkSeconds=.6f, CradleRiseSeconds=.9f;
        Transform cradle; float cradleDown, cradleDepth;
        // 0 = standing, 1 = fully sunk (and hidden).
        public float CradleDown => cradleDown;
        void BindCradle(Transform deck,float floor) { cradle=deck; cradleDepth=floor+.3f; cradleDown=0; }
        void PresentCradle(float dt)
        {
            if(!cradle) return;
            bool up=!Run.ArcadeRules||Idle||Run.DockPadUp;
            cradleDown=Mathf.MoveTowards(cradleDown,up?0:1,Mathf.Max(0,dt)/(up?CradleRiseSeconds:CradleSinkSeconds));
            bool shown=cradleDown<1;
            if(cradle.gameObject.activeSelf!=shown) cradle.gameObject.SetActive(shown);
            if(shown) cradle.localPosition=Vector3.down*(Mathf.SmoothStep(0,1,cradleDown)*cradleDepth);
        }
    }
}
